// Assets/Scripts/Presentation/Weapon/WeaponKickPresenter.cs
// 总注释：武器后坐力表现组件

using UnityEngine;

namespace LiangWu.GameFeel
{
    public sealed class WeaponKickPresenter : MonoBehaviour
    {
        [SerializeField] private Transform target; // 如果不指定，则默认作用于自身
        [SerializeField] private bool useUnscaledTime;
        [SerializeField] private bool restoreBasePoseOnDisable = true; // 禁用时恢复初始位置与旋转

        [Header("位置后坐")]
        [SerializeField, Range(0f, 4f)] private float positionDampingRatio = 0.55f;
        [SerializeField, Min(0f)] private float positionFrequency = 14f;
        [SerializeField] private Vector3 firePositionOffset = new Vector3(0f, 0f, -0.045f);   // 直接可见后缩
        [SerializeField] private Vector3 firePositionVelocity = new Vector3(0f, 0f, -0.12f);   // 回弹补味道
        [SerializeField] private float maxPositionOffset = 0.12f;

        [Header("旋转后坐")]
        [SerializeField, Range(0f, 4f)] private float rotationDampingRatio = 0.55f;
        [SerializeField, Min(0f)] private float rotationFrequency = 14f;
        [SerializeField] private Vector3 fireRotationOffset = new Vector3(-6.5f, 1.2f, 2.2f); // 直接可见抬枪/轻扭
        [SerializeField] private Vector3 fireRotationVelocity = new Vector3(-6f, 1.1f, 2f);   // 回弹补味道
        [SerializeField] private Vector3 maxRotationOffset = new Vector3(18f, 10f, 10f);

        private Vector3 _baseLocalPosition;
        private Quaternion _baseLocalRotation;
        private SpringVector3 _positionSpring;
        private SpringVector3 _rotationSpring;
        private bool _initialized;

        private void Awake()
        {
            InitIfNeeded();
        }

        private void OnEnable()
        {
            InitIfNeeded();
        }

        private void LateUpdate()
        {
            if (!_initialized || target == null)
            {
                return;
            }

            float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;

            _positionSpring.SetTarget(Vector3.zero);
            _rotationSpring.SetTarget(Vector3.zero);

            Vector3 posOffset = _positionSpring.Step(dt, positionDampingRatio, positionFrequency);
            Vector3 rotOffset = _rotationSpring.Step(dt, rotationDampingRatio, rotationFrequency);

            posOffset = Vector3.ClampMagnitude(posOffset, maxPositionOffset);
            rotOffset = new Vector3(
                Mathf.Clamp(rotOffset.x, -maxRotationOffset.x, maxRotationOffset.x),
                Mathf.Clamp(rotOffset.y, -maxRotationOffset.y, maxRotationOffset.y),
                Mathf.Clamp(rotOffset.z, -maxRotationOffset.z, maxRotationOffset.z)
            );

            target.localPosition = _baseLocalPosition + posOffset;
            target.localRotation = _baseLocalRotation * Quaternion.Euler(rotOffset);
        }

        private void OnDisable()
        {
            if (restoreBasePoseOnDisable && _initialized && target != null)
            {
                target.localPosition = _baseLocalPosition;
                target.localRotation = _baseLocalRotation;
            }
        }

        public void PlayFireKick()
        {
            PlayFireKick(1f);
        }

        public void PlayFireKick(float strength)
        {
            InitIfNeeded();

            float s = Mathf.Max(0f, strength);
            if (s <= 0f)
            {
                return;
            }

            // 先直接给位移/旋转，再补一点速度。
            _positionSpring.AddOffset(firePositionOffset * s);
            _rotationSpring.AddOffset(fireRotationOffset * s);

            _positionSpring.AddVelocity(firePositionVelocity * s);
            _rotationSpring.AddVelocity(fireRotationVelocity * s);
        }

        public void AddImpulse(Vector3 positionVelocity, Vector3 rotationVelocity)
        {
            InitIfNeeded();
            _positionSpring.AddVelocity(positionVelocity);
            _rotationSpring.AddVelocity(rotationVelocity);
        }

        public void ResetStateImmediate()
        {
            InitIfNeeded();
            _positionSpring.Reset(Vector3.zero);
            _rotationSpring.Reset(Vector3.zero);

            if (target != null)
            {
                target.localPosition = _baseLocalPosition;
                target.localRotation = _baseLocalRotation;
            }
        }

        private void InitIfNeeded()
        {
            if (_initialized)
            {
                return;
            }

            if (target == null)
            {
                target = transform;
            }

            _baseLocalPosition = target.localPosition;
            _baseLocalRotation = target.localRotation;
            _positionSpring = new SpringVector3(Vector3.zero);
            _rotationSpring = new SpringVector3(Vector3.zero);
            _initialized = true;
        }
    }
}