using UnityEngine;
using UnityEngine.UI;
using System.IO;

public class RigGSController : MonoBehaviour
{
    [Header("Components")]
    public PointCloudRenderer pointCloud;
    public SkeletonVisualizer skeleton;
    public Camera mainCamera;
    public Transform modelRoot; // Parent of pointCloud + skeleton for rotation

    [Header("Playback")]
    public float fps = 10f;
    public bool autoPlay = true;
    public bool loop = true;

    [Header("Model Interaction")]
    public float rotationSpeed = 150f;
    public float zoomSpeed = 5f;
    public float minZoom = 0.5f;
    public float maxZoom = 20f;
    public bool jointEditMode = false;

    [Header("UI (optional)")]
    public Slider frameSlider;
    public Toggle playToggle;
    public Button prevButton;
    public Button nextButton;
    public Text frameLabel;
    public Toggle editModeToggle;
    public Text editModeLabel;

    [Header("Input Paths")]
    public string plyFramesDirectory = "";
    public string animationJsonPath = "";

    private int currentFrame = 0;
    private int totalFrames = 50;
    private float timer = 0f;
    private bool isPlaying = false;

    // Rotation state
    private Vector3 lastMousePosition;
    private bool isRotatingModel = false;
    private bool isOrbitingCamera = false;

    // Joint dragging
    private JointDragHandler jointDragHandler;
    private bool wasEditMode = false;

    void Start()
    {
        isPlaying = autoPlay;

        if (mainCamera == null)
            mainCamera = Camera.main;

        // Find or create model root
        if (modelRoot == null)
        {
            var rootGo = new GameObject("ModelRoot");
            rootGo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            modelRoot = rootGo.transform;
        }

        // Parent pointCloud and skeleton under modelRoot
        if (pointCloud != null && pointCloud.transform.parent == null)
            pointCloud.transform.SetParent(modelRoot, false);
        if (skeleton != null && skeleton.transform.parent == null)
            skeleton.transform.SetParent(modelRoot, false);

        if (string.IsNullOrEmpty(plyFramesDirectory))
            plyFramesDirectory = Path.Combine(Application.dataPath, "Data", "ply_frames");
        if (string.IsNullOrEmpty(animationJsonPath))
            animationJsonPath = Path.Combine(Application.dataPath, "Data", "animation.json");

        if (pointCloud != null)
        {
            pointCloud.plyDirectory = plyFramesDirectory;
            pointCloud.frameCount = totalFrames;
        }

        if (skeleton != null)
        {
            skeleton.animationJsonPath = animationJsonPath;
            skeleton.frameCount = totalFrames;
            skeleton.Initialize();
        }

        if (pointCloud != null)
            totalFrames = Mathf.Min(pointCloud.frameCount, skeleton != null ? skeleton.frameCount : totalFrames);

        // Get or add JointDragHandler on skeleton
        if (skeleton != null)
        {
            jointDragHandler = skeleton.GetComponent<JointDragHandler>();
            if (jointDragHandler == null)
                jointDragHandler = skeleton.gameObject.AddComponent<JointDragHandler>();
            jointDragHandler.skeleton = skeleton;
            jointDragHandler.mainCamera = mainCamera;
            jointDragHandler.modelRoot = modelRoot;
            jointDragHandler.enabled = jointEditMode;
        }

        // Wire up UI
        if (frameSlider != null)
        {
            frameSlider.minValue = 0;
            frameSlider.maxValue = totalFrames - 1;
            frameSlider.wholeNumbers = true;
            frameSlider.onValueChanged.AddListener(OnSliderChanged);
        }
        if (playToggle != null)
            playToggle.onValueChanged.AddListener(OnPlayToggled);
        if (prevButton != null)
            prevButton.onClick.AddListener(PrevFrame);
        if (nextButton != null)
            nextButton.onClick.AddListener(NextFrame);
        if (editModeToggle != null)
            editModeToggle.onValueChanged.AddListener(OnEditModeToggled);
        if (frameLabel != null)
            frameLabel.text = $"Frame {currentFrame + 1} / {totalFrames}";
        if(editModeLabel != null)
            editModeLabel.text = "Play Mode";

        ShowFrame(0);
    }

    void Update()
    {
        // --- Playback ---
        if (isPlaying)
        {
            timer += Time.deltaTime;
            if (timer >= 1f / fps)
            {
                timer -= 1f / fps;
                NextFrame();
            }
        }

        // --- Joint Edit Mode toggle ---
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            jointEditMode = !jointEditMode;
            if (editModeToggle != null) editModeToggle.SetIsOnWithoutNotify(jointEditMode);
            if (jointDragHandler != null) jointDragHandler.enabled = jointEditMode;
        }

        // --- Mouse Interactions ---
        // In joint edit mode, left-click for dragging joints
        // Otherwise, left-drag = rotate model, right-drag = orbit camera

        if (!jointEditMode)
        {
            HandleModelRotation();
            HandleCameraOrbit();
            HandleZoom();
        }

        // --- Keyboard ---
        if (Input.GetKeyDown(KeyCode.Space) && !Input.GetKey(KeyCode.LeftControl)) TogglePlay();
        if (Input.GetKeyDown(KeyCode.RightArrow)) NextFrame();
        if (Input.GetKeyDown(KeyCode.LeftArrow)) PrevFrame();
        if (Input.GetKeyDown(KeyCode.E)) ExportCurrentFrame();
        if (Input.GetKeyDown(KeyCode.R)) ResetModelRotation();
    }

    void HandleModelRotation()
    {
        // Left-drag: rotate model (point cloud + skeleton)
        if (Input.GetMouseButtonDown(0) && !IsOverUI())
        {
            isRotatingModel = true;
            lastMousePosition = Input.mousePosition;
        }

        if (Input.GetMouseButton(0) && isRotatingModel && modelRoot != null)
        {
            Vector3 delta = Input.mousePosition - lastMousePosition;
            lastMousePosition = Input.mousePosition;

            // Rotate around world axes in camera-local space for intuitive control
            float rotX = -delta.y * rotationSpeed * Time.deltaTime;
            float rotY = delta.x * rotationSpeed * Time.deltaTime;

            modelRoot.Rotate(mainCamera.transform.right, rotX, Space.World);
            modelRoot.Rotate(Vector3.up, rotY, Space.World);
        }

        if (Input.GetMouseButtonUp(0))
            isRotatingModel = false;
    }

    void HandleCameraOrbit()
    {
        // Right-drag: orbit camera around model
        if (Input.GetMouseButtonDown(1))
        {
            isOrbitingCamera = true;
            lastMousePosition = Input.mousePosition;
        }

        if (Input.GetMouseButton(1) && isOrbitingCamera && mainCamera != null)
        {
            Vector3 delta = Input.mousePosition - lastMousePosition;
            lastMousePosition = Input.mousePosition;

            Vector3 orbitCenter = modelRoot != null ? modelRoot.position : Vector3.zero;

            mainCamera.transform.RotateAround(orbitCenter, Vector3.up, delta.x * 0.3f);
            mainCamera.transform.RotateAround(orbitCenter, mainCamera.transform.right, -delta.y * 0.3f);
        }

        if (Input.GetMouseButtonUp(1))
            isOrbitingCamera = false;
    }

    void HandleZoom()
    {
        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (Mathf.Abs(scroll) > 0.001f && mainCamera != null)
        {
            Vector3 orbitCenter = modelRoot != null ? modelRoot.position : Vector3.zero;
            Vector3 dir = (mainCamera.transform.position - orbitCenter).normalized;
            float dist = Vector3.Distance(mainCamera.transform.position, orbitCenter);
            float newDist = Mathf.Clamp(dist - scroll * zoomSpeed, minZoom, maxZoom);
            mainCamera.transform.position = orbitCenter + dir * newDist;
        }
    }

    void ShowFrame(int frame)
    {
        currentFrame = Mathf.Clamp(frame, 0, totalFrames - 1);
        pointCloud?.SetFrame(currentFrame);
        skeleton?.SetFrame(currentFrame);

        if (frameSlider != null)
            frameSlider.SetValueWithoutNotify(currentFrame);
        if (frameLabel != null)
            frameLabel.text = $"Frame {currentFrame + 1}/{totalFrames}";
    }

    public void NextFrame()
    {
        int next = currentFrame + 1;
        if (next >= totalFrames)
        {
            if (loop) next = 0;
            else { isPlaying = false; return; }
        }
        ShowFrame(next);
    }

    public void PrevFrame()
    {
        int prev = currentFrame - 1;
        if (prev < 0) prev = loop ? totalFrames - 1 : 0;
        ShowFrame(prev);
    }

    public void TogglePlay()
    {
        isPlaying = !isPlaying;
        if (playToggle != null) playToggle.SetIsOnWithoutNotify(isPlaying);
    }

    public void ResetModelRotation()
    {
        if (modelRoot != null)
            modelRoot.rotation = Quaternion.identity;
    }

    void OnSliderChanged(float v) => ShowFrame((int)v);
    void OnPlayToggled(bool v) => isPlaying = v;

    void OnEditModeToggled(bool v)
    {
        jointEditMode = v;
        if (jointDragHandler != null) jointDragHandler.enabled = v;
        if (editModeLabel != null)
            editModeLabel.text = v ? "[EDIT MODE] Drag joints to re-pose" : "";
    }

    public void ExportCurrentFrame()
    {
        string dir = Path.Combine(Application.dataPath, "Edited");
        Directory.CreateDirectory(dir);
        skeleton?.ExportEditedAnimation(Path.Combine(dir, "animation_edited.json"));
    }

    bool IsOverUI()
    {
        if (UnityEngine.EventSystems.EventSystem.current == null) return false;
        return UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
    }

    void OnGUI()
    {
        string modeStr = jointEditMode ? "EDIT" : (isPlaying ? "PLAY" : "PAUSE");
        string editHint = jointEditMode ? " | Tab=Exit Edit  Drag=Move Joints" : "";
        string rotHint = jointEditMode ? "" : " | L-Drag=Rotate Model  R-Drag=Orbit  Scroll=Zoom";

        GUILayout.BeginArea(new Rect(10, 10, 500, 100));
        GUILayout.Label($"RigGS Viewer | Frame {currentFrame + 1}/{totalFrames} | [{modeStr}]{editHint}{rotHint}");
        GUILayout.Label("Space=Play/Pause  Arrows=Frame  Tab=Edit Mode  R=Reset Rotation  E=Export");
        GUILayout.EndArea();
    }
}
