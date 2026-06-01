using UnityEngine;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

public class SkeletonVisualizer : MonoBehaviour
{
    [Header("Skeleton")]
    public float jointScale = 0.05f;
    public float boneThickness = 0.02f;
    public Material jointMaterial;
    public Material boneMaterial;
    public LayerMask jointLayer = 8; // Layer for joint raycasting

    [Header("Data")]
    public string animationJsonPath = "";
    public int frameCount = 50;

    [System.Serializable]
    public class AnimationData
    {
        public int num_frames;
        public int[] parents;
        public List<FrameData> frames;
    }

    [System.Serializable]
    public class FrameData
    {
        public int frame;
        public float time;
        public List<List<float>> joints;
    }

    private AnimationData animData;
    private List<GameObject> jointObjects = new();
    private List<GameObject> boneObjects = new();
    private int[] parents;
    private Vector3[][] allJointPositions;
    private int currentFrame = 0;
    private bool[] jointEdited; // Track which joints were manually edited

    /// <summary>
    /// Called by RigGSController after setting animationJsonPath.
    /// </summary>
    public void Initialize()
    {
        if (string.IsNullOrEmpty(animationJsonPath))
            animationJsonPath = Path.Combine(Application.dataPath, "Data", "animation.json");

        if (!File.Exists(animationJsonPath))
        {
            Debug.LogWarning($"Animation JSON not found: {animationJsonPath}");
            return;
        }

        LoadAnimationData();
        CreateSkeletonHierarchy();
    }

    void LoadAnimationData()
    {
        string json = File.ReadAllText(animationJsonPath);
        animData = JsonConvert.DeserializeObject<AnimationData>(json);

        parents = animData.parents;
        frameCount = animData.num_frames;

        allJointPositions = new Vector3[frameCount][];
        for (int f = 0; f < animData.frames.Count && f < frameCount; f++)
        {
            var joints = animData.frames[f].joints;
            allJointPositions[f] = new Vector3[joints.Count];
            for (int j = 0; j < joints.Count; j++)
            {
                allJointPositions[f][j] = new Vector3(
                    joints[j][0], joints[j][1], joints[j][2]);
            }
        }

        jointEdited = new bool[parents.Length];

        Debug.Log($"SkeletonVisualizer: {animData.num_frames} frames, {parents.Length} joints");
    }

    void CreateSkeletonHierarchy()
    {
        foreach (var go in jointObjects) if (go != null) Destroy(go);
        foreach (var go in boneObjects) if (go != null) Destroy(go);
        jointObjects.Clear();
        boneObjects.Clear();

        // Create default materials if needed
        if (jointMaterial == null)
        {
            jointMaterial = new Material(Shader.Find("Standard"));
            jointMaterial.color = Color.red;
        }
        if (boneMaterial == null)
        {
            boneMaterial = new Material(Shader.Find("Standard"));
            boneMaterial.color = new Color(0.3f, 0.3f, 0.8f, 0.7f);
        }

        // Create joints
        for (int i = 0; i < parents.Length; i++)
        {
            var joint = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            joint.name = $"Joint_{i}";
            joint.transform.localScale = Vector3.one * jointScale;
            joint.transform.SetParent(transform, false);

            // Set layer for raycasting
            joint.layer = jointLayer;

            var ren = joint.GetComponent<Renderer>();
            ren.material = new Material(jointMaterial);
            ren.material.color = Color.red;

            // Make collider bigger for easier grabbing
            var col = joint.GetComponent<SphereCollider>();
            if (col != null) col.radius = 2.5f;

            jointObjects.Add(joint);
        }

        // Create bones
        for (int i = 1; i < parents.Length; i++)
        {
            var bone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bone.name = $"Bone_{parents[i]}_to_{i}";
            bone.transform.SetParent(transform, false);
            bone.layer = jointLayer;

            var ren = bone.GetComponent<Renderer>();
            ren.material = new Material(boneMaterial);
            ren.material.color = new Color(0.3f, 0.3f, 0.8f, 0.7f);

            var col = bone.GetComponent<CapsuleCollider>();
            if (col != null) col.radius = 2f;

            boneObjects.Add(bone);
        }

        SetFrame(0);
    }

    public void SetFrame(int frame)
    {
        if (allJointPositions == null || frame >= allJointPositions.Length) return;
        currentFrame = frame;
        var positions = allJointPositions[frame];

        for (int i = 0; i < positions.Length && i < jointObjects.Count; i++)
        {
            jointObjects[i].transform.localPosition = positions[i];
        }

        UpdateBones();
    }

    void UpdateBones()
    {
        int boneIdx = 0;
        for (int i = 1; i < parents.Length && boneIdx < boneObjects.Count; i++, boneIdx++)
        {
            if (i >= jointObjects.Count || parents[i] >= jointObjects.Count) continue;

            Vector3 child = jointObjects[i].transform.localPosition;
            Vector3 parentPos = jointObjects[parents[i]].transform.localPosition;
            Vector3 mid = (child + parentPos) * 0.5f;
            float length = Vector3.Distance(child, parentPos);

            // Skip zero-length bones
            if (length < 0.0001f) continue;

            Vector3 dir = (child - parentPos).normalized;

            boneObjects[boneIdx].transform.localPosition = mid;
            boneObjects[boneIdx].transform.localScale =
                new Vector3(boneThickness * 2f, length * 0.5f, boneThickness * 2f);
            if (dir != Vector3.zero)
                boneObjects[boneIdx].transform.up = dir;
        }
    }

    // --- Public API for JointDragHandler ---

    /// <summary>Returns the list of joint GameObjects for raycasting.</summary>
    public List<GameObject> GetJointObjects() => jointObjects;

    /// <summary>Set a single joint's position and update bones.</summary>
    public void SetJointPosition(int index, Vector3 localPosition)
    {
        if (index < 0 || index >= jointObjects.Count) return;
        jointObjects[index].transform.localPosition = localPosition;

        // Also update the stored position for the current frame
        if (currentFrame < allJointPositions.Length && index < allJointPositions[currentFrame].Length)
            allJointPositions[currentFrame][index] = localPosition;

        UpdateBones();
    }

    /// <summary>Mark a joint as manually edited for export.</summary>
    public void MarkJointEdited(int index)
    {
        if (index >= 0 && index < jointEdited.Length)
            jointEdited[index] = true;
    }

    // --- Export ---

    public void ExportEditedAnimation(string outputPath)
    {
        var export = new AnimationData
        {
            num_frames = frameCount,
            parents = parents,
            frames = new List<FrameData>()
        };

        for (int f = 0; f < frameCount; f++)
        {
            var fd = new FrameData
            {
                frame = f,
                time = (float)f / frameCount,
                joints = new List<List<float>>()
            };

            var pos = allJointPositions[f];
            for (int j = 0; j < pos.Length; j++)
            {
                fd.joints.Add(new List<float> { pos[j].x, pos[j].y, pos[j].z });
            }
            export.frames.Add(fd);
        }

        string json = JsonConvert.SerializeObject(export, Formatting.Indented);
        File.WriteAllText(outputPath, json);
        Debug.Log($"Exported animation to {outputPath}");
    }
}
