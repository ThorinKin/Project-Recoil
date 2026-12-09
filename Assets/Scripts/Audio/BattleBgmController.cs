// Assets/Scripts/Audio/BattleBgmController.cs
// 总注释：挂GameManager。战斗 BGM 控制器；监听主流程进入/退出战斗，自动淡入淡出循环播放战斗 BGM。

using UnityEngine;

public sealed class BattleBgmController : MonoBehaviour
{
    [Header("BGM")]
    [SerializeField] private AudioClip battleLoopClip;
    [SerializeField] private float battleVolume = 0.5f;
    [SerializeField] private float battlePitch = 1f;
    [SerializeField] private float fadeInDuration = 0.65f;
    [SerializeField] private float fadeOutDuration = 0.45f;
    [SerializeField] private bool playOnRunStarted = true;
    [SerializeField] private bool stopOnRunEnded = true;

    [Header("Source")]
    [SerializeField] private bool createSourceUnderAudioRoot = true;
    [SerializeField] private AudioSource sourceOverride;

    [Header("Debug")]
    [SerializeField] private bool logTransitions = false;

    private AudioSource _source;
    private float _currentVolume;
    private float _targetVolume;
    private bool _wantsPlay;

    private void Awake()
    {
        EnsureSource();
        ApplySourceClip();
        SetVolumeImmediate(0f);
    }

    private void OnEnable()
    {
        GameSignals.OnRunStarted += HandleRunStarted;
        GameSignals.OnRunEnded += HandleRunEnded;
        SyncWithGameStateImmediate();
    }

    private void OnDisable()
    {
        GameSignals.OnRunStarted -= HandleRunStarted;
        GameSignals.OnRunEnded -= HandleRunEnded;

        if (_source != null)
        {
            _source.Stop();
        }

        _wantsPlay = false;
        _targetVolume = 0f;
        _currentVolume = 0f;
    }

    private void Update()
    {
        EnsureSource();
        ApplySourceClip();

        if (_source == null)
        {
            return;
        }

        if (_wantsPlay && battleLoopClip != null && !_source.isPlaying)
        {
            _source.Play();
        }

        float dt = Time.unscaledDeltaTime;
        float duration = _targetVolume > _currentVolume ? fadeInDuration : fadeOutDuration;
        float speed = duration > 0.0001f ? 1f / duration : 999f;
        _currentVolume = Mathf.MoveTowards(_currentVolume, _targetVolume, dt * speed * Mathf.Max(_targetVolume, battleVolume, 0.0001f));
        _source.volume = Mathf.Max(0f, _currentVolume);

        if (!_wantsPlay && _currentVolume <= 0.0001f && _source.isPlaying)
        {
            _source.Stop();
        }
    }

    public void PlayBattleLoop()
    {
        EnsureSource();
        ApplySourceClip();

        if (_source == null || battleLoopClip == null)
        {
            return;
        }

        _wantsPlay = true;
        _targetVolume = Mathf.Max(0f, battleVolume);

        if (logTransitions)
        {
            Debug.Log("[BattleBgmController] PlayBattleLoop");
        }
    }

    public void StopBattleLoop(bool immediate = false)
    {
        _wantsPlay = false;
        _targetVolume = 0f;

        if (immediate)
        {
            SetVolumeImmediate(0f);
            if (_source != null)
            {
                _source.Stop();
            }
        }

        if (logTransitions)
        {
            Debug.Log("[BattleBgmController] StopBattleLoop immediate=" + immediate);
        }
    }

    private void HandleRunStarted()
    {
        if (!playOnRunStarted)
        {
            return;
        }

        PlayBattleLoop();
    }

    private void HandleRunEnded()
    {
        if (!stopOnRunEnded)
        {
            return;
        }

        StopBattleLoop(false);
    }

    private void SyncWithGameStateImmediate()
    {
        if (GameManager.Instance == null)
        {
            StopBattleLoop(true);
            return;
        }

        bool inBattle = GameManager.Instance.State == GameManager.FlowState.InRun
            || GameManager.Instance.State == GameManager.FlowState.TransitionIn;

        if (inBattle)
        {
            EnsureSource();
            ApplySourceClip();
            _wantsPlay = battleLoopClip != null;
            _targetVolume = Mathf.Max(0f, battleVolume);
            _currentVolume = _targetVolume;

            if (_source != null)
            {
                _source.volume = _currentVolume;
                if (_wantsPlay && !_source.isPlaying)
                {
                    _source.Play();
                }
            }
        }
        else
        {
            StopBattleLoop(true);
        }
    }

    private void EnsureSource()
    {
        if (_source != null)
        {
            return;
        }

        if (sourceOverride != null)
        {
            _source = sourceOverride;
            ConfigureSource(_source);
            return;
        }

        if (!createSourceUnderAudioRoot)
        {
            _source = GetComponent<AudioSource>();
            if (_source == null)
            {
                _source = gameObject.AddComponent<AudioSource>();
            }

            ConfigureSource(_source);
            return;
        }

        Transform parent = ResolveAudioRoot();
        if (parent == null)
        {
            _source = GetComponent<AudioSource>();
            if (_source == null)
            {
                _source = gameObject.AddComponent<AudioSource>();
            }

            ConfigureSource(_source);
            return;
        }

        Transform child = parent.Find("BattleBgmAudio");
        if (child == null)
        {
            GameObject go = new GameObject("BattleBgmAudio");
            go.transform.SetParent(parent, false);
            child = go.transform;
        }

        _source = child.GetComponent<AudioSource>();
        if (_source == null)
        {
            _source = child.gameObject.AddComponent<AudioSource>();
        }

        ConfigureSource(_source);
    }

    private void ConfigureSource(AudioSource audioSource)
    {
        if (audioSource == null)
        {
            return;
        }

        audioSource.playOnAwake = false;
        audioSource.loop = true;
        audioSource.spatialBlend = 0f;
        audioSource.dopplerLevel = 0f;
        audioSource.rolloffMode = AudioRolloffMode.Linear;
        audioSource.pitch = Mathf.Clamp(battlePitch, -3f, 3f);
        audioSource.volume = Mathf.Max(0f, _currentVolume);
        audioSource.clip = battleLoopClip;
    }

    private void ApplySourceClip()
    {
        if (_source == null)
        {
            return;
        }

        if (_source.clip != battleLoopClip)
        {
            bool wasPlaying = _source.isPlaying;
            _source.Stop();
            _source.clip = battleLoopClip;
            if (wasPlaying && _wantsPlay && battleLoopClip != null)
            {
                _source.Play();
            }
        }

        _source.pitch = Mathf.Clamp(battlePitch, -3f, 3f);
    }

    private void SetVolumeImmediate(float value)
    {
        _currentVolume = Mathf.Max(0f, value);
        _targetVolume = _currentVolume;

        if (_source != null)
        {
            _source.volume = _currentVolume;
        }
    }

    private Transform ResolveAudioRoot()
    {
        if (GameManager.Instance != null
            && GameManager.Instance.Refs != null
            && GameManager.Instance.Refs.audioRoot != null)
        {
            return GameManager.Instance.Refs.audioRoot;
        }

        return null;
    }
}
