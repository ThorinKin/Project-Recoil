// Assets/Scripts/Enemy/EnemyBomberBrain.cs
// 总注释：挂爆爆兵预制体。简单追玩家；贴近后爆炸，接入轻量碰撞滑动和敌人间分离，减少互相重叠与穿墙。

using UnityEngine;

public sealed class EnemyBomberBrain : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private EnemyActor enemyActor;
    [SerializeField] private CapsuleCollider movementCapsule;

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

    [Header("Debug")]
    [SerializeField] private bool autoFindEnemyActor = true;
    [SerializeField] private bool autoFindMovementCapsule = true;
    [SerializeField] private bool autoFindVfxRoot = true;
    [SerializeField] private bool logExplode = false;

    private bool _hasExploded;
    private Transform _vfxRoot;

    private void Awake()
    {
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
            Explode(target.position);
            return;
        }

        MoveByDisplacement(moveDir * (moveSpeed * Time.deltaTime));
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

    private void Explode(Vector3 targetPos)
    {
        _hasExploded = true;

        if (logExplode)
        {
            Debug.Log($"[EnemyBomberBrain] Explode => radius:{explosionRadius}, damage:{explosionDamage}");
        }

        PlayExplosionAudio();
        SpawnExplosionVfx();
        ApplyExplosionDamageToPlayer();

        Destroy(gameObject);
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
