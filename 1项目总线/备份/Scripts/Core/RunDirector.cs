// Assets/Scripts/Core/RunDirector.cs
// 总注释：挂 GameManager（也支持 GameManager 运行时自动补挂）。负责本局存活时间 / 击杀统计 / 难度导演；持续给 EnemySpawner 喂运行时参数。

using UnityEngine;

public sealed class RunDirector : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private EnemySpawner enemySpawner;

    [Header("Danger Curve")]
    [SerializeField] private float surviveTimeDangerPerSecond = 0.020f;
    [SerializeField] private float killDangerPerEnemy = 0.030f;

    [Header("Spawn Tuning")]
    [SerializeField] private float minSpawnIntervalScale = 0.38f;
    [SerializeField] private int maxAliveBonusPerDangerStep = 2;
    [SerializeField] private int bomberNthDecreasePerDangerStep = 1;
    [SerializeField] private float spawnDangerStep = 1.35f;

    [Header("Enemy Tuning")]
    [SerializeField] private float hpMultiplierPerDanger = 0.30f;
    [SerializeField] private float moveSpeedMultiplierPerDanger = 0.12f;
    [SerializeField] private float damageMultiplierPerDanger = 0.16f;
    [SerializeField] private float bomberRadiusMultiplierPerDanger = 0.14f;

    [Header("Debug")]
    [SerializeField] private bool autoFindSpawner = true;
    [SerializeField] private bool logDirector = false;

    public static RunDirector Instance { get; private set; }

    public bool IsRunActive { get; private set; }
    public float SurviveTime { get; private set; }
    public int KillCount { get; private set; }
    public float Danger { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;

        if (enemySpawner == null && autoFindSpawner)
        {
            enemySpawner = GetComponent<EnemySpawner>();
            if (enemySpawner == null)
            {
                enemySpawner = FindObjectOfType<EnemySpawner>(true);
            }
        }
    }

    private void OnEnable()
    {
        GameSignals.OnRunStarted += HandleRunStarted;
        GameSignals.OnRunEnded += HandleRunEnded;
        GameSignals.OnEnemyKilled += HandleEnemyKilled;
    }

    private void OnDisable()
    {
        GameSignals.OnRunStarted -= HandleRunStarted;
        GameSignals.OnRunEnded -= HandleRunEnded;
        GameSignals.OnEnemyKilled -= HandleEnemyKilled;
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
        if (!IsRunActive)
        {
            return;
        }

        if (GameManager.Instance != null && GameManager.Instance.State != GameManager.FlowState.InRun)
        {
            return;
        }

        SurviveTime += Time.deltaTime;
        Danger = ComputeDanger();
        PushTuningToSpawner();
    }

    private void HandleRunStarted()
    {
        IsRunActive = true;
        SurviveTime = 0f;
        KillCount = 0;
        Danger = 0f;

        if (enemySpawner == null && autoFindSpawner)
        {
            enemySpawner = GetComponent<EnemySpawner>();
            if (enemySpawner == null)
            {
                enemySpawner = FindObjectOfType<EnemySpawner>(true);
            }
        }

        PushTuningToSpawner();
    }

    private void HandleRunEnded()
    {
        IsRunActive = false;
    }

    private void HandleEnemyKilled(EnemyActor enemy, DamageInfo damage)
    {
        if (!IsRunActive)
        {
            return;
        }

        if (!IsPlayerOwnedDamage(damage))
        {
            return;
        }

        KillCount++;
        Danger = ComputeDanger();
        PushTuningToSpawner();

        if (logDirector)
        {
            Debug.Log($"[RunDirector] kill:{KillCount}, survive:{SurviveTime:F1}, danger:{Danger:F2}");
        }
    }

    private float ComputeDanger()
    {
        float timeDanger = SurviveTime * Mathf.Max(0f, surviveTimeDangerPerSecond);
        float killDanger = KillCount * Mathf.Max(0f, killDangerPerEnemy);
        return timeDanger + killDanger;
    }

    private void PushTuningToSpawner()
    {
        if (enemySpawner == null)
        {
            return;
        }

        float intervalScale = 1f / (1f + Danger * 0.45f);
        intervalScale = Mathf.Clamp(intervalScale, minSpawnIntervalScale, 1f);

        int dangerStep = Mathf.FloorToInt(Danger / Mathf.Max(0.01f, spawnDangerStep));
        int maxAliveBonus = Mathf.Max(0, dangerStep * Mathf.Max(0, maxAliveBonusPerDangerStep));
        int bomberNthOffset = Mathf.Max(0, dangerStep * Mathf.Max(0, bomberNthDecreasePerDangerStep));

        float hpMultiplier = 1f + Danger * Mathf.Max(0f, hpMultiplierPerDanger);
        float moveSpeedMultiplier = 1f + Danger * Mathf.Max(0f, moveSpeedMultiplierPerDanger);
        float damageMultiplier = 1f + Danger * Mathf.Max(0f, damageMultiplierPerDanger);
        float bomberRadiusMultiplier = 1f + Danger * Mathf.Max(0f, bomberRadiusMultiplierPerDanger);

        enemySpawner.SetRuntimeDirectorState(
            intervalScale,
            maxAliveBonus,
            bomberNthOffset,
            hpMultiplier,
            moveSpeedMultiplier,
            damageMultiplier,
            bomberRadiusMultiplier);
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
