// Assets/Scripts/Core/FurySystem.cs
// 总注释：挂 GameManager。狂热系统；监听 Fury 请求，驱动持续时间与镜头 FOV，发出 Fury Started / Ended 信号给武器与表现层。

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

    [Header("Combo Tier Pulse")]
    [SerializeField] private float comboTierPulseAdd = 5f;
    [SerializeField] private float comboTierPulseDampingRatio = 0.52f;
    [SerializeField] private float comboTierPulseFrequency = 5.6f;
    [SerializeField] private float comboTierPulseVelocity = 26f;
    [SerializeField] private float comboTierPulseTierScale = 0.16f;

    [Header("Player Hurt Fov Pulse")]
    [SerializeField] private float playerHurtFovAdd = -4f;
    [SerializeField] private float playerHurtFovDampingRatio = 0.58f;
    [SerializeField] private float playerHurtFovFrequency = 8.5f;
    [SerializeField] private float playerHurtFovVelocity = -18f;

    [Header("Audio")]

    [SerializeField] private AudioClip furyEnterClip;
    [SerializeField] private AudioClip furyLoopClip;
    [SerializeField] private AudioClip furyEndClip;
    [SerializeField] private float furyEnterVolume = 0.96f;
    [SerializeField] private float furyLoopVolume = 0.72f;
    [SerializeField] private float furyEndVolume = 0.92f;

    public static FurySystem Instance { get; private set; }
    public static bool IsFuryActive => Instance != null && Instance.IsActive;

    public bool IsActive { get; private set; }
    public float RemainingTime { get; private set; }
    public float FuryDuration => Mathf.Max(0.1f, furyDuration);

    private Camera _cachedCamera;
    private float _baseFov;
    private bool _runActive;
    private bool _recoveringFov;
    private int _lastComboTier;
    private SpringFloat _comboPulseFov = new SpringFloat(0f);
    private SpringFloat _playerHurtPulseFov = new SpringFloat(0f);
    private AudioSource _furyLoopSource;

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
        GameSignals.OnComboTierChanged += HandleComboTierChanged;
    }

    private void OnDisable()
    {
        GameSignals.OnRunStarted -= HandleRunStarted;
        GameSignals.OnRunEnded -= HandleRunEnded;
        GameSignals.OnFuryRequested -= HandleFuryRequested;
        GameSignals.OnComboTierChanged -= HandleComboTierChanged;

        ForceStopFury(immediate: true);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    // 仅在非狂热、非回收、且连击脉冲已经睡眠时，同步当前相机 FOV 作为基础值。
    private void RefreshIdleBaseFov()
    {
        if (_cachedCamera == null)
        {
            return;
        }

        if (IsActive || _recoveringFov)
        {
            return;
        }

        if (!_comboPulseFov.CanSleep(0.01f, 0.05f))
        {
            return;
        }

        if (!_playerHurtPulseFov.CanSleep(0.01f, 0.05f))
        {
            return;
        }

        _baseFov = _cachedCamera.fieldOfView;
    }

    private void Update()
    {
        CacheCameraIfNeeded();
        RefreshIdleBaseFov();

        if (IsActive)
        {
            RemainingTime -= Time.deltaTime;
            if (RemainingTime <= 0f)
            {
                ForceStopFury(immediate: false);
            }
        }

        float presentationDt = HitStopService.GetDeltaTime(true);

        _comboPulseFov.SetTarget(0f);
        _comboPulseFov.Step(presentationDt, comboTierPulseDampingRatio, comboTierPulseFrequency);

        _playerHurtPulseFov.SetTarget(0f);
        _playerHurtPulseFov.Step(presentationDt, playerHurtFovDampingRatio, playerHurtFovFrequency);

        UpdateCameraFov(presentationDt);
    }

    private void HandleRunStarted()
    {
        _runActive = true;
        _lastComboTier = 0;
        _comboPulseFov.Reset(0f);
        _playerHurtPulseFov.Reset(0f);
        CacheCameraIfNeeded();
        _recoveringFov = false;
        _baseFov = 0f;

        ForceStopFury(immediate: true);
    }

    private void HandleRunEnded()
    {
        _runActive = false;
        _lastComboTier = 0;
        _comboPulseFov.Reset(0f);
        _playerHurtPulseFov.Reset(0f);
        ForceStopFury(immediate: false);
    }


    private void HandleComboTierChanged(int tier)
    {
        if (!_runActive)
        {
            _lastComboTier = tier;
            return;
        }

        if (tier > _lastComboTier && tier > 0)
        {
            // 升档时给相机 FOV 一个更明显的弹簧呼吸
            float tierMul = 1f + Mathf.Max(0, tier - 1) * Mathf.Max(0f, comboTierPulseTierScale);
            float add = Mathf.Max(0f, comboTierPulseAdd) * tierMul;
            float velocity = Mathf.Max(0f, comboTierPulseVelocity) * tierMul;

            _comboPulseFov.AddOffset(add);
            _comboPulseFov.AddVelocity(velocity);
        }

        _lastComboTier = tier;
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
        _comboPulseFov.Reset(0f);
        _playerHurtPulseFov.Reset(0f);

        bool wasActive = IsActive;
        IsActive = true;
        RemainingTime = Mathf.Max(0.1f, furyDuration);

        if (!wasActive)
        {
            if (enterHitStopDuration > 0f)
            {
                HitStopService.Request(enterHitStopDuration, enterHitStopTimeScale, priority: 10);
            }

            CameraShakeService.RequestShake(enterShakeAmplitude, enterShakeFrequency, enterShakeDuration, new Vector3(1f, 0.4f, 1f));
            PlayFuryEnterAudio();
            StartFuryLoopAudio();
            GameSignals.OnFuryStarted?.Invoke();
        }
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

        StopFuryLoopAudio();

        if (wasActive)
        {
            if (!immediate)
            {
                PlayFuryEndAudio();
            }
            GameSignals.OnFuryEnded?.Invoke();
        }
    }

    private void UpdateCameraFov(float dt)
    {
        if (_cachedCamera == null)
        {
            return;
        }

        if (!IsActive && !_recoveringFov && _comboPulseFov.CanSleep() && _playerHurtPulseFov.CanSleep())
        {
            return;
        }

        float pulseOffset = _comboPulseFov.Value + _playerHurtPulseFov.Value;
        float target = IsActive ? (_baseFov + furyFovAdd + pulseOffset) : (_baseFov + pulseOffset);
        float t = 1f - Mathf.Exp(-Mathf.Max(0.01f, fovSharpness) * dt);
        _cachedCamera.fieldOfView = Mathf.Lerp(_cachedCamera.fieldOfView, target, t);

        if (!IsActive
            && Mathf.Abs(_cachedCamera.fieldOfView - _baseFov) <= 0.05f
            && _comboPulseFov.CanSleep(0.01f, 0.05f)
            && _playerHurtPulseFov.CanSleep(0.01f, 0.05f))
        {
            _cachedCamera.fieldOfView = _baseFov;
            _recoveringFov = false;
        }
    }


    public static void RequestPlayerHurtFovPulse(float amountScale = 1f)
    {
        if (Instance == null)
        {
            return;
        }

        Instance.InternalRequestPlayerHurtFovPulse(amountScale);
    }

    private void InternalRequestPlayerHurtFovPulse(float amountScale)
    {
        CacheCameraIfNeeded();
        RefreshIdleBaseFov();

        float scale = Mathf.Max(0f, amountScale);
        if (scale <= 0f)
        {
            return;
        }

        float add = Mathf.Abs(playerHurtFovAdd) * scale;
        float velocity = Mathf.Abs(playerHurtFovVelocity) * scale;

        _playerHurtPulseFov.AddOffset(-add);
        _playerHurtPulseFov.AddVelocity(-velocity);
    }

    // 狂热进入 one-shot；不依赖场景额外挂节点，直接走一次性音效服务。
    private void PlayFuryEnterAudio()
    {
        if (furyEnterClip == null)
        {
            return;
        }

        AudioOneShotService.Play2D(furyEnterClip, furyEnterVolume);
    }

    // 狂热结束 one-shot；用于和 loop 声分开，结束时给玩家一个明显的收口。
    private void PlayFuryEndAudio()
    {
        if (furyEndClip == null)
        {
            return;
        }

        AudioOneShotService.Play2D(furyEndClip, furyEndVolume);
    }

    // 狂热持续 loop；运行时在 AudioRoot 下创建一个临时 2D AudioSource，退出狂热时停掉并销毁。
    private void StartFuryLoopAudio()
    {
        if (furyLoopClip == null)
        {
            return;
        }

        if (_furyLoopSource == null)
        {
            GameObject go = new GameObject("FuryLoopAudio");
            Transform parent = null;
            if (GameManager.Instance != null && GameManager.Instance.Refs != null)
            {
                parent = GameManager.Instance.Refs.audioRoot;
            }

            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }

            _furyLoopSource = go.AddComponent<AudioSource>();
            _furyLoopSource.playOnAwake = false;
            _furyLoopSource.loop = true;
            _furyLoopSource.spatialBlend = 0f;
            _furyLoopSource.dopplerLevel = 0f;
        }

        _furyLoopSource.clip = furyLoopClip;
        _furyLoopSource.volume = Mathf.Clamp01(furyLoopVolume);
        _furyLoopSource.pitch = 1f;
        if (!_furyLoopSource.isPlaying)
        {
            _furyLoopSource.Play();
        }
    }

    private void StopFuryLoopAudio()
    {
        if (_furyLoopSource == null)
        {
            return;
        }

        _furyLoopSource.Stop();
        Destroy(_furyLoopSource.gameObject);
        _furyLoopSource = null;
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
