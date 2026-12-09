// Assets/Scripts/Core/Math/SpringFloat.cs
// 总注释：通用 float 阻尼弹簧

using UnityEngine;

namespace LiangWu.GameFeel // 游戏手感相关工具
{
    [System.Serializable]
    public struct SpringFloat
    {
        [SerializeField] private float _value;
        [SerializeField] private float _velocity;
        [SerializeField] private float _target;

        public float Value => _value;
        public float Velocity => _velocity;
        public float Target => _target;

        public SpringFloat(float value)
        {
            _value = value;
            _velocity = 0f;
            _target = value;
        }

        public void Reset(float value)
        {
            _value = value;
            _velocity = 0f;
            _target = value;
        }

        public void SnapTo(float value)
        {
            _value = value;
            _target = value;
            _velocity = 0f;
        }

        public void SetTarget(float target)
        {
            _target = target;
        }

        public void AddVelocity(float deltaVelocity)
        {
            _velocity += deltaVelocity;
        }

        public void AddOffset(float delta)
        {
            _value += delta;
        }

        public bool CanSleep(float offsetEpsilon = 0.0001f, float velocityEpsilon = 0.001f)
        {
            return Mathf.Abs(_target - _value) <= offsetEpsilon && Mathf.Abs(_velocity) <= velocityEpsilon;
        }

        public float Step(float dt, float dampingRatio, float frequency)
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
                _velocity = 0f;
                return _value;
            }

            float d = dampingRatio;
            float w = frequency * Mathf.PI * 2f;
            float p = _value;
            float v = _velocity;
            float g = _target;
            float offset = p - g;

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

                float co2 = Mathf.Abs(denom) > 1e-5f ? (v - offset * r1) / denom : 0f;
                float co1 = offset - co2;

                p = co1 * e1 + co2 * e2 + g;
                v = co1 * e1 * r1 + co2 * e2 * r2;
            }

            _value = p;
            _velocity = v;
            return _value;
        }
    }
}
