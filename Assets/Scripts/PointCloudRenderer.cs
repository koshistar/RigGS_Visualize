using UnityEngine;
using System.IO;

public class PointCloudRenderer : MonoBehaviour
{
    [Header("Rendering")]
    public Mesh pointMesh;
    public Material pointMaterial;
    public float pointSize = 0.015f;

    [Header("Data")]
    public string plyDirectory = "";
    public int frameCount = 50;

    [Header("Transform")]
    public Transform modelRoot;

    private PlyLoader.Point[][] allFrames;
    private ComputeBuffer colorBuffer;
    private int currentFrame = 0;
    private int batchSize = 1023;
    private Vector4[] colorCache = new Vector4[1023];

    void Start()
    {
        if (pointMesh == null)
            pointMesh = CreateQuadMesh();

        if (pointMaterial == null)
        {
            var shader = Shader.Find("RigGS/PointCloud");
            if (shader == null)
            {
                Debug.LogError("Shader 'RigGS/PointCloud' not found. Ensure PointCloudShader.shader is in the project.");
                return;
            }
            pointMaterial = new Material(shader);
            pointMaterial.enableInstancing = true;
        }

        LoadAllFrames();
    }

    Mesh CreateQuadMesh()
    {
        var mesh = new Mesh();
        float hs = 1f;
        mesh.vertices = new Vector3[] {
            new(-hs, -hs, 0), new(hs, -hs, 0),
            new(-hs, hs, 0), new(hs, hs, 0)
        };
        mesh.uv = new Vector2[] { new(0,0), new(1,0), new(0,1), new(1,1) };
        mesh.triangles = new int[] { 0, 2, 1, 2, 3, 1 };
        mesh.RecalculateNormals();
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);
        return mesh;
    }

    void LoadAllFrames()
    {
        if (string.IsNullOrEmpty(plyDirectory))
            plyDirectory = Path.Combine(Application.dataPath, "Data", "ply_frames");

        allFrames = new PlyLoader.Point[frameCount][];
        int loaded = 0;

        for (int f = 0; f < frameCount; f++)
        {
            string path = Path.Combine(plyDirectory, $"frame_{f:0000}.ply");
            if (!File.Exists(path))
            {
                if (f < 3) Debug.LogWarning($"Missing PLY: {path}");
                continue;
            }

            try
            {
                var data = PlyLoader.Load(path);
                allFrames[f] = data.GetGaussians();
                loaded++;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"Failed to load PLY {path}: {ex.Message}");
            }
        }

        Debug.Log($"PointCloudRenderer: {loaded}/{frameCount} frames loaded");
        if (loaded > 0 && allFrames[0] != null)
            Debug.Log($"  Frame 0: {allFrames[0].Length} gaussians, first pos={allFrames[0][0].position}, color={allFrames[0][0].color}");
    }

    public void SetFrame(int frame)
    {
        currentFrame = Mathf.Clamp(frame, 0, frameCount - 1);
        ReleaseBuffer();
    }

    void Update()
    {
        if (allFrames == null) return;
        var gaussians = allFrames[currentFrame];
        if (gaussians == null || gaussians.Length == 0) return;

        // Recreate buffer if needed
        if (colorBuffer == null || colorBuffer.count != gaussians.Length)
        {
            ReleaseBuffer();
            colorBuffer = new ComputeBuffer(gaussians.Length, 16);
        }

        // Fill full color buffer once
        if (gaussians.Length > colorCache.Length)
            colorCache = new Vector4[gaussians.Length];
        for (int i = 0; i < gaussians.Length; i++)
        {
            var c = gaussians[i].color;
            colorCache[i] = new Vector4(c.r, c.g, c.b, c.a);
        }
        colorBuffer.SetData(colorCache, 0, 0, gaussians.Length);
        pointMaterial.SetBuffer("_ColorBuffer", colorBuffer);
        pointMaterial.SetFloat("_PointSize", pointSize);

        // Get root matrix
        Matrix4x4 rootMatrix = (modelRoot != null) ? modelRoot.localToWorldMatrix : Matrix4x4.identity;

        // Render in batches of 1023
        int batches = Mathf.CeilToInt((float)gaussians.Length / batchSize);

        for (int b = 0; b < batches; b++)
        {
            int start = b * batchSize;
            int n = Mathf.Min(batchSize, gaussians.Length - start);

            // Set color offset so shader reads from correct index
            pointMaterial.SetInt("_ColorOffset", start);

            var matrices = new Matrix4x4[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 worldPos = rootMatrix.MultiplyPoint3x4(gaussians[start + i].position);
                matrices[i] = Matrix4x4.TRS(worldPos, Quaternion.identity, Vector3.one * pointSize);
            }

            Graphics.DrawMeshInstanced(pointMesh, 0, pointMaterial, matrices, n);
        }
    }

    void ReleaseBuffer()
    {
        if (colorBuffer != null)
        {
            colorBuffer.Release();
            colorBuffer = null;
        }
    }

    void OnDestroy()
    {
        ReleaseBuffer();
    }
}
