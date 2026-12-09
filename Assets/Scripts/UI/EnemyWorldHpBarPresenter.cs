// Assets/Scripts/UI/EnemyWorldHpBarPresenter.cs
// 总注释：敌人世界空间血条表现组件，挂血条所在画布。

using UnityEngine;

[DefaultExecutionOrder(200)]
public sealed class EnemyWorldHpBarPresenter : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private Health health;
    [SerializeField] private Transform redFill;
    [SerializeField] private Transform whiteLag;

    [Header("Billboard")]
    [SerializeField] private Camera targetCamera;
    [SerializeField] private bool useCameraMainIfNull = true;

    [SerializeField] private Vector3 billboardEulerOffset = Vector3.zero; // 旋转偏移

    [Header("White Lag")]
    [SerializeField] private float whiteLagDelay = 0.06f;
    [SerializeField] private float whiteLagCatchupSpeed = 3.5f;
    [SerializeField] private bool snapWhiteLagOnHeal = true;

    [Header("Debug")]
    [SerializeField] private bool autoFindRefs = true;

    private float _targetNormalized = 1f;
    private float _whiteNormalized = 1f;
    private float _whiteLagDelayTimer = 0f;

    private void Awake()
    {
        if (autoFindRefs)
        {
            AutoFindRefs();
        }

        ResolveCamera();
        SyncImmediateFromHealth();
    }

    private void OnEnable()
    {
        if (health != null)
        {
            health.Damaged += HandleHealthChanged;
            health.Died += HandleHealthChanged;
        }

        SyncImmediateFromHealth();
    }

    private void OnDisable()
    {
        if (health != null)
        {
            health.Damaged -= HandleHealthChanged;
            health.Died -= HandleHealthChanged;
        }
    }

    private void LateUpdate()
    {
        UpdateBillboard();
        UpdateWhiteLag();
    }

    private void HandleHealthChanged(DamageInfo damage)
    {
        RefreshTargetFromHealth();
    }

    private void AutoFindRefs()
    {
        if (health == null)
        {
            health = GetComponentInParent<Health>();
        }

        if (redFill == null)
        {
            Transform t = transform.Find("HpBar/RedFill");
            if (t != null)
            {
                redFill = t;
            }
        }

        if (whiteLag == null)
        {
            Transform t = transform.Find("HpBar/WhiteLag");
            if (t != null)
            {
                whiteLag = t;
            }
        }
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
        if (targetCamera == null)
        {
            ResolveCamera();
            if (targetCamera == null)
            {
                return;
            }
        }

        transform.rotation = targetCamera.transform.rotation * Quaternion.Euler(billboardEulerOffset);
    }

    private void UpdateWhiteLag()
    {
        if (whiteLag == null)
        {
            return;
        }

        if (_whiteNormalized <= _targetNormalized + 0.0001f)
        {
            _whiteNormalized = _targetNormalized;
            ApplyScaleX(whiteLag, _whiteNormalized);
            return;
        }

        if (_whiteLagDelayTimer > 0f)
        {
            _whiteLagDelayTimer -= Time.deltaTime;
            return;
        }

        _whiteNormalized = Mathf.MoveTowards(
            _whiteNormalized,
            _targetNormalized,
            whiteLagCatchupSpeed * Time.deltaTime
        );

        ApplyScaleX(whiteLag, _whiteNormalized);
    }

    private void SyncImmediateFromHealth()
    {
        RefreshTargetFromHealth();

        _whiteNormalized = _targetNormalized;
        ApplyScaleX(redFill, _targetNormalized);
        ApplyScaleX(whiteLag, _whiteNormalized);
    }

    private void RefreshTargetFromHealth()
    {
        float next = 1f;

        if (health != null && health.MaxHp > 0)
        {
            next = Mathf.Clamp01((float)health.CurrentHp / health.MaxHp);
        }

        bool isDamage = next < _targetNormalized - 0.0001f;
        bool isHeal = next > _targetNormalized + 0.0001f;

        _targetNormalized = next;
        ApplyScaleX(redFill, _targetNormalized);

        if (isDamage)
        {
            _whiteLagDelayTimer = whiteLagDelay;
        }
        else if (isHeal && snapWhiteLagOnHeal)
        {
            _whiteNormalized = _targetNormalized;
            ApplyScaleX(whiteLag, _whiteNormalized);
            _whiteLagDelayTimer = 0f;
        }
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