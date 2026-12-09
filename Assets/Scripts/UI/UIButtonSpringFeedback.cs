// Assets/Scripts/UI/UIButtonSpringFeedback.cs
// 总注释：UGUI 按钮弹簧反馈。支持鼠标悬浮放大、按下缩小、松开回弹。

using LiangWu.GameFeel;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class UIButtonSpringFeedback : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler,
    IPointerDownHandler,
    IPointerUpHandler
{
    [Header("Target")]
    [SerializeField] private RectTransform target;
    [SerializeField] private bool useUnscaledTime = true;
    [SerializeField] private bool restoreBaseScaleOnDisable = true;

    [Header("Spring")]
    [SerializeField, Range(0f, 4f)] private float dampingRatio = 0.52f;
    [SerializeField, Min(0f)] private float frequency = 13f;

    [Header("Scale")]
    [SerializeField] private float hoverScale = 1.1f;
    [SerializeField] private float pressedScale = 0.9f;
    [SerializeField] private float hoverVelocity = 4.2f;
    [SerializeField] private float pressVelocity = 8.5f;

    private Vector3 _baseScale;
    private SpringFloat _scaleSpring;
    private bool _initialized;
    private bool _isHovered;
    private bool _isPressed;

    public static UIButtonSpringFeedback AttachTo(Button button)
    {
        if (button == null)
        {
            return null;
        }

        UIButtonSpringFeedback feedback = button.GetComponent<UIButtonSpringFeedback>();
        if (feedback == null)
        {
            feedback = button.gameObject.AddComponent<UIButtonSpringFeedback>();
        }

        feedback.InitializeForRuntime();
        return feedback;
    }

    private void Awake()
    {
        InitializeForRuntime();
    }

    private void OnEnable()
    {
        InitializeForRuntime();
        SnapVisualToCurrentTarget();
    }

    private void Update()
    {
        if (!_initialized || target == null)
        {
            return;
        }

        float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        float scale = _scaleSpring.Step(dt, dampingRatio, frequency);
        target.localScale = _baseScale * scale;
    }

    private void OnDisable()
    {
        _isHovered = false;
        _isPressed = false;

        if (!_initialized)
        {
            return;
        }

        _scaleSpring.Reset(1f);

        if (restoreBaseScaleOnDisable && target != null)
        {
            target.localScale = _baseScale;
        }
    }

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

        _baseScale = target.localScale;
        _scaleSpring = new SpringFloat(1f);
        _initialized = true;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        _isHovered = true;
        if (!_isPressed)
        {
            ApplyVisualTarget(AdditiveVelocityForTarget(hoverScale, hoverVelocity));
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        _isHovered = false;
        if (!_isPressed)
        {
            ApplyVisualTarget(AdditiveVelocityForTarget(1f, hoverVelocity));
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left)
        {
            return;
        }

        _isPressed = true;
        ApplyVisualTarget(AdditiveVelocityForTarget(pressedScale, pressVelocity));
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left)
        {
            return;
        }

        _isPressed = false;
        float targetScale = _isHovered ? hoverScale : 1f;
        ApplyVisualTarget(AdditiveVelocityForTarget(targetScale, pressVelocity));
    }

    private void ApplyVisualTarget(float velocity)
    {
        if (!_initialized)
        {
            InitializeForRuntime();
        }

        float targetScale = _isPressed
            ? pressedScale
            : (_isHovered ? hoverScale : 1f);

        _scaleSpring.SetTarget(targetScale);
        _scaleSpring.AddVelocity(velocity);
    }

    private float AdditiveVelocityForTarget(float nextTarget, float strength)
    {
        float dir = Mathf.Sign(nextTarget - _scaleSpring.Value);
        if (Mathf.Approximately(dir, 0f))
        {
            dir = Mathf.Sign(nextTarget - _scaleSpring.Target);
        }
        if (Mathf.Approximately(dir, 0f))
        {
            dir = 1f;
        }

        return dir * Mathf.Abs(strength);
    }

    private void SnapVisualToCurrentTarget()
    {
        if (!_initialized || target == null)
        {
            return;
        }

        float scale = _isPressed
            ? pressedScale
            : (_isHovered ? hoverScale : 1f);

        _scaleSpring.SnapTo(scale);
        target.localScale = _baseScale * scale;
    }
}
