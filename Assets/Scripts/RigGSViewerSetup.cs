using UnityEngine;

/// <summary>
/// Auto-configures the RigGS Viewer scene at runtime.
/// Creates required GameObject hierarchy if not present.
/// Attach to an empty GameObject in the scene.
/// </summary>
[ExecuteAlways]
public class RigGSViewerSetup : MonoBehaviour
{
    [Header("Settings")]
    public bool autoSetup = true;
    public int jointLayer = 8;

    void Awake()
    {
        if (!autoSetup) return;
        if (Application.isPlaying)
            SetupScene();
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        if (!Application.isPlaying && autoSetup)
        {
            UnityEditor.EditorApplication.delayCall += SetupScene;
        }
    }
#endif

    void SetupScene()
    {
        // --- Camera ---
        Camera cam = Camera.main;
        if (cam == null)
        {
            var camGo = new GameObject("Main Camera");
            cam = camGo.AddComponent<Camera>();
            camGo.tag = "MainCamera";
        }
        cam.transform.SetPositionAndRotation(
            new Vector3(0, 0.3f, -2.5f),
            Quaternion.identity
        );
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.08f, 0.08f, 0.1f);
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = 100f;

        // --- Event System (required for UI raycasting) ---
        if (FindObjectOfType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<UnityEngine.EventSystems.EventSystem>();
            esGo.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }

        // --- Controller ---
        var controller = FindObjectOfType<RigGSController>();
        if (controller == null)
        {
            var ctrlGo = new GameObject("RigGS Controller");
            controller = ctrlGo.AddComponent<RigGSController>();
        }
        controller.mainCamera = cam;

        // --- PointCloud ---
        var pointCloud = FindObjectOfType<PointCloudRenderer>();
        if (pointCloud == null)
        {
            var pcGo = new GameObject("PointCloud");
            pointCloud = pcGo.AddComponent<PointCloudRenderer>();
        }
        pointCloud.pointSize = 0.015f;
        controller.pointCloud = pointCloud;

        // --- Skeleton ---
        var skeleton = FindObjectOfType<SkeletonVisualizer>();
        if (skeleton == null)
        {
            var skGo = new GameObject("Skeleton");
            skeleton = skGo.AddComponent<SkeletonVisualizer>();
        }
        skeleton.jointScale = 0.03f;
        skeleton.boneThickness = 0.008f;
        skeleton.jointLayer = jointLayer;
        controller.skeleton = skeleton;

        // --- Model Root ---
        // Ensure pointCloud and skeleton are parented under modelRoot
        if (controller.modelRoot != null)
        {
            if (pointCloud.transform.parent == null)
                pointCloud.transform.SetParent(controller.modelRoot, false);
            if (skeleton.transform.parent == null)
                skeleton.transform.SetParent(controller.modelRoot, false);
        }

        // --- PointCloud modelRoot reference ---
        pointCloud.modelRoot = controller.modelRoot;

        // --- Joint Drag Handler ---
        var dragHandler = skeleton.GetComponent<JointDragHandler>();
        if (dragHandler == null)
            dragHandler = skeleton.gameObject.AddComponent<JointDragHandler>();
        dragHandler.skeleton = skeleton;
        dragHandler.mainCamera = cam;
        dragHandler.modelRoot = controller.modelRoot;
        dragHandler.jointLayerMask = 1 << jointLayer;
        dragHandler.enabled = false; // Start in view mode

        Debug.Log($"[RigGSViewerSetup] Scene configured. Joint layer: {jointLayer}");
    }
}
