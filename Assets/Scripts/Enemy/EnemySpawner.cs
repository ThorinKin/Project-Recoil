// Assets/Scripts/Enemy/EnemySpawner.cs
// 总注释：挂 GameManager。敌人生成器；在 InRun 阶段按时间间隔持续生成敌人；从 EnemySpawnRoot 的子锚点随机刷出追击兵或爆爆兵；同时支持 RunDirector 运行时调参。

using System.Collections.Generic;
using UnityEngine;

public sealed class EnemySpawner : MonoBehaviour
{
    [Header("Prefab")]
    [SerializeField] private GameObject enemyChaserPrefab;
    [SerializeField] private GameObject enemyBomberPrefab;

    [Header("Spawn")]
    [SerializeField] private float firstSpawnDelay = 0.35f;
    [SerializeField] private float spawnInterval = 1.1f;
    [SerializeField] private int maxAliveCount = 18;
    [SerializeField] private int bomberEveryNthSpawn = 5;

    [Header("Refs")]
    [SerializeField] private MainSceneRefs sceneRefs;

    [Header("Debug")]
    [SerializeField] private bool autoFindSceneRefs = true;
    [SerializeField] private bool logSpawn = false;

    private readonly List<GameObject> _aliveEnemies = new List<GameObject>();
    private readonly List<Transform> _spawnPoints = new List<Transform>();

    private bool _runActive;
    private float _nextSpawnTime;
    private int _spawnCounter;

    private float _baseSpawnInterval;
    private int _baseMaxAliveCount;
    private int _baseBomberEveryNthSpawn;

    private float _runtimeSpawnIntervalScale = 1f;
    private int _runtimeMaxAliveBonus;
    private int _runtimeBomberNthOffset;
    private float _enemyHpMultiplier = 1f;
    private float _enemyMoveSpeedMultiplier = 1f;
    private float _enemyDamageMultiplier = 1f;
    private float _bomberRadiusMultiplier = 1f;

    private void Awake()
    {
        _baseSpawnInterval = spawnInterval;
        _baseMaxAliveCount = maxAliveCount;
        _baseBomberEveryNthSpawn = bomberEveryNthSpawn;

        if (sceneRefs == null && autoFindSceneRefs)
        {
            sceneRefs = FindObjectOfType<MainSceneRefs>(true);
        }

        CacheSpawnPoints();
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
    }

    private void Update()
    {
        if (!_runActive)
        {
            return;
        }

        if (GameManager.Instance != null && GameManager.Instance.State != GameManager.FlowState.InRun)
        {
            return;
        }

        CleanupNullEntries();

        if (_aliveEnemies.Count >= GetCurrentMaxAliveCount())
        {
            return;
        }

        if (Time.time < _nextSpawnTime)
        {
            return;
        }

        SpawnOneEnemy();
        _nextSpawnTime = Time.time + GetCurrentSpawnInterval();
    }

    public void SetRuntimeDirectorState(
        float spawnIntervalScale,
        int maxAliveBonus,
        int bomberNthOffset,
        float enemyHpMultiplier,
        float enemyMoveSpeedMultiplier,
        float enemyDamageMultiplier,
        float bomberRadiusMultiplier)
    {
        _runtimeSpawnIntervalScale = Mathf.Clamp(spawnIntervalScale, 0.1f, 4f);
        _runtimeMaxAliveBonus = Mathf.Max(0, maxAliveBonus);
        _runtimeBomberNthOffset = Mathf.Max(0, bomberNthOffset);
        _enemyHpMultiplier = Mathf.Max(0.1f, enemyHpMultiplier);
        _enemyMoveSpeedMultiplier = Mathf.Max(0.1f, enemyMoveSpeedMultiplier);
        _enemyDamageMultiplier = Mathf.Max(0.1f, enemyDamageMultiplier);
        _bomberRadiusMultiplier = Mathf.Max(0.1f, bomberRadiusMultiplier);
    }

    private void HandleRunStarted()
    {
        if (sceneRefs == null && autoFindSceneRefs)
        {
            sceneRefs = FindObjectOfType<MainSceneRefs>(true);
        }

        CacheSpawnPoints();
        ClearAllAliveEnemies();

        _spawnCounter = 0;
        _runActive = true;
        _nextSpawnTime = Time.time + firstSpawnDelay;
        ResetRuntimeState();
    }

    private void HandleRunEnded()
    {
        _runActive = false;
    }

    private void ResetRuntimeState()
    {
        _runtimeSpawnIntervalScale = 1f;
        _runtimeMaxAliveBonus = 0;
        _runtimeBomberNthOffset = 0;
        _enemyHpMultiplier = 1f;
        _enemyMoveSpeedMultiplier = 1f;
        _enemyDamageMultiplier = 1f;
        _bomberRadiusMultiplier = 1f;
    }

    private void CacheSpawnPoints()
    {
        _spawnPoints.Clear();

        if (sceneRefs == null || sceneRefs.enemySpawnRoot == null)
        {
            return;
        }

        Transform root = sceneRefs.enemySpawnRoot;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child != null)
            {
                _spawnPoints.Add(child);
            }
        }

        if (_spawnPoints.Count == 0)
        {
            _spawnPoints.Add(root);
        }
    }

    private void SpawnOneEnemy()
    {
        if (_spawnPoints.Count == 0)
        {
            return;
        }

        GameObject prefab = ChooseEnemyPrefab();
        if (prefab == null)
        {
            return;
        }

        Transform spawnPoint = _spawnPoints[Random.Range(0, _spawnPoints.Count)];
        GameObject enemy = Instantiate(prefab, spawnPoint.position, spawnPoint.rotation);

        EnemyActor actor = enemy.GetComponent<EnemyActor>();
        if (actor != null && PlayerSpawnService.CurrentPlayerTransform != null)
        {
            actor.SetTarget(PlayerSpawnService.CurrentPlayerTransform);
        }

        ApplyRuntimeScaling(enemy);

        _aliveEnemies.Add(enemy);
        _spawnCounter++;

        if (logSpawn)
        {
            Debug.Log($"[EnemySpawner] Spawn => {enemy.name} at {spawnPoint.position}");
        }
    }

    private void ApplyRuntimeScaling(GameObject enemy)
    {
        if (enemy == null)
        {
            return;
        }

        Health health = enemy.GetComponent<Health>();
        if (health != null)
        {
            int scaledHp = Mathf.Max(1, Mathf.RoundToInt(health.MaxHp * _enemyHpMultiplier));
            health.SetMaxHpRuntime(scaledHp, resetCurrentHp: true);
        }

        EnemyChaserBrain chaser = enemy.GetComponent<EnemyChaserBrain>();
        if (chaser != null)
        {
            chaser.ApplyRuntimeScaling(_enemyMoveSpeedMultiplier, _enemyDamageMultiplier);
        }

        EnemyBomberBrain bomber = enemy.GetComponent<EnemyBomberBrain>();
        if (bomber != null)
        {
            bomber.ApplyRuntimeScaling(_enemyMoveSpeedMultiplier, _enemyDamageMultiplier, _bomberRadiusMultiplier);
        }
    }

    private GameObject ChooseEnemyPrefab()
    {
        int bomberNth = Mathf.Max(2, _baseBomberEveryNthSpawn - _runtimeBomberNthOffset);
        bool spawnBomber = bomberNth > 0
            && (_spawnCounter + 1) % bomberNth == 0
            && enemyBomberPrefab != null;

        if (spawnBomber)
        {
            return enemyBomberPrefab;
        }

        if (enemyChaserPrefab != null)
        {
            return enemyChaserPrefab;
        }

        return enemyBomberPrefab;
    }

    private float GetCurrentSpawnInterval()
    {
        return Mathf.Max(0.08f, _baseSpawnInterval * _runtimeSpawnIntervalScale);
    }

    private int GetCurrentMaxAliveCount()
    {
        return Mathf.Max(1, _baseMaxAliveCount + _runtimeMaxAliveBonus);
    }

    private void CleanupNullEntries()
    {
        for (int i = _aliveEnemies.Count - 1; i >= 0; i--)
        {
            if (_aliveEnemies[i] == null)
            {
                _aliveEnemies.RemoveAt(i);
            }
        }
    }

    private void ClearAllAliveEnemies()
    {
        for (int i = 0; i < _aliveEnemies.Count; i++)
        {
            if (_aliveEnemies[i] != null)
            {
                Destroy(_aliveEnemies[i]);
            }
        }

        _aliveEnemies.Clear();
    }
}
