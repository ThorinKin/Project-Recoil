// Assets/Scripts/Player/PlayerMover.cs
// 总注释：挂玩家预制体。玩家移动控制；读取 PlayerInputReader 的移动输入，在 XZ 平面进行平滑移动。
// 额外接入轻量 kinematic capsule motor，避免穿墙。
// 承接外部击退/受击小跳等附加位移。

using UnityEngine;

public sealed class PlayerMover : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private PlayerInputReader inputReader;
    [SerializeField] private CapsuleCollider movementCapsule;

    [Header("Move")]
    [SerializeField] private float moveSpeed = 6.5f;        // 移速
    [SerializeField] private float acceleration = 18f;      // 加速度
    [SerializeField] private float deceleration = 24f;      // 减速度
    [SerializeField] private bool lockYToSpawnHeight = false;

    [Header("Collision")]
    [SerializeField] private bool enableCollision = true;
    [SerializeField] private LayerMask collisionMask;
    [SerializeField] private float collisionSkinWidth = 0.03f;
    [SerializeField] private int slideIterations = 3;
    [SerializeField] private int depenetrationIterations = 2;

    [Header("Strafe")]
    [SerializeField] private bool slowMoveWhileFiring = true;
    [SerializeField, Range(0.1f, 1f)] private float fireMoveSpeedMultiplier = 0.70f; // 持续开火扫射时的移速倍率，0.70 代表降低 30%

    [Header("External Force")]
    [SerializeField] private bool enableExternalForce = true;
    [SerializeField] private float externalPlanarDamping = 15f;
    [SerializeField] private float externalVerticalGravity = 22f;
    [SerializeField] private float maxExternalPlanarSpeed = 12f;
    [SerializeField] private float maxExternalVerticalSpeed = 8f;

    [Header("Debug")]
    [SerializeField] private bool autoFindInputReader = false;
    [SerializeField] private bool autoFindMovementCapsule = true;

    private Vector3 _currentVelocity;
    private Vector3 _externalPlanarVelocity;
    private float _externalVerticalVelocity;
    private float _baseY;

    public Vector3 CurrentVelocity => _currentVelocity + _externalPlanarVelocity + Vector3.up * _externalVerticalVelocity;
    public float BaseY => _baseY;

    private void Awake()
    {
        if (inputReader == null && autoFindInputReader)
        {
            inputReader = GetComponent<PlayerInputReader>();
        }

        if (movementCapsule == null && autoFindMovementCapsule)
        {
            movementCapsule = GetComponentInChildren<CapsuleCollider>();
        }

        if (collisionMask.value == 0)
        {
            collisionMask = LayerMask.GetMask("Wall");
        }

        _baseY = transform.position.y;
    }

    private void Update()
    {
        if (inputReader == null)
        {
            return;
        }

        float dt = Time.deltaTime;
        Vector2 moveInput = inputReader.MoveInput;

        float moveSpeedMultiplier = RunUpgradeService.MoveSpeedMultiplier;
        if (slowMoveWhileFiring && inputReader.FireHeld)
        {
            moveSpeedMultiplier *= Mathf.Clamp(fireMoveSpeedMultiplier, 0.1f, 1f);
        }

        Vector3 desiredVelocity = new Vector3(moveInput.x, 0f, moveInput.y) * (moveSpeed * Mathf.Max(0.1f, moveSpeedMultiplier));
        float lerpRate = desiredVelocity.sqrMagnitude > 0.0001f ? acceleration : deceleration;

        _currentVelocity = Vector3.Lerp(
            _currentVelocity,
            desiredVelocity,
            1f - Mathf.Exp(-lerpRate * dt)
        );

        if (enableExternalForce)
        {
            float planarLerp = 1f - Mathf.Exp(-Mathf.Max(0f, externalPlanarDamping) * dt);
            _externalPlanarVelocity = Vector3.Lerp(_externalPlanarVelocity, Vector3.zero, planarLerp);
        }
        else
        {
            _externalPlanarVelocity = Vector3.zero;
            _externalVerticalVelocity = 0f;
        }

        MoveByDisplacement((_currentVelocity + _externalPlanarVelocity) * dt, updateBaseYFromCurrentPosition: false);
        TickExternalVertical(dt);
    }

    public void ApplyKnockback(Vector3 worldDirection, float planarSpeed, float verticalSpeed)
    {
        if (!enableExternalForce)
        {
            return;
        }

        Vector3 planarDir = worldDirection;
        planarDir.y = 0f;
        if (planarDir.sqrMagnitude > 0.0001f)
        {
            planarDir.Normalize();
            _externalPlanarVelocity += planarDir * Mathf.Max(0f, planarSpeed);
            float maxPlanar = Mathf.Max(0f, maxExternalPlanarSpeed);
            if (maxPlanar > 0f)
            {
                _externalPlanarVelocity = Vector3.ClampMagnitude(_externalPlanarVelocity, maxPlanar);
            }
        }

        if (verticalSpeed > 0f)
        {
            _externalVerticalVelocity = Mathf.Max(_externalVerticalVelocity, Mathf.Min(verticalSpeed, Mathf.Max(0f, maxExternalVerticalSpeed)));
        }
    }

    public void MoveByDisplacement(Vector3 displacement, bool updateBaseYFromCurrentPosition = false)
    {
        if (updateBaseYFromCurrentPosition)
        {
            _baseY = transform.position.y;
        }

        if (lockYToSpawnHeight)
        {
            displacement.y = 0f;
        }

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

        if (lockYToSpawnHeight)
        {
            Vector3 pos = transform.position;
            pos.y = _baseY;
            transform.position = pos;
        }
    }

    public void ResetMotionImmediate(bool preserveBaseY = false)
    {
        _currentVelocity = Vector3.zero;
        _externalPlanarVelocity = Vector3.zero;
        _externalVerticalVelocity = 0f;
        if (!preserveBaseY)
        {
            _baseY = transform.position.y;
        }
    }

    public void SnapToBaseHeight()
    {
        Vector3 pos = transform.position;
        pos.y = _baseY;
        transform.position = pos;
        _externalVerticalVelocity = 0f;
    }

    private void TickExternalVertical(float dt)
    {
        if (!enableExternalForce)
        {
            return;
        }

        Vector3 pos = transform.position;
        bool hasVerticalMotion = _externalVerticalVelocity > 0.0001f || pos.y > _baseY + 0.0001f;
        if (!hasVerticalMotion)
        {
            if (pos.y < _baseY)
            {
                pos.y = _baseY;
                transform.position = pos;
            }
            return;
        }

        pos.y += _externalVerticalVelocity * dt;
        _externalVerticalVelocity -= Mathf.Max(0f, externalVerticalGravity) * dt;

        if (pos.y <= _baseY)
        {
            pos.y = _baseY;
            _externalVerticalVelocity = 0f;
        }

        transform.position = pos;
    }
}
