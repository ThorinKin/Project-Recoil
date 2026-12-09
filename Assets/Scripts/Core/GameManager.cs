// Assets/Scripts/Core/GameManager.cs
// 总注释：GameManager 总控；负责场景流程、全局状态切换与 UI 过渡。

using System.Collections;
using LiangWu.GameFeel;
using UnityEngine;

public sealed class GameManager : MonoBehaviour
{
    public enum FlowState
    {
        MainMenu,
        TransitionIn,
        InRun,
        RunEnd,
        TransitionOut,
    }

    [Header("Scene Context")]
    [SerializeField] private MainSceneRefs refs;

    [Header("Start Transition")]
    [SerializeField] private float startMaskFadeInDuration = 0.18f;
    [SerializeField] private float startBlackHoldDuration = 0.02f;
    [SerializeField] private float startMaskFadeOutDuration = 0.45f;
    [SerializeField] private float startFovFrom = 10f;
    [SerializeField] private float startFovPeak = 50f;
    [SerializeField] private float battleFov = 40f;
    [SerializeField] private float startFovUpDuration = 0.18f;
    [SerializeField] private float startFovDownDuration = 0.42f;

    [Header("Death Transition")]
    [SerializeField] private float deathFovPeak = 50f;
    [SerializeField] private float deathFovFinal = 10f;
    [SerializeField] private float deathFovUpDuration = 0.14f;
    [SerializeField] private float deathFovDownDuration = 0.42f;
    [SerializeField] private float deathMaskFadeDelay = 0.06f;
    [SerializeField] private float deathMaskFadeDuration = 0.34f;
    [SerializeField] private float deathBlackHoldDuration = 0.08f;

    [Header("Back To Menu")]
    [SerializeField] private float backMaskFadeInDuration = 0.2f;
    [SerializeField] private float backBlackHoldDuration = 0.02f;
    [SerializeField] private float backMaskFadeOutDuration = 0.3f;

    [Header("Debug")]
    [SerializeField] private bool autoFindRefs = true;
    [SerializeField] private bool logState = true;

    public static GameManager Instance { get; private set; }

    public FlowState State { get; private set; } = FlowState.MainMenu;
    public MainSceneRefs Refs => refs;

    private Coroutine _flowRoutine;
    private MessagePanelPresenter _messagePanelPresenter;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (refs == null && autoFindRefs)
        {
            refs = FindObjectOfType<MainSceneRefs>(true);
        }

        if (refs == null)
        {
            Debug.LogError("[GameManager] MainSceneRefs is missing.");
            enabled = false;
            return;
        }

        if (!refs.IsReady())
        {
            Debug.LogError("[GameManager] MainSceneRefs is not ready. Please check inspector bindings.");
            enabled = false;
            return;
        }

        EnsureMaskCanvasGroup();
        SetMaskAlphaImmediate(0f);
        refs.mask.SetActive(false);

        SetCameraFovImmediate(battleFov);
        EnsureRuntimeSystems();
        EnsureUiPresenters();

        BindButtons();
        EnterMainMenuImmediate();
    }

    private void EnsureRuntimeSystems()
    {
        EnsureOptionalComponent<PlayerSpawnService>();
        EnsureOptionalComponent<EnemySpawner>();
        EnsureOptionalComponent<RunDirector>();
        EnsureOptionalComponent<ComboSystem>();
        EnsureOptionalComponent<FurySystem>();
        EnsureOptionalComponent<RunUpgradeService>();
        EnsureOptionalComponent<RunEndController>();
    }

    private void EnsureUiPresenters()
    {
        if (refs == null)
        {
            return;
        }

        if (refs.message != null)
        {
            _messagePanelPresenter = refs.message.GetComponent<MessagePanelPresenter>();
            if (_messagePanelPresenter == null)
            {
                _messagePanelPresenter = refs.message.AddComponent<MessagePanelPresenter>();
            }

            _messagePanelPresenter.InitializeForRuntime();
            _messagePanelPresenter.SetHiddenImmediate();
        }

        UIButtonSpringFeedback.AttachTo(refs.startButton);
        UIButtonSpringFeedback.AttachTo(refs.quitButton);
        UIButtonSpringFeedback.AttachTo(refs.nextRunButton);
        UIButtonSpringFeedback.AttachTo(refs.backButton);
    }

    private T EnsureOptionalComponent<T>() where T : Component
    {
        T found = GetComponent<T>();
        if (found != null)
        {
            return found;
        }

        found = FindObjectOfType<T>(true);
        if (found != null)
        {
            return found;
        }

        return gameObject.AddComponent<T>();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }

        UnbindButtons();
    }

    private void BindButtons()
    {
        refs.startButton.onClick.AddListener(OnClickStart);
        refs.quitButton.onClick.AddListener(OnClickQuit);
        refs.nextRunButton.onClick.AddListener(OnClickNextRun);
        refs.backButton.onClick.AddListener(OnClickBackToMenu);
    }

    private void UnbindButtons()
    {
        if (refs == null) return;

        refs.startButton.onClick.RemoveListener(OnClickStart);
        refs.quitButton.onClick.RemoveListener(OnClickQuit);
        refs.nextRunButton.onClick.RemoveListener(OnClickNextRun);
        refs.backButton.onClick.RemoveListener(OnClickBackToMenu);
    }

    private void OnClickStart()
    {
        if (State != FlowState.MainMenu) return;
        StartRun();
    }

    private void OnClickNextRun()
    {
        if (State != FlowState.RunEnd) return;
        StartRun();
    }

    private void OnClickBackToMenu()
    {
        if (State != FlowState.RunEnd) return;
        BackToMenu();
    }

    private void OnClickQuit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void StartRun()
    {
        PlayFlow(StartRunRoutine());
    }

    public void EndRun(string message)
    {
        if (State != FlowState.InRun)
        {
            return;
        }

        PlayFlow(EndRunRoutine(message));
    }

    public void BackToMenu()
    {
        PlayFlow(BackToMenuRoutine());
    }

    private void PlayFlow(IEnumerator routine)
    {
        if (_flowRoutine != null)
        {
            StopCoroutine(_flowRoutine);
        }

        _flowRoutine = StartCoroutine(routine);
    }

    private IEnumerator StartRunRoutine()
    {
        bool leaveRunEndMessage = State == FlowState.RunEnd;
        SetState(FlowState.TransitionIn);

        if (leaveRunEndMessage && _messagePanelPresenter != null && refs.message.activeSelf)
        {
            yield return _messagePanelPresenter.PlayHide();
        }

        CanvasGroup maskGroup = EnsureMaskCanvasGroup();
        if (maskGroup == null)
        {
            yield break;
        }

        refs.mask.SetActive(true);

        // 从 MainMenu 进游戏时要先做一层 fade in
        if (maskGroup.alpha < 0.999f)
        {
            yield return FadeMaskTo(1f, startMaskFadeInDuration);
        }
        else
        {
            maskGroup.alpha = 1f;
        }

        // 切全局显隐：隐藏 Main，显示 HUD，收起 Message。
        refs.main.SetActive(false);
        refs.hud.SetActive(true);
        refs.message.SetActive(false);

        SetCameraFovImmediate(startFovFrom);
        GameSignals.OnRunStarted?.Invoke();

        // 给 PlayerSpawn / CameraFollow / HUD 一点初始化帧，避免首帧抖动或引用未就绪。
        yield return null;
        yield return null;
        yield return null;
        yield return null;

        if (startBlackHoldDuration > 0f)
        {
            yield return HitStopService.WaitForPresentationSeconds(startBlackHoldDuration);
        }

        // 黑场阶段结束，正式进入 InRun。
        SetState(FlowState.InRun);

        Coroutine fovRoutine = StartCoroutine(PlayFovSequence(
            startFovFrom,
            startFovPeak,
            battleFov,
            startFovUpDuration,
            startFovDownDuration
        ));

        // 确保已经进入整片黑幕后再淡出，避免露出脏帧。
        yield return FadeMaskTo(0f, startMaskFadeOutDuration);

        if (fovRoutine != null)
        {
            yield return fovRoutine;
        }

        SetCameraFovImmediate(battleFov);
    }

    private IEnumerator EndRunRoutine(string message)
    {
        SetState(FlowState.RunEnd);
        GameSignals.OnRunEnded?.Invoke();

        refs.message.SetActive(false);

        float currentFov = GetCurrentCameraFov();

        // FOV 轻微顶上去一下。
        yield return TweenCameraFov(currentFov, deathFovPeak, deathFovUpDuration);

        // FOV 拉回到 deathFovFinal，同时淡入黑幕。
        SetMaskAlphaImmediate(0f);
        refs.mask.SetActive(true);

        float elapsed = 0f;
        float total = Mathf.Max(0.0001f, deathFovDownDuration);

        while (elapsed < total)
        {
            elapsed += HitStopService.GetDeltaTime(true);
            float t = Mathf.Clamp01(elapsed / total);

            float fovT = EaseOutCubic(t);
            float fov = Mathf.LerpUnclamped(deathFovPeak, deathFovFinal, fovT);
            SetCameraFovImmediate(fov);

            float fadeT = Mathf.Clamp01((elapsed - deathMaskFadeDelay) / Mathf.Max(0.0001f, deathMaskFadeDuration));
            float alpha = Mathf.LerpUnclamped(0f, 1f, EaseOutCubic(fadeT));
            SetMaskAlphaImmediate(alpha);

            yield return null;
        }

        SetCameraFovImmediate(deathFovFinal);
        SetMaskAlphaImmediate(1f);

        if (deathBlackHoldDuration > 0f)
        {
            yield return HitStopService.WaitForPresentationSeconds(deathBlackHoldDuration);
        }

        refs.messageText.text = message;
        refs.hud.SetActive(false);

        if (_messagePanelPresenter != null)
        {
            yield return _messagePanelPresenter.PlayShow();
        }
        else
        {
            refs.message.SetActive(true);
        }
    }

    private IEnumerator BackToMenuRoutine()
    {
        SetState(FlowState.TransitionOut);

        if (_messagePanelPresenter != null && refs.message.activeSelf)
        {
            yield return _messagePanelPresenter.PlayHide();
        }

        CanvasGroup maskGroup = EnsureMaskCanvasGroup();
        if (maskGroup == null)
        {
            yield break;
        }

        refs.mask.SetActive(true);

        // 只有当前黑幕还没完全盖住时，才补一段 fade 到全黑。
        if (maskGroup.alpha < 0.999f)
        {
            yield return FadeMaskTo(1f, backMaskFadeInDuration);
        }
        else
        {
            maskGroup.alpha = 1f;
        }

        // 切回主菜单显隐。
        refs.hud.SetActive(false);
        refs.message.SetActive(false);

        EnterMainMenuImmediate();
        SetCameraFovImmediate(battleFov);

        // 给主菜单 UI / Canvas / Camera 一点稳定时间。
        yield return null;
        yield return null;
        yield return null;
        yield return null;

        if (backBlackHoldDuration > 0f)
        {
            yield return HitStopService.WaitForPresentationSeconds(backBlackHoldDuration);
        }

        // 确保已经到全黑后，再把黑幕淡下去。
        yield return FadeMaskTo(0f, backMaskFadeOutDuration);
    }

    private void EnterMainMenuImmediate()
    {
        SetState(FlowState.MainMenu);

        refs.main.SetActive(true);
        refs.hud.SetActive(false);

        if (_messagePanelPresenter != null)
        {
            _messagePanelPresenter.SetHiddenImmediate();
        }
        else
        {
            refs.message.SetActive(false);
        }
    }

    private IEnumerator FadeMaskTo(float targetAlpha, float duration)
    {
        if (refs.mask == null)
        {
            yield break;
        }

        CanvasGroup group = EnsureMaskCanvasGroup();
        refs.mask.SetActive(true);

        float from = group.alpha;

        if (duration <= 0f)
        {
            group.alpha = targetAlpha;
            if (targetAlpha <= 0f)
            {
                refs.mask.SetActive(false);
            }
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += HitStopService.GetDeltaTime(true);
            float t = Mathf.Clamp01(elapsed / duration);
            t = EaseOutCubic(t);
            group.alpha = Mathf.LerpUnclamped(from, targetAlpha, t);
            yield return null;
        }

        group.alpha = targetAlpha;

        if (targetAlpha <= 0f)
        {
            refs.mask.SetActive(false);
        }
    }

    private IEnumerator TweenCameraFov(float from, float to, float duration)
    {
        if (refs == null || refs.mainCamera == null)
        {
            yield break;
        }

        if (duration <= 0f)
        {
            SetCameraFovImmediate(to);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += HitStopService.GetDeltaTime(true);
            float t = Mathf.Clamp01(elapsed / duration);
            t = EaseOutCubic(t);
            SetCameraFovImmediate(Mathf.LerpUnclamped(from, to, t));
            yield return null;
        }

        SetCameraFovImmediate(to);
    }

    private IEnumerator PlayFovSequence(float from, float peak, float end, float upDuration, float downDuration)
    {
        yield return TweenCameraFov(from, peak, upDuration);
        yield return TweenCameraFov(peak, end, downDuration);
    }

    private CanvasGroup EnsureMaskCanvasGroup()
    {
        if (refs.mask == null)
        {
            return null;
        }

        CanvasGroup group = refs.mask.GetComponent<CanvasGroup>();
        if (group == null)
        {
            group = refs.mask.AddComponent<CanvasGroup>();
        }

        return group;
    }

    private void SetMaskAlphaImmediate(float alpha)
    {
        if (refs == null || refs.mask == null)
        {
            return;
        }

        CanvasGroup group = EnsureMaskCanvasGroup();
        group.alpha = alpha;

        if (alpha > 0f)
        {
            refs.mask.SetActive(true);
        }
        else
        {
            refs.mask.SetActive(false);
        }
    }

    private float GetCurrentCameraFov()
    {
        if (refs == null || refs.mainCamera == null)
        {
            return battleFov;
        }

        return refs.mainCamera.fieldOfView;
    }

    private void SetCameraFovImmediate(float fov)
    {
        if (refs == null || refs.mainCamera == null)
        {
            return;
        }

        refs.mainCamera.fieldOfView = fov;
    }

    private static float EaseOutCubic(float t)
    {
        t = Mathf.Clamp01(t);
        return 1f - Mathf.Pow(1f - t, 3f);
    }

    private void SetState(FlowState next)
    {
        State = next;
        if (logState)
        {
            Debug.Log($"[GameManager] State => {State}");
        }
    }
}