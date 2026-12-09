// Assets/Scripts/Persentation/Camera/CameraFollowTarget.cs
// 总注释：挂主相机。主相机跟随目标；当前阶段只做单主相机平滑跟随。
// 首次绑定目标时，直接使用当前场景相机与目标的相对偏移作为 followOffset，沿用编辑器里调好的镜头。

using UnityEngine;

[DefaultExecutionOrder(100)]
public sealed class CameraFollowTarget : MonoBehaviour
{
    private static CameraFollowTarget _instance;

    [Header("Target")]
    [SerializeField] private Transform target; // 直接在编辑器里绑定调试 / 运行时通过 SetTarget() 绑定

    [Header("Follow")]
    [SerializeField] private Vector3 followOffset = new Vector3(0f, 8.5f, -6f); // 默认偏移，编辑器里调好后会覆盖
    [SerializeField] private bool captureOffsetFromSceneOnFirstBind = false; // 首次绑定时捕获当前场景相机与目标的相对偏移
    [SerializeField] private float followSmoothTime = 0.12f; // 跟随平滑时间，数值越小跟得越紧

    [Header("Camera")]
    [SerializeField] private bool forceFixedRotation = true; // 是否强制固定旋转
    [SerializeField] private Vector3 fixedEulerAngles = new Vector3(55f, 0f, 0f); // 固定旋转欧拉角
    [SerializeField] private bool forceFieldOfView = false; // 是否强制固定视野
    [SerializeField] private float fieldOfView = 40f; // 固定视野

    private Camera _camera;
    private Vector3 _followVelocity;
    private bool _offsetCaptured;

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

        Vector3 desiredPosition = target.position + followOffset;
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