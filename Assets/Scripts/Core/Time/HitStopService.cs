// Assets/Scripts/Core/Time/HitStopService.cs
// 总注释：全局时间特效服务；统一处理 hit stop、慢动作，以及给 UI / 相机 / 表现层提供“受时间特效影响的 unscaled 时间”。

using System.Collections;
using UnityEngine;

namespace LiangWu.GameFeel
{
    [DefaultExecutionOrder(-1000)]
    public sealed class HitStopService : MonoBehaviour
    {
        private static HitStopService _instance;

        [Header("Default")]
        [SerializeField] private float defaultHitStopTimeScale = 0f;
        [SerializeField] private bool dontDestroyOnLoad = true;
        [SerializeField] private bool restoreFixedDeltaTime = true;

        private float _hitStopRemaining;
        private float _activeHitStopScale = 1f;
        private int _activeHitStopPriority;

        private float _slowMoRemaining;
        private float _slowMoTargetScale = 1f;
        private float _slowMoRestoreDuration = 0.18f;
        private float _slowMoRestoreElapsed;
        private bool _slowMoRecovering;
        private int _slowMoPriority;

        private float _baseFixedDeltaTime;
        private float _presentationTime;
        private float _appliedScale = 1f;

        public static bool IsActive => _instance != null && _instance._hitStopRemaining > 0f;
        public static float Remaining => _instance != null ? _instance._hitStopRemaining : 0f;
        public static bool IsSlowMotionActive => _instance != null && (_instance._slowMoRemaining > 0f || _instance._slowMoRecovering);
        public static float CurrentPresentationScale => Instance.GetEffectiveScale();
        public static float PresentationDeltaTime => Time.unscaledDeltaTime * CurrentPresentationScale;
        public static float PresentationTime => Instance._presentationTime;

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
            _presentationTime = 0f;
            _appliedScale = Mathf.Clamp01(Time.timeScale);

            if (dontDestroyOnLoad)
            {
                DontDestroyOnLoad(gameObject);
            }
        }

        private void Update()
        {
            float unscaledDt = Time.unscaledDeltaTime;

            TickHitStop(unscaledDt);
            TickSlowMotion(unscaledDt);

            float effectiveScale = GetEffectiveScale();
            ApplyTimeScale(effectiveScale);
            _presentationTime += unscaledDt * effectiveScale;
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
            float requestedScale = timeScale >= 0f ? Mathf.Clamp01(timeScale) : Mathf.Clamp01(inst.defaultHitStopTimeScale);

            bool shouldOverride = priority > inst._activeHitStopPriority;
            bool shouldExtend = Mathf.Approximately(priority, inst._activeHitStopPriority) && duration > inst._hitStopRemaining;
            bool shouldIntensify = Mathf.Approximately(priority, inst._activeHitStopPriority) && requestedScale < inst._activeHitStopScale;

            if (!IsActive || shouldOverride || shouldExtend || shouldIntensify)
            {
                inst._hitStopRemaining = Mathf.Max(inst._hitStopRemaining, duration);
                inst._activeHitStopScale = requestedScale;
                inst._activeHitStopPriority = priority;
            }
        }

        public static void RequestSlowMotion(float duration, float timeScale, float restoreDuration = 0.18f, int priority = 0)
        {
            if (duration <= 0f)
            {
                return;
            }

            HitStopService inst = Instance;
            float requestedScale = Mathf.Clamp01(timeScale);
            if (requestedScale >= 0.999f)
            {
                return;
            }

            bool hasSlowMo = inst._slowMoRemaining > 0f || inst._slowMoRecovering;
            bool shouldOverride = priority > inst._slowMoPriority;
            bool shouldExtend = Mathf.Approximately(priority, inst._slowMoPriority) && duration > inst._slowMoRemaining;
            bool shouldIntensify = Mathf.Approximately(priority, inst._slowMoPriority) && requestedScale < inst._slowMoTargetScale;

            if (!hasSlowMo || shouldOverride || shouldExtend || shouldIntensify)
            {
                inst._slowMoRemaining = Mathf.Max(inst._slowMoRemaining, duration);
                inst._slowMoTargetScale = requestedScale;
                inst._slowMoRestoreDuration = Mathf.Max(0.0001f, restoreDuration);
                inst._slowMoRestoreElapsed = 0f;
                inst._slowMoRecovering = false;
                inst._slowMoPriority = priority;
            }
        }

        public static void CancelSlowMotion()
        {
            if (_instance == null)
            {
                return;
            }

            _instance._slowMoRemaining = 0f;
            _instance._slowMoTargetScale = 1f;
            _instance._slowMoRestoreElapsed = 0f;
            _instance._slowMoRecovering = false;
            _instance._slowMoPriority = 0;
        }

        public static void Cancel()
        {
            if (_instance == null)
            {
                return;
            }

            _instance._hitStopRemaining = 0f;
            _instance._activeHitStopPriority = 0;
            _instance._activeHitStopScale = 1f;
            CancelSlowMotion();
            _instance.RestoreTimeScale();
        }

        public static float GetDeltaTime(bool useUnscaledTime)
        {
            return useUnscaledTime ? PresentationDeltaTime : Time.deltaTime;
        }

        public static float GetTime(bool useUnscaledTime)
        {
            return useUnscaledTime ? PresentationTime : Time.time;
        }

        public static IEnumerator WaitForPresentationSeconds(float seconds)
        {
            if (seconds <= 0f)
            {
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < seconds)
            {
                elapsed += PresentationDeltaTime;
                yield return null;
            }
        }

        private void TickHitStop(float unscaledDt)
        {
            if (_hitStopRemaining <= 0f)
            {
                _hitStopRemaining = 0f;
                _activeHitStopScale = 1f;
                _activeHitStopPriority = 0;
                return;
            }

            _hitStopRemaining -= unscaledDt;
            if (_hitStopRemaining <= 0f)
            {
                _hitStopRemaining = 0f;
                _activeHitStopScale = 1f;
                _activeHitStopPriority = 0;
            }
        }

        private void TickSlowMotion(float unscaledDt)
        {
            if (_slowMoRemaining > 0f)
            {
                _slowMoRemaining -= unscaledDt;
                if (_slowMoRemaining <= 0f)
                {
                    _slowMoRemaining = 0f;
                    _slowMoRecovering = true;
                    _slowMoRestoreElapsed = 0f;
                }
                return;
            }

            if (_slowMoRecovering)
            {
                _slowMoRestoreElapsed += unscaledDt;
                if (_slowMoRestoreElapsed >= _slowMoRestoreDuration)
                {
                    _slowMoRecovering = false;
                    _slowMoTargetScale = 1f;
                    _slowMoRestoreElapsed = 0f;
                    _slowMoPriority = 0;
                }
            }
        }

        private float GetEffectiveScale()
        {
            float hitScale = _hitStopRemaining > 0f ? Mathf.Clamp01(_activeHitStopScale) : 1f;

            float slowScale = 1f;
            if (_slowMoRemaining > 0f)
            {
                slowScale = Mathf.Clamp01(_slowMoTargetScale);
            }
            else if (_slowMoRecovering)
            {
                float t = Mathf.Clamp01(_slowMoRestoreElapsed / Mathf.Max(0.0001f, _slowMoRestoreDuration));
                t = 1f - Mathf.Pow(1f - t, 3f);
                slowScale = Mathf.LerpUnclamped(_slowMoTargetScale, 1f, t);
            }

            return Mathf.Clamp01(Mathf.Min(hitScale, slowScale));
        }

        private void ApplyTimeScale(float value)
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Abs(_appliedScale - value) <= 0.0001f)
            {
                return;
            }

            Time.timeScale = value;
            if (restoreFixedDeltaTime)
            {
                Time.fixedDeltaTime = _baseFixedDeltaTime * Mathf.Max(0.0001f, value);
            }

            _appliedScale = value;
        }

        private void RestoreTimeScale()
        {
            Time.timeScale = 1f;
            if (restoreFixedDeltaTime)
            {
                Time.fixedDeltaTime = _baseFixedDeltaTime;
            }
            _appliedScale = 1f;
        }
    }
}
