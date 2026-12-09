// Assets/Scripts/Core/MainSceneRefs.cs
// 总注释：挂 MainSceneRefs。主场景引用总管；把 UI / 相机 / 运行时锚点 统一收口给 GameManager 与后续系统使用。

using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class MainSceneRefs : MonoBehaviour 
{
    [Header("UI Root")]
    public Canvas canvas;
    public GameObject mask;
    public GameObject main;
    public GameObject hud;
    public GameObject message;

    [Header("Main")]
    public Button startButton;
    public Button quitButton;

    [Header("HUD")]
    public RectTransform guideRoot;
    public RectTransform hpBarRoot;
    public Image[] hpHeartFullImages;
    public Image[] hpHeartFlashImages;

    [Header("Message")]
    public Text messageText;
    public Button nextRunButton;
    public Button backButton;

    [Header("World")]
    public Camera mainCamera;

    [Header("Runtime Anchors")]
    public Transform playerSpawn;
    public Transform enemySpawnRoot;
    public Transform vfxRoot;
    public Transform poolRoot;
    public Transform audioRoot;

    public bool IsReady()
    {
        return canvas != null
            && main != null
            && hud != null
            && message != null
            && startButton != null
            && quitButton != null
            && nextRunButton != null
            && backButton != null
            && messageText != null
            && mainCamera != null
            && playerSpawn != null
            && enemySpawnRoot != null
            && vfxRoot != null
            && poolRoot != null
            && audioRoot != null;
    }
}