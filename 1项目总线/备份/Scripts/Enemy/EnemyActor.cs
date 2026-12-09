// Assets/Scripts/Enemy/EnemyActor.cs
// 总注释：挂敌人预制体。敌人公共运行时入口；管理 Health / 受击表现 / 死亡销毁 / 命中与死亡音效。

using LiangWu.GameFeel;
using UnityEngine;

public sealed class EnemyActor : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private Health health;
    [SerializeField] private FlashColorPresenter flashColorPresenter;
    [SerializeField] private TransformPunchScale hitPunchScale;
    [SerializeField] private Collider[] hurtColliders;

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

    [Header("Debug")]
    [SerializeField] private bool autoFindRefs = true;

    private bool _deathHandled;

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
        }
    }

    private void OnEnable()
    {
        if (health != null)
        {
            health.Damaged += HandleDamaged;
            health.Died += HandleDied;
        }
    }

    private void OnDisable()
    {
        if (health != null)
        {
            health.Damaged -= HandleDamaged;
            health.Died -= HandleDied;
        }
    }

    public void SetTarget(Transform target)
    {
        CurrentTarget = target;
    }

    private void HandleDamaged(DamageInfo damage)
    {
        flashColorPresenter?.Flash(1f);
        hitPunchScale?.Play(1f);

        if (health != null && health.CurrentHp <= 0)
        {
            return;
        }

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

    private void HandleDied(DamageInfo damage)
    {
        if (_deathHandled)
        {
            return;
        }

        _deathHandled = true;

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

        if (destroyOnDeath)
        {
            Destroy(gameObject, destroyDelay);
        }
    }
}
