// Assets/Scripts/Player/PlayerAimController.cs
// 总注释：挂玩家预制体。根据鼠标在水平面的落点驱动玩家朝向；只转 Y 不俯仰。
// 数学平面求交。对外开 AimPointWorld / AimForwardWorld

using UnityEngine;

[DefaultExecutionOrder(10)]
public sealed class PlayerAimController : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private Camera aimCamera; 
    [SerializeField] private Transform rotateRoot; // 

    [Header("Aim Plane")]
    [SerializeField] private bool useCurrentHeightAsAimPlane = true; // 是否使用当前高度作为瞄准平面高度；否则使用 fixedAimPlaneHeight
    [SerializeField] private float fixedAimPlaneHeight = 0f; // 固定瞄准平面高度，单位为米

    [Header("Rotation")]
    [SerializeField] private bool smoothRotation = false;   // 是否平滑旋转；否则直接瞬转
    [SerializeField] private float rotationSharpness = 24f; // 旋转锐度，数值越大旋转越快
    [SerializeField] private float yawOffset = 0f;  // Yaw 旋转偏移
    [SerializeField] private float minAimDistance = 0.01f; // 最小瞄准距离，当鼠标落点与玩家位置的水平距离小于该值时视为没有有效瞄准点

    [Header("Debug")]
    [SerializeField] private bool autoFindCamera = true; // 是否自动寻找相机引用
    [SerializeField] private bool autoUseSelfAsRotateRoot = true; // 是否自动使用自身作为旋转根节点引用
    [SerializeField] private bool drawDebugRay = false; // 画调试射线

    public Vector3 AimPointWorld { get; private set; }
    public Vector3 AimForwardWorld { get; private set; } = Vector3.forward;
    public bool HasAimPoint { get; private set; }

    private Plane _aimPlane;

    private void Awake()
    {
        if (rotateRoot == null && autoUseSelfAsRotateRoot)
        {
            rotateRoot = transform;
        }

        if (aimCamera == null && autoFindCamera)
        {
            if (GameManager.Instance != null && GameManager.Instance.Refs != null)
            {
                aimCamera = GameManager.Instance.Refs.mainCamera;
            }

            if (aimCamera == null)
            {
                aimCamera = Camera.main;
            }
        }

        Vector3 initialForward = rotateRoot != null ? rotateRoot.forward : transform.forward;
        initialForward.y = 0f;
        if (initialForward.sqrMagnitude > minAimDistance)
        {
            AimForwardWorld = initialForward.normalized;
        }
    }

    private void Update()
    {
        if (!CanAim())
        {
            HasAimPoint = false;
            return;
        }

        UpdateAimPlane();

        Ray mouseRay = aimCamera.ScreenPointToRay(Input.mousePosition);
        if (!_aimPlane.Raycast(mouseRay, out float enter))
        {
            HasAimPoint = false;
            return;
        }

        Vector3 hitPoint = mouseRay.GetPoint(enter);
        Vector3 origin = rotateRoot != null ? rotateRoot.position : transform.position;
        Vector3 flatDirection = hitPoint - origin;
        flatDirection.y = 0f;

        if (flatDirection.sqrMagnitude <= minAimDistance)
        {
            HasAimPoint = false;
            return;
        }

        HasAimPoint = true;
        AimPointWorld = hitPoint;
        AimForwardWorld = flatDirection.normalized;

        Quaternion targetRotation = Quaternion.LookRotation(AimForwardWorld, Vector3.up) * Quaternion.Euler(0f, yawOffset, 0f);

        if (smoothRotation)
        {
            float t = 1f - Mathf.Exp(-rotationSharpness * Time.deltaTime);
            rotateRoot.rotation = Quaternion.Slerp(rotateRoot.rotation, targetRotation, t);
        }
        else
        {
            rotateRoot.rotation = targetRotation;
        }

        if (drawDebugRay)
        {
            Debug.DrawLine(origin + Vector3.up * 0.05f, hitPoint, Color.cyan);
            Debug.DrawRay(hitPoint, Vector3.up * 0.35f, Color.yellow);
        }
    }

    public void ForceSnapToAimImmediate()
    {
        if (!HasAimPoint || rotateRoot == null)
        {
            return;
        }

        Quaternion targetRotation = Quaternion.LookRotation(AimForwardWorld, Vector3.up) * Quaternion.Euler(0f, yawOffset, 0f);
        rotateRoot.rotation = targetRotation;
    }

    private bool CanAim()
    {
        if (rotateRoot == null)
        {
            return false;
        }

        if (aimCamera == null)
        {
            if (autoFindCamera)
            {
                aimCamera = Camera.main;
            }

            if (aimCamera == null)
            {
                return false;
            }
        }

        if (GameManager.Instance == null)
        {
            return true;
        }

        return GameManager.Instance.State == GameManager.FlowState.InRun;
    }

    private void UpdateAimPlane()
    {
        float planeY = useCurrentHeightAsAimPlane
            ? rotateRoot.position.y
            : fixedAimPlaneHeight;

        _aimPlane = new Plane(Vector3.up, new Vector3(0f, planeY, 0f));
    }
}
