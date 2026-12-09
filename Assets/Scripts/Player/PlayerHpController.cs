// Assets/Scripts/Player/PlayerHpController.cs
// 总注释：挂玩家预制体。负责 HUD/HpBar 5 颗心逻辑、受伤反馈、死亡收口。

using System.Collections;
using LiangWu.GameFeel;
using UnityEngine;
using UnityEngine.UI;

public sealed class PlayerHpController : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private Health health;
    [SerializeField] private PlayerInputReader inputReader;
    [SerializeField] private PlayerMover playerMover;
    [SerializeField] private PlayerAimController aimController;
    [SerializeField] private PlayerShooter shooter;
    [SerializeField] private PlayerDashController dashController;

    [Header("Hit Feel")]
    [SerializeField] private Transform hitFeelRoot;
    [SerializeField] private FlashColorPresenter hitFlashPresenter;
    [SerializeField] private bool autoCreateHitFlashPresenter = true;
    [SerializeField] private float hitFlashStrength = 1f;
    [SerializeField] private bool matchEnemyFlashFeel = true;
    [SerializeField] private float tunedFlashDampingRatio = 0.58f;
    [SerializeField] private float tunedFlashFrequency = 10f;
    [SerializeField] private float tunedBaseFlashAmount = 1f;
    [SerializeField] private float tunedFlashVelocity = 3.2f;

    [Header("Rule")]
    [SerializeField] private int maxHp = 5;

    [Header("Damage Invincible")]
    [SerializeField] private float damageInvincibleDuration = 0.55f;
    [SerializeField] private bool flashDuringDamageInvincible = true;
    [SerializeField] private float damageInvincibleFlashStrength = 0.88f;
    [SerializeField] private float damageInvincibleFlashInterval = 0.085f;

    [Header("Damage Knockback")]
    [SerializeField] private float damageKnockbackPlanarSpeed = 8.2f;
    [SerializeField] private float damageKnockbackVerticalSpeed = 3.4f;

    [Header("Damage Camera Feel")]
    [SerializeField] private bool requestPlayerHurtFovPulse = true;
    [SerializeField] private float playerHurtFovPulseScale = 1f;

    [Header("Damage Time Fx")]
    [SerializeField] private float damageHitStopDuration = 0.035f;
    [SerializeField] private float damageHitStopTimeScale = 0f;
    [SerializeField] private int damageHitStopPriority = 20;
    [SerializeField] private bool enableDamageSlowMotion = true;
    [SerializeField] private float damageSlowMotionTimeScale = 0.22f;
    [SerializeField] private float damageSlowMotionRestoreDuration = 0.22f;
    [SerializeField] private int damageSlowMotionPriority = 12;

    [Header("Damage Audio")]
    [SerializeField] private AudioClip[] damageAudioClips;
    [SerializeField] private float damageAudioVolume = 0.92f;
    [SerializeField] private float damageAudioPitchMin = 0.98f;
    [SerializeField] private float damageAudioPitchMax = 1.03f;

    [Header("Heart Hit Fx")]
    [SerializeField] private float heartPunchUpDistance = 22f;
    [SerializeField] private float heartPunchDuration = 0.28f;
    [SerializeField] private float heartPunchScale = 0.28f;
    [SerializeField] private int flashBlinkCount = 3;
    [SerializeField] private float flashBlinkInterval = 0.06f;

    [Header("Invincible")]
    [SerializeField] private bool invincible = false;

    [Header("Debug")]
    [SerializeField] private bool autoFindHealth = true;
    [SerializeField] private bool autoFindPlayerRefs = true;
    [SerializeField] private bool logDamage = false;

    private MainSceneRefs _refs;
    private RectTransform[] _heartRoots;
    private Vector2[] _heartAnchoredBasePos;
    private Vector3[] _heartBaseLocalScales;
    private Coroutine[] _heartFxRoutines;
    private Coroutine _damageInvincibleFlashRoutine;
    private float _tempInvincibleUntil;
    private float _damageInvincibleVisualUntil;

    public bool IsDead => health != null && health.IsDead;
    public bool IsInvincible => invincible || Time.time < _tempInvincibleUntil;

    private void Awake()
    {
        if (health == null && autoFindHealth)
        {
            health = GetComponent<Health>();
        }

        if (autoFindPlayerRefs)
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

            if (dashController == null)
            {
                dashController = GetComponent<PlayerDashController>();
            }
        }

        EnsureHealthSetup();
        EnsureHitFlashPresenter();
        CacheHudRefs();
    }

    private void OnEnable()
    {
        if (health != null)
        {
            health.Damaged += HandleDamaged;
            health.Died += HandleDied;
        }

        GameSignals.OnRunStarted += HandleRunStarted;

        RefreshAllHeartsImmediate();
        PushHpSignal();
    }

    private void OnDisable()
    {
        if (health != null)
        {
            health.Damaged -= HandleDamaged;
            health.Died -= HandleDied;
        }

        GameSignals.OnRunStarted -= HandleRunStarted;
        StopDamageInvincibleFlashRoutine();
    }

    public void SetInvincible(bool value)
    {
        invincible = value;
        if (!value)
        {
            _tempInvincibleUntil = 0f;
        }
    }

    public void SetInvincibleForSeconds(float duration)
    {
        if (duration <= 0f)
        {
            return;
        }

        _tempInvincibleUntil = Mathf.Max(_tempInvincibleUntil, Time.time + duration);
    }

    public void ApplyPlayerDamage(in DamageInfo damage)
    {
        if (health == null || health.IsDead || IsInvincible)
        {
            return;
        }

        if (logDamage)
        {
            Debug.Log($"[PlayerHpController] Apply damage => {damage.amount}");
        }

        health.ApplyDamage(damage);
    }

    private void HandleRunStarted()
    {
        invincible = false;
        _tempInvincibleUntil = 0f;
        _damageInvincibleVisualUntil = 0f;
        StopDamageInvincibleFlashRoutine();
        HitStopService.Cancel();
        SetPlayerControlEnabled(true);

        if (health != null)
        {
            health.ResetHealth();
        }

        if (hitFlashPresenter != null)
        {
            hitFlashPresenter.ResetStateImmediate();
        }

        RefreshAllHeartsImmediate();
        PushHpSignal();
    }

    private void HandleDamaged(DamageInfo damage)
    {
        RefreshAllHeartsImmediate();
        PushHpSignal();

        if (damageInvincibleDuration > 0f)
        {
            SetInvincibleForSeconds(damageInvincibleDuration);
            _damageInvincibleVisualUntil = Mathf.Max(_damageInvincibleVisualUntil, Time.time + damageInvincibleDuration);
        }

        // 受击后立即触发一次闪白，并在短暂无敌期间按间隔重复闪白。
        if (hitFlashPresenter != null)
        {
            hitFlashPresenter.Flash(hitFlashStrength);
            RestartDamageInvincibleFlashRoutine();
        }

        // 玩家受击缩放继续并入 DashController 的姿态系统统一结算。
        if (dashController != null)
        {
            dashController.PlayHitScalePunch(1f);
        }

        ApplyDamageKnockback(damage);
        PlayDamageAudio();
        RequestDamageCameraFeel();
        RequestDamageTimeFx();

        int lostHeartIndex = health != null ? Mathf.Clamp(health.CurrentHp, 0, maxHp - 1) : -1;
        // 5->4  index=4Ҳ Heart(5)
        PlayHeartLostFx(lostHeartIndex);
    }

    private void HandleDied(DamageInfo damage)
    {
        invincible = true;
        _damageInvincibleVisualUntil = 0f;
        StopDamageInvincibleFlashRoutine();
        SetPlayerControlEnabled(false);

        RefreshAllHeartsImmediate();
        PushHpSignal();

        GameSignals.OnPlayerDied?.Invoke(damage);
    }

    private void ApplyDamageKnockback(DamageInfo damage)
    {
        if (playerMover == null)
        {
            return;
        }

        Vector3 knockbackDir = ResolveDamageKnockbackDirection(damage);
        if (knockbackDir.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        playerMover.ApplyKnockback(
            knockbackDir,
            Mathf.Max(0f, damageKnockbackPlanarSpeed),
            Mathf.Max(0f, damageKnockbackVerticalSpeed));
    }

    private Vector3 ResolveDamageKnockbackDirection(DamageInfo damage)
    {
        Vector3 dir = damage.hitDir;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.0001f)
        {
            return dir.normalized;
        }

        if (damage.sourceObject != null)
        {
            dir = transform.position - damage.sourceObject.transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
            {
                return dir.normalized;
            }
        }

        return Vector3.zero;
    }

    private void RequestDamageCameraFeel()
    {
        if (!requestPlayerHurtFovPulse)
        {
            return;
        }

        FurySystem.RequestPlayerHurtFovPulse(playerHurtFovPulseScale);
    }

    private void RequestDamageTimeFx()
    {
        if (damageHitStopDuration > 0f)
        {
            HitStopService.Request(damageHitStopDuration, damageHitStopTimeScale, damageHitStopPriority);
        }

        if (enableDamageSlowMotion && damageInvincibleDuration > 0f)
        {
            HitStopService.RequestSlowMotion(
                damageInvincibleDuration,
                damageSlowMotionTimeScale,
                damageSlowMotionRestoreDuration,
                damageSlowMotionPriority);
        }
    }

    private void PlayDamageAudio()
    {
        if (damageAudioClips == null || damageAudioClips.Length == 0)
        {
            return;
        }

        AudioOneShotService.PlayRandom2D(
            damageAudioClips,
            Mathf.Max(0f, damageAudioVolume),
            damageAudioPitchMin,
            damageAudioPitchMax);
    }

    private void RestartDamageInvincibleFlashRoutine()
    {
        if (!flashDuringDamageInvincible || hitFlashPresenter == null || damageInvincibleFlashInterval <= 0f)
        {
            return;
        }

        StopDamageInvincibleFlashRoutine();
        _damageInvincibleFlashRoutine = StartCoroutine(CoDamageInvincibleFlash());
    }

    private void StopDamageInvincibleFlashRoutine()
    {
        if (_damageInvincibleFlashRoutine != null)
        {
            StopCoroutine(_damageInvincibleFlashRoutine);
            _damageInvincibleFlashRoutine = null;
        }
    }

    private IEnumerator CoDamageInvincibleFlash()
    {
        while (!IsDead && Time.time < _damageInvincibleVisualUntil)
        {
            hitFlashPresenter?.Flash(damageInvincibleFlashStrength);
            yield return HitStopService.WaitForPresentationSeconds(damageInvincibleFlashInterval);
        }

        _damageInvincibleFlashRoutine = null;
    }

    private void SetPlayerControlEnabled(bool value)
    {
        if (inputReader != null)
        {
            inputReader.enabled = value;
        }

        if (playerMover != null)
        {
            playerMover.enabled = value;
            if (value)
            {
                playerMover.ResetMotionImmediate();
            }
        }

        if (aimController != null)
        {
            aimController.enabled = value;
        }

        if (shooter != null)
        {
            shooter.enabled = value;
        }
    }

    private void EnsureHealthSetup()
    {
        if (health == null)
        {
            Debug.LogError("[PlayerHpController] Health is missing.");
            return;
        }

        maxHp = Mathf.Max(1, maxHp);
    }

    // 保证玩家受击闪白组件可用。
    private void EnsureHitFlashPresenter()
    {
        if (hitFlashPresenter == null)
        {
            hitFlashPresenter = GetComponentInChildren<FlashColorPresenter>(true);
        }

        if (hitFeelRoot == null)
        {
            hitFeelRoot = FindChildByName(transform, "VisualRoot");
            if (hitFeelRoot == null)
            {
                hitFeelRoot = transform;
            }
        }

        if (hitFlashPresenter == null && autoCreateHitFlashPresenter && hitFeelRoot != null)
        {
            hitFlashPresenter = hitFeelRoot.gameObject.AddComponent<FlashColorPresenter>();
        }

        if (matchEnemyFlashFeel && hitFlashPresenter != null)
        {
            hitFlashPresenter.SetRuntimeTuning(
                tunedFlashDampingRatio,
                tunedFlashFrequency,
                tunedBaseFlashAmount,
                tunedFlashVelocity
            );
        }
    }

    private void CacheHudRefs()
    {
        _refs = GameManager.Instance != null ? GameManager.Instance.Refs : FindObjectOfType<MainSceneRefs>(true);
        if (_refs == null || _refs.hpBarRoot == null)
        {
            Debug.LogWarning("[PlayerHpController] MainSceneRefs or hpBarRoot is missing.");
            return;
        }

        int heartCount = Mathf.Min(
            maxHp,
            _refs.hpHeartFullImages != null ? _refs.hpHeartFullImages.Length : 0,
            _refs.hpHeartFlashImages != null ? _refs.hpHeartFlashImages.Length : 0
        );

        _heartRoots = new RectTransform[heartCount];
        _heartAnchoredBasePos = new Vector2[heartCount];
        _heartBaseLocalScales = new Vector3[heartCount];
        _heartFxRoutines = new Coroutine[heartCount];

        for (int i = 0; i < heartCount; i++)
        {
            Image full = _refs.hpHeartFullImages[i];
            if (full != null)
            {
                _heartRoots[i] = full.transform.parent as RectTransform;
                if (_heartRoots[i] != null)
                {
                    _heartAnchoredBasePos[i] = _heartRoots[i].anchoredPosition;
                    _heartBaseLocalScales[i] = _heartRoots[i].localScale;
                }
            }
        }
    }

    private void RefreshAllHeartsImmediate()
    {
        if (_refs == null)
        {
            CacheHudRefs();
        }

        if (_refs == null || _refs.hpHeartFullImages == null || _refs.hpHeartFlashImages == null)
        {
            return;
        }

        int currentHp = health != null ? Mathf.Clamp(health.CurrentHp, 0, maxHp) : 0;
        int count = Mathf.Min(_refs.hpHeartFullImages.Length, _refs.hpHeartFlashImages.Length, maxHp);

        for (int i = 0; i < count; i++)
        {
            bool isAliveHeart = i < currentHp;

            if (_refs.hpHeartFullImages[i] != null)
            {
                _refs.hpHeartFullImages[i].gameObject.SetActive(isAliveHeart);
            }

            if (_refs.hpHeartFlashImages[i] != null)
            {
                _refs.hpHeartFlashImages[i].gameObject.SetActive(false);
            }

            if (_heartRoots != null && i < _heartRoots.Length && _heartRoots[i] != null)
            {
                _heartRoots[i].anchoredPosition = _heartAnchoredBasePos[i];
                if (_heartBaseLocalScales != null && i < _heartBaseLocalScales.Length)
                {
                    _heartRoots[i].localScale = _heartBaseLocalScales[i] == Vector3.zero ? Vector3.one : _heartBaseLocalScales[i];
                }
            }
        }
    }

    private void PlayHeartLostFx(int heartIndex)
    {
        if (_refs == null || _heartRoots == null)
        {
            return;
        }

        if (heartIndex < 0 || heartIndex >= _heartRoots.Length)
        {
            return;
        }

        if (_heartFxRoutines[heartIndex] != null)
        {
            StopCoroutine(_heartFxRoutines[heartIndex]);
        }

        _heartFxRoutines[heartIndex] = StartCoroutine(CoHeartLostFx(heartIndex));
    }

    private IEnumerator CoHeartLostFx(int heartIndex)
    {
        RectTransform heartRoot = _heartRoots[heartIndex];
        Image flash = _refs.hpHeartFlashImages[heartIndex];

        if (heartRoot == null || flash == null)
        {
            yield break;
        }

        Vector2 basePos = _heartAnchoredBasePos[heartIndex];
        Vector3 baseScale = (_heartBaseLocalScales != null && heartIndex < _heartBaseLocalScales.Length && _heartBaseLocalScales[heartIndex] != Vector3.zero)
            ? _heartBaseLocalScales[heartIndex]
            : Vector3.one;

        float elapsed = 0f;
        while (elapsed < heartPunchDuration)
        {
            elapsed += HitStopService.GetDeltaTime(true);
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.0001f, heartPunchDuration));

            float envelope = 1f - t * 0.35f;
            float yOffset = Mathf.Sin(t * Mathf.PI) * envelope * heartPunchUpDistance;
            float scaleMul = 1f + Mathf.Sin(t * Mathf.PI) * envelope * Mathf.Max(0f, heartPunchScale);

            heartRoot.anchoredPosition = basePos + new Vector2(0f, yOffset);
            heartRoot.localScale = baseScale * scaleMul;

            yield return null;
        }

        heartRoot.anchoredPosition = basePos;
        heartRoot.localScale = baseScale;

        for (int i = 0; i < flashBlinkCount; i++)
        {
            flash.gameObject.SetActive(true);
            yield return HitStopService.WaitForPresentationSeconds(flashBlinkInterval);

            flash.gameObject.SetActive(false);
            yield return HitStopService.WaitForPresentationSeconds(flashBlinkInterval);
        }

        _heartFxRoutines[heartIndex] = null;
    }

    private void PushHpSignal()
    {
        if (health == null)
        {
            return;
        }

        GameSignals.OnPlayerHpChanged?.Invoke(health.CurrentHp, health.MaxHp);
    }

    private static Transform FindChildByName(Transform root, string targetName)
    {
        if (root == null || string.IsNullOrEmpty(targetName))
        {
            return null;
        }

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == targetName)
            {
                return child;
            }

            Transform nested = FindChildByName(child, targetName);
            if (nested != null)
            {
                return nested;
            }
        }

        return null;
    }
}
