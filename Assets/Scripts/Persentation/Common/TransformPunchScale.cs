// Assets/Scripts/Presentation/Common/TransformPunchScale.cs
// 总注释：通用缩放弹击组件；受击时立即打出可见缩放，再靠弹簧回弹。

using UnityEngine;

namespace LiangWu.GameFeel
{
    public sealed class TransformPunchScale : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private bool useUnscaledTime;
        [SerializeField] private bool restoreBaseScaleOnDisable = true;

        [Header("Spring")]
        [SerializeField, Range(0f, 4f)] private float dampingRatio = 0.55f;
        [SerializeField, Min(0f)] private float frequency = 12f;

        [Header("Punch")]
        [SerializeField] private Vector3 basePunchOffset = new Vector3(0.22f, -0.15f, 0.22f);
        [SerializeField] private Vector3 punchVelocity = new Vector3(0.35f, -0.2f, 0.35f);
        [SerializeField] private float maxOffsetMagnitude = 0.6f;

        private Vector3 _baseScale;
        private SpringVector3 _spring;
        private bool _initialized;

        // 运行时调参；给外部脚本把缩放弹击参数调到指定值用
        public void SetRuntimeTuning(
            float newDampingRatio,
            float newFrequency,
            Vector3 newBasePunchOffset,
            Vector3 newPunchVelocity,
            float newMaxOffsetMagnitude)
        {
            dampingRatio = Mathf.Clamp(newDampingRatio, 0f, 4f);
            frequency = Mathf.Max(0f, newFrequency);
            basePunchOffset = newBasePunchOffset;
            punchVelocity = newPunchVelocity;
            maxOffsetMagnitude = Mathf.Max(0f, newMaxOffsetMagnitude);
        }

        private void Awake()
        {
            InitIfNeeded();
        }

        private void OnEnable()
        {
            InitIfNeeded();
        }

        private void Update()
        {
            if (!_initialized || target == null)
            {
                return;
            }

            float dt = HitStopService.GetDeltaTime(useUnscaledTime);
            _spring.SetTarget(Vector3.zero);

            Vector3 value = _spring.Step(dt, dampingRatio, frequency);
            value = Vector3.ClampMagnitude(value, maxOffsetMagnitude);

            target.localScale = _baseScale + value;
        }

        private void OnDisable()
        {
            if (restoreBaseScaleOnDisable && target != null && _initialized)
            {
                target.localScale = _baseScale;
            }
        }

        public void Play()
        {
            Play(1f);
        }

        public void Play(float strength)
        {
            InitIfNeeded();

            float s = Mathf.Max(0f, strength);
            if (s <= 0f || target == null)
            {
                return;
            }

            _spring.AddOffset(basePunchOffset * s);
            _spring.AddVelocity(punchVelocity * s);

            Vector3 immediate = Vector3.ClampMagnitude(_spring.Value, maxOffsetMagnitude);
            target.localScale = _baseScale + immediate;
        }

        public void ResetStateImmediate()
        {
            InitIfNeeded();
            _spring.Reset(Vector3.zero);

            if (target != null)
            {
                target.localScale = _baseScale;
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

            _baseScale = target.localScale;
            _spring = new SpringVector3(Vector3.zero);
            _initialized = true;
        }
    }
}