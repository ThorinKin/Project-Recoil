// Assets/Scripts/Core/ComboSystem.cs
// 总注释：挂 GameManager（也支持 GameManager 运行时自动补挂）。连杀充能第一版；随击杀增长、停止击杀后快速衰减；满 5 档时发出 Fury 请求。

using UnityEngine;

public sealed class ComboSystem : MonoBehaviour
{
    [Header("Rule")]
    [SerializeField] private int maxTier = 5;
    [SerializeField] private float chargePerKill = 1f;
    [SerializeField] private float decayDelay = 1.15f;
    [SerializeField] private float decayPerSecond = 1.85f;

    public float Charge { get; private set; }
    public int CurrentTier { get; private set; }

    private float _lastKillTime = -999f;
    private bool _runActive;
    private bool _furyLocked;

    private void OnEnable()
    {
        GameSignals.OnRunStarted += HandleRunStarted;
        GameSignals.OnRunEnded += HandleRunEnded;
        GameSignals.OnEnemyKilled += HandleEnemyKilled;
        GameSignals.OnFuryStarted += HandleFuryStarted;
        GameSignals.OnFuryEnded += HandleFuryEnded;
    }

    private void OnDisable()
    {
        GameSignals.OnRunStarted -= HandleRunStarted;
        GameSignals.OnRunEnded -= HandleRunEnded;
        GameSignals.OnEnemyKilled -= HandleEnemyKilled;
        GameSignals.OnFuryStarted -= HandleFuryStarted;
        GameSignals.OnFuryEnded -= HandleFuryEnded;
    }

    private void Update()
    {
        if (!_runActive || _furyLocked)
        {
            return;
        }

        if (Time.time < _lastKillTime + Mathf.Max(0f, decayDelay))
        {
            return;
        }

        if (Charge <= 0f)
        {
            return;
        }

        Charge = Mathf.Max(0f, Charge - Mathf.Max(0f, decayPerSecond) * Time.deltaTime);
        RefreshTier();
    }

    private void HandleRunStarted()
    {
        _runActive = true;
        Charge = 0f;
        _lastKillTime = -999f;
        _furyLocked = false;
        SetTierImmediate(0);
    }

    private void HandleRunEnded()
    {
        _runActive = false;
        Charge = 0f;
        _furyLocked = false;
        SetTierImmediate(0);
    }

    private void HandleEnemyKilled(EnemyActor enemy, DamageInfo damage)
    {
        if (!_runActive || _furyLocked)
        {
            return;
        }

        if (!IsPlayerOwnedDamage(damage))
        {
            return;
        }

        Charge = Mathf.Clamp(Charge + Mathf.Max(0.1f, chargePerKill), 0f, Mathf.Max(1, maxTier));
        _lastKillTime = Time.time;
        RefreshTier();

        if (CurrentTier >= maxTier)
        {
            _furyLocked = true;
            GameSignals.OnFuryRequested?.Invoke();
        }
    }

    private void HandleFuryStarted()
    {
        Charge = 0f;
        SetTierImmediate(0);
    }

    private void HandleFuryEnded()
    {
        _furyLocked = false;
        Charge = 0f;
        _lastKillTime = Time.time;
        SetTierImmediate(0);
    }

    private void RefreshTier()
    {
        int tier = Mathf.Clamp(Mathf.FloorToInt(Charge + 0.0001f), 0, Mathf.Max(0, maxTier));
        if (Charge >= maxTier - 0.0001f)
        {
            tier = maxTier;
        }
        SetTierImmediate(tier);
    }

    private void SetTierImmediate(int tier)
    {
        tier = Mathf.Clamp(tier, 0, Mathf.Max(0, maxTier));
        if (CurrentTier == tier)
        {
            return;
        }

        CurrentTier = tier;
        GameSignals.OnComboTierChanged?.Invoke(CurrentTier);
    }

    private bool IsPlayerOwnedDamage(DamageInfo damage)
    {
        if (damage.sourceObject == null)
        {
            return false;
        }

        if (PlayerSpawnService.CurrentPlayerInstance != null)
        {
            if (damage.sourceObject == PlayerSpawnService.CurrentPlayerInstance)
            {
                return true;
            }

            if (damage.sourceObject.transform.IsChildOf(PlayerSpawnService.CurrentPlayerInstance.transform))
            {
                return true;
            }
        }

        if (damage.sourceObject.CompareTag("Player"))
        {
            return true;
        }

        if (damage.sourceObject.GetComponent<PlayerShooter>() != null)
        {
            return true;
        }

        return damage.sourceObject.GetComponentInParent<PlayerShooter>() != null;
    }
}
