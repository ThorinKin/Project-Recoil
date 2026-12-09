// Assets/Scripts/Player/PlayerHpController.cs
// 总注释：挂玩家预制体。负责 HUD/HpBar 5 颗心逻辑、受伤反馈、死亡收口。

using System.Collections;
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

    [Header("Rule")]
    [SerializeField] private int maxHp = 5;

    [Header("Heart Hit Fx")]
    [SerializeField] private float heartPunchUpDistance = 22f;
    [SerializeField] private float heartPunchDuration = 0.28f;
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
    private Coroutine[] _heartFxRoutines;
    private float _tempInvincibleUntil;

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
        }

        EnsureHealthSetup();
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
        SetPlayerControlEnabled(true);

        if (health != null)
        {
            health.ResetHealth();
        }

        RefreshAllHeartsImmediate();
        PushHpSignal();
    }

    private void HandleDamaged(DamageInfo damage)
    {
        RefreshAllHeartsImmediate();
        PushHpSignal();

        int lostHeartIndex = health != null ? Mathf.Clamp(health.CurrentHp, 0, maxHp - 1) : -1;
        // 5->4 掉的是 index=4，也就是 Heart(5)
        PlayHeartLostFx(lostHeartIndex);
    }

    private void HandleDied(DamageInfo damage)
    {
        invincible = true;
        SetPlayerControlEnabled(false);

        RefreshAllHeartsImmediate();
        PushHpSignal();

        GameSignals.OnPlayerDied?.Invoke(damage);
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

        float elapsed = 0f;
        while (elapsed < heartPunchDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.0001f, heartPunchDuration));

            float yOffset = Mathf.Sin(t * Mathf.PI) * (1f - t * 0.35f) * heartPunchUpDistance;
            heartRoot.anchoredPosition = basePos + new Vector2(0f, yOffset);

            yield return null;
        }

        heartRoot.anchoredPosition = basePos;

        for (int i = 0; i < flashBlinkCount; i++)
        {
            flash.gameObject.SetActive(true);
            yield return new WaitForSecondsRealtime(flashBlinkInterval);

            flash.gameObject.SetActive(false);
            yield return new WaitForSecondsRealtime(flashBlinkInterval);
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
}