// Assets/Scripts/Core/Math/SpringVector3.cs
// 总注释：通用 Vector3 阻尼弹簧；localPosition / localScale / 任意三维偏移回弹。

using UnityEngine;

namespace LiangWu.GameFeel
{
    [System.Serializable]
    public struct SpringVector3
    {
        [SerializeField] private Vector3 _value;
        [SerializeField] private Vector3 _velocity;
        [SerializeField] private Vector3 _target;

        public Vector3 Value => _value;
        public Vector3 Velocity => _velocity;
        public Vector3 Target => _target;

        public SpringVector3(Vector3 value)
        {
            _value = value;
            _velocity = Vector3.zero;
            _target = value;
        }

        public void Reset(Vector3 value)
        {
            _value = value;
            _velocity = Vector3.zero;
            _target = value;
        }

        public void SnapTo(Vector3 value)
        {
            _value = value;
            _target = value;
            _velocity = Vector3.zero;
        }

        public void SetTarget(Vector3 target)
        {
            _target = target;
        }

        public void AddVelocity(Vector3 deltaVelocity)
        {
            _velocity += deltaVelocity;
        }

        public void AddOffset(Vector3 delta)
        {
            _value += delta;
        }

        public bool CanSleep(float offsetEpsilon = 0.0001f, float velocityEpsilon = 0.001f)
        {
            return (_target - _value).sqrMagnitude <= offsetEpsilon * offsetEpsilon
                && _velocity.sqrMagnitude <= velocityEpsilon * velocityEpsilon;
        }

        public Vector3 Step(float dt, float dampingRatio, float frequency)
        {
            if (dt <= 0f)
            {
                return _value;
            }

            dampingRatio = Mathf.Max(0f, dampingRatio);
            frequency = Mathf.Max(0f, frequency);

            if (frequency <= Mathf.Epsilon)
            {
                _value = _target;
                _velocity = Vector3.zero;
                return _value;
            }

            float d = dampingRatio;
            float w = frequency * Mathf.PI * 2f;
            Vector3 p = _value;
            Vector3 v = _velocity;
            Vector3 g = _target;
            Vector3 offset = p - g;

            if (Mathf.Approximately(d, 1f))
            {
                float decay = Mathf.Exp(-w * dt);
                float t = dt * decay;

                float c0 = decay + t * w;
                float c2 = decay - t * w;
                float c3 = t * w * w;

                p = offset * c0 + v * t + g;
                v = v * c2 - offset * c3;
            }
            else if (d < 1f)
            {
                float decay = Mathf.Exp(-d * w * dt);
                float c = Mathf.Sqrt(1f - d * d);
                float wd = w * c;
                float angle = wd * dt;

                float i = Mathf.Cos(angle);
                float j = Mathf.Sin(angle);

                float y = wd > 1e-5f ? j / wd : dt;
                float z = c > 1e-5f ? j / c : angle;

                p = (offset * (i + z * d) + v * y) * decay + g;
                v = (v * (i - z * d) - offset * (z * w)) * decay;
            }
            else
            {
                float c = Mathf.Sqrt(d * d - 1f);
                float r1 = -w * (d - c);
                float r2 = -w * (d + c);
                float e1 = Mathf.Exp(r1 * dt);
                float e2 = Mathf.Exp(r2 * dt);
                float denom = 2f * w * c;

                float co2x = Mathf.Abs(denom) > 1e-5f ? (v.x - offset.x * r1) / denom : 0f;
                float co2y = Mathf.Abs(denom) > 1e-5f ? (v.y - offset.y * r1) / denom : 0f;
                float co2z = Mathf.Abs(denom) > 1e-5f ? (v.z - offset.z * r1) / denom : 0f;

                Vector3 co2 = new Vector3(co2x, co2y, co2z);
                Vector3 co1 = offset - co2;

                p = new Vector3(
                    co1.x * e1 + co2.x * e2 + g.x,
                    co1.y * e1 + co2.y * e2 + g.y,
                    co1.z * e1 + co2.z * e2 + g.z
                );

                v = new Vector3(
                    co1.x * e1 * r1 + co2.x * e2 * r2,
                    co1.y * e1 * r1 + co2.y * e2 * r2,
                    co1.z * e1 * r1 + co2.z * e2 * r2
                );
            }

            _value = p;
            _velocity = v;
            return _value;
        }
    }
}
