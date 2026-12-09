// Assets/Scripts/Player/PlayerMover.cs
// 总注释：挂玩家预制体。玩家移动控制；读取 PlayerInputReader 的移动输入，在 XZ 平面进行平滑移动。
// 额外接入一个轻量 kinematic capsule motor，避免穿墙。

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

    [Header("Debug")]
    [SerializeField] private bool autoFindInputReader = false;
    [SerializeField] private bool autoFindMovementCapsule = true;

    private Vector3 _currentVelocity;
    private float _baseY;

    public Vector3 CurrentVelocity => _currentVelocity;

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

        Vector3 desiredVelocity = new Vector3(moveInput.x, 0f, moveInput.y) * moveSpeed;
        float lerpRate = desiredVelocity.sqrMagnitude > 0.0001f ? acceleration : deceleration;

        _currentVelocity = Vector3.Lerp(
            _currentVelocity,
            desiredVelocity,
            1f - Mathf.Exp(-lerpRate * dt)
        );

        MoveByDisplacement(_currentVelocity * dt, updateBaseYFromCurrentPosition: false);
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

    public void ResetMotionImmediate()
    {
        _currentVelocity = Vector3.zero;
        _baseY = transform.position.y;
    }
}
