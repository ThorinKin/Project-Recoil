// Assets/Scripts/Enemy/EnemySpawner.cs
// 总注释：挂 GameManager。敌人生成器；在 InRun 阶段按时间间隔持续生成敌人；从 EnemySpawnRoot 的子锚点随机刷出追击兵或爆爆兵。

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

    private void Awake()
    {
        if (sceneRefs == null && autoFindSceneRefs)
        {
            sceneRefs = FindObjectOfType<MainSceneRefs>(true);
        }

        CacheSpawnPoints();
    }

    private void OnEnable()
    {
        GameSignals.OnRunStarted += HandleRunStarted;
    }

    private void OnDisable()
    {
        GameSignals.OnRunStarted -= HandleRunStarted;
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

        if (_aliveEnemies.Count >= maxAliveCount)
        {
            return;
        }

        if (Time.time < _nextSpawnTime)
        {
            return;
        }

        SpawnOneEnemy();
        _nextSpawnTime = Time.time + spawnInterval;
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

        _aliveEnemies.Add(enemy);
        _spawnCounter++;

        if (logSpawn)
        {
            Debug.Log($"[EnemySpawner] Spawn => {enemy.name} at {spawnPoint.position}");
        }
    }

    private GameObject ChooseEnemyPrefab()
    {
        bool spawnBomber = bomberEveryNthSpawn > 0
            && (_spawnCounter + 1) % bomberEveryNthSpawn == 0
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