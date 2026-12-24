using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Plays procedural AnimClips on a CharacterInstance with smooth crossfades,
/// additive hit-reaction overlays and a breathing overlay whose rate/amp is
/// driven by stamina (tired fighters breathe deeper and faster).
/// </summary>
public class PoseEngine
{
    private readonly CharacterInstance _c;
    private AnimClip _clip;
    private float _time;
    private float _speed = 1f;
    private float _fade;
    private float _fadeDur = 0.15f;
    private readonly PoseData _from = new PoseData();
    private readonly PoseData _clipPose = new PoseData();
    private readonly PoseData _current = new PoseData();
    private bool _hasPose;
    private readonly HashSet<string> _keys = new HashSet<string>();

    // additive reaction overlay
    private PoseData _reaction;
    private float _reactionWeight;
    private float _reactionDecay; // per second

    // breathing overlay
    public bool BreathEnabled = true;
    public float BreathRate = 1.6f;   // cycles per second
    public float BreathAmp = 0.6f;    // 0..1 (tired = bigger)
    private float _breathPhase;

    public bool Enabled = true;
    public float TimeNorm => _clip != null && _clip.Duration > 0f ? Mathf.Clamp01(_time / _clip.Duration) : 1f;
    public string CurrentClipName => _clip != null ? _clip.Name : null;
    public bool Finished => _clip != null && !_clip.Loop && _time >= _clip.Duration;

    public PoseEngine(CharacterInstance c)
    {
        _c = c;
    }

    public void Play(AnimClip clip, float fade = 0.15f, float speed = 1f)
    {
        if (clip == null) return;
        if (_clip == clip && _time < _clip.Duration) { _speed = speed; return; }
        if (_hasPose) _from.CopyFrom(_current);
        _clip = clip;
        _time = 0f;
        _speed = speed;
        _fade = 0f;
        _fadeDur = Mathf.Max(0.001f, fade);
        Evaluate(0f, _current);
        _hasPose = true;
    }

    public void Play(string clipName, float fade = 0.15f, float speed = 1f)
    {
        Play(PoseLibrary.Get(clipName), fade, speed);
    }

    public void SetSpeed(float speed) { _speed = speed; }

    public void AddReaction(PoseData reaction, float weight, float decayPerSec)
    {
        _reaction = reaction;
        _reactionWeight = weight;
        _reactionDecay = decayPerSec;
    }

    public void Stop()
    {
        _clip = null;
    }

    public void Update(float dt)
    {
        if (!Enabled || _c == null) return;
        if (_clip != null)
        {
            _time += dt * _speed;
            if (_time >= _clip.Duration)
            {
                if (_clip.Loop) _time %= _clip.Duration;
                else _time = _clip.Duration;
            }
            Evaluate(_time, _clipPose);
            if (_fade < _fadeDur)
            {
                _fade += dt;
                float u = _fade / _fadeDur;
                BlendInto(_current, _from, _clipPose, u * u * (3f - 2f * u));
            }
            else
            {
                _current.CopyFrom(_clipPose);
            }
            _hasPose = true;
        }

        if (_reaction != null && _reactionWeight > 0.001f)
        {
            _keys.Clear();
            foreach (var k in _reaction.Bones.Keys) _keys.Add(k);
            foreach (var bone in _keys)
            {
                Quaternion rq = Quaternion.Slerp(Quaternion.identity, _reaction.Get(bone), _reactionWeight);
                _current.Bones[bone] = _current.Get(bone) * rq;
            }
            _reactionWeight = Mathf.Max(0f, _reactionWeight - dt * _reactionDecay);
        }

        if (BreathEnabled)
        {
            _breathPhase += dt * BreathRate * Mathf.PI * 2f;
            float b = Mathf.Sin(_breathPhase) * BreathAmp;
            if (Mathf.Abs(b) > 0.001f)
            {
                Quaternion chest = Quaternion.Euler(b * 2.2f, 0f, 0f);
                _current.Bones["chest"] = _current.Get("chest") * chest;
                _current.Bones["head"] = _current.Get("head") * Quaternion.Euler(b * 0.8f, 0f, 0f);
            }
        }

        Apply();
    }

    private void Apply()
    {
        Transform rootBone = _c.Bone("root");
        if (rootBone != null)
        {
            Vector3 rest = _c.RestLocalPos["root"];
            rootBone.localPosition = rest + _current.RootPos;
            rootBone.localRotation = _current.RootRot;
        }
        foreach (var kv in _c.Bones)
        {
            if (kv.Key == "root") continue;
            kv.Value.localRotation = _current.Get(kv.Key);
        }
    }

    private void Evaluate(float t, PoseData dst)
    {
        if (_clip == null || _clip.Keys.Count == 0) { dst.CopyFrom(_current); return; }
        var keys = _clip.Keys;
        if (t <= keys[0].Time) { dst.CopyFrom(keys[0].Pose); return; }
        int last = keys.Count - 1;
        if (t >= keys[last].Time) { dst.CopyFrom(keys[last].Pose); return; }
        for (int i = 0; i < last; i++)
        {
            float t0 = keys[i].Time, t1 = keys[i + 1].Time;
            if (t >= t0 && t <= t1)
            {
                float u = (t - t0) / Mathf.Max(0.0001f, t1 - t0);
                u = u * u * (3f - 2f * u);
                BlendInto(dst, keys[i].Pose, keys[i + 1].Pose, u);
                return;
            }
        }
        dst.CopyFrom(keys[last].Pose);
    }

    private static void BlendInto(PoseData dst, PoseData a, PoseData b, float u)
    {
        dst.Bones.Clear();
        foreach (var kv in a.Bones)
        {
            Quaternion qa = kv.Value;
            Quaternion qb = b.Get(kv.Key);
            dst.Bones[kv.Key] = Quaternion.Slerp(qa, qb, u);
        }
        foreach (var kv in b.Bones)
        {
            if (dst.Bones.ContainsKey(kv.Key)) continue;
            dst.Bones[kv.Key] = Quaternion.Slerp(Quaternion.identity, kv.Value, u);
        }
        dst.RootPos = Vector3.Lerp(a.RootPos, b.RootPos, u);
        dst.RootRot = Quaternion.Slerp(a.RootRot, b.RootRot, u);
    }
}
