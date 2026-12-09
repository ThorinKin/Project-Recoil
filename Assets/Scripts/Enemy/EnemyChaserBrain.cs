// Assets/Scripts/Enemy/EnemyChaserBrain.cs
// 总注释：挂追击兵预制体。简单追玩家；接入轻量碰撞滑动和敌人间分离，减少互相重叠与穿墙。

using UnityEngine;

public sealed class EnemyChaserBrain : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private EnemyActor enemyActor;
    [SerializeField] private CapsuleCollider movementCapsule;

    [Header("Move")]
    [SerializeField] private float moveSpeed = 2.8f;
    [SerializeField] private float rotateSharpness = 18f;
    [SerializeField] private float stopRange = 0.85f;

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
    [SerializeField] private float separationWeight = 1.35f;
    [SerializeField] private float maxSeparationOffsetPerFrame = 0.08f;

    [Header("Attack")]
    [SerializeField] private float attackRange = 1.15f;
    [SerializeField] private float attackInterval = 0.8f;
    [SerializeField] private int contactDamage = 1;

    [Header("Debug")]
    [SerializeField] private bool autoFindEnemyActor = true;
    [SerializeField] private bool autoFindMovementCapsule = true;
    [SerializeField] private bool logAttack = false;

    private float _nextAttackTime;
    private float _baseMoveSpeed;
    private int _baseContactDamage;

    private void Awake()
    {
        _baseMoveSpeed = moveSpeed;
        _baseContactDamage = contactDamage;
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
    }

    public void ApplyRuntimeScaling(float moveSpeedMultiplier, float damageMultiplier)
    {
        moveSpeed = _baseMoveSpeed * Mathf.Max(0.1f, moveSpeedMultiplier);
        contactDamage = Mathf.Max(1, Mathf.RoundToInt(_baseContactDamage * Mathf.Max(0.1f, damageMultiplier)));
    }

    public void ResetRuntimeScaling()
    {
        moveSpeed = _baseMoveSpeed;
        contactDamage = _baseContactDamage;
    }

    private void Update()
    {
        if (enemyActor == null || enemyActor.IsDead)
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

        Vector3 frameDisplacement = Vector3.zero;

        if (dist > stopRange)
        {
            frameDisplacement += moveDir * (moveSpeed * Time.deltaTime);
        }
        else
        {
            frameDisplacement += ResolveSeparationDisplacement();
        }

        if (enemyActor != null)
        {
            frameDisplacement += enemyActor.ConsumeHitKnockbackDisplacement(Time.deltaTime);
        }

        MoveByDisplacement(frameDisplacement);

        if (dist <= attackRange && Time.time >= _nextAttackTime)
        {
            _nextAttackTime = Time.time + attackInterval;
            DoContactAttack(target, dirToTarget);
        }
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

    private Vector3 ResolveSeparationDisplacement()
    {
        if (!enableEnemySeparation || movementCapsule == null)
        {
            return Vector3.zero;
        }

        Vector3 separation = KinematicCapsuleMotor.ComputeSeparationOffset(
            transform,
            movementCapsule,
            separationMask,
            separationDistance,
            maxSeparationOffsetPerFrame);

        if (separation.sqrMagnitude <= 0.00001f)
        {
            return Vector3.zero;
        }

        return separation;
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

    private void DoContactAttack(Transform target, Vector3 dir)
    {
        if (logAttack)
        {
            Debug.Log($"[EnemyChaserBrain] Contact attack => {contactDamage}");
        }

        PlayerHpController playerHp = target.GetComponent<PlayerHpController>();
        if (playerHp == null)
        {
            playerHp = target.GetComponentInParent<PlayerHpController>();
        }

        if (playerHp == null)
        {
            return;
        }

        DamageInfo damage = new DamageInfo
        {
            amount = Mathf.Max(1, contactDamage),
            hitPoint = target.position,
            hitDir = dir,
            sourceType = DamageSourceType.Contact,
            sourceObject = gameObject
        };

        playerHp.ApplyPlayerDamage(damage);
    }
}
