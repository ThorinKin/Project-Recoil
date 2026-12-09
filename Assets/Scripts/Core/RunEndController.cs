// Assets/Scripts/Core/RunEndController.cs
// 总注释：挂 RunEndController。监听玩家死亡信号，组合本局统计文案并驱动 GameManager.EndRun(message)。

using UnityEngine;

public sealed class RunEndController : MonoBehaviour
{
    [Header("Message")]
    [SerializeField] private string deadTitle = "YOU DIED";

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

        GameManager.Instance.EndRun(BuildDeadMessage());
    }

    private string BuildDeadMessage()
    {
        int killCount = RunDirector.Instance != null ? RunDirector.Instance.KillCount : 0;
        float surviveTime = RunDirector.Instance != null ? RunDirector.Instance.SurviveTime : 0f;
        int shownSurviveSeconds = Mathf.FloorToInt(Mathf.Max(0f, surviveTime));

        string nextRunEffect = "未生成";
        string permanentEffect = "未达成";
        float permanentThreshold = 60f;

        RunUpgradeService upgradeService = RunUpgradeService.Instance;
        if (upgradeService == null)
        {
            upgradeService = FindObjectOfType<RunUpgradeService>(true);
        }

        if (upgradeService != null)
        {
            permanentThreshold = upgradeService.PermanentRewardMinSurviveSeconds;
            upgradeService.RollRunEndRewards(surviveTime, out nextRunEffect, out permanentEffect);
        }
        else
        {
            float remain = Mathf.Max(0f, permanentThreshold - Mathf.Max(0f, surviveTime));
            permanentEffect = $"未达成（再生存 {remain:F1} 秒可获得）";
        }

        if (string.IsNullOrWhiteSpace(nextRunEffect))
        {
            nextRunEffect = "未生成";
        }

        if (string.IsNullOrWhiteSpace(permanentEffect))
        {
            float remain = Mathf.Max(0f, permanentThreshold - Mathf.Max(0f, surviveTime));
            permanentEffect = remain > 0.0001f
                ? $"未达成（再生存 {remain:F1} 秒可获得）"
                : "本局未获得";
        }

        return
            $"{deadTitle}\n\n" +
            $"存活：{shownSurviveSeconds}秒 击杀：{killCount}\n\n" +
            $"下局增益：{nextRunEffect}\n" +
            $"永久增益：{permanentEffect}";
    }
}
