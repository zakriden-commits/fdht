using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Procedural animation library. Every clip is a set of keyframed bone
/// rotations (local Euler degrees, identity = rest pose) plus root offset.
/// Model faces +Z locally. Pitch forward for arms/legs = negative X,
/// elbow flex = negative X, knee flex = positive X, head nod = positive X.
/// </summary>
public class PoseData
{
    public Dictionary<string, Quaternion> Bones = new Dictionary<string, Quaternion>();
    public Vector3 RootPos = Vector3.zero;
    public Quaternion RootRot = Quaternion.identity;

    public PoseData Clone()
    {
        var p = new PoseData();
        p.CopyFrom(this);
        return p;
    }

    public void CopyFrom(PoseData o)
    {
        Bones.Clear();
        foreach (var kv in o.Bones) Bones[kv.Key] = kv.Value;
        RootPos = o.RootPos;
        RootRot = o.RootRot;
    }

    public Quaternion Get(string bone)
    {
        return Bones.TryGetValue(bone, out Quaternion q) ? q : Quaternion.identity;
    }
}

public class PoseBuilder
{
    public Dictionary<string, Quaternion> B = new Dictionary<string, Quaternion>();
    public Vector3 RootPos = Vector3.zero;
    public Quaternion RootRot = Quaternion.identity;

    public PoseBuilder S(string bone, float x, float y, float z)
    {
        B[bone] = Quaternion.Euler(x, y, z);
        return this;
    }

    public PoseBuilder Root(float x, float y, float z)
    {
        RootPos = new Vector3(x, y, z);
        return this;
    }

    public PoseBuilder RootRotE(float x, float y, float z)
    {
        RootRot = Quaternion.Euler(x, y, z);
        return this;
    }

    public PoseBuilder Merge(PoseBuilder o)
    {
        foreach (var kv in o.B) B[kv.Key] = kv.Value;
        RootPos = o.RootPos;
        RootRot = o.RootRot;
        return this;
    }

    public PoseBuilder Clone()
    {
        var b = new PoseBuilder();
        foreach (var kv in B) b.B[kv.Key] = kv.Value;
        b.RootPos = RootPos;
        b.RootRot = RootRot;
        return b;
    }

    public PoseData Build()
    {
        var p = new PoseData();
        foreach (var kv in B) p.Bones[kv.Key] = kv.Value;
        p.RootPos = RootPos;
        p.RootRot = RootRot;
        return p;
    }
}

public class AnimClip
{
    public string Name;
    public float Duration;
    public bool Loop;
    public List<Key> Keys = new List<Key>();

    public class Key
    {
        public float Time;
        public PoseData Pose;
    }
}

public static class PoseLibrary
{
    public static readonly Dictionary<string, AnimClip> Clips = BuildAll();

    private static AnimClip Clip(string name, float dur, bool loop, params (float, PoseBuilder)[] keys)
    {
        var c = new AnimClip { Name = name, Duration = dur, Loop = loop };
        foreach (var (t, p) in keys) c.Keys.Add(new AnimClip.Key { Time = t, Pose = p.Build() });
        return c;
    }

    /// Orthodox boxing guard stance (built fresh so clips can modify it).
    public static PoseBuilder Guard()
    {
        var b = new PoseBuilder();
        // legs: lead (L) foot forward, trail (R) back
        b.S("hipL", -16, 0, -4).S("kneeL", 22, 0, 0).S("ankleL", -6, 0, 0).S("toeL", 0, 0, 0);
        b.S("hipR", 14, 0, 5).S("kneeR", 12, 0, 0).S("ankleR", -14, 18, 0).S("toeR", -18, 0, 0);
        // arms: lead jab hand out, rear hand glued to cheek
        b.S("shoulderL", -50, -6, -14).S("elbowL", -58, 0, 0).S("wristL", -6, 0, 0);
        b.S("shoulderR", -34, 8, 10).S("elbowR", -82, 0, 0).S("wristR", -6, 0, 0);
        // torso coiled slightly, chin tucked
        b.S("spine", 7, 16, 0).S("chest", 2, 8, 0);
        b.S("neck", 10, 4, 0).S("head", 10, 6, 0);
        b.Root(0, -0.035f, 0.02f);
        return b;
    }

    private static PoseBuilder With(PoseBuilder b, string bone, float x, float y, float z)
    {
        return b.S(bone, x, y, z);
    }

    private static Dictionary<string, AnimClip> BuildAll()
    {
        var d = new Dictionary<string, AnimClip>();

        // ---------------- idle / movement ----------------
        {
            var k0 = Guard();
            var k1 = Guard().Root(0.012f, -0.058f, 0.02f)
                .S("spine", 9, 18, 0).S("chest", 3, 9, 0)
                .S("shoulderL", -55, -6, -15).S("elbowL", -54, 0, 0)
                .S("kneeL", 27, 0, 0).S("kneeR", 16, 0, 0).S("head", 12, 6, 0);
            var k2 = Guard().Root(-0.01f, -0.032f, 0.02f)
                .S("spine", 6, 14, 0).S("shoulderL", -48, -6, -13).S("head", 9, 5, 0);
            d["idle"] = Clip("idle", 2.4f, true, (0f, k0), (0.6f, k1), (1.2f, k2), (1.8f, k1), (2.4f, k0.Clone()));
        }
        {
            // walk cycle (used forward and backpedal), arms stay in guard
            PoseBuilder Step(float hipL, float kneeL, float ankL, float hipR, float kneeR, float ankR, float ry, float rz)
            {
                return Guard().Root(0, ry, rz)
                    .S("hipL", hipL, 0, -4).S("kneeL", kneeL, 0, 0).S("ankleL", ankL, 0, 0)
                    .S("hipR", hipR, 0, 5).S("kneeR", kneeR, 0, 0).S("ankleR", ankR, 14, 0);
            }
            var s0 = Step(-26, 16, 6, 20, 30, -16, -0.045f, 0.03f);
            var s1 = Step(-4, 10, -2, 4, 34, -20, -0.03f, 0.0f);
            var s2 = Step(20, 32, -18, -26, 16, 6, -0.045f, -0.03f);
            var s3 = Step(4, 34, -20, -4, 10, -2, -0.03f, 0.0f);
            d["walk"] = Clip("walk", 0.85f, true, (0f, s0), (0.21f, s1), (0.42f, s2), (0.64f, s3), (0.85f, s0.Clone()));
            // loose entrance walk: arms swing
            var w0 = Step(-24, 16, 6, 18, 28, -14, -0.02f, 0)
                .S("shoulderL", 10, 0, -8).S("elbowL", -28, 0, 0)
                .S("shoulderR", -16, 0, 8).S("elbowR", -24, 0, 0)
                .S("spine", 3, -6, 0).S("chest", 1, -2, 0).S("head", 2, 0, 0).S("neck", 2, 0, 0);
            var w1 = Step(16, 30, -14, -22, 16, 4, -0.02f, 0)
                .S("shoulderL", -16, 0, -8).S("elbowL", -24, 0, 0)
                .S("shoulderR", 10, 0, 8).S("elbowR", -28, 0, 0)
                .S("spine", 3, 6, 0).S("chest", 1, 2, 0).S("head", 2, 0, 0).S("neck", 2, 0, 0);
            d["walkLoose"] = Clip("walkLoose", 0.85f, true, (0f, w0), (0.42f, w1), (0.85f, w0.Clone()));
        }
        {
            var b = Guard()
                .S("shoulderL", -58, -10, -16).S("elbowL", -74, 0, 0)
                .S("shoulderR", -52, 12, 14).S("elbowR", -84, 0, 0)
                .S("head", 19, 2, 0).S("neck", 14, 0, 0)
                .S("spine", 11, 10, 0).Root(0, -0.055f, 0.01f);
            d["block"] = Clip("block", 0.4f, true, (0f, b), (0.4f, b.Clone()));
        }

        // ---------------- punches (duration 1 beat) ----------------
        // 1: left straight (jab)
        {
            var wind = Guard().S("shoulderL", -64, -6, -14).S("elbowL", -38, 0, 0)
                .S("spine", 6, 10, 0).Root(0, -0.04f, -0.01f);
            var strike = Guard()
                .S("shoulderL", -88, -4, -7).S("elbowL", -4, 0, 0).S("wristL", -8, 0, 0)
                .S("shoulderR", -30, 10, 8).S("elbowR", -96, 0, 0)
                .S("spine", 5, 26, 0).S("chest", 2, 12, 0)
                .S("neck", 13, 3, 0).S("head", 14, 2, 0)
                .S("hipL", -27, 0, -4).S("kneeL", 26, 0, 0)
                .Root(0, -0.045f, 0.13f);
            var rec = Guard().S("shoulderL", -68, -5, -12).S("elbowL", -34, 0, 0);
            d["jabL"] = Clip("jabL", 1f, false, (0f, Guard()), (0.30f, wind), (0.48f, strike), (0.72f, rec), (1f, Guard()));
        }
        // 4: right straight (cross)
        {
            var wind = Guard().S("shoulderR", -18, 24, 16).S("elbowR", -58, 0, 0)
                .S("spine", 8, 32, 0).S("chest", 3, 12, 0).Root(0, -0.04f, -0.03f);
            var strike = Guard()
                .S("shoulderR", -90, 4, -6).S("elbowR", -3, 0, 0).S("wristR", -8, 0, 0)
                .S("shoulderL", -44, -8, -10).S("elbowL", -78, 0, 0)
                .S("spine", 9, -32, 0).S("chest", 3, -15, 0)
                .S("neck", 14, -4, 0).S("head", 15, -6, 0)
                .S("hipR", -4, 0, 5).S("kneeR", 16, 0, 0).S("ankleR", -6, 38, 0)
                .S("kneeL", 30, 0, 0)
                .Root(0, -0.05f, 0.16f);
            var rec = Guard().S("shoulderR", -66, 8, 2).S("elbowR", -36, 0, 0);
            d["crossR"] = Clip("crossR", 1f, false, (0f, Guard()), (0.30f, wind), (0.50f, strike), (0.74f, rec), (1f, Guard()));
        }
        // 2: left hook
        {
            var wind = Guard().Root(0, -0.095f, 0.0f)
                .S("spine", 12, 36, 0).S("chest", 5, 14, 0)
                .S("shoulderL", -36, -40, -34).S("elbowL", -90, 0, 0)
                .S("head", 18, 6, 0).S("kneeL", 34, 0, 0).S("kneeR", 26, 0, 0);
            var strike = Guard()
                .S("shoulderL", -74, 32, -4).S("elbowL", -84, 0, 0)
                .S("shoulderR", -26, 12, 12).S("elbowR", -92, 0, 0)
                .S("spine", 9, -30, 0).S("chest", 3, -13, 0)
                .S("neck", 15, -6, 0).S("head", 16, -9, 0)
                .S("ankleR", -8, 26, 0).S("kneeL", 30, 0, 0)
                .Root(0, -0.06f, 0.08f);
            var rec = Guard().S("shoulderL", -58, 6, -16).S("elbowL", -70, 0, 0);
            d["hookL"] = Clip("hookL", 1f, false, (0f, Guard()), (0.32f, wind), (0.52f, strike), (0.76f, rec), (1f, Guard()));
        }
        // 5: right hook
        {
            var wind = Guard().Root(0, -0.095f, 0.0f)
                .S("spine", 12, -36, 0).S("chest", 5, -14, 0)
                .S("shoulderR", -36, 40, 34).S("elbowR", -90, 0, 0)
                .S("head", 18, -6, 0).S("kneeL", 26, 0, 0).S("kneeR", 34, 0, 0);
            var strike = Guard()
                .S("shoulderR", -74, -32, 4).S("elbowR", -84, 0, 0)
                .S("shoulderL", -44, -10, -12).S("elbowL", -88, 0, 0)
                .S("spine", 9, 32, 0).S("chest", 3, 14, 0)
                .S("neck", 15, 8, 0).S("head", 16, 10, 0)
                .S("ankleL", -8, -22, 0).S("kneeR", 30, 0, 0)
                .Root(0, -0.06f, 0.09f);
            var rec = Guard().S("shoulderR", -58, -6, 16).S("elbowR", -70, 0, 0);
            d["hookR"] = Clip("hookR", 1f, false, (0f, Guard()), (0.32f, wind), (0.52f, strike), (0.76f, rec), (1f, Guard()));
        }
        // 3: left uppercut
        {
            var wind = Guard().Root(0, -0.135f, -0.02f)
                .S("spine", 21, 26, 0).S("chest", 8, 12, 0)
                .S("shoulderL", -16, 0, -22).S("elbowL", -102, 0, 0)
                .S("head", 24, 6, 0).S("neck", 12, 0, 0)
                .S("hipL", -32, 0, -4).S("kneeL", 38, 0, 0).S("hipR", 22, 0, 5).S("kneeR", 32, 0, 0);
            var strike = Guard()
                .S("shoulderL", -108, 0, -8).S("elbowL", -34, 0, 0).S("wristL", -10, 0, 0)
                .S("shoulderR", -28, 10, 10).S("elbowR", -96, 0, 0)
                .S("spine", -3, -8, 0).S("chest", -1, -6, 0)
                .S("neck", 8, -2, 0).S("head", 7, -4, 0)
                .S("hipL", -9, 0, -4).S("kneeL", 12, 0, 0).S("hipR", 8, 0, 5).S("kneeR", 10, 0, 0)
                .Root(0, -0.02f, 0.06f);
            var rec = Guard().S("shoulderL", -60, -4, -14).S("elbowL", -66, 0, 0);
            d["upperL"] = Clip("upperL", 1f, false, (0f, Guard()), (0.34f, wind), (0.56f, strike), (0.80f, rec), (1f, Guard()));
        }
        // 6: right uppercut
        {
            var wind = Guard().Root(0, -0.135f, -0.02f)
                .S("spine", 21, -26, 0).S("chest", 8, -12, 0)
                .S("shoulderR", -16, 0, 22).S("elbowR", -102, 0, 0)
                .S("head", 24, -6, 0).S("neck", 12, 0, 0)
                .S("hipR", 22, 0, 5).S("kneeR", 38, 0, 0).S("hipL", -32, 0, -4).S("kneeL", 32, 0, 0);
            var strike = Guard()
                .S("shoulderR", -108, 0, 8).S("elbowR", -34, 0, 0).S("wristR", -10, 0, 0)
                .S("shoulderL", -44, -10, -12).S("elbowL", -92, 0, 0)
                .S("spine", -3, 10, 0).S("chest", -1, 8, 0)
                .S("neck", 8, 4, 0).S("head", 7, 4, 0)
                .S("hipR", 8, 0, 5).S("kneeR", 12, 0, 0).S("hipL", -9, 0, -4).S("kneeL", 10, 0, 0)
                .Root(0, -0.02f, 0.07f);
            var rec = Guard().S("shoulderR", -60, 4, 14).S("elbowR", -66, 0, 0);
            d["upperR"] = Clip("upperR", 1f, false, (0f, Guard()), (0.34f, wind), (0.56f, strike), (0.80f, rec), (1f, Guard()));
        }

        // ---------------- reactions ----------------
        {
            var hit = Guard()
                .S("head", -19, 17, 8).S("neck", -11, 8, 0)
                .S("spine", -13, 7, 5).S("chest", -7, 4, 2)
                .S("shoulderL", -24, -4, -24).S("elbowL", -28, 0, 0)
                .S("shoulderR", -16, 6, 18).S("elbowR", -38, 0, 0)
                .Root(0, -0.02f, -0.08f).RootRotE(-5, 0, 3);
            var stag = Guard().S("head", -7, 8, 3).S("spine", -5, 3, 2).Root(0, -0.03f, -0.03f);
            d["hitHead"] = Clip("hitHead", 0.55f, false, (0f, Guard()), (0.14f, hit), (0.32f, stag), (0.55f, Guard()));
        }
        {
            var hit = Guard()
                .S("spine", 27, 4, 0).S("chest", 13, 2, 0)
                .S("head", 25, 0, 0).S("neck", 15, 0, 0)
                .S("shoulderL", -13, -4, -6).S("elbowL", -44, 0, 0)
                .S("shoulderR", -11, 6, 10).S("elbowR", -50, 0, 0)
                .S("kneeL", 34, 0, 0).S("kneeR", 26, 0, 0)
                .Root(0, -0.075f, -0.055f);
            var stag = Guard().S("spine", 12, 2, 0).S("head", 13, 0, 0).Root(0, -0.05f, -0.02f);
            d["hitBody"] = Clip("hitBody", 0.6f, false, (0f, Guard()), (0.16f, hit), (0.36f, stag), (0.6f, Guard()));
        }
        {
            // knockdown fall (pose fallback; ragdoll normally does the work)
            var fall = new PoseBuilder()
                .S("head", -6, 10, 6).S("neck", -4, 4, 0)
                .S("spine", -8, 0, 4).S("chest", -4, 0, 2)
                .S("shoulderL", -30, -20, -58).S("elbowL", -22, 0, 0)
                .S("shoulderR", -44, 16, 48).S("elbowR", -34, 0, 0)
                .S("hipL", -14, 0, -10).S("kneeL", 26, 0, 0)
                .S("hipR", 8, 0, 12).S("kneeR", 14, 0, 0)
                .Root(0, -0.84f, 0).RootRotE(-80, 0, 6);
            d["knockdown"] = Clip("knockdown", 0.8f, false, (0f, Guard()), (0.35f, fall), (0.8f, fall));
            var lying = fall.Clone().RootRotE(-86, 0, 4)
                .S("hipL", -20, 0, -12).S("kneeL", 34, 0, 0)
                .S("shoulderR", -120, 10, 70).S("elbowR", -30, 0, 0);
            d["lying"] = Clip("lying", 0.5f, true, (0f, lying), (0.5f, lying.Clone()));
            d["koLying"] = d["lying"];
        }
        {
            var lying = new PoseBuilder()
                .S("head", -6, 10, 6).S("neck", -4, 4, 0).S("spine", -8, 0, 4)
                .S("shoulderL", -30, -20, -58).S("elbowL", -22, 0, 0)
                .S("shoulderR", -120, 10, 74).S("elbowR", -30, 0, 0)
                .S("hipL", -20, 0, -12).S("kneeL", 34, 0, 0)
                .S("hipR", 8, 0, 12).S("kneeR", 14, 0, 0)
                .Root(0, -0.85f, 0).RootRotE(-86, 0, 4);
            var roll = lying.Clone().Root(0.05f, -0.62f, 0.05f).RootRotE(-52, 24, 22)
                .S("kneeL", 60, 0, 0).S("kneeR", 48, 0, 0);
            var kneel = Guard().Root(0, -0.52f, 0.04f).RootRotE(-10, 0, 0)
                .S("hipL", -78, 0, -6).S("kneeL", 92, 0, 0).S("ankleL", -18, 0, 0)
                .S("hipR", -34, 0, 8).S("kneeR", 78, 0, 0)
                .S("spine", 16, 6, 0).S("head", 16, 0, 0)
                .S("shoulderL", -18, -6, -12).S("elbowL", -40, 0, 0);
            var crouch = Guard().Root(0, -0.24f, 0.02f)
                .S("hipL", -52, 0, -6).S("kneeL", 58, 0, 0)
                .S("hipR", -20, 0, 8).S("kneeR", 44, 0, 0)
                .S("spine", 13, 4, 0).S("head", 8, 0, 0);
            var wobble = Guard().S("head", -6, 8, 5).S("spine", -4, 3, 3)
                .S("shoulderL", -30, -6, -26).S("elbowL", -36, 0, 0)
                .S("shoulderR", -28, 8, 22).S("elbowR", -44, 0, 0).Root(0, -0.04f, 0);
            d["getup"] = Clip("getup", 1.7f, false,
                (0f, lying), (0.5f, roll), (0.9f, kneel), (1.25f, crouch), (1.5f, wobble), (1.7f, Guard()));
        }
        {
            PoseBuilder Celebrate(float y, float yaw, float hopL, float hopR)
            {
                return Guard().RootRotE(0, yaw, 0).Root(0, y, 0)
                    .S("shoulderL", -168, 0, -20).S("elbowL", -14, 0, 0)
                    .S("shoulderR", -168, 0, 20).S("elbowR", -14, 0, 0)
                    .S("head", -10, 0, 0).S("neck", -6, 0, 0)
                    .S("spine", -5, 0, 0).S("chest", -3, 0, 0)
                    .S("hipL", hopL, 0, -8).S("kneeL", 12, 0, 0)
                    .S("hipR", hopR, 0, 8).S("kneeR", 12, 0, 0);
            }
            d["celebrate"] = Clip("celebrate", 1.1f, true,
                (0f, Celebrate(0f, -8, -6, 8)), (0.28f, Celebrate(0.13f, 0, -16, -4)),
                (0.55f, Celebrate(0f, 8, 8, -6)), (0.83f, Celebrate(0.13f, 0, -4, -16)),
                (1.1f, Celebrate(0f, -8, -6, 8)));
            var win = Guard()
                .S("shoulderR", -172, 0, 12).S("elbowR", -6, 0, 0)
                .S("head", -8, -8, 0).S("spine", -3, -4, 0).S("chest", -2, -2, 0);
            d["winArm"] = Clip("winArm", 0.5f, true, (0f, win), (0.5f, win.Clone()));
            var lose = new PoseBuilder().Root(0, -0.06f, 0)
                .S("head", 27, 0, 0).S("neck", 16, 0, 0).S("spine", 23, 0, 0).S("chest", 8, 0, 0)
                .S("shoulderL", -8, 0, -8).S("elbowL", -12, 0, 0)
                .S("shoulderR", -8, 0, 8).S("elbowR", -12, 0, 0)
                .S("hipL", -8, 0, -4).S("kneeL", 14, 0, 0).S("hipR", 6, 0, 5).S("kneeR", 12, 0, 0);
            d["lose"] = Clip("lose", 0.5f, true, (0f, lose), (0.5f, lose.Clone()));
        }
        {
            // hospital sitting (on a chair, turned toward the bed)
            var sit = new PoseBuilder().Root(0, -0.56f, 0)
                .S("hipL", -84, -8, -6).S("kneeL", 86, 0, 0).S("ankleL", -2, 0, 0)
                .S("hipR", -84, 8, 6).S("kneeR", 88, 0, 0).S("ankleR", -4, 0, 0)
                .S("spine", 11, -16, 0).S("chest", 4, -8, 0)
                .S("neck", 9, -6, 0).S("head", 13, -16, 0)
                .S("shoulderL", -40, -4, -10).S("elbowL", -30, 0, 0)
                .S("shoulderR", -24, 12, 8).S("elbowR", -42, 0, 0);
            d["sitting"] = Clip("sitting", 0.5f, true, (0f, sit), (0.5f, sit.Clone()));
            // lying in hospital bed
            var bed = new PoseBuilder().Root(0, -0.42f, 0).RootRotE(-84, 0, 0)
                .S("head", 5, 14, 0).S("neck", 3, 8, 0).S("spine", -3, 0, 0).S("chest", -2, 0, 0)
                .S("shoulderL", -8, -14, -12).S("elbowL", -20, 0, 0)
                .S("shoulderR", -16, -24, 10).S("elbowR", -58, 0, 0)
                .S("hipL", -3, 0, -4).S("kneeL", 7, 0, 0)
                .S("hipR", -1, 0, 4).S("kneeR", 5, 0, 0);
            d["lyingBed"] = Clip("lyingBed", 0.5f, true, (0f, bed), (0.5f, bed.Clone()));
        }

        // ---------------- referee ----------------
        PoseBuilder RefBase()
        {
            return new PoseBuilder().Root(0, 0, 0)
                .S("shoulderL", -4, 0, -7).S("elbowL", -10, 0, 0).S("wristL", 0, 0, 0)
                .S("shoulderR", -4, 0, 7).S("elbowR", -10, 0, 0).S("wristR", 0, 0, 0)
                .S("spine", 2, 0, 0).S("chest", 1, 0, 0).S("neck", 2, 0, 0).S("head", 3, 0, 0)
                .S("hipL", -6, 0, -3).S("kneeL", 6, 0, 0).S("ankleL", -2, 0, 0)
                .S("hipR", 6, 0, 3).S("kneeR", 6, 0, 0).S("ankleR", -8, 0, 0);
        }
        {
            var idle = RefBase();
            var idle2 = RefBase().S("head", 3, 14, 0).S("spine", 2, 6, 0);
            var idle3 = RefBase().S("head", 3, -14, 0).S("spine", 2, -6, 0);
            d["refIdle"] = Clip("refIdle", 3.2f, true, (0f, idle), (1.1f, idle2), (2.1f, idle3), (3.2f, idle.Clone()));
            var point = RefBase()
                .S("shoulderR", -66, 0, 4).S("elbowR", -6, 0, 0)
                .S("head", 17, 0, 0).S("neck", 10, 0, 0).S("spine", 9, 0, 0);
            d["refPoint"] = Clip("refPoint", 0.45f, false, (0f, idle), (0.14f, point), (0.45f, point));
            d["refPointHold"] = Clip("refPointHold", 0.4f, true, (0f, point), (0.4f, point.Clone()));
            var instruct = RefBase()
                .S("shoulderL", -56, 0, -24).S("elbowL", -36, 0, 0)
                .S("shoulderR", -56, 0, 24).S("elbowR", -36, 0, 0)
                .S("head", 4, 0, 0);
            d["refInstruct"] = Clip("refInstruct", 0.5f, true, (0f, instruct), (0.5f, instruct.Clone()));
            var handsOff = RefBase()
                .S("shoulderL", -22, 0, -40).S("elbowL", -22, 0, 0)
                .S("shoulderR", -22, 0, 40).S("elbowR", -22, 0, 0)
                .S("head", -4, 0, 0);
            d["refHandsOff"] = Clip("refHandsOff", 0.5f, true, (0f, handsOff), (0.5f, handsOff.Clone()));
            var kneel = RefBase().Root(0, -0.54f, 0.06f)
                .S("hipL", -76, 0, -6).S("kneeL", 94, 0, 0).S("ankleL", -20, 0, 0)
                .S("hipR", -30, 0, 8).S("kneeR", 82, 0, 0).S("ankleR", -12, 0, 0)
                .S("spine", 13, 0, 0).S("head", 19, 0, 0).S("neck", 10, 0, 0)
                .S("shoulderR", -58, 0, 4).S("elbowR", -18, 0, 0)
                .S("shoulderL", -10, 0, -10).S("elbowL", -30, 0, 0);
            d["refKneel"] = Clip("refKneel", 0.6f, true, (0f, kneel), (0.6f, kneel.Clone()));
            var raise = RefBase()
                .S("shoulderR", -162, 0, 10).S("elbowR", -8, 0, 0)
                .S("head", -6, 0, 0);
            d["refRaise"] = Clip("refRaise", 0.5f, true, (0f, raise), (0.5f, raise.Clone()));
            // referee walk (arms swinging low)
            PoseBuilder RStep(float hipL, float kneeL, float hipR, float kneeR, float swL, float swR)
            {
                return RefBase()
                    .S("hipL", hipL, 0, -3).S("kneeL", kneeL, 0, 0)
                    .S("hipR", hipR, 0, 3).S("kneeR", kneeR, 0, 0)
                    .S("shoulderL", swL, 0, -7).S("elbowL", -14, 0, 0)
                    .S("shoulderR", swR, 0, 7).S("elbowR", -14, 0, 0)
                    .Root(0, -0.02f, 0);
            }
            d["refWalk"] = Clip("refWalk", 0.8f, true,
                (0f, RStep(-24, 14, 16, 26, -14, 10)), (0.4f, RStep(16, 26, -24, 14, 10, -14)),
                (0.8f, RStep(-24, 14, 16, 26, -14, 10)));
        }

        return d;
    }

    public static AnimClip Get(string name)
    {
        return Clips.TryGetValue(name, out AnimClip c) ? c : Clips["idle"];
    }
}
