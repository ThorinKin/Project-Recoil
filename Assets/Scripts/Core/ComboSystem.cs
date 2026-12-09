// Assets/Scripts/Core/ComboSystem.cs
// 总注释：挂 GameManager。连杀充能系统；随击杀增长、停止击杀后快速衰减；内部 4 段充能，达到 S 档时发出 Fury 请求。

using System.Collections.Generic;
using UnityEngine;


public sealed class ComboSystem : MonoBehaviour
{
    [Header("Rule")]
    [SerializeField] private int maxTier = 4;
    [SerializeField] private float chargePerKill = 1f;
    [SerializeField] private float decayDelay = 1.15f;
    [SerializeField] private float decayPerSecond = 1.85f;

    [Header("Presentation")]
    [SerializeField] private AudioClip[] tierUpClips;
    [SerializeField] private float tierUpVolume = 0.95f;
    [SerializeField] private float tierUpPitchMin = 0.98f;
    [SerializeField] private float tierUpPitchMax = 1.03f;
    [SerializeField] private float tierUpClipRepeatCooldown = 5f;

    public float Charge { get; private set; }
    public int MaxTier => Mathf.Max(1, maxTier);
    public int CurrentTier { get; private set; }

    private float _lastKillTime = -999f;
    private bool _runActive;
    private bool _furyLocked;
    private readonly Dictionary<AudioClip, float> _tierClipCooldownUntil = new Dictionary<AudioClip, float>(8);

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
        _tierClipCooldownUntil.Clear();
        SetTierImmediate(0);
    }

    private void HandleRunEnded()
    {
        _runActive = false;
        Charge = 0f;
        _furyLocked = false;
        _tierClipCooldownUntil.Clear();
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

        int previousTier = CurrentTier;
        CurrentTier = tier;

        if (_runActive && !_furyLocked && CurrentTier > previousTier && CurrentTier > 0)
        {
            PlayTierUpAudio(CurrentTier);
        }

        GameSignals.OnComboTierChanged?.Invoke(CurrentTier);
    }

    // 连击升档音效；优先按档位取对应 clip。同一个 clip 在冷却时间内不重复播放
    private void PlayTierUpAudio(int tier)
    {
        if (tierUpClips == null || tierUpClips.Length == 0)
        {
            return;
        }

        AudioClip clip = null;
        int index = Mathf.Clamp(tier - 1, 0, tierUpClips.Length - 1);
        if (index >= 0 && index < tierUpClips.Length)
        {
            clip = tierUpClips[index];
        }

        if (clip == null)
        {
            clip = PickAvailableTierUpClip();
        }

        if (clip == null)
        {
            return;
        }

        if (!CanPlayTierClip(clip))
        {
            return;
        }

        AudioOneShotService.Play2D(clip, tierUpVolume, Random.Range(tierUpPitchMin, tierUpPitchMax));
        MarkTierClipPlayed(clip);
    }

    // 从升档音效列表里找一个当前不在冷却中的 clip；只作为空槽位时的兜底。
    private AudioClip PickAvailableTierUpClip()
    {
        if (tierUpClips == null || tierUpClips.Length == 0)
        {
            return null;
        }

        for (int i = 0; i < tierUpClips.Length; i++)
        {
            AudioClip clip = tierUpClips[i];
            if (clip != null && CanPlayTierClip(clip))
            {
                return clip;
            }
        }

        return null;
    }

    // 同一个升档 clip 的简单冷却判断；默认 5 秒内不重复播放。
    private bool CanPlayTierClip(AudioClip clip)
    {
        if (clip == null)
        {
            return false;
        }

        float cooldown = Mathf.Max(0f, tierUpClipRepeatCooldown);
        if (cooldown <= 0f)
        {
            return true;
        }

        if (_tierClipCooldownUntil.TryGetValue(clip, out float nextAllowedTime) && Time.unscaledTime < nextAllowedTime)
        {
            return false;
        }

        return true;
    }

    // 记录某个升档 clip 的下次可播放时间。
    private void MarkTierClipPlayed(AudioClip clip)
    {
        if (clip == null)
        {
            return;
        }

        _tierClipCooldownUntil[clip] = Time.unscaledTime + Mathf.Max(0f, tierUpClipRepeatCooldown);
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
