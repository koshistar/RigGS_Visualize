using UnityEngine;

/// <summary>
/// Handles mouse dragging of skeleton joints in edit mode.
/// Attached to the SkeletonVisualizer GameObject.
/// </summary>
public class JointDragHandler : MonoBehaviour
{
    public SkeletonVisualizer skeleton;
    public Camera mainCamera;
    public Transform modelRoot;
    public LayerMask jointLayerMask = -1;
    public float dragPlaneDistance = 3f;

    private int draggingJointIndex = -1;
    private Vector3 dragOffset;
    private Plane dragPlane;
    private bool isDragging = false;

    // Expose current drag state
    public bool IsDragging => isDragging;
    public int DraggingJointIndex => draggingJointIndex;

    void Start()
    {
        if (skeleton == null)
            skeleton = GetComponent<SkeletonVisualizer>();
        if (mainCamera == null)
            mainCamera = Camera.main;
        if (modelRoot == null && skeleton != null)
            modelRoot = skeleton.transform.parent;
    }

    void Update()
    {
        if (skeleton == null || mainCamera == null) return;

        // Detect mouse down on a joint
        if (Input.GetMouseButtonDown(0) && !isDragging)
        {
            TryStartDrag();
        }

        // Continue dragging
        if (Input.GetMouseButton(0) && isDragging && draggingJointIndex >= 0)
        {
            ContinueDrag();
        }

        // Release
        if (Input.GetMouseButtonUp(0) && isDragging)
        {
            EndDrag();
        }
    }

    void TryStartDrag()
    {
        Ray ray = mainCamera.ScreenPointToRay(Input.mousePosition);
        RaycastHit hit;

        if (Physics.Raycast(ray, out hit, 100f, jointLayerMask))
        {
            // Find which joint was hit by checking all joint objects
            var joints = skeleton.GetJointObjects();
            for (int i = 0; i < joints.Count; i++)
            {
                if (hit.transform == joints[i].transform || hit.transform.IsChildOf(joints[i].transform))
                {
                    draggingJointIndex = i;
                    isDragging = true;

                    // Create drag plane perpendicular to camera facing direction
                    Vector3 jointWorldPos = joints[i].transform.position;
                    Vector3 planeNormal = mainCamera.transform.forward;
                    dragPlane = new Plane(planeNormal, jointWorldPos);

                    // Calculate initial offset
                    float enter;
                    if (dragPlane.Raycast(ray, out enter))
                    {
                        Vector3 hitPoint = ray.GetPoint(enter);
                        dragOffset = jointWorldPos - hitPoint;
                    }

                    // Highlight the joint
                    HighlightJoint(i, true);
                    break;
                }
            }
        }
    }

    void ContinueDrag()
    {
        Ray ray = mainCamera.ScreenPointToRay(Input.mousePosition);
        float enter;

        if (dragPlane.Raycast(ray, out enter))
        {
            Vector3 hitPoint = ray.GetPoint(enter);
            Vector3 newWorldPos = hitPoint + dragOffset;

            // Convert to local space of skeleton parent
            Transform parent = skeleton.transform;
            Vector3 newLocalPos = parent.InverseTransformPoint(newWorldPos);

            // Update skeleton joint position
            skeleton.SetJointPosition(draggingJointIndex, newLocalPos);
        }
    }

    void EndDrag()
    {
        if (draggingJointIndex >= 0)
        {
            HighlightJoint(draggingJointIndex, false);
            skeleton.MarkJointEdited(draggingJointIndex);
        }
        draggingJointIndex = -1;
        isDragging = false;
    }

    void HighlightJoint(int index, bool highlight)
    {
        var joints = skeleton.GetJointObjects();
        if (index < 0 || index >= joints.Count) return;

        var ren = joints[index].GetComponent<Renderer>();
        if (ren != null)
        {
            ren.material.color = highlight ? Color.yellow : Color.red;
            if (highlight)
                joints[index].transform.localScale = Vector3.one * skeleton.jointScale * 1.5f;
            else
                joints[index].transform.localScale = Vector3.one * skeleton.jointScale;
        }
    }
}
