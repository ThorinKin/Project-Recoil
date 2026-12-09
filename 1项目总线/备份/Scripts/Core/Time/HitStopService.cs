// Assets/Scripts/Core/Time/HitStopService.cs
// 总注释：全局短暂停顿服务；

using UnityEngine;

namespace LiangWu.GameFeel
{
    [DefaultExecutionOrder(-1000)]
    public sealed class HitStopService : MonoBehaviour
    {
        private static HitStopService _instance;

        [SerializeField] private float defaultTimeScale = 0f;
        [SerializeField] private bool dontDestroyOnLoad = true;
        [SerializeField] private bool restoreFixedDeltaTime = true;

        private float _remaining;
        private float _activeTimeScale = 1f;
        private int _activePriority;
        private bool _applied;
        private float _baseFixedDeltaTime;

        public static bool IsActive => _instance != null && _instance._remaining > 0f;
        public static float Remaining => _instance != null ? _instance._remaining : 0f;

        private static HitStopService Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindObjectOfType<HitStopService>();
                    if (_instance == null)
                    {
                        GameObject go = new GameObject("HitStopService");
                        _instance = go.AddComponent<HitStopService>();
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
            _baseFixedDeltaTime = Time.fixedDeltaTime;

            if (dontDestroyOnLoad)
            {
                DontDestroyOnLoad(gameObject);
            }
        }

        private void Update()
        {
            if (_remaining <= 0f)
            {
                if (_applied)
                {
                    RestoreTimeScale();
                }
                return;
            }

            if (!_applied)
            {
                ApplyTimeScale(_activeTimeScale);
            }

            _remaining -= Time.unscaledDeltaTime;
            if (_remaining <= 0f)
            {
                _remaining = 0f;
                RestoreTimeScale();
            }
        }

        private void OnDisable()
        {
            if (_instance == this)
            {
                RestoreTimeScale();
            }
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                RestoreTimeScale();
                _instance = null;
            }
        }

        public static void Request(float duration, float timeScale = -1f, int priority = 0)
        {
            if (duration <= 0f)
            {
                return;
            }

            HitStopService inst = Instance;
            float requestedScale = timeScale >= 0f ? Mathf.Clamp01(timeScale) : Mathf.Clamp01(inst.defaultTimeScale);

            bool shouldOverride = priority > inst._activePriority;
            bool shouldExtend = Mathf.Approximately(priority, inst._activePriority) && duration > inst._remaining;
            bool shouldIntensify = Mathf.Approximately(priority, inst._activePriority) && requestedScale < inst._activeTimeScale;

            if (!IsActive || shouldOverride || shouldExtend || shouldIntensify)
            {
                inst._remaining = Mathf.Max(inst._remaining, duration);
                inst._activeTimeScale = requestedScale;
                inst._activePriority = priority;
                inst.ApplyTimeScale(inst._activeTimeScale);
            }
        }

        public static void Cancel()
        {
            if (_instance == null)
            {
                return;
            }

            _instance._remaining = 0f;
            _instance._activePriority = 0;
            _instance._activeTimeScale = 1f;
            _instance.RestoreTimeScale();
        }

        private void ApplyTimeScale(float value)
        {
            Time.timeScale = value;
            if (restoreFixedDeltaTime)
            {
                Time.fixedDeltaTime = _baseFixedDeltaTime * Mathf.Max(0.0001f, value);
            }
            _applied = true;
        }

        private void RestoreTimeScale()
        {
            Time.timeScale = 1f;
            if (restoreFixedDeltaTime)
            {
                Time.fixedDeltaTime = _baseFixedDeltaTime;
            }
            _applied = false;
            _activePriority = 0;
            _activeTimeScale = 1f;
        }
    }
}
