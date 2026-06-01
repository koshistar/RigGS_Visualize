using UnityEngine;
using System.Collections.Generic;
using System.IO;
using System;
using System.Globalization;

/// <summary>
/// Loads PLY files (ASCII and binary formats) exported by bake_animation.py.
/// ASCII format: x y z r g b per line
/// Binary format: binary_little_endian, 6 properties (x,y,z float32, r,g,b uint8)
/// </summary>
public class PlyLoader
{
    public struct Point
    {
        public Vector3 position;
        public Color color;
    }

    public struct PlyData
    {
        public Point[] points;
        public int vertexCount;
        public int jointCount; // Last N vertices are skeleton joints (color: red=255,0,0)

        public Point[] GetGaussians()
        {
            if (jointCount >= vertexCount) return new Point[0];
            int n = vertexCount - jointCount;
            Point[] g = new Point[n];
            Array.Copy(points, 0, g, 0, n);
            return g;
        }

        public Point[] GetJoints()
        {
            if (jointCount <= 0) return new Point[0];
            Point[] j = new Point[jointCount];
            Array.Copy(points, vertexCount - jointCount, j, 0, jointCount);
            return j;
        }
    }

    /// <summary>
    /// Load a PLY file. Auto-detects ASCII vs binary format from header.
    /// </summary>
    public static PlyData Load(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read);

        // Read header to detect format and vertex count
        string headerFirst = "";
        string format = "";
        int vertexCount = 0;
        bool headerEnd = false;
        long headerByteLength = 0;

        // Use StreamReader for header parsing (text)
        using (var reader = new StreamReader(fs, System.Text.Encoding.ASCII, false, 4096, true))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                headerByteLength += System.Text.Encoding.ASCII.GetByteCount(line) + 1; // +1 for newline
                if (line.StartsWith("format "))
                    format = line.Substring(7).Trim();
                if (line.StartsWith("element vertex "))
                    vertexCount = int.Parse(line.Substring(15).Trim());
                if (line == "end_header")
                {
                    headerEnd = true;
                    break;
                }
            }
        }

        if (!headerEnd || vertexCount <= 0)
            throw new Exception($"Invalid PLY header in {path}");

        bool isAscii = format.StartsWith("ascii", StringComparison.OrdinalIgnoreCase);
        bool isBinary = format.StartsWith("binary_little_endian", StringComparison.OrdinalIgnoreCase);

        if (!isAscii && !isBinary)
            throw new Exception($"Unsupported PLY format: {format}");

        var points = new Point[vertexCount];

        // Seek to data start
        fs.Seek(headerByteLength, SeekOrigin.Begin);

        if (isAscii)
        {
            using var reader = new StreamReader(fs, System.Text.Encoding.ASCII);
            for (int i = 0; i < vertexCount; i++)
            {
                string line = reader.ReadLine();
                if (line == null) break;
                string[] parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 6) continue;

                float x = float.Parse(parts[0], CultureInfo.InvariantCulture);
                float y = float.Parse(parts[1], CultureInfo.InvariantCulture);
                float z = float.Parse(parts[2], CultureInfo.InvariantCulture);
                byte r = byte.Parse(parts[3], CultureInfo.InvariantCulture);
                byte g = byte.Parse(parts[4], CultureInfo.InvariantCulture);
                byte b = byte.Parse(parts[5], CultureInfo.InvariantCulture);

                points[i] = new Point
                {
                    position = new Vector3(x, y, z),
                    color = new Color32(r, g, b, 255)
                };
            }
        }
        else // binary_little_endian
        {
            using var br = new BinaryReader(fs);
            for (int i = 0; i < vertexCount; i++)
            {
                float x = br.ReadSingle();
                float y = br.ReadSingle();
                float z = br.ReadSingle();
                byte r = br.ReadByte();
                byte g = br.ReadByte();
                byte b = br.ReadByte();

                points[i] = new Point
                {
                    position = new Vector3(x, y, z),
                    color = new Color32(r, g, b, 255)
                };
            }
        }

        // Detect joint count: count trailing red points (255,0,0)
        int jointCount = 0;
        for (int i = vertexCount - 1; i >= 0; i--)
        {
            var c = points[i].color;
            if (Mathf.Approximately(c.r, 1f) && Mathf.Approximately(c.g, 0f) && Mathf.Approximately(c.b, 0f))
                jointCount++;
            else
                break;
        }

        return new PlyData
        {
            points = points,
            vertexCount = vertexCount,
            jointCount = jointCount
        };
    }
}
