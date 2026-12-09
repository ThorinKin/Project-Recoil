// Assets/Scripts/Persentation/Camera/CameraFollowTarget.cs
// 总注释：挂主相机。主相机跟随目标；首绑目标时可沿用场景里调好的基础偏移。

using UnityEngine;

[DefaultExecutionOrder(100)]
public sealed class CameraFollowTarget : MonoBehaviour
{
    private static CameraFollowTarget _instance;

    [Header("Target")]
    [SerializeField] private Transform target; // 直接在编辑器里绑测试目标 / 运行时通过 SetTarget() 绑定

    [Header("Follow")]
    [SerializeField] private Vector3 followOffset = new Vector3(0f, 8.5f, -6f); // 基础偏移；编辑器里调好主镜头构图后可直接沿用
    [SerializeField] private bool captureOffsetFromSceneOnFirstBind = false; // 首次绑定时，自动抓取当前场景相机与目标的相对偏移
    [SerializeField] private float followSmoothTime = 0.12f; // 主跟随平滑时间，越小越跟手

    [Header("Aim Lead")]
    [SerializeField] private bool enableAimLead = true; // 是否开启朝瞄准方向前引视野
    [SerializeField] private float aimLeadDistance = 1.75f; // 前引距离（米），只作用在 XZ 平面
    [SerializeField] private float aimLeadSmoothTime = 0.08f; // 有明确瞄准方向时，前引跟随平滑时间
    [SerializeField] private float aimLeadReturnSmoothTime = 0.12f; // 前引回正时的平滑时间
    [SerializeField] private float minLeadDirectionMagnitude = 0.05f; // 方向过小时视为无有效前引

    [Header("Camera")]
    [SerializeField] private bool forceFixedRotation = true; // 是否强制固定旋转
    [SerializeField] private Vector3 fixedEulerAngles = new Vector3(55f, 0f, 0f); // 固定旋转欧拉角
    [SerializeField] private bool forceFieldOfView = false; // 是否强制固定视野
    [SerializeField] private float fieldOfView = 40f; // 固定视野

    private Camera _camera;
    private Vector3 _followVelocity;
    private Vector3 _aimLeadOffset;
    private Vector3 _aimLeadVelocity;
    private bool _offsetCaptured;
    private PlayerAimController _cachedAimController;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(this);
            return;
        }

        _instance = this;
        _camera = GetComponent<Camera>();
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
        }
    }

    private void LateUpdate()
    {
        if (forceFixedRotation)
        {
            transform.rotation = Quaternion.Euler(fixedEulerAngles);
        }

        if (forceFieldOfView && _camera != null)
        {
            _camera.fieldOfView = fieldOfView;
        }

        if (target == null)
        {
            return;
        }

        ResolveAimControllerIfNeeded();

        Vector3 desiredAimLead = ComputeDesiredAimLeadOffset();
        float leadSmoothTime = desiredAimLead.sqrMagnitude > 0.0001f
            ? Mathf.Max(0.01f, aimLeadSmoothTime)
            : Mathf.Max(0.01f, aimLeadReturnSmoothTime);

        _aimLeadOffset = Vector3.SmoothDamp(
            _aimLeadOffset,
            desiredAimLead,
            ref _aimLeadVelocity,
            leadSmoothTime);
        _aimLeadOffset.y = 0f;

        Vector3 desiredPosition = target.position + followOffset + _aimLeadOffset;
        transform.position = Vector3.SmoothDamp(
            transform.position,
            desiredPosition,
            ref _followVelocity,
            followSmoothTime
        );
    }

    public static void SetTarget(Transform newTarget)
    {
        CameraFollowTarget inst = FindOrCreateInstance();
        inst.BindTarget(newTarget);
    }

    private void BindTarget(Transform newTarget)
    {
        target = newTarget;
        _cachedAimController = null;
        _aimLeadOffset = Vector3.zero;
        _aimLeadVelocity = Vector3.zero;

        if (target == null)
        {
            _followVelocity = Vector3.zero;
            return;
        }

        if (captureOffsetFromSceneOnFirstBind && !_offsetCaptured)
        {
            followOffset = transform.position - target.position;
            _offsetCaptured = true;
        }
    }

    private Vector3 ComputeDesiredAimLeadOffset()
    {
        if (!enableAimLead || target == null || aimLeadDistance <= 0f)
        {
            return Vector3.zero;
        }

        Vector3 leadDirection = Vector3.zero;

        if (_cachedAimController != null && _cachedAimController.enabled)
        {
            if (_cachedAimController.HasAimPoint)
            {
                leadDirection = _cachedAimController.AimForwardWorld;
            }
        }

        if (leadDirection.sqrMagnitude <= 0.0001f)
        {
            leadDirection = target.forward;
        }

        leadDirection.y = 0f;
        if (leadDirection.sqrMagnitude <= minLeadDirectionMagnitude * minLeadDirectionMagnitude)
        {
            return Vector3.zero;
        }

        leadDirection.Normalize();
        return leadDirection * aimLeadDistance;
    }

    private void ResolveAimControllerIfNeeded()
    {
        if (target == null || _cachedAimController != null)
        {
            return;
        }

        _cachedAimController = target.GetComponent<PlayerAimController>();
        if (_cachedAimController == null)
        {
            _cachedAimController = target.GetComponentInChildren<PlayerAimController>();
        }
    }

    private static CameraFollowTarget FindOrCreateInstance()
    {
        if (_instance != null)
        {
            return _instance;
        }

        _instance = FindObjectOfType<CameraFollowTarget>();
        if (_instance != null)
        {
            return _instance;
        }

        Camera cam = Camera.main;
        if (cam != null)
        {
            _instance = cam.gameObject.AddComponent<CameraFollowTarget>();
            return _instance;
        }

        GameObject go = new GameObject("CameraFollowTarget");
        Camera newCam = go.AddComponent<Camera>();
        _instance = go.AddComponent<CameraFollowTarget>();
        _instance._camera = newCam;
        return _instance;
    }
}
