// Assets/Scripts/Player/PlayerDashController.cs
// 总注释：挂玩家预制体。处理 Shift 冲刺、短时无敌帧、短暂接管移动/瞄准/射击，以及基于弹簧阻尼的蓄力/前冲姿态表现。

using System.Collections.Generic;
using LiangWu.GameFeel;
using UnityEngine;
using UnityEngine.Rendering;

[DefaultExecutionOrder(20)]
public sealed class PlayerDashController : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private enum DashState
    {
        Idle,
        Windup,
        Active,
        Recover,
    }

    [Header("Refs")]
    [SerializeField] private PlayerInputReader inputReader;
    [SerializeField] private PlayerMover playerMover;
    [SerializeField] private PlayerAimController aimController;
    [SerializeField] private PlayerShooter shooter;
    [SerializeField] private PlayerHpController playerHpController;
    [SerializeField] private Transform visualRoot;
    [SerializeField] private Transform gunPivot;
    [SerializeField] private AudioClip dashSfx;

    [Header("Rule")]
    [SerializeField] private float dashCooldown = 0.85f; 
    [SerializeField] private float windupDuration = 0.09f; 
    [SerializeField] private float dashDuration = 0.14f; 
    [SerializeField] private float recoverDuration = 0.10f;
    [SerializeField] private float dashDistance = 3.2f;
    [SerializeField] private float invincibleDuration = 0.18f;
    [SerializeField] private bool lockYToStartHeight = true;
    [SerializeField] private bool disableAimDuringDash = true;
    [SerializeField] private bool disableShootDuringDash = true;
    [SerializeField] private bool moveDirectionPriority = true;
    [SerializeField] private bool allowAimFallbackDirection = true;

    [Header("Pose Spring")]
    [SerializeField, Range(0f, 4f)] private float poseDampingRatio = 0.58f;
    [SerializeField, Min(0f)] private float poseFrequency = 14f;
    [SerializeField] private float maxVisualOffset = 0.3f;
    [SerializeField] private float maxGunOffset = 0.35f;
    [SerializeField] private float maxBodyScaleOffset = 0.35f;

    [Header("Windup Pose")]
    [SerializeField] private Vector3 windupVisualLocalOffset = new Vector3(0f, 0f, -0.05f);
    [SerializeField] private Vector3 windupVisualVelocity = new Vector3(0f, 0f, -0.22f);
    [SerializeField] private Vector3 windupBodyScaleOffset = new Vector3(0.08f, 0f, -0.12f);
    [SerializeField] private Vector3 windupBodyScaleVelocity = new Vector3(0.10f, 0f, -0.16f);
    [SerializeField] private Vector3 windupGunLocalOffset = new Vector3(0f, 0f, -0.10f);
    [SerializeField] private Vector3 windupGunVelocity = new Vector3(0f, 0f, -0.28f);

    [Header("Dash Pose")]
    [SerializeField] private Vector3 dashVisualLocalOffset = new Vector3(0f, 0f, 0.08f); // 视觉上稍微往前挤压一点点
    [SerializeField] private Vector3 dashVisualVelocity = new Vector3(0f, 0f, 0.38f); // 前冲时的视觉速度
    [SerializeField] private Vector3 dashBodyScaleOffset = new Vector3(-0.10f, 0f, 0.18f); // 前冲时稍微压扁、拉长
    [SerializeField] private Vector3 dashBodyScaleVelocity = new Vector3(-0.16f, 0f, 0.26f); // 前冲时的压扁、拉长速度
    [SerializeField] private Vector3 dashGunLocalOffset = new Vector3(0f, 0f, 0.09f);
    [SerializeField] private Vector3 dashGunVelocity = new Vector3(0f, 0f, 0.30f);

    [Header("Feel")]
    [SerializeField] private float dashShakeAmplitude = 0.16f; // 冲刺时的相机震动幅度
    [SerializeField] private float dashShakeFrequency = 19f; // 冲刺时的相机震动频率
    [SerializeField] private float dashShakeDuration = 0.16f; // 冲刺时的相机震动持续时间
    [SerializeField] private float dashSfxVolume = 0.95f; // 冲刺音效音量
    [SerializeField] private float invincibleFlashInterval = 0.045f; // 无敌闪烁时的闪烁频率（不使用平滑才有用）

    [Header("Invincible Visual")]
    [SerializeField] private Material invincibleFadeMaterialTemplate; // 指定一个现成的 URP Transparent/Fade 模板材质，不要临时硬掰 Opaque。
    [SerializeField] private bool useSmoothInvincibleFade = true;
    [SerializeField, Range(0.05f, 1f)] private float invincibleMinAlpha = 0.42f;
    [SerializeField] private bool fadeEmissionWithAlpha = true;

    [Header("Hit Punch")]
    [SerializeField] private bool enableHitScalePunch = true; // 玩家受击时是否启用缩放弹击
    [SerializeField, Range(0f, 4f)] private float hitScalePunchDampingRatio = 0.52f; // 玩家受击缩放弹击的阻尼比，越大越快回弹，越小越有弹性
    [SerializeField, Min(0f)] private float hitScalePunchFrequency = 11f; // 玩家受击缩放弹击的频率，越大越快振动                                             
    [SerializeField] private Vector3 hitScalePunchOffset = new Vector3(0.32f, -0.22f, 0.32f); // 玩家受击缩放弹击的初始偏移（相对于基础缩放的增量）
    [SerializeField] private Vector3 hitScalePunchVelocity = new Vector3(0.55f, -0.32f, 0.55f); // 玩家受击缩放弹击的初始速度
    [SerializeField] private float maxHitScaleOffset = 0.6f; // 玩家受击缩放弹击的最大偏移（相对于基础缩放的增量）

    [Header("Debug")]
    [SerializeField] private bool autoFindRefs = true;
    [SerializeField] private bool autoFindVisuals = true;
    [SerializeField] private bool logDash = false;

    public bool IsDashBusy => _state != DashState.Idle;
    public bool IsDashActive => _state == DashState.Active;
    public float CooldownRemaining => Mathf.Max(0f, _nextDashReadyTime - Time.time);

    private DashState _state;
    private float _stateElapsed;
    private float _nextDashReadyTime;
    private float _dashStartY;
    private float _dashProgress01;
    private Vector3 _dashDirection = Vector3.forward;

    private Vector3 _baseVisualLocalPosition;
    private Vector3 _baseVisualLocalScale;
    private Vector3 _baseGunLocalPosition;
    private SpringVector3 _visualOffsetSpring;
    private SpringVector3 _bodyScaleOffsetSpring;
    private SpringVector3 _gunOffsetSpring;
    private SpringVector3 _hitScaleOffsetSpring;
    private bool _poseInitialized;

    private Renderer[] _cachedRenderers;
    private bool _renderersVisible = true;

    private sealed class FadeRendererBinding
    {
        public Renderer renderer;
        public Material[] originalSharedMaterials;
        public Material[] transparentMaterials;
        public Color[] baseColors;
        public Color[] emissionColors;
    }

    private FadeRendererBinding[] _fadeRendererBindings;
    private readonly List<Material> _runtimeFadeMaterials = new List<Material>(8);
    private bool _transparentFadeModeActive;
    private float _dashInvincibleFadeStartTime;
    private float _dashInvincibleFadeDuration;

    private void Awake()
    {
        if (autoFindRefs)
        {
            if (inputReader == null)
            {
                inputReader = GetComponent<PlayerInputReader>();
            }

            if (playerMover == null)
            {
                playerMover = GetComponent<PlayerMover>();
            }

            if (aimController == null)
            {
                aimController = GetComponent<PlayerAimController>();
            }

            if (shooter == null)
            {
                shooter = GetComponent<PlayerShooter>();
            }

            if (playerHpController == null)
            {
                playerHpController = GetComponent<PlayerHpController>();
            }
        }

        if (autoFindVisuals)
        {
            if (visualRoot == null)
            {
                Transform found = transform.Find("VisualRoot");
                if (found != null)
                {
                    visualRoot = found;
                }
            }

            if (gunPivot == null)
            {
                Transform found = transform.Find("VisualRoot/GunPivot");
                if (found != null)
                {
                    gunPivot = found;
                }
            }
        }

        InitPoseIfNeeded();
        CacheRenderers();
    }

    private void OnEnable()
    {
        GameSignals.OnRunStarted += HandleRunStarted;
    }

    private void OnDisable()
    {
        GameSignals.OnRunStarted -= HandleRunStarted;
        CancelDashImmediate(keepDeadInvincible: true);
        RestoreVisualImmediate();
        ResetInvincibleVisualImmediate();
        SetRenderersVisible(true);
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        if (!CanUpdateGameplay())
        {
            if (_state != DashState.Idle)
            {
                CancelDashImmediate(keepDeadInvincible: true);
            }

            UpdatePose(dt);
            UpdateInvincibleFlash();
            return;
        }

        if (_state == DashState.Idle)
        {
            TryStartDash();
        }
        else
        {
            TickDashState(dt);
        }

        UpdatePose(dt);
        UpdateInvincibleFlash();
    }

    public void CancelDashImmediate(bool keepDeadInvincible = false)
    {
        _state = DashState.Idle;
        _stateElapsed = 0f;
        _dashProgress01 = 0f;
        _dashDirection = transform.forward.sqrMagnitude > 0.0001f ? transform.forward.normalized : Vector3.forward;

        if (lockYToStartHeight)
        {
            Vector3 pos = transform.position;
            pos.y = _dashStartY;
            transform.position = pos;
        }

        RestoreGameplayControllers();

        if (playerHpController != null && !keepDeadInvincible && !playerHpController.IsDead)
        {
            playerHpController.SetInvincible(false);
        }
    }

    private void HandleRunStarted()
    {
        _nextDashReadyTime = 0f;
        _dashProgress01 = 0f;
        _state = DashState.Idle;
        _stateElapsed = 0f;

        if (playerHpController != null)
        {
            playerHpController.SetInvincible(false);
        }

        RestoreGameplayControllers();
        RestoreVisualImmediate();
        ResetInvincibleVisualImmediate();
        SetRenderersVisible(true);
    }

    private bool CanUpdateGameplay()
    {
        if (!enabled)
        {
            return false;
        }

        if (playerHpController != null && playerHpController.IsDead)
        {
            return false;
        }

        if (GameManager.Instance == null)
        {
            return true;
        }

        return GameManager.Instance.State == GameManager.FlowState.InRun;
    }

    private void TryStartDash()
    {
        if (!WasDashPressedThisFrame())
        {
            return;
        }

        if (Time.time < _nextDashReadyTime)
        {
            return;
        }

        Vector3 dashDir = ResolveDashDirection();
        if (dashDir.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        BeginWindup(dashDir);
    }

    private bool WasDashPressedThisFrame()
    {
        if (inputReader != null && inputReader.DashPressedThisFrame)
        {
            return true;
        }

        return Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift);
    }

    private Vector3 ResolveDashDirection()
    {
        Vector2 moveInput = ResolveMoveInputImmediate();
        if (moveDirectionPriority && moveInput.sqrMagnitude > 0.0001f)
        {
            Vector3 moveDir = new Vector3(moveInput.x, 0f, moveInput.y);
            return moveDir.normalized;
        }

        if (allowAimFallbackDirection && aimController != null)
        {
            if (aimController.HasAimPoint && aimController.AimForwardWorld.sqrMagnitude > 0.0001f)
            {
                Vector3 aimDir = aimController.AimForwardWorld;
                aimDir.y = 0f;
                if (aimDir.sqrMagnitude > 0.0001f)
                {
                    return aimDir.normalized;
                }
            }

            Vector3 cachedAimDir = aimController.AimForwardWorld;
            cachedAimDir.y = 0f;
            if (cachedAimDir.sqrMagnitude > 0.0001f)
            {
                return cachedAimDir.normalized;
            }
        }

        Vector3 forward = transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude > 0.0001f)
        {
            return forward.normalized;
        }

        return Vector3.forward;
    }

    private Vector2 ResolveMoveInputImmediate()
    {
        float x = 0f;
        float y = 0f;

        if (Input.GetKey(KeyCode.A)) x -= 1f;
        if (Input.GetKey(KeyCode.D)) x += 1f;
        if (Input.GetKey(KeyCode.S)) y -= 1f;
        if (Input.GetKey(KeyCode.W)) y += 1f;

        Vector2 move = new Vector2(x, y);
        if (move.sqrMagnitude > 1f)
        {
            move.Normalize();
        }

        if (move.sqrMagnitude > 0.0001f)
        {
            return move;
        }

        return inputReader != null ? inputReader.MoveInput : Vector2.zero;
    }

    private void BeginWindup(Vector3 dashDir)
    {
        _state = DashState.Windup;
        _stateElapsed = 0f;
        _dashProgress01 = 0f;
        _dashDirection = dashDir.normalized;
        _dashStartY = playerMover != null ? playerMover.BaseY : transform.position.y;

        if (lockYToStartHeight && playerMover != null)
        {
            playerMover.SnapToBaseHeight();
        }
        _nextDashReadyTime = Time.time + GetCurrentDashCooldown();

        SuppressGameplayControllers();
        SnapFacingToDashDirection();
        PushPoseImpulse(
            windupVisualVelocity,
            windupBodyScaleVelocity,
            windupGunVelocity
        );

        if (logDash)
        {
            Debug.Log($"[PlayerDashController] Begin windup => dir:{_dashDirection}");
        }
    }

    private void TickDashState(float dt)
    {
        _stateElapsed += dt;

        switch (_state)
        {
            case DashState.Windup:
                SnapFacingToDashDirection();
                if (_stateElapsed >= Mathf.Max(0.0001f, windupDuration))
                {
                    EnterDashActive();
                }
                break;

            case DashState.Active:
                TickDashActive();
                if (_stateElapsed >= Mathf.Max(0.0001f, dashDuration))
                {
                    EnterRecover();
                }
                break;

            case DashState.Recover:
                if (_stateElapsed >= Mathf.Max(0.0001f, recoverDuration))
                {
                    FinishDash();
                }
                break;
        }
    }

    private void EnterDashActive()
    {
        _state = DashState.Active;
        _stateElapsed = 0f;
        _dashProgress01 = 0f;

        if (playerHpController != null)
        {
            playerHpController.SetInvincibleForSeconds(invincibleDuration);
        }

        _dashInvincibleFadeStartTime = Time.time;
        _dashInvincibleFadeDuration = Mathf.Max(0.0001f, invincibleDuration);

        PlayDashAudio();
        CameraShakeService.RequestShake(dashShakeAmplitude, dashShakeFrequency, dashShakeDuration, new Vector3(1f, 0f, 1f));
        GameSignals.OnPlayerDashed?.Invoke(transform.position);

        PushPoseImpulse(
            dashVisualVelocity,
            dashBodyScaleVelocity,
            dashGunVelocity
        );

        if (logDash)
        {
            Debug.Log("[PlayerDashController] Enter active");
        }
    }

    private void TickDashActive()
    {
        float duration = Mathf.Max(0.0001f, dashDuration);
        float t = Mathf.Clamp01(_stateElapsed / duration);
        float eased = EaseOutCubic(t);
        float delta01 = Mathf.Max(0f, eased - _dashProgress01);
        _dashProgress01 = eased;

        float dashDistanceMul = RunUpgradeService.DashDistanceMultiplier;
        Vector3 dashDisplacement = _dashDirection * (dashDistance * Mathf.Max(0.1f, dashDistanceMul) * delta01);

        if (playerMover != null)
        {
            playerMover.MoveByDisplacement(dashDisplacement, updateBaseYFromCurrentPosition: false);
            if (lockYToStartHeight)
            {
                Vector3 pos = transform.position;
                pos.y = _dashStartY;
                transform.position = pos;
            }
        }
        else
        {
            Vector3 nextPosition = transform.position + dashDisplacement;
            if (lockYToStartHeight)
            {
                nextPosition.y = _dashStartY;
            }

            transform.position = nextPosition;
        }

        SnapFacingToDashDirection();
    }

    private void EnterRecover()
    {
        _state = DashState.Recover;
        _stateElapsed = 0f;
        _dashProgress01 = 1f;

        if (logDash)
        {
            Debug.Log("[PlayerDashController] Enter recover");
        }
    }

    private void FinishDash()
    {
        _state = DashState.Idle;
        _stateElapsed = 0f;
        _dashProgress01 = 0f;

        RestoreGameplayControllers();
        SetRenderersVisible(true);

        if (logDash)
        {
            Debug.Log("[PlayerDashController] Finish dash");
        }
    }

    private float GetCurrentDashCooldown()
    {
        float cooldownMul = RunUpgradeService.DashCooldownMultiplier;
        return Mathf.Max(0.01f, dashCooldown * Mathf.Clamp(cooldownMul, 0.18f, 10f));
    }

    private void SuppressGameplayControllers()
    {
        if (playerMover != null)
        {
            playerMover.enabled = false;
            playerMover.ResetMotionImmediate(preserveBaseY: true);
        }

        if (disableAimDuringDash && aimController != null)
        {
            aimController.enabled = false;
        }

        if (disableShootDuringDash && shooter != null)
        {
            shooter.enabled = false;
        }
    }

    private void RestoreGameplayControllers()
    {
        if (playerHpController != null && playerHpController.IsDead)
        {
            return;
        }

        if (GameManager.Instance != null && GameManager.Instance.State != GameManager.FlowState.InRun)
        {
            return;
        }

        if (playerMover != null)
        {
            playerMover.enabled = true;
            playerMover.ResetMotionImmediate(preserveBaseY: true);
        }

        if (disableAimDuringDash && aimController != null)
        {
            aimController.enabled = true;
            aimController.ForceSnapToAimImmediate();
        }

        if (disableShootDuringDash && shooter != null)
        {
            shooter.enabled = true;
        }
    }

    private void SnapFacingToDashDirection()
    {
        Vector3 dir = _dashDirection;
        dir.y = 0f;
        if (dir.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
    }

    private void InitPoseIfNeeded()
    {
        if (_poseInitialized)
        {
            return;
        }

        if (visualRoot != null)
        {
            _baseVisualLocalPosition = visualRoot.localPosition;
            _baseVisualLocalScale = visualRoot.localScale;
        }

        if (gunPivot != null)
        {
            _baseGunLocalPosition = gunPivot.localPosition;
        }

        _visualOffsetSpring = new SpringVector3(Vector3.zero);
        _bodyScaleOffsetSpring = new SpringVector3(Vector3.zero);
        _gunOffsetSpring = new SpringVector3(Vector3.zero);
        _hitScaleOffsetSpring = new SpringVector3(Vector3.zero);
        _poseInitialized = true;
    }

    private void UpdatePose(float dt)
    {
        InitPoseIfNeeded();

        Vector3 targetVisualOffset = Vector3.zero;
        Vector3 targetBodyScaleOffset = Vector3.zero;
        Vector3 targetGunOffset = Vector3.zero;

        if (_state == DashState.Windup)
        {
            targetVisualOffset = windupVisualLocalOffset;
            targetBodyScaleOffset = windupBodyScaleOffset;
            targetGunOffset = windupGunLocalOffset;
        }
        else if (_state == DashState.Active)
        {
            targetVisualOffset = dashVisualLocalOffset;
            targetBodyScaleOffset = dashBodyScaleOffset;
            targetGunOffset = dashGunLocalOffset;
        }

        _visualOffsetSpring.SetTarget(targetVisualOffset);
        _bodyScaleOffsetSpring.SetTarget(targetBodyScaleOffset);
        _gunOffsetSpring.SetTarget(targetGunOffset);
        _hitScaleOffsetSpring.SetTarget(Vector3.zero);

        _visualOffsetSpring.Step(dt, poseDampingRatio, poseFrequency);
        _bodyScaleOffsetSpring.Step(dt, poseDampingRatio, poseFrequency);
        _gunOffsetSpring.Step(dt, poseDampingRatio, poseFrequency);
        _hitScaleOffsetSpring.Step(dt, hitScalePunchDampingRatio, hitScalePunchFrequency);

        if (visualRoot != null)
        {
            Vector3 visualOffset = Vector3.ClampMagnitude(_visualOffsetSpring.Value, maxVisualOffset);
            Vector3 bodyScaleOffset = Vector3.ClampMagnitude(_bodyScaleOffsetSpring.Value, maxBodyScaleOffset);
            Vector3 hitScaleOffset = Vector3.ClampMagnitude(_hitScaleOffsetSpring.Value, maxHitScaleOffset);

            visualRoot.localPosition = _baseVisualLocalPosition + visualOffset;

            Vector3 nextScale = _baseVisualLocalScale + bodyScaleOffset + hitScaleOffset;
            nextScale.x = Mathf.Max(0.05f, nextScale.x);
            nextScale.y = Mathf.Max(0.05f, nextScale.y);
            nextScale.z = Mathf.Max(0.05f, nextScale.z);
            visualRoot.localScale = nextScale;
        }

        if (gunPivot != null)
        {
            Vector3 gunOffset = Vector3.ClampMagnitude(_gunOffsetSpring.Value, maxGunOffset);
            gunPivot.localPosition = _baseGunLocalPosition + gunOffset;
        }
    }

    private void PushPoseImpulse(Vector3 visualVelocity, Vector3 bodyScaleVelocity, Vector3 gunVelocity)
    {
        InitPoseIfNeeded();
        _visualOffsetSpring.AddVelocity(visualVelocity);
        _bodyScaleOffsetSpring.AddVelocity(bodyScaleVelocity);
        _gunOffsetSpring.AddVelocity(gunVelocity);
    }

    // 玩家受击缩放弹击；并入 DashController 的姿态系统统一结算
    public void PlayHitScalePunch(float strength = 1f)
    {
        if (!enableHitScalePunch)
        {
            return;
        }

        InitPoseIfNeeded();

        float s = Mathf.Max(0f, strength);
        if (s <= 0f)
        {
            return;
        }

        _hitScaleOffsetSpring.AddOffset(hitScalePunchOffset * s);
        _hitScaleOffsetSpring.AddVelocity(hitScalePunchVelocity * s);
    }

    private void RestoreVisualImmediate()
    {
        InitPoseIfNeeded();
        _visualOffsetSpring.Reset(Vector3.zero);
        _bodyScaleOffsetSpring.Reset(Vector3.zero);
        _gunOffsetSpring.Reset(Vector3.zero);
        _hitScaleOffsetSpring.Reset(Vector3.zero);

        if (visualRoot != null)
        {
            visualRoot.localPosition = _baseVisualLocalPosition;
            visualRoot.localScale = _baseVisualLocalScale;
        }

        if (gunPivot != null)
        {
            gunPivot.localPosition = _baseGunLocalPosition;
        }
    }

    private void UpdateInvincibleFlash()
    {
        bool shouldFlash = _state != DashState.Idle
            && playerHpController != null
            && playerHpController.IsInvincible
            && !playerHpController.IsDead;

        if (useSmoothInvincibleFade)
        {
            if (!shouldFlash)
            {
                ResetInvincibleVisualImmediate();
                SetRenderersVisible(true);
                return;
            }

            SetRenderersVisible(true);
            EnsureTransparentFadeMode();

            // 切到运行时透明材质后，每帧都清一次 MPB
            ClearFadeRendererPropertyBlocks();

            float duration = Mathf.Max(0.0001f, _dashInvincibleFadeDuration);
            float t = Mathf.Clamp01((Time.time - _dashInvincibleFadeStartTime) / duration);
            float pulse = Mathf.Sin(t * Mathf.PI);
            float alpha = Mathf.LerpUnclamped(1f, Mathf.Clamp01(invincibleMinAlpha), pulse);
            ApplyInvincibleFadeAlpha(alpha);
            return;
        }

        ResetInvincibleVisualImmediate();

        if (!shouldFlash)
        {
            SetRenderersVisible(true);
            return;
        }

        float interval = Mathf.Max(0.01f, invincibleFlashInterval);
        bool visible = Mathf.FloorToInt(Time.time / interval) % 2 == 0;
        SetRenderersVisible(visible);
    }

    private void CacheRenderers()
    {
        _cachedRenderers = GetComponentsInChildren<Renderer>(true);
        _renderersVisible = true;
    }

    private void EnsureTransparentFadeMode()
    {
        if (_transparentFadeModeActive)
        {
            return;
        }

        CacheFadeRendererBindingsIfNeeded();
        if (_fadeRendererBindings == null || _fadeRendererBindings.Length == 0)
        {
            return;
        }

        for (int i = 0; i < _fadeRendererBindings.Length; i++)
        {
            FadeRendererBinding binding = _fadeRendererBindings[i];
            if (binding == null || binding.renderer == null)
            {
                continue;
            }

            if (binding.transparentMaterials == null || binding.transparentMaterials.Length == 0)
            {
                binding.transparentMaterials = BuildTransparentMaterials(binding.originalSharedMaterials);
            }

            if (binding.transparentMaterials != null && binding.transparentMaterials.Length > 0)
            {
                binding.renderer.sharedMaterials = binding.transparentMaterials;
            }
        }

        // 切到运行时透明材质后立刻清一次 MPB，避免旧的 PropertyBlock 继续压颜色。
        ClearFadeRendererPropertyBlocks();
        ApplyInvincibleFadeAlpha(1f);
        _transparentFadeModeActive = true;
    }

    private void ResetInvincibleVisualImmediate()
    {
        ApplyInvincibleFadeAlpha(1f);
        ClearFadeRendererPropertyBlocks();

        if (!_transparentFadeModeActive || _fadeRendererBindings == null)
        {
            return;
        }

        for (int i = 0; i < _fadeRendererBindings.Length; i++)
        {
            FadeRendererBinding binding = _fadeRendererBindings[i];
            if (binding == null || binding.renderer == null || binding.originalSharedMaterials == null)
            {
                continue;
            }

            binding.renderer.sharedMaterials = binding.originalSharedMaterials;
        }

        _transparentFadeModeActive = false;
    }

    private void CacheFadeRendererBindingsIfNeeded()
    {
        if (_fadeRendererBindings != null && _fadeRendererBindings.Length > 0)
        {
            return;
        }

        if (_cachedRenderers == null || _cachedRenderers.Length == 0)
        {
            CacheRenderers();
        }

        if (_cachedRenderers == null)
        {
            _fadeRendererBindings = System.Array.Empty<FadeRendererBinding>();
            return;
        }

        _fadeRendererBindings = new FadeRendererBinding[_cachedRenderers.Length];

        for (int i = 0; i < _cachedRenderers.Length; i++)
        {
            Renderer renderer = _cachedRenderers[i];
            if (renderer == null)
            {
                continue;
            }

            Material[] originals = renderer.sharedMaterials;
            if (originals == null || originals.Length == 0)
            {
                continue;
            }

            Color[] baseColors = new Color[originals.Length];
            Color[] emissionColors = new Color[originals.Length];
            for (int j = 0; j < originals.Length; j++)
            {
                Material original = originals[j];
                baseColors[j] = ReadBaseColor(original);
                emissionColors[j] = ReadEmissionColor(original);
            }

            _fadeRendererBindings[i] = new FadeRendererBinding
            {
                renderer = renderer,
                originalSharedMaterials = originals,
                baseColors = baseColors,
                emissionColors = emissionColors,
            };
        }
    }

    private Material[] BuildTransparentMaterials(Material[] sourceMaterials)
    {
        if (sourceMaterials == null || sourceMaterials.Length == 0)
        {
            return null;
        }

        Material[] runtimeMaterials = new Material[sourceMaterials.Length];
        for (int i = 0; i < sourceMaterials.Length; i++)
        {
            Material source = sourceMaterials[i];
            if (source == null)
            {
                continue;
            }

            Material template = invincibleFadeMaterialTemplate != null ? invincibleFadeMaterialTemplate : source;
            Material runtime = new Material(template)
            {
                name = template.name + "_DashFadeRuntime"
            };

            ConfigureTransparent(runtime);
            CopyFadeSourceColors(source, runtime);
            runtimeMaterials[i] = runtime;
            _runtimeFadeMaterials.Add(runtime);
        }

        return runtimeMaterials;
    }

    private void ClearFadeRendererPropertyBlocks()
    {
        if (_fadeRendererBindings == null)
        {
            return;
        }

        for (int i = 0; i < _fadeRendererBindings.Length; i++)
        {
            FadeRendererBinding binding = _fadeRendererBindings[i];
            if (binding == null || binding.renderer == null)
            {
                continue;
            }

            binding.renderer.SetPropertyBlock(null);
        }
    }

    private void CopyFadeSourceColors(Material sourceMaterial, Material runtimeMaterial)
    {
        if (sourceMaterial == null || runtimeMaterial == null)
        {
            return;
        }

        Color baseColor = ReadBaseColor(sourceMaterial);
        if (runtimeMaterial.HasProperty(BaseColorId))
        {
            runtimeMaterial.SetColor(BaseColorId, baseColor);
        }

        if (runtimeMaterial.HasProperty(ColorId))
        {
            runtimeMaterial.SetColor(ColorId, baseColor);
        }

        Color emissionColor = ReadEmissionColor(sourceMaterial);
        if (runtimeMaterial.HasProperty(EmissionColorId))
        {
            runtimeMaterial.SetColor(EmissionColorId, emissionColor);
        }
    }

    private void ApplyInvincibleFadeAlpha(float alpha)
    {
        if (_fadeRendererBindings == null)
        {
            return;
        }

        alpha = Mathf.Clamp01(alpha);

        for (int i = 0; i < _fadeRendererBindings.Length; i++)
        {
            FadeRendererBinding binding = _fadeRendererBindings[i];
            if (binding == null || binding.transparentMaterials == null)
            {
                continue;
            }

            int count = binding.transparentMaterials.Length;
            for (int j = 0; j < count; j++)
            {
                Material runtimeMaterial = binding.transparentMaterials[j];
                if (runtimeMaterial == null)
                {
                    continue;
                }

                Color baseColor = (binding.baseColors != null && j < binding.baseColors.Length)
                    ? binding.baseColors[j]
                    : Color.white;
                baseColor.a = alpha;

                if (runtimeMaterial.HasProperty(BaseColorId))
                {
                    runtimeMaterial.SetColor(BaseColorId, baseColor);
                }

                if (runtimeMaterial.HasProperty(ColorId))
                {
                    runtimeMaterial.SetColor(ColorId, baseColor);
                }

                if (fadeEmissionWithAlpha && runtimeMaterial.HasProperty(EmissionColorId))
                {
                    Color emission = (binding.emissionColors != null && j < binding.emissionColors.Length)
                        ? binding.emissionColors[j]
                        : Color.black;
                    emission *= alpha;
                    emission.a = alpha;
                    runtimeMaterial.SetColor(EmissionColorId, emission);
                }
            }
        }
    }

    private static void ConfigureTransparent(Material material)
    {
        if (material == null)
        {
            return;
        }

        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = (int)RenderQueue.Transparent;

        if (material.HasProperty("_Surface"))
        {
            material.SetFloat("_Surface", 1f);
        }

        // 对齐项目里 Enemy_Fade 的做法：Transparent + Premultiply。
        if (material.HasProperty("_Blend"))
        {
            material.SetFloat("_Blend", 0f);
        }

        if (material.HasProperty("_SrcBlend"))
        {
            material.SetFloat("_SrcBlend", (float)BlendMode.One);
        }

        if (material.HasProperty("_DstBlend"))
        {
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        }

        if (material.HasProperty("_SrcBlendAlpha"))
        {
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        }

        if (material.HasProperty("_DstBlendAlpha"))
        {
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        }

        if (material.HasProperty("_ZWrite"))
        {
            material.SetFloat("_ZWrite", 0f);
        }

        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
        material.DisableKeyword("_ALPHATEST_ON");
        material.DisableKeyword("_ALPHAMODULATE_ON");
    }

    private static Color ReadBaseColor(Material material)
    {
        if (material == null)
        {
            return Color.white;
        }

        if (material.HasProperty(BaseColorId))
        {
            return material.GetColor(BaseColorId);
        }

        if (material.HasProperty(ColorId))
        {
            return material.GetColor(ColorId);
        }

        return Color.white;
    }

    private static Color ReadEmissionColor(Material material)
    {
        if (material != null && material.HasProperty(EmissionColorId))
        {
            return material.GetColor(EmissionColorId);
        }

        return Color.black;
    }

    private void SetRenderersVisible(bool visible)
    {
        if (_cachedRenderers == null)
        {
            CacheRenderers();
        }

        if (_renderersVisible == visible || _cachedRenderers == null)
        {
            return;
        }

        for (int i = 0; i < _cachedRenderers.Length; i++)
        {
            Renderer r = _cachedRenderers[i];
            if (r == null)
            {
                continue;
            }

            r.enabled = visible;
        }

        _renderersVisible = visible;
    }

    private void OnDestroy()
    {
        ResetInvincibleVisualImmediate();

        for (int i = 0; i < _runtimeFadeMaterials.Count; i++)
        {
            if (_runtimeFadeMaterials[i] != null)
            {
                Destroy(_runtimeFadeMaterials[i]);
            }
        }

        _runtimeFadeMaterials.Clear();
    }

    private void PlayDashAudio()
    {
        if (dashSfx == null)
        {
            return;
        }

        float pitch = Random.Range(0.98f, 1.02f);
        AudioOneShotService.Play2D(dashSfx, dashSfxVolume, pitch);
    }

    private static float EaseOutCubic(float t)
    {
        t = Mathf.Clamp01(t);
        float inv = 1f - t;
        return 1f - inv * inv * inv;
    }
}
