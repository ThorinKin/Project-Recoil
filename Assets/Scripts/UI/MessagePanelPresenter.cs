// Assets/Scripts/UI/MessagePanelPresenter.cs
// 总注释：Message 面板进出场表现。运行时自动补 CanvasGroup，支持从下方滑入滑出 + 淡入淡出 + 弹簧阻尼。

using System.Collections;
using LiangWu.GameFeel;
using UnityEngine;

public sealed class MessagePanelPresenter : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private RectTransform target;
    [SerializeField] private bool useUnscaledTime = true;

    [Header("Motion")]
    [SerializeField] private float hiddenOffsetY = -180f;
    [SerializeField, Range(0f, 4f)] private float dampingRatio = 0.62f;
    [SerializeField, Min(0f)] private float frequency = 4.8f;
    [SerializeField] private float showStartVelocity = 680f;
    [SerializeField] private float hideStartVelocity = -520f;
    [SerializeField] private float maxDuration = 0.75f;

    [Header("Fade")]
    [SerializeField] private float fadePower = 1.15f;

    private CanvasGroup _canvasGroup;
    private Vector2 _shownAnchoredPosition;
    private SpringFloat _ySpring;
    private bool _initialized;

    public void InitializeForRuntime()
    {
        if (_initialized)
        {
            return;
        }

        if (target == null)
        {
            target = transform as RectTransform;
        }

        if (target == null)
        {
            return;
        }

        _canvasGroup = GetComponent<CanvasGroup>();
        if (_canvasGroup == null)
        {
            _canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }

        _shownAnchoredPosition = target.anchoredPosition;
        _ySpring = new SpringFloat(_shownAnchoredPosition.y);
        _initialized = true;
    }

    public void SetHiddenImmediate()
    {
        InitializeForRuntime();
        if (!_initialized)
        {
            return;
        }

        ApplyStateImmediate(GetHiddenY(), 0f, false);
        gameObject.SetActive(false);
    }

    public void SetShownImmediate()
    {
        InitializeForRuntime();
        if (!_initialized)
        {
            return;
        }

        gameObject.SetActive(true);
        ApplyStateImmediate(_shownAnchoredPosition.y, 1f, true);
    }

    public IEnumerator PlayShow()
    {
        InitializeForRuntime();
        if (!_initialized)
        {
            yield break;
        }

        bool wasActive = gameObject.activeSelf;
        float startY = wasActive ? target.anchoredPosition.y : GetHiddenY();

        gameObject.SetActive(true);

        _ySpring.Reset(startY);
        _ySpring.SetTarget(_shownAnchoredPosition.y);
        _ySpring.AddVelocity(showStartVelocity);

        _canvasGroup.interactable = false;
        _canvasGroup.blocksRaycasts = false;

        float elapsed = 0f;
        while (elapsed < maxDuration)
        {
            float dt = HitStopService.GetDeltaTime(useUnscaledTime);
            elapsed += dt;

            float y = _ySpring.Step(dt, dampingRatio, frequency);
            ApplyPose(y, EvaluateAlpha(y));

            if (_ySpring.CanSleep(0.4f, 6f))
            {
                break;
            }

            yield return null;
        }

        ApplyStateImmediate(_shownAnchoredPosition.y, 1f, true);
    }

    public IEnumerator PlayHide()
    {
        InitializeForRuntime();
        if (!_initialized || !gameObject.activeSelf)
        {
            yield break;
        }

        _ySpring.Reset(target.anchoredPosition.y);
        _ySpring.SetTarget(GetHiddenY());
        _ySpring.AddVelocity(hideStartVelocity);

        _canvasGroup.interactable = false;
        _canvasGroup.blocksRaycasts = false;

        float elapsed = 0f;
        while (elapsed < maxDuration)
        {
            float dt = HitStopService.GetDeltaTime(useUnscaledTime);
            elapsed += dt;

            float y = _ySpring.Step(dt, dampingRatio, frequency);
            ApplyPose(y, EvaluateAlpha(y));

            if (_ySpring.CanSleep(0.4f, 6f))
            {
                break;
            }

            yield return null;
        }

        ApplyStateImmediate(GetHiddenY(), 0f, false);
        gameObject.SetActive(false);
    }

    private void ApplyStateImmediate(float y, float alpha, bool interactive)
    {
        _ySpring.SnapTo(y);
        ApplyPose(y, alpha);
        _canvasGroup.interactable = interactive;
        _canvasGroup.blocksRaycasts = interactive;
    }

    private void ApplyPose(float y, float alpha)
    {
        Vector2 anchored = target.anchoredPosition;
        anchored.y = y;
        target.anchoredPosition = anchored;

        _canvasGroup.alpha = Mathf.Clamp01(alpha);
    }

    private float EvaluateAlpha(float currentY)
    {
        float hiddenY = GetHiddenY();
        float shownY = _shownAnchoredPosition.y;
        float distance = shownY - hiddenY;
        if (Mathf.Abs(distance) <= 0.001f)
        {
            return 1f;
        }

        float t = Mathf.InverseLerp(hiddenY, shownY, currentY);
        return Mathf.Pow(Mathf.Clamp01(t), Mathf.Max(0.01f, fadePower));
    }

    private float GetHiddenY()
    {
        return _shownAnchoredPosition.y + hiddenOffsetY;
    }
}
