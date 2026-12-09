// Assets/Scripts/Enemy/EnemyBomberBrain.cs
// 总注释：挂爆爆兵预制体。简单追玩家；贴近后爆炸，接入轻量碰撞滑动和敌人间分离，减少互相重叠与穿墙。

using LiangWu.GameFeel;
using UnityEngine;

public sealed class EnemyBomberBrain : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private EnemyActor enemyActor;
    [SerializeField] private CapsuleCollider movementCapsule; // 用于碰撞检测和分离计算的胶囊体

    [Header("Move")]
    [SerializeField] private float moveSpeed = 2.4f;
    [SerializeField] private float rotateSharpness = 18f;
    [SerializeField] private float explodeDistance = 1.35f;

    [Header("Collision")]
    [SerializeField] private bool enableCollision = true;
    [SerializeField] private LayerMask collisionMask;
    [SerializeField] private float collisionSkinWidth = 0.025f;
    [SerializeField] private int slideIterations = 2;
    [SerializeField] private int depenetrationIterations = 1;

    [Header("Separation")]
    [SerializeField] private bool enableEnemySeparation = true;
    [SerializeField] private LayerMask separationMask;
    [SerializeField] private float separationDistance = 0.18f;
    [SerializeField] private float separationWeight = 1.25f;
    [SerializeField] private float maxSeparationOffsetPerFrame = 0.08f;

    [Header("Explosion")]
    [SerializeField] private float explosionRadius = 2.25f;
    [SerializeField] private int explosionDamage = 2;
    [SerializeField] private GameObject explosionVfxPrefab;
    [SerializeField] private float explosionVfxLifeTime = 2f;

    [Header("Explosion Sfx")]
    [SerializeField] private AudioClip[] explosionClips;
    [SerializeField] private float explosionSfxVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float explosionSfxSpatialBlend = 0.95f;
    [SerializeField] private float explosionSfxMinDistance = 2f;
    [SerializeField] private float explosionSfxMaxDistance = 24f;

    [Header("Explosion Camera Shake")]
    [SerializeField] private float explosionShakeAmplitude = 0.30f;
    [SerializeField] private float explosionShakeFrequency = 20f;
    [SerializeField] private float explosionShakeDuration = 0.20f;
    [SerializeField] private Vector3 explosionShakeAxis = new Vector3(1f, 0.45f, 1f);

    [Header("Explosion Hit Stop")]
    [SerializeField] private float explosionHitStopDuration = 0.045f;
    [SerializeField] private float explosionHitStopTimeScale = 0.10f;
    [SerializeField] private int explosionHitStopPriority = 4;

    [Header("Debug")]
    [SerializeField] private bool autoFindEnemyActor = true;
    [SerializeField] private bool autoFindMovementCapsule = true;
    [SerializeField] private bool autoFindVfxRoot = true;
    [SerializeField] private bool logExplode = false;

    private bool _hasExploded;
    private Transform _vfxRoot;
    private float _baseMoveSpeed;
    private float _baseExplosionRadius;
    private int _baseExplosionDamage;

    private void Awake()
    {
        _baseMoveSpeed = moveSpeed;
        _baseExplosionRadius = explosionRadius;
        _baseExplosionDamage = explosionDamage;
        if (enemyActor == null && autoFindEnemyActor)
        {
            enemyActor = GetComponent<EnemyActor>();
        }

        if (movementCapsule == null && autoFindMovementCapsule)
        {
            movementCapsule = GetComponentInChildren<CapsuleCollider>();
        }

        if (collisionMask.value == 0)
        {
            collisionMask = LayerMask.GetMask("Wall", "Player");
        }

        if (separationMask.value == 0)
        {
            separationMask = LayerMask.GetMask("Enemy");
        }

        if (autoFindVfxRoot && GameManager.Instance != null && GameManager.Instance.Refs != null)
        {
            _vfxRoot = GameManager.Instance.Refs.vfxRoot;
        }
    }

    public void ApplyRuntimeScaling(float moveSpeedMultiplier, float damageMultiplier, float radiusMultiplier)
    {
        moveSpeed = _baseMoveSpeed * Mathf.Max(0.1f, moveSpeedMultiplier);
        explosionDamage = Mathf.Max(1, Mathf.RoundToInt(_baseExplosionDamage * Mathf.Max(0.1f, damageMultiplier)));
        explosionRadius = _baseExplosionRadius * Mathf.Max(0.1f, radiusMultiplier);
    }

    public void ResetRuntimeScaling()
    {
        moveSpeed = _baseMoveSpeed;
        explosionDamage = _baseExplosionDamage;
        explosionRadius = _baseExplosionRadius;
    }

    private void OnEnable()
    {
        GameSignals.OnEnemyKilled += HandleEnemyKilled;
    }

    private void OnDisable()
    {
        GameSignals.OnEnemyKilled -= HandleEnemyKilled;
    }

    private void Update()
    {
        if (_hasExploded || enemyActor == null || enemyActor.IsDead)
        {
            return;
        }

        if (GameManager.Instance != null && GameManager.Instance.State != GameManager.FlowState.InRun)
        {
            return;
        }

        Transform target = ResolveTarget();
        if (target == null)
        {
            return;
        }

        Vector3 selfPos = transform.position;
        Vector3 targetPos = target.position;
        Vector3 toTarget = targetPos - selfPos;
        toTarget.y = 0f;

        float sqrDist = toTarget.sqrMagnitude;
        if (sqrDist <= 0.0001f)
        {
            return;
        }

        float dist = Mathf.Sqrt(sqrDist);
        Vector3 dirToTarget = toTarget / dist;
        Vector3 moveDir = ResolveMoveDirection(dirToTarget);

        if (moveDir.sqrMagnitude > 0.0001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
            float rotT = 1f - Mathf.Exp(-rotateSharpness * Time.deltaTime);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotT);
        }

        if (dist <= explodeDistance)
        {
            Explode(destroySelfImmediately: true);
            return;
        }

        Vector3 frameDisplacement = moveDir * (moveSpeed * Time.deltaTime);
        if (enemyActor != null)
        {
            frameDisplacement += enemyActor.ConsumeHitKnockbackDisplacement(Time.deltaTime);
        }

        MoveByDisplacement(frameDisplacement);
    }

    private Transform ResolveTarget()
    {
        Transform target = enemyActor.CurrentTarget;
        if (target != null)
        {
            return target;
        }

        if (PlayerSpawnService.CurrentPlayerTransform != null)
        {
            enemyActor.SetTarget(PlayerSpawnService.CurrentPlayerTransform);
            return PlayerSpawnService.CurrentPlayerTransform;
        }

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            enemyActor.SetTarget(player.transform);
            return player.transform;
        }

        return null;
    }

    private Vector3 ResolveMoveDirection(Vector3 dirToTarget)
    {
        Vector3 moveDir = dirToTarget;

        if (enableEnemySeparation)
        {
            Vector3 separation = KinematicCapsuleMotor.ComputeSeparationOffset(
                transform,
                movementCapsule,
                separationMask,
                separationDistance,
                maxSeparationOffsetPerFrame);

            if (separation.sqrMagnitude > 0.00001f)
            {
                moveDir += separation.normalized * separationWeight;
            }
        }

        moveDir.y = 0f;
        if (moveDir.sqrMagnitude > 0.0001f)
        {
            moveDir.Normalize();
        }

        return moveDir;
    }

    private void MoveByDisplacement(Vector3 displacement)
    {
        if (displacement.sqrMagnitude <= 0.0000001f)
        {
            return;
        }

        displacement.y = 0f;

        if (enableCollision && movementCapsule != null)
        {
            KinematicCapsuleMotor.MoveAndSlide(
                transform,
                movementCapsule,
                displacement,
                collisionMask,
                collisionSkinWidth,
                slideIterations,
                depenetrationIterations);
        }
        else
        {
            transform.position += displacement;
        }
    }

    private void HandleEnemyKilled(EnemyActor enemy, DamageInfo damage)
    {
        if (enemyActor == null || enemy == null || enemy != enemyActor)
        {
            return;
        }

        if (_hasExploded)
        {
            return;
        }

        if (GameManager.Instance != null && GameManager.Instance.State != GameManager.FlowState.InRun)
        {
            return;
        }

        Explode(destroySelfImmediately: false);
    }

    private void Explode(bool destroySelfImmediately)
    {
        _hasExploded = true;

        if (logExplode)
        {
            Debug.Log($"[EnemyBomberBrain] Explode => radius:{explosionRadius}, damage:{explosionDamage}, destroyNow:{destroySelfImmediately}");
        }

        PlayExplosionAudio();
        SpawnExplosionVfx();
        ApplyExplosionDamageToPlayer();
        ApplyExplosionCameraShake();
        ApplyExplosionHitStop();

        if (destroySelfImmediately)
        {
            Destroy(gameObject);
        }
    }

    private void ApplyExplosionCameraShake()
    {
        if (explosionShakeAmplitude <= 0f || explosionShakeDuration <= 0f)
        {
            return;
        }

        CameraShakeService.RequestShake(
            explosionShakeAmplitude,
            explosionShakeFrequency,
            explosionShakeDuration,
            explosionShakeAxis);
    }

    private void ApplyExplosionHitStop()
    {
        if (explosionHitStopDuration <= 0f)
        {
            return;
        }

        HitStopService.Request(
            explosionHitStopDuration,
            explosionHitStopTimeScale,
            priority: Mathf.Max(0, explosionHitStopPriority));
    }

    private void ApplyExplosionDamageToPlayer()
    {
        Transform player = PlayerSpawnService.CurrentPlayerTransform;
        if (player == null)
        {
            return;
        }

        Vector3 toPlayer = player.position - transform.position;
        toPlayer.y = 0f;

        if (toPlayer.sqrMagnitude > explosionRadius * explosionRadius)
        {
            return;
        }

        PlayerHpController playerHp = player.GetComponent<PlayerHpController>();
        if (playerHp == null)
        {
            playerHp = player.GetComponentInParent<PlayerHpController>();
        }

        if (playerHp == null)
        {
            return;
        }

        Vector3 hitDir = toPlayer.sqrMagnitude > 0.0001f ? toPlayer.normalized : transform.forward;

        DamageInfo damage = new DamageInfo
        {
            amount = Mathf.Max(1, explosionDamage),
            hitPoint = player.position,
            hitDir = hitDir,
            sourceType = DamageSourceType.Explosion,
            sourceObject = gameObject
        };

        playerHp.ApplyPlayerDamage(damage);
    }

    private void PlayExplosionAudio()
    {
        AudioOneShotService.PlayRandomAt(
            explosionClips,
            transform.position,
            explosionSfxVolume,
            0.96f,
            1.03f,
            explosionSfxSpatialBlend,
            explosionSfxMinDistance,
            explosionSfxMaxDistance
        );
    }

    private void SpawnExplosionVfx()
    {
        if (explosionVfxPrefab == null)
        {
            return;
        }

        Transform parent = _vfxRoot != null ? _vfxRoot : null;
        GameObject go = Instantiate(explosionVfxPrefab, transform.position, Quaternion.identity, parent);
        Destroy(go, explosionVfxLifeTime);
    }
}
