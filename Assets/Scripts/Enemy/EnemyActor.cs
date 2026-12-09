// Assets/Scripts/Enemy/EnemyActor.cs
// 总注释：挂敌人预制体。敌人公共运行时入口；管理 Health / 受击表现 / 死亡销毁 / 命中与死亡音效。承接敌人受击击退。

using System.Collections;
using System.Collections.Generic;
using LiangWu.GameFeel;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class EnemyActor : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [Header("Refs")]
    [SerializeField] private Health health;
    [SerializeField] private FlashColorPresenter flashColorPresenter;
    [SerializeField] private TransformPunchScale hitPunchScale;
    [SerializeField] private Collider[] hurtColliders;

    [Header("Hit Knockback")]
    [SerializeField] private bool enableHitKnockback = true;
    [SerializeField] private float hitKnockbackSpeed = 2.8f;
    [SerializeField] private float hitKnockbackDamping = 17f;
    [SerializeField] private float maxAccumulatedHitKnockbackSpeed = 5.6f;

    [Header("Death Visual")]
    [SerializeField] private Transform deathScaleTarget;
    [SerializeField] private Renderer[] deathFadeRenderers;
    [SerializeField] private Material deathFadeMaterial;

    [Header("Sfx")]
    [SerializeField] private AudioClip[] hitClips;
    [SerializeField] private AudioClip[] deathClips;
    [SerializeField] private float hitSfxVolume = 0.92f;
    [SerializeField] private float deathSfxVolume = 0.96f;
    [SerializeField, Range(0f, 1f)] private float sfxSpatialBlend = 0.92f;
    [SerializeField] private float sfxMinDistance = 2f;
    [SerializeField] private float sfxMaxDistance = 22f;

    [Header("Death")]
    [SerializeField] private bool disableCollidersOnDeath = true;
    [SerializeField] private bool destroyOnDeath = true;
    [SerializeField] private float destroyDelay = 0.05f;
    [SerializeField] private bool useSpringFadeDeath = true;
    [SerializeField, Min(0.01f)] private float deathFxDuration = 0.22f;
    [SerializeField, Min(1f)] private float deathScaleMultiplier = 2f;
    [SerializeField, Range(0f, 4f)] private float deathScaleDampingRatio = 0.42f;
    [SerializeField, Min(0f)] private float deathScaleFrequency = 8f;
    [SerializeField] private float deathScaleInitialVelocity = 7f;

    [Header("Debug")]
    [SerializeField] private bool autoFindRefs = true;

    private readonly List<Material> _deathFadeMaterialInstances = new List<Material>(8);
    private readonly List<Color> _baseColors = new List<Color>(8);
    private readonly List<Color> _baseEmissionColors = new List<Color>(8);

    private bool _deathHandled;
    private Vector3 _pendingHitKnockbackVelocity;

    public Transform CurrentTarget { get; private set; }
    public bool IsDead => health != null && health.IsDead;
    public Health Health => health;

    private void Awake()
    {
        if (autoFindRefs)
        {
            if (health == null)
            {
                health = GetComponent<Health>();
            }

            if (flashColorPresenter == null)
            {
                flashColorPresenter = GetComponentInChildren<FlashColorPresenter>(true);
            }

            if (hitPunchScale == null)
            {
                hitPunchScale = GetComponentInChildren<TransformPunchScale>(true);
            }

            if (hurtColliders == null || hurtColliders.Length == 0)
            {
                hurtColliders = GetComponentsInChildren<Collider>(true);
            }

            if (deathScaleTarget == null)
            {
                deathScaleTarget = FindChildByName(transform, "VisualRoot");
                if (deathScaleTarget == null)
                {
                    deathScaleTarget = transform;
                }
            }

            if (deathFadeRenderers == null || deathFadeRenderers.Length == 0)
            {
                Transform renderRoot = deathScaleTarget != null ? deathScaleTarget : transform;
                deathFadeRenderers = renderRoot.GetComponentsInChildren<Renderer>(true);
            }
        }
    }

    private void OnEnable()
    {
        if (health != null)
        {
            health.Damaged += HandleDamaged;
            health.Died += HandleDied;
        }

        _pendingHitKnockbackVelocity = Vector3.zero;
        _deathHandled = false;
    }

    private void OnDisable()
    {
        if (health != null)
        {
            health.Damaged -= HandleDamaged;
            health.Died -= HandleDied;
        }
    }

    private void OnDestroy()
    {
        for (int i = 0; i < _deathFadeMaterialInstances.Count; i++)
        {
            if (_deathFadeMaterialInstances[i] != null)
            {
                Destroy(_deathFadeMaterialInstances[i]);
            }
        }

        _deathFadeMaterialInstances.Clear();
        _baseColors.Clear();
        _baseEmissionColors.Clear();
    }

    public void SetTarget(Transform target)
    {
        CurrentTarget = target;
    }

    public Vector3 ConsumeHitKnockbackDisplacement(float dt)
    {
        if (!enableHitKnockback || _pendingHitKnockbackVelocity.sqrMagnitude <= 0.000001f)
        {
            return Vector3.zero;
        }

        Vector3 displacement = _pendingHitKnockbackVelocity * Mathf.Max(0f, dt);
        displacement.y = 0f;

        float lerp = 1f - Mathf.Exp(-Mathf.Max(0f, hitKnockbackDamping) * Mathf.Max(0f, dt));
        _pendingHitKnockbackVelocity = Vector3.Lerp(_pendingHitKnockbackVelocity, Vector3.zero, lerp);
        _pendingHitKnockbackVelocity.y = 0f;

        return displacement;
    }

    private void HandleDamaged(DamageInfo damage)
    {
        flashColorPresenter?.Flash(1f);
        hitPunchScale?.Play(1f);

        if (health != null && health.CurrentHp <= 0)
        {
            return;
        }

        ApplyHitKnockback(damage);

        Vector3 hitPoint = damage.hitPoint.sqrMagnitude > 0.0001f ? damage.hitPoint : transform.position;
        AudioOneShotService.PlayRandomAt(
            hitClips,
            hitPoint,
            hitSfxVolume,
            0.97f,
            1.04f,
            sfxSpatialBlend,
            sfxMinDistance,
            sfxMaxDistance
        );
    }

    private void ApplyHitKnockback(DamageInfo damage)
    {
        if (!enableHitKnockback)
        {
            return;
        }

        Vector3 dir = damage.hitDir;
        dir.y = 0f;
        if (dir.sqrMagnitude <= 0.0001f)
        {
            if (damage.sourceObject != null)
            {
                dir = transform.position - damage.sourceObject.transform.position;
                dir.y = 0f;
            }
        }

        if (dir.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        _pendingHitKnockbackVelocity += dir.normalized * Mathf.Max(0f, hitKnockbackSpeed);
        float maxSpeed = Mathf.Max(0f, maxAccumulatedHitKnockbackSpeed);
        if (maxSpeed > 0f)
        {
            _pendingHitKnockbackVelocity = Vector3.ClampMagnitude(_pendingHitKnockbackVelocity, maxSpeed);
        }
    }

    private void HandleDied(DamageInfo damage)
    {
        if (_deathHandled)
        {
            return;
        }

        _deathHandled = true;
        _pendingHitKnockbackVelocity = Vector3.zero;

        AudioOneShotService.PlayRandomAt(
            deathClips,
            transform.position,
            deathSfxVolume,
            0.97f,
            1.03f,
            sfxSpatialBlend,
            sfxMinDistance,
            sfxMaxDistance
        );

        // 先发死亡信号，再禁用同物体上的其它脚本。爆爆兵会在这里接到 OnEnemyKilled，并补一次死亡爆炸；
        GameSignals.OnEnemyKilled?.Invoke(this, damage);

        if (disableCollidersOnDeath && hurtColliders != null)
        {
            for (int i = 0; i < hurtColliders.Length; i++)
            {
                if (hurtColliders[i] != null)
                {
                    hurtColliders[i].enabled = false;
                }
            }
        }

        MonoBehaviour[] behaviours = GetComponents<MonoBehaviour>();
        for (int i = 0; i < behaviours.Length; i++)
        {
            MonoBehaviour mb = behaviours[i];
            if (mb != null && mb != this)
            {
                mb.enabled = false;
            }
        }

        // 死亡入口先清一次 PropertyBlock。FlashColorPresenter 在 Renderer 上通过 MPB 写 _BaseColor/_Color；
        ClearDeathFadeRendererPropertyBlocks();

        if (useSpringFadeDeath)
        {
            StartCoroutine(PlayDeathSpringFadeRoutine());
            return;
        }

        if (destroyOnDeath)
        {
            Destroy(gameObject, destroyDelay);
        }
    }

    private IEnumerator PlayDeathSpringFadeRoutine()
    {
        PrepareDeathFadeMaterials();

        // 切完运行时 Fade 材质后再清一次，保证 renderer 当前显示不再受旧 MPB 干扰。
        ClearDeathFadeRendererPropertyBlocks();
        ApplyFadeAlpha(1f);

        Transform scaleTarget = deathScaleTarget != null ? deathScaleTarget : transform;
        Vector3 baseScale = scaleTarget != null ? scaleTarget.localScale : Vector3.one;

        SpringFloat scaleSpring = new SpringFloat(1f);
        scaleSpring.SetTarget(Mathf.Max(1f, deathScaleMultiplier));
        scaleSpring.AddVelocity(Mathf.Max(0f, deathScaleInitialVelocity));

        float duration = Mathf.Max(0.01f, deathFxDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            float dt = Mathf.Max(0.0001f, Time.deltaTime);
            elapsed += dt;

            float scaleFactor = scaleSpring.Step(dt, deathScaleDampingRatio, deathScaleFrequency);
            if (scaleTarget != null)
            {
                scaleTarget.localScale = baseScale * scaleFactor;
            }

            float t = Mathf.Clamp01(elapsed / duration);
            float alpha = 1f - t;
            alpha *= alpha;

            // 淡出期间每帧都清一下 MPB，彻底压住 FlashColorPresenter 或别的脚本留下的颜色覆盖。
            ClearDeathFadeRendererPropertyBlocks();
            ApplyFadeAlpha(alpha);

            yield return null;
        }

        if (scaleTarget != null)
        {
            scaleTarget.localScale = baseScale * Mathf.Max(1f, deathScaleMultiplier);
        }

        ClearDeathFadeRendererPropertyBlocks();
        ApplyFadeAlpha(0f);

        if (destroyOnDeath)
        {
            Destroy(gameObject);
        }
    }

    // 初始化死亡淡出材质；运行时仍然使用 Fade 模板的透明配置
    private void PrepareDeathFadeMaterials()
    {
        _deathFadeMaterialInstances.Clear();
        _baseColors.Clear();
        _baseEmissionColors.Clear();

        if (deathFadeRenderers == null)
        {
            return;
        }

        for (int i = 0; i < deathFadeRenderers.Length; i++)
        {
            Renderer renderer = deathFadeRenderers[i];
            if (renderer == null)
            {
                continue;
            }

            Material sourceMaterial = renderer.sharedMaterial;
            if (sourceMaterial == null)
            {
                continue;
            }

            Material runtimeFadeMaterial = BuildRuntimeFadeMaterial(sourceMaterial);
            renderer.sharedMaterial = runtimeFadeMaterial;

            _deathFadeMaterialInstances.Add(runtimeFadeMaterial);
            _baseColors.Add(ReadBaseColor(sourceMaterial));
            _baseEmissionColors.Add(ReadEmissionColor(sourceMaterial));
        }
    }

    // 清空死亡淡出渲染器上的 MaterialPropertyBlock。
    private void ClearDeathFadeRendererPropertyBlocks()
    {
        if (deathFadeRenderers == null)
        {
            return;
        }

        for (int i = 0; i < deathFadeRenderers.Length; i++)
        {
            Renderer renderer = deathFadeRenderers[i];
            if (renderer == null)
            {
                continue;
            }

            renderer.SetPropertyBlock(null);
        }
    }

    // 根据 alpha 同步写入 BaseColor / Color / EmissionColor，保证普通色和自发光一起淡出。
    private void ApplyFadeAlpha(float alpha)
    {
        alpha = Mathf.Clamp01(alpha);
        int count = Mathf.Min(_deathFadeMaterialInstances.Count, _baseColors.Count, _baseEmissionColors.Count);
        for (int i = 0; i < count; i++)
        {
            Material mat = _deathFadeMaterialInstances[i];
            if (mat == null)
            {
                continue;
            }

            Color baseColor = _baseColors[i];
            baseColor.a *= alpha;

            if (mat.HasProperty(BaseColorId))
            {
                mat.SetColor(BaseColorId, baseColor);
            }
            if (mat.HasProperty(ColorId))
            {
                mat.SetColor(ColorId, baseColor);
            }

            if (mat.HasProperty(EmissionColorId))
            {
                Color emission = _baseEmissionColors[i] * alpha;
                mat.SetColor(EmissionColorId, emission);
            }
        }
    }

    private Material BuildRuntimeFadeMaterial(Material sourceMaterial)
    {
        Material runtimeMat;
        if (deathFadeMaterial != null)
        {
            runtimeMat = new Material(deathFadeMaterial);
            runtimeMat.CopyPropertiesFromMaterial(deathFadeMaterial);
        }
        else
        {
            runtimeMat = new Material(sourceMaterial);
        }

        runtimeMat.name = sourceMaterial.name + "_DeathFadeRuntime";

        if (sourceMaterial.HasProperty(BaseColorId) && runtimeMat.HasProperty(BaseColorId))
        {
            runtimeMat.SetColor(BaseColorId, sourceMaterial.GetColor(BaseColorId));
        }
        else if (sourceMaterial.HasProperty(ColorId) && runtimeMat.HasProperty(ColorId))
        {
            runtimeMat.SetColor(ColorId, sourceMaterial.GetColor(ColorId));
        }

        if (sourceMaterial.HasProperty(EmissionColorId) && runtimeMat.HasProperty(EmissionColorId))
        {
            runtimeMat.SetColor(EmissionColorId, sourceMaterial.GetColor(EmissionColorId));
        }

        return runtimeMat;
    }

    private static Color ReadBaseColor(Material material)
    {
        if (material == null)
        {
            return Color.white;
        }

        if (material.HasProperty(BaseColorId))
        {
            return material.GetColor(BaseColorId);
        }

        if (material.HasProperty(ColorId))
        {
            return material.GetColor(ColorId);
        }

        return Color.white;
    }

    private static Color ReadEmissionColor(Material material)
    {
        if (material == null || !material.HasProperty(EmissionColorId))
        {
            return Color.black;
        }

        return material.GetColor(EmissionColorId);
    }

    private static Transform FindChildByName(Transform root, string targetName)
    {
        if (root == null || string.IsNullOrEmpty(targetName))
        {
            return null;
        }

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == targetName)
            {
                return child;
            }

            Transform nested = FindChildByName(child, targetName);
            if (nested != null)
            {
                return nested;
            }
        }

        return null;
    }
}
