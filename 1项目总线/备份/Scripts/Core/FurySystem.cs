// Assets/Scripts/Core/FurySystem.cs
// 总注释：挂 GameManager（也支持 GameManager 运行时自动补挂）。狂热第一版；监听 Fury 请求，驱动持续时间与镜头 FOV，发出 Fury Started / Ended 信号给武器与表现层。

using LiangWu.GameFeel;
using UnityEngine;

public sealed class FurySystem : MonoBehaviour
{
    [Header("Rule")]
    [SerializeField] private float furyDuration = 7.5f;

    [Header("Enter Feel")]
    [SerializeField] private float enterHitStopDuration = 0.05f;
    [SerializeField] private float enterHitStopTimeScale = 0.10f;
    [SerializeField] private float enterShakeAmplitude = 0.22f;
    [SerializeField] private float enterShakeFrequency = 24f;
    [SerializeField] private float enterShakeDuration = 0.18f;

    [Header("Fov")]
    [SerializeField] private float furyFovAdd = 10f;
    [SerializeField] private float fovSharpness = 9f;

    public static FurySystem Instance { get; private set; }
    public static bool IsFuryActive => Instance != null && Instance.IsActive;

    public bool IsActive { get; private set; }
    public float RemainingTime { get; private set; }

    private Camera _cachedCamera;
    private float _baseFov;
    private bool _runActive;
    private bool _recoveringFov;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
    }

    private void OnEnable()
    {
        GameSignals.OnRunStarted += HandleRunStarted;
        GameSignals.OnRunEnded += HandleRunEnded;
        GameSignals.OnFuryRequested += HandleFuryRequested;
    }

    private void OnDisable()
    {
        GameSignals.OnRunStarted -= HandleRunStarted;
        GameSignals.OnRunEnded -= HandleRunEnded;
        GameSignals.OnFuryRequested -= HandleFuryRequested;

        ForceStopFury(immediate: true);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        CacheCameraIfNeeded();

        if (IsActive)
        {
            RemainingTime -= Time.deltaTime;
            if (RemainingTime <= 0f)
            {
                ForceStopFury(immediate: false);
            }
        }

        UpdateCameraFov(Time.unscaledDeltaTime);
    }

    private void HandleRunStarted()
    {
        _runActive = true;
        CacheCameraIfNeeded();
        CaptureBaseFov();
        _recoveringFov = false;
        ForceStopFury(immediate: true);
    }

    private void HandleRunEnded()
    {
        _runActive = false;
        ForceStopFury(immediate: false);
    }

    private void HandleFuryRequested()
    {
        if (!_runActive)
        {
            return;
        }

        if (GameManager.Instance != null && GameManager.Instance.State != GameManager.FlowState.InRun)
        {
            return;
        }

        StartFury();
    }

    private void StartFury()
    {
        CacheCameraIfNeeded();
        CaptureBaseFov();
        _recoveringFov = false;

        IsActive = true;
        RemainingTime = Mathf.Max(0.1f, furyDuration);

        if (enterHitStopDuration > 0f)
        {
            HitStopService.Request(enterHitStopDuration, enterHitStopTimeScale, priority: 10);
        }

        CameraShakeService.RequestShake(enterShakeAmplitude, enterShakeFrequency, enterShakeDuration, new Vector3(1f, 0.4f, 1f));
        GameSignals.OnFuryStarted?.Invoke();
    }

    private void ForceStopFury(bool immediate)
    {
        bool wasActive = IsActive;

        IsActive = false;
        RemainingTime = 0f;
        CacheCameraIfNeeded();
        _recoveringFov = !immediate;

        if (immediate && _cachedCamera != null)
        {
            if (_baseFov <= 0.01f)
            {
                _baseFov = _cachedCamera.fieldOfView;
            }
            _cachedCamera.fieldOfView = _baseFov;
        }

        if (wasActive)
        {
            GameSignals.OnFuryEnded?.Invoke();
        }
    }

    private void UpdateCameraFov(float dt)
    {
        if (_cachedCamera == null)
        {
            return;
        }

        if (!IsActive && !_recoveringFov)
        {
            return;
        }

        float target = IsActive ? (_baseFov + furyFovAdd) : _baseFov;
        float t = 1f - Mathf.Exp(-Mathf.Max(0.01f, fovSharpness) * dt);
        _cachedCamera.fieldOfView = Mathf.Lerp(_cachedCamera.fieldOfView, target, t);

        if (!IsActive && Mathf.Abs(_cachedCamera.fieldOfView - _baseFov) <= 0.05f)
        {
            _cachedCamera.fieldOfView = _baseFov;
            _recoveringFov = false;
        }
    }

    private void CacheCameraIfNeeded()
    {
        if (_cachedCamera != null)
        {
            return;
        }

        if (GameManager.Instance != null && GameManager.Instance.Refs != null)
        {
            _cachedCamera = GameManager.Instance.Refs.mainCamera;
        }

        if (_cachedCamera == null)
        {
            _cachedCamera = Camera.main;
        }
    }

    private void CaptureBaseFov()
    {
        if (_cachedCamera == null)
        {
            return;
        }

        if (!IsActive)
        {
            _baseFov = _cachedCamera.fieldOfView;
        }
    }
}
