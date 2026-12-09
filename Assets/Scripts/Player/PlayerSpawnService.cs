// Assets/Scripts/Player/PlayerSpawnService.cs
// 总注释：挂 GameManager。玩家运行时生成服务；监听 RunStarted，在 PlayerSpawn 生成玩家 prefab，并把主相机跟随目标切到该玩家。

using UnityEngine;

public sealed class PlayerSpawnService : MonoBehaviour
{
    [Header("Prefab")]
    [SerializeField] private GameObject playerPrefab;

    [Header("Debug")]
    [SerializeField] private bool autoFindSceneRefs = false;
    [SerializeField] private bool forcePlayerTag = true;
    [SerializeField] private bool logSpawn = false;

    private MainSceneRefs _sceneRefs;
    private GameObject _currentPlayerInstance;

    public static Transform CurrentPlayerTransform { get; private set; }
    public static GameObject CurrentPlayerInstance { get; private set; }

    private void Awake()
    {
        if (autoFindSceneRefs)
        {
            _sceneRefs = FindObjectOfType<MainSceneRefs>(true);
        }
    }

    private void OnEnable()
    {
        GameSignals.OnRunStarted += HandleRunStarted;
    }

    private void OnDisable()
    {
        GameSignals.OnRunStarted -= HandleRunStarted;
    }

    private void HandleRunStarted()
    {
        SpawnPlayer();
    }

    private void SpawnPlayer()
    {
        if (_sceneRefs == null)
        {
            _sceneRefs = FindObjectOfType<MainSceneRefs>(true);
        }

        if (_sceneRefs == null)
        {
            Debug.LogError("[PlayerSpawnService] MainSceneRefs is missing.");
            return;
        }

        if (_sceneRefs.playerSpawn == null)
        {
            Debug.LogError("[PlayerSpawnService] playerSpawn is missing.");
            return;
        }

        if (playerPrefab == null)
        {
            Debug.LogError("[PlayerSpawnService] playerPrefab is missing.");
            return;
        }

        if (_currentPlayerInstance != null)
        {
            Destroy(_currentPlayerInstance);
            _currentPlayerInstance = null;
        }

        Transform spawn = _sceneRefs.playerSpawn;
        _currentPlayerInstance = Instantiate(playerPrefab, spawn.position, spawn.rotation);

        if (forcePlayerTag)
        {
            _currentPlayerInstance.tag = "Player";
        }

        EnsureRuntimePresenters(_currentPlayerInstance);

        CurrentPlayerInstance = _currentPlayerInstance;
        CurrentPlayerTransform = _currentPlayerInstance.transform;

        PlayerMover mover = _currentPlayerInstance.GetComponent<PlayerMover>();
        if (mover != null)
        {
            mover.ResetMotionImmediate();
        }

        CameraFollowTarget.SetTarget(_currentPlayerInstance.transform);

        if (logSpawn)
        {
            Debug.Log($"[PlayerSpawnService] Spawn player at {spawn.position}");
        }
    }

    private static void EnsureRuntimePresenters(GameObject player)
    {
        if (player == null)
        {
            return;
        }

        if (player.GetComponent<PlayerChargeBarPresenter>() == null)
        {
            player.AddComponent<PlayerChargeBarPresenter>();
        }
    }

    public Transform GetCurrentPlayerTransform()
    {
        return _currentPlayerInstance != null ? _currentPlayerInstance.transform : null;
    }
}