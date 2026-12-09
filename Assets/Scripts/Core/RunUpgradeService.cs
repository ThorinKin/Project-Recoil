// Assets/Scripts/Core/RunUpgradeService.cs
// 总注释：挂 GameManager。当前进程内的轻量肉鸽/成长服务；
// 每局结束随机给 1 条下一局增益；首局没有肉鸽增益。
// 永久成长要求本局至少生存 60 秒才触发；不达标时只在结算里提示条件。
// 不落盘，只在本次启动期间生效。玩家相关脚本通过静态 getter 读取当前局的运行时倍率。

using UnityEngine;

public sealed class RunUpgradeService : MonoBehaviour
{
    private enum RewardKind
    {
        BulletDamage,
        FireRate,
        DashDistance,
        MoveSpeed,
        DashCooldown,
    }

    private readonly struct RewardEntry
    {
        public readonly RewardKind kind;
        public readonly float value;
        public readonly string label;

        public RewardEntry(RewardKind kind, float value, string label)
        {
            this.kind = kind;
            this.value = value;
            this.label = label;
        }
    }

    [Header("Permanent Reward")]
    [SerializeField] private float permanentRewardMinSurviveSeconds = 60f;

    [Header("Debug")]
    [SerializeField] private bool logRewardRoll = false;

    public static RunUpgradeService Instance { get; private set; }

    public static float BulletDamageMultiplier => Instance != null ? Instance._currentBulletDamageMultiplier : 1f;
    public static float FireRateMultiplier => Instance != null ? Instance._currentFireRateMultiplier : 1f;
    public static float MoveSpeedMultiplier => Instance != null ? Instance._currentMoveSpeedMultiplier : 1f;
    public static float DashCooldownMultiplier => Instance != null ? Instance._currentDashCooldownMultiplier : 1f;
    public static float DashDistanceMultiplier => Instance != null ? Instance._currentDashDistanceMultiplier : 1f;

    public float PermanentRewardMinSurviveSeconds => Mathf.Max(0f, permanentRewardMinSurviveSeconds);

    private static readonly RewardEntry[] NextRunRewardPool =
    {
        new RewardEntry(RewardKind.DashDistance, 0.15f, "冲刺距离 +15%"),
        new RewardEntry(RewardKind.FireRate, 0.12f, "攻速 +12%"),
        new RewardEntry(RewardKind.MoveSpeed, 0.10f, "移速 +10%"),
        new RewardEntry(RewardKind.DashCooldown, 0.12f, "冲刺 CD -12%"),
    };

    private static readonly RewardEntry[] PermanentRewardPool =
    {
        new RewardEntry(RewardKind.DashDistance, 0.02f, "冲刺距离 +2%"),
        new RewardEntry(RewardKind.FireRate, 0.02f, "攻速 +2%"),
        new RewardEntry(RewardKind.MoveSpeed, 0.02f, "移速 +2%"),
        new RewardEntry(RewardKind.DashCooldown, 0.02f, "冲刺 CD -2%"),
    };

    private float _pendingNextBulletDamageAdd;
    private float _pendingNextFireRateAdd;
    private float _pendingNextMoveSpeedAdd;
    private float _pendingNextDashCooldownReduce;
    private float _pendingNextDashDistanceAdd;

    private float _permanentBulletDamageAdd;
    private float _permanentFireRateAdd;
    private float _permanentMoveSpeedAdd;
    private float _permanentDashCooldownReduce;
    private float _permanentDashDistanceAdd;

    private float _currentBulletDamageMultiplier = 1f;
    private float _currentFireRateMultiplier = 1f;
    private float _currentMoveSpeedMultiplier = 1f;
    private float _currentDashCooldownMultiplier = 1f;
    private float _currentDashDistanceMultiplier = 1f;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
        RebuildCurrentRunMultipliers(clearPending: false);
    }

    private void OnEnable()
    {
        GameSignals.OnRunStarted += HandleRunStarted;
        GameSignals.OnRunEnded += HandleRunEnded;
    }

    private void OnDisable()
    {
        GameSignals.OnRunStarted -= HandleRunStarted;
        GameSignals.OnRunEnded -= HandleRunEnded;

        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void RollRunEndRewards(float surviveTimeSeconds, out string nextRunText, out string permanentText)
    {
        RewardEntry nextRunReward = PickRandomReward(NextRunRewardPool);
        ApplyPendingReward(nextRunReward);
        nextRunText = nextRunReward.label;

        float surviveTime = Mathf.Max(0f, surviveTimeSeconds);
        float threshold = Mathf.Max(0f, permanentRewardMinSurviveSeconds);

        if (surviveTime >= threshold)
        {
            RewardEntry permanentReward = PickRandomReward(PermanentRewardPool, nextRunReward.kind);
            ApplyPermanentReward(permanentReward);
            permanentText = permanentReward.label;
        }
        else
        {
            if (threshold <= 0.0001f)
            {
                permanentText = "本局未获得";
            }
            else
            {
                float remain = Mathf.Max(0f, threshold - surviveTime);
                permanentText = $"未达成（再生存 {remain:F1} 秒可获得）";
            }
        }

        if (logRewardRoll)
        {
            Debug.Log($"[RunUpgradeService] Roll => survive:{surviveTime:F1}, next:'{nextRunText}', permanent:'{permanentText}'");
        }
    }

    private void HandleRunStarted()
    {
        RebuildCurrentRunMultipliers(clearPending: true);
    }

    private void HandleRunEnded()
    {
        // 结算后到下一局开始前，不需要额外处理；保留当前倍率直到下一局正式开始时再刷新。
    }

    private void RebuildCurrentRunMultipliers(bool clearPending)
    {
        _currentBulletDamageMultiplier = Mathf.Max(0.1f, 1f + _permanentBulletDamageAdd + _pendingNextBulletDamageAdd);
        _currentFireRateMultiplier = Mathf.Max(0.1f, 1f + _permanentFireRateAdd + _pendingNextFireRateAdd);
        _currentMoveSpeedMultiplier = Mathf.Max(0.1f, 1f + _permanentMoveSpeedAdd + _pendingNextMoveSpeedAdd);
        _currentDashCooldownMultiplier = Mathf.Clamp(1f - (_permanentDashCooldownReduce + _pendingNextDashCooldownReduce), 0.18f, 10f);
        _currentDashDistanceMultiplier = Mathf.Max(0.1f, 1f + _permanentDashDistanceAdd + _pendingNextDashDistanceAdd);

        if (clearPending)
        {
            _pendingNextBulletDamageAdd = 0f;
            _pendingNextFireRateAdd = 0f;
            _pendingNextMoveSpeedAdd = 0f;
            _pendingNextDashCooldownReduce = 0f;
            _pendingNextDashDistanceAdd = 0f;
        }
    }

    private void ApplyPendingReward(RewardEntry entry)
    {
        switch (entry.kind)
        {
            case RewardKind.BulletDamage:
                _pendingNextBulletDamageAdd += Mathf.Max(0f, entry.value);
                break;
            case RewardKind.FireRate:
                _pendingNextFireRateAdd += Mathf.Max(0f, entry.value);
                break;
            case RewardKind.MoveSpeed:
                _pendingNextMoveSpeedAdd += Mathf.Max(0f, entry.value);
                break;
            case RewardKind.DashCooldown:
                _pendingNextDashCooldownReduce += Mathf.Max(0f, entry.value);
                break;
            case RewardKind.DashDistance:
                _pendingNextDashDistanceAdd += Mathf.Max(0f, entry.value);
                break;
        }
    }

    private void ApplyPermanentReward(RewardEntry entry)
    {
        switch (entry.kind)
        {
            case RewardKind.BulletDamage:
                _permanentBulletDamageAdd += Mathf.Max(0f, entry.value);
                break;
            case RewardKind.FireRate:
                _permanentFireRateAdd += Mathf.Max(0f, entry.value);
                break;
            case RewardKind.MoveSpeed:
                _permanentMoveSpeedAdd += Mathf.Max(0f, entry.value);
                break;
            case RewardKind.DashCooldown:
                _permanentDashCooldownReduce += Mathf.Max(0f, entry.value);
                break;
            case RewardKind.DashDistance:
                _permanentDashDistanceAdd += Mathf.Max(0f, entry.value);
                break;
        }
    }

    private static RewardEntry PickRandomReward(RewardEntry[] pool, RewardKind? avoidKind = null)
    {
        if (pool == null || pool.Length == 0)
        {
            return new RewardEntry(RewardKind.BulletDamage, 0f, string.Empty);
        }

        if (avoidKind.HasValue && pool.Length > 1)
        {
            for (int guard = 0; guard < 12; guard++)
            {
                RewardEntry picked = pool[Random.Range(0, pool.Length)];
                if (picked.kind != avoidKind.Value)
                {
                    return picked;
                }
            }
        }

        return pool[Random.Range(0, pool.Length)];
    }
}
