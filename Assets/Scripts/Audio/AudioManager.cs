using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Procedural audio playback: one-shot pool for punches/swings/voice,
/// dedicated looping sources for crowd, music and per-fighter breathing.
/// </summary>
public class AudioManager : MonoBehaviour
{
    private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
    private AudioSource[] _pool;
    private int _poolIdx;
    private AudioSource _crowd;
    private AudioSource _music;
    private AudioSource _countVoice;
    private AudioSource _breathP1;
    private AudioSource _breathP2;
    private string _crowdName = "";
    private string _musicName = "";

    public void Init()
    {
        var root = new GameObject("AudioRoot");
        root.transform.SetParent(transform, false);

        _pool = new AudioSource[18];
        for (int i = 0; i < _pool.Length; i++)
        {
            var go = new GameObject("pool_" + i);
            go.transform.SetParent(root.transform, false);
            _pool[i] = go.AddComponent<AudioSource>();
            _pool[i].playOnAwake = false;
            _pool[i].spatialBlend = 0f;
        }
        _crowd = MakeSource(root.transform, "crowd");
        _music = MakeSource(root.transform, "music");
        _countVoice = MakeSource(root.transform, "countVoice");
        _breathP1 = MakeSource(root.transform, "breath1");
        _breathP2 = MakeSource(root.transform, "breath2");
        foreach (var s in new[] { _crowd, _music, _breathP1, _breathP2 })
        {
            s.loop = true;
            s.playOnAwake = false;
        }
        _breathP1.clip = Load("breath_loop");
        _breathP2.clip = Load("breath_loop");
    }

    private AudioSource MakeSource(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var s = go.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        return s;
    }

    public AudioClip Load(string name)
    {
        if (_clips.TryGetValue(name, out AudioClip c)) return c;
        c = Resources.Load<AudioClip>("Audio/" + name);
        if (c == null) Debug.LogWarning("Audio missing: " + name);
        _clips[name] = c;
        return c;
    }

    public void PlayOneShot(string name, float volume = 1f, float pitch = 1f)
    {
        AudioClip c = Load(name);
        if (c == null) return;
        var s = _pool[_poolIdx];
        _poolIdx = (_poolIdx + 1) % _pool.Length;
        s.clip = c;
        s.volume = volume;
        s.pitch = pitch * Random.Range(0.96f, 1.05f);
        s.Play();
    }

    public void PlayHit(string kind, float power01)
    {
        // kind: body / head / power / block
        int v = Random.Range(1, 4);
        string folder = kind == "power" ? "hit_power_" : kind == "head" ? "hit_head_" : kind == "block" ? "block_" : "hit_body_";
        if (kind == "block") v = Random.Range(1, 3);
        PlayOneShot(folder + v, 0.75f + power01 * 0.4f);
    }

    public void PlaySwing(float power01)
    {
        PlayOneShot("swing_" + Random.Range(1, 4), 0.45f + power01 * 0.5f);
    }

    public void PlayGrunt()
    {
        PlayOneShot("grunt_" + Random.Range(1, 4), 0.7f);
    }

    public void PlayGasp(bool tired)
    {
        PlayOneShot(tired ? "gasp_3" : "gasp_" + Random.Range(1, 3), tired ? 0.95f : 0.7f);
    }

    public void PlayCountVoice(int n)
    {
        AudioClip c = Load("count_" + Mathf.Clamp(n, 1, 10));
        if (c == null) return;
        _countVoice.clip = c;
        _countVoice.volume = 1f;
        _countVoice.pitch = Random.Range(0.98f, 1.03f);
        _countVoice.Play();
    }

    public void SetCrowd(string clipName, float volume)
    {
        if (_crowdName != clipName)
        {
            _crowdName = clipName;
            _crowd.clip = Load(clipName);
            _crowd.volume = volume;
            if (_crowd.clip != null && !_crowd.isPlaying) _crowd.Play();
        }
        _crowd.volume = volume;
    }

    public void CrowdExcitement(float level)
    {
        // level 0..1 spikes gain briefly via pitch/volume bumpers handled by caller timing
        _crowd.volume = Mathf.Clamp(_crowd.volume + level * 0.12f, 0f, 0.95f);
    }

    public void PlayCrowdGasp() { PlayOneShot("crowd_gasp", 0.9f); }
    public void PlayCrowdCheer() { PlayOneShot("crowd_cheer", 0.95f); }

    public void SetMusic(string clipName, float volume)
    {
        if (_musicName != clipName)
        {
            _musicName = clipName;
            _music.clip = Load(clipName);
            _music.volume = volume;
            if (_music.clip != null && !_music.isPlaying) _music.Play();
        }
        _music.volume = volume;
    }

    public void StopMusic()
    {
        _musicName = "";
        _music.Stop();
    }

    public void StopCrowd()
    {
        _crowdName = "";
        _crowd.Stop();
    }

    /// Breathing audibility by exhaustion: slot 0 = player side, 1 = enemy.
    public void SetBreathing(int slot, float tired01, bool active)
    {
        AudioSource s = slot == 0 ? _breathP1 : _breathP2;
        if (!active)
        {
            s.volume = 0f;
            if (s.isPlaying) s.Stop();
            return;
        }
        if (!s.isPlaying) s.Play();
        s.volume = Mathf.Clamp01((tired01 - 0.35f) * 1.6f) * 0.55f;
        s.pitch = 0.85f + tired01 * 0.45f;
    }

    public void PlayBell(bool final)
    {
        PlayOneShot(final ? "bell_final" : "bell", 1f);
    }
}
