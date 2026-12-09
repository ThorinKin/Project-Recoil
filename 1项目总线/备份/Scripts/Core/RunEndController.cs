// Assets/Scripts/Core/RunEndController.cs
// 总注释：挂RunEndController。运行结算控制器；监听玩家死亡信号，驱动 GameManager.EndRun(message)。

using UnityEngine;

public sealed class RunEndController : MonoBehaviour
{
    [Header("Message")]
    [SerializeField] private string deadMessage = "YOU DIED\n\n下一局将获得攻击力 +15%\n永久获得攻击力 +2%";

    [Header("Debug")]
    [SerializeField] private bool logRunEnd = false;

    private void OnEnable()
    {
        GameSignals.OnPlayerDied += HandlePlayerDied;
    }

    private void OnDisable()
    {
        GameSignals.OnPlayerDied -= HandlePlayerDied;
    }

    private void HandlePlayerDied(DamageInfo damage)
    {
        if (GameManager.Instance == null)
        {
            return;
        }

        if (logRunEnd)
        {
            Debug.Log("[RunEndController] Player died => EndRun");
        }

        GameManager.Instance.EndRun(deadMessage);
    }
}