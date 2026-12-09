// Assets/Scripts/Presentation/Camera/CameraShakeService.cs
// 总注释：全局相机抖动服务；集中收集抖动请求，统一在 LateUpdate 中对目标相机做局部偏移。
// 按 基准位置 + 抖动偏移 叠加，每帧先回收自己上帧的偏移，再叠加本帧新偏移，尽量避免和相机跟随脚本打架。

using System.Collections.Generic;
using UnityEngine;

namespace LiangWu.GameFeel
{
    [DefaultExecutionOrder(900)]
    public sealed class CameraShakeService : MonoBehaviour
    {
        private sealed class ShakeInstance
        {
            public float amplitude;
            public float frequency;
            public float duration;
            public float elapsed;
            public Vector3 axis;
            public float seedX;
            public float seedY;
            public float seedZ;
        }

        private static CameraShakeService _instance;

        [SerializeField] private Transform shakeTarget;
        [SerializeField] private bool dontDestroyOnLoad = true;
        [SerializeField] private bool useUnscaledTime = true;
        [SerializeField] private float globalAmplitudeMultiplier = 1f;
        [SerializeField] private float globalFrequencyMultiplier = 1f;
        [SerializeField] private float positionalClamp = 2f;

        private readonly List<ShakeInstance> _shakes = new List<ShakeInstance>(16);
        private Vector3 _appliedOffset;

        private static CameraShakeService Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindObjectOfType<CameraShakeService>();
                    if (_instance == null)
                    {
                        GameObject go = new GameObject("CameraShakeService");
                        _instance = go.AddComponent<CameraShakeService>();
                    }
                }
                return _instance;
            }
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            TryResolveShakeTarget();

            if (dontDestroyOnLoad)
            {
                DontDestroyOnLoad(gameObject);
            }
        }

        private void LateUpdate()
        {
            TryResolveShakeTarget();
            if (shakeTarget == null)
            {
                return;
            }

            // 先回收上帧由本组件施加的偏移，得到当前逻辑/跟随脚本算完后的基准位置。
            shakeTarget.localPosition -= _appliedOffset;
            _appliedOffset = Vector3.zero;

            float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            float time = useUnscaledTime ? Time.unscaledTime : Time.time;

            Vector3 totalOffset = Vector3.zero;

            for (int i = _shakes.Count - 1; i >= 0; i--)
            {
                ShakeInstance s = _shakes[i];
                s.elapsed += dt;
                if (s.elapsed >= s.duration)
                {
                    _shakes.RemoveAt(i);
                    continue;
                }

                float normalized = Mathf.Clamp01(s.elapsed / Mathf.Max(0.0001f, s.duration));
                float envelope = 1f - normalized;
                float frequency = s.frequency * globalFrequencyMultiplier;
                float amplitude = s.amplitude * globalAmplitudeMultiplier * envelope;
                float sampleTime = time * frequency;

                float nx = (Mathf.PerlinNoise(s.seedX, sampleTime) - 0.5f) * 2f;
                float ny = (Mathf.PerlinNoise(s.seedY, sampleTime) - 0.5f) * 2f;
                float nz = (Mathf.PerlinNoise(s.seedZ, sampleTime) - 0.5f) * 2f;
                Vector3 noise = new Vector3(nx, ny, nz);

                totalOffset += Vector3.Scale(noise, s.axis.normalized) * amplitude;
            }

            totalOffset = Vector3.ClampMagnitude(totalOffset, positionalClamp);
            shakeTarget.localPosition += totalOffset;
            _appliedOffset = totalOffset;
        }

        private void OnDisable()
        {
            ResetOffsetImmediate();
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                ResetOffsetImmediate();
                _instance = null;
            }
        }

        public static void SetShakeTarget(Transform target)
        {
            if (target == null)
            {
                return;
            }

            CameraShakeService inst = Instance;
            inst.ResetOffsetImmediate();
            inst.shakeTarget = target;
        }

        public static void RequestShake(float amplitude, float frequency, float duration)
        {
            RequestShake(amplitude, frequency, duration, Vector3.one);
        }

        public static void RequestShake(float amplitude, float frequency, float duration, Vector3 axisMask)
        {
            if (amplitude <= 0f || frequency <= 0f || duration <= 0f)
            {
                return;
            }

            CameraShakeService inst = Instance;
            inst._shakes.Add(new ShakeInstance
            {
                amplitude = amplitude,
                frequency = frequency,
                duration = duration,
                elapsed = 0f,
                axis = new Vector3(
                    Mathf.Abs(axisMask.x) < 0.0001f ? 0f : axisMask.x,
                    Mathf.Abs(axisMask.y) < 0.0001f ? 0f : axisMask.y,
                    Mathf.Abs(axisMask.z) < 0.0001f ? 0f : axisMask.z),
                seedX = Random.value * 1000f + 11.31f,
                seedY = Random.value * 1000f + 37.17f,
                seedZ = Random.value * 1000f + 73.49f,
            });
        }

        public static void ClearAll()
        {
            if (_instance == null)
            {
                return;
            }

            _instance._shakes.Clear();
            _instance.ResetOffsetImmediate();
        }

        private void TryResolveShakeTarget()
        {
            if (shakeTarget != null)
            {
                return;
            }

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                shakeTarget = mainCam.transform;
            }
        }

        private void ResetOffsetImmediate()
        {
            if (shakeTarget != null)
            {
                shakeTarget.localPosition -= _appliedOffset;
            }
            _appliedOffset = Vector3.zero;
        }
    }
}
