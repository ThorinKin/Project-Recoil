// Assets/Scripts/UI/PlayerChargeBarPresenter.cs
// 总注释：挂玩家预制体。把 WorldCanvas/ChargeBar 当作连杀充能 + Fury 倒计时条来驱动；

using LiangWu.GameFeel;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(210)]
public sealed class PlayerChargeBarPresenter : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private ComboSystem comboSystem; 
    [SerializeField] private Transform worldCanvas; 
    [SerializeField] private Transform greenFill;
    [SerializeField] private Transform whiteLag;
    [SerializeField] private Transform orangeFill;
    [SerializeField] private Text tierText;
    [SerializeField] private Transform tierPunchTarget;
    [SerializeField] private TransformPunchScale tierPunch; 

    [Header("Rule Mirror")]
    [SerializeField] private int defaultMaxTier = 4;
    [SerializeField] private float defaultFuryDuration = 7.5f;

    [Header("Billboard")]
    [SerializeField] private Camera targetCamera; 
    [SerializeField] private bool useCameraMainIfNull = true;
    [SerializeField] private Vector3 billboardEulerOffset = Vector3.zero;

    [Header("Normal Fill")]
    [SerializeField] private float greenGrowSpeed = 8.0f;
    [SerializeField] private float greenDecaySpeed = 9.5f;
    [SerializeField] private float whiteLagDelay = 0.06f;
    [SerializeField] private float whiteLagCatchupSpeed = 3.5f;
    [SerializeField] private bool snapWhiteLagOnGrow = true;

    [Header("Fury Fill")]
    [SerializeField] private float orangeFollowSpeed = 12f;

    [Header("Tier Text Punch")]
    [SerializeField] private float tierPunchStrength = 1.0f;
    [SerializeField] private float furyEnterPunchStrength = 1.15f;
    [SerializeField] private float furyEndPunchStrength = 0.90f;
    [SerializeField] private float punchDampingRatio = 0.48f;
    [SerializeField] private float punchFrequency = 11.5f;
    [SerializeField] private Vector3 punchOffset = new Vector3(0.24f, 0.24f, 0f);
    [SerializeField] private Vector3 punchVelocity = new Vector3(0.14f, 0.14f, 0f);
    [SerializeField] private float punchMaxOffset = 0.40f;

    [Header("Debug")]
    [SerializeField] private bool autoFindRefs = true;
    [SerializeField] private bool autoFindComboSystem = true;

    private float _greenDisplayed;
    private float _whiteDisplayed;
    private float _orangeDisplayed;
    private float _whiteLagDelayTimer;
    private float _lastGreenTarget;
    private int _shownTier = int.MinValue;
    private bool _lastFuryActive;

    private void Awake()
    {
        if (autoFindRefs)
        {
            AutoFindRefs();
        }

        EnsureTierPunch();
        ResolveCamera();
        SyncImmediate();
    }

    private void OnEnable()
    {
        GameSignals.OnRunStarted += HandleRunStarted;
        GameSignals.OnRunEnded += HandleRunEnded;
        SyncImmediate();
    }

    private void OnDisable()
    {
        GameSignals.OnRunStarted -= HandleRunStarted;
        GameSignals.OnRunEnded -= HandleRunEnded;
    }

    private void LateUpdate()
    {
        if (comboSystem == null && autoFindComboSystem)
        {
            comboSystem = FindObjectOfType<ComboSystem>(true);
        }

        ResolveCamera();
        UpdateBillboard();
        UpdateChargeUi();
    }

    private void HandleRunStarted()
    {
        SyncImmediate();
    }

    private void HandleRunEnded()
    {
        SyncImmediate();
    }

    private void AutoFindRefs()
    {
        if (comboSystem == null && autoFindComboSystem)
        {
            comboSystem = FindObjectOfType<ComboSystem>(true);
        }

        if (worldCanvas == null)
        {
            worldCanvas = transform.Find("WorldCanvas");
        }

        Transform chargeRoot = worldCanvas != null ? worldCanvas.Find("ChargeBar") : null;
        if (greenFill == null && chargeRoot != null)
        {
            greenFill = chargeRoot.Find("GreenFill");
        }

        if (whiteLag == null && chargeRoot != null)
        {
            whiteLag = chargeRoot.Find("WhiteLag");
        }

        if (orangeFill == null && chargeRoot != null)
        {
            orangeFill = chargeRoot.Find("OrangeFill");
        }

        if (tierText == null && worldCanvas != null)
        {
            Transform textTf = worldCanvas.Find("Text");
            if (textTf != null)
            {
                tierText = textTf.GetComponent<Text>();
            }
        }

        if (tierPunchTarget == null && tierText != null)
        {
            tierPunchTarget = tierText.transform;
        }
    }

    private void EnsureTierPunch()
    {
        if (tierPunchTarget == null && tierText != null)
        {
            tierPunchTarget = tierText.transform;
        }

        if (tierPunchTarget == null)
        {
            return;
        }

        if (tierPunch == null)
        {
            tierPunch = tierPunchTarget.GetComponent<TransformPunchScale>();
            if (tierPunch == null)
            {
                tierPunch = tierPunchTarget.gameObject.AddComponent<TransformPunchScale>();
            }
        }

        tierPunch.SetRuntimeTuning(
            punchDampingRatio,
            punchFrequency,
            punchOffset,
            punchVelocity,
            punchMaxOffset
        );
        tierPunch.ResetStateImmediate();
    }

    private void ResolveCamera()
    {
        if (targetCamera == null && useCameraMainIfNull)
        {
            targetCamera = Camera.main;
        }
    }

    private void UpdateBillboard()
    {
        if (worldCanvas == null || targetCamera == null)
        {
            return;
        }

        worldCanvas.rotation = targetCamera.transform.rotation * Quaternion.Euler(billboardEulerOffset);
    }

    private void SyncImmediate()
    {
        int maxTier = GetMaxTier();
        bool furyActive = FurySystem.IsFuryActive;
        float rawCharge = GetRawCharge();
        int displayTier = furyActive ? maxTier : GetDisplayTierIndex(rawCharge, maxTier);
        float greenTarget = furyActive ? 0f : GetTierFill01(rawCharge, maxTier);
        float orangeTarget = furyActive ? GetFuryRemaining01() : 0f;

        _greenDisplayed = greenTarget;
        _whiteDisplayed = greenTarget;
        _orangeDisplayed = orangeTarget;
        _whiteLagDelayTimer = 0f;
        _lastGreenTarget = greenTarget;
        _shownTier = displayTier;
        _lastFuryActive = furyActive;

        SetFuryModeVisual(furyActive);
        ApplyScaleX(greenFill, _greenDisplayed);
        ApplyScaleX(whiteLag, _whiteDisplayed);
        ApplyScaleX(orangeFill, _orangeDisplayed);
        SetTierText(displayTier);
    }

    private void UpdateChargeUi()
    {
        int maxTier = GetMaxTier();
        bool furyActive = FurySystem.IsFuryActive;
        float rawCharge = GetRawCharge();
        int displayTier = furyActive ? maxTier : GetDisplayTierIndex(rawCharge, maxTier);

        if (furyActive != _lastFuryActive)
        {
            _lastFuryActive = furyActive;
            SetFuryModeVisual(furyActive);

            if (furyActive)
            {
                _orangeDisplayed = 1f;
                ApplyScaleX(orangeFill, _orangeDisplayed);
                PlayTierPunch(furyEnterPunchStrength);
            }
            else
            {
                float greenNow = GetTierFill01(rawCharge, maxTier);
                _greenDisplayed = greenNow;
                _whiteDisplayed = greenNow;
                _lastGreenTarget = greenNow;
                _whiteLagDelayTimer = 0f;
                ApplyScaleX(greenFill, _greenDisplayed);
                ApplyScaleX(whiteLag, _whiteDisplayed);
                PlayTierPunch(furyEndPunchStrength);
            }
        }

        if (displayTier != _shownTier)
        {
            _shownTier = displayTier;
            SetTierText(displayTier);
            PlayTierPunch(tierPunchStrength);
        }

        if (furyActive)
        {
            float orangeTarget = GetFuryRemaining01();
            _orangeDisplayed = Mathf.MoveTowards(_orangeDisplayed, orangeTarget, Mathf.Max(0.01f, orangeFollowSpeed) * Time.deltaTime);
            ApplyScaleX(orangeFill, _orangeDisplayed);
            return;
        }

        float greenTarget = GetTierFill01(rawCharge, maxTier);
        bool targetDropped = greenTarget < _lastGreenTarget - 0.0001f;
        bool targetGrew = greenTarget > _lastGreenTarget + 0.0001f;
        _lastGreenTarget = greenTarget;

        float greenSpeed = greenTarget >= _greenDisplayed ? greenGrowSpeed : greenDecaySpeed;
        _greenDisplayed = Mathf.MoveTowards(_greenDisplayed, greenTarget, Mathf.Max(0.01f, greenSpeed) * Time.deltaTime);
        ApplyScaleX(greenFill, _greenDisplayed);

        if (targetDropped)
        {
            _whiteLagDelayTimer = whiteLagDelay;
        }
        else if (targetGrew && snapWhiteLagOnGrow)
        {
            _whiteDisplayed = _greenDisplayed;
            ApplyScaleX(whiteLag, _whiteDisplayed);
        }

        UpdateWhiteLag();
    }

    private void UpdateWhiteLag()
    {
        if (whiteLag == null)
        {
            return;
        }

        if (_whiteDisplayed <= _greenDisplayed + 0.0001f)
        {
            _whiteDisplayed = _greenDisplayed;
            ApplyScaleX(whiteLag, _whiteDisplayed);
            return;
        }

        if (_whiteLagDelayTimer > 0f)
        {
            _whiteLagDelayTimer -= Time.deltaTime;
            return;
        }

        _whiteDisplayed = Mathf.MoveTowards(
            _whiteDisplayed,
            _greenDisplayed,
            Mathf.Max(0.01f, whiteLagCatchupSpeed) * Time.deltaTime
        );
        ApplyScaleX(whiteLag, _whiteDisplayed);
    }

    private void SetFuryModeVisual(bool furyActive)
    {
        if (greenFill != null)
        {
            greenFill.gameObject.SetActive(!furyActive);
        }

        if (whiteLag != null)
        {
            whiteLag.gameObject.SetActive(!furyActive);
        }

        if (orangeFill != null)
        {
            orangeFill.gameObject.SetActive(furyActive);
        }
    }

    private void SetTierText(int displayTier)
    {
        if (tierText == null)
        {
            return;
        }

        tierText.text = GetTierLabel(displayTier);
    }

    private void PlayTierPunch(float strength)
    {
        if (tierPunch == null)
        {
            return;
        }

        tierPunch.Play(Mathf.Max(0f, strength));
    }

    private int GetMaxTier()
    {
        if (comboSystem != null)
        {
            return comboSystem.MaxTier;
        }

        return Mathf.Max(1, defaultMaxTier);
    }

    private float GetRawCharge()
    {
        return comboSystem != null ? Mathf.Max(0f, comboSystem.Charge) : 0f;
    }

    private float GetFuryRemaining01()
    {
        FurySystem fury = FurySystem.Instance;
        float duration = fury != null ? fury.FuryDuration : Mathf.Max(0.01f, defaultFuryDuration);
        float remain = fury != null ? Mathf.Max(0f, fury.RemainingTime) : 0f;
        return Mathf.Clamp01(remain / Mathf.Max(0.01f, duration));
    }

    private static int GetDisplayTierIndex(float rawCharge, int maxTier)
    {
        maxTier = Mathf.Max(1, maxTier);
        rawCharge = Mathf.Max(0f, rawCharge);

        if (rawCharge >= maxTier - 0.0001f)
        {
            return maxTier;
        }

        int wholeTierCount = Mathf.Max(0, Mathf.FloorToInt(rawCharge + 0.0001f));
        return Mathf.Clamp(wholeTierCount, 0, maxTier);
    }

    private static string GetTierLabel(int displayTier)
    {
        switch (Mathf.Clamp(displayTier, 0, 4))
        {
            case 4: return "S";
            case 3: return "A";
            case 2: return "B";
            case 1: return "C";
            default: return "D";
        }
    }

    private static float GetTierFill01(float rawCharge, int maxTier)
    {
        maxTier = Mathf.Max(1, maxTier);
        rawCharge = Mathf.Max(0f, rawCharge);

        if (rawCharge >= maxTier - 0.0001f)
        {
            return 1f;
        }

        int wholeTierCount = Mathf.Max(0, Mathf.FloorToInt(rawCharge + 0.0001f));
        return Mathf.Clamp01(rawCharge - wholeTierCount);
    }

    private static void ApplyScaleX(Transform target, float value)
    {
        if (target == null)
        {
            return;
        }

        Vector3 scale = target.localScale;
        scale.x = Mathf.Clamp01(value);
        target.localScale = scale;
    }
}