// Assets/Scripts/Audio/AudioOneShotService.cs
// 总注释：通用一次性音效服务；负责在 AudioRoot 下生成临时 AudioSource，播放 one-shot 音效后自动销毁。

using UnityEngine;

public sealed class AudioOneShotService : MonoBehaviour
{
    private static AudioOneShotService _instance;

    private static AudioOneShotService Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindObjectOfType<AudioOneShotService>();
                if (_instance == null)
                {
                    GameObject go = new GameObject("AudioOneShotService");
                    _instance = go.AddComponent<AudioOneShotService>();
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
    }

    public static void Play2D(AudioClip clip, float volume = 1f, float pitch = 1f)
    {
        if (clip == null)
        {
            return;
        }

        Instance.InternalPlay(
            clip: clip,
            position: Vector3.zero,
            volume: volume,
            pitch: pitch,
            spatialBlend: 0f,
            minDistance: 1f,
            maxDistance: 20f
        );
    }

    public static void PlayRandom2D(AudioClip[] clips, float volume = 1f, float pitchMin = 0.96f, float pitchMax = 1.04f)
    {
        AudioClip clip = PickRandomClip(clips);
        if (clip == null)
        {
            return;
        }

        float pitch = Random.Range(pitchMin, pitchMax);
        Play2D(clip, volume, pitch);
    }

    public static void PlayAt(
        AudioClip clip,
        Vector3 position,
        float volume = 1f,
        float pitch = 1f,
        float spatialBlend = 1f,
        float minDistance = 1f,
        float maxDistance = 20f)
    {
        if (clip == null)
        {
            return;
        }

        Instance.InternalPlay(
            clip: clip,
            position: position,
            volume: volume,
            pitch: pitch,
            spatialBlend: spatialBlend,
            minDistance: minDistance,
            maxDistance: maxDistance
        );
    }

    public static void PlayRandomAt(
        AudioClip[] clips,
        Vector3 position,
        float volume = 1f,
        float pitchMin = 0.96f,
        float pitchMax = 1.04f,
        float spatialBlend = 1f,
        float minDistance = 1f,
        float maxDistance = 20f)
    {
        AudioClip clip = PickRandomClip(clips);
        if (clip == null)
        {
            return;
        }

        float pitch = Random.Range(pitchMin, pitchMax);

        PlayAt(
            clip: clip,
            position: position,
            volume: volume,
            pitch: pitch,
            spatialBlend: spatialBlend,
            minDistance: minDistance,
            maxDistance: maxDistance
        );
    }

    private static AudioClip PickRandomClip(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0)
        {
            return null;
        }

        int validCount = 0;
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] != null)
            {
                validCount++;
            }
        }

        if (validCount == 0)
        {
            return null;
        }

        int pick = Random.Range(0, validCount);
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] == null)
            {
                continue;
            }

            if (pick == 0)
            {
                return clips[i];
            }

            pick--;
        }

        return null;
    }

    private void InternalPlay(
        AudioClip clip,
        Vector3 position,
        float volume,
        float pitch,
        float spatialBlend,
        float minDistance,
        float maxDistance)
    {
        Transform parent = ResolveAudioRoot();

        GameObject go = new GameObject("SFX_" + clip.name);
        if (parent != null)
        {
            go.transform.SetParent(parent, false);
        }

        go.transform.position = position;

        AudioSource source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.clip = clip;
        source.volume = Mathf.Clamp01(volume);
        source.pitch = Mathf.Clamp(pitch, -3f, 3f);
        source.spatialBlend = Mathf.Clamp01(spatialBlend);
        source.minDistance = Mathf.Max(0.01f, minDistance);
        source.maxDistance = Mathf.Max(source.minDistance, maxDistance);
        source.rolloffMode = AudioRolloffMode.Linear;
        source.dopplerLevel = 0f;
        source.loop = false;

        source.Play();

        float life = clip.length / Mathf.Max(0.01f, Mathf.Abs(source.pitch));
        Destroy(go, life + 0.08f);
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