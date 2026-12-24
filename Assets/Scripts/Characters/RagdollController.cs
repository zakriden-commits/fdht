using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runtime ragdoll: attaches Rigidbody + CapsuleCollider + CharacterJoint
/// chains to the existing bone hierarchy (the skinned mesh follows the
/// bones automatically). Enabled on knockdowns, removed on get-up.
/// </summary>
public class RagdollController : MonoBehaviour
{
    private CharacterInstance _c;
    public bool Active { get; private set; }

    private readonly List<Component> _created = new List<Component>();
    private readonly List<GameObject> _colHolders = new List<GameObject>();
    private Rigidbody _rootRb;
    private Rigidbody _chestRb;
    private Rigidbody _headRb;

    // bone -> (child bone for span, capsule radius, mass)
    private static readonly Dictionary<string, (string child, float radius, float mass)> Segments =
        new Dictionary<string, (string, float, float)>
        {
            { "root",      ("spine",     0.155f, 13f) },
            { "spine",     ("chest",     0.145f, 11f) },
            { "chest",     ("neck",      0.135f, 10f) },
            { "neck",      ("head",      0.065f,  2f) },
            { "head",      (null,        0.110f,  4.5f) },
            { "shoulderL", ("elbowL",    0.072f,  3f) },
            { "elbowL",    ("wristL",    0.058f,  2f) },
            { "wristL",    (null,        0.068f,  1.6f) },
            { "shoulderR", ("elbowR",    0.072f,  3f) },
            { "elbowR",    ("wristR",    0.058f,  2f) },
            { "wristR",    (null,        0.068f,  1.6f) },
            { "hipL",      ("kneeL",     0.082f,  5f) },
            { "kneeL",     ("ankleL",    0.056f,  2.4f) },
            { "ankleL",    ("toeL",      0.048f,  1.2f) },
            { "toeL",      (null,        0.040f,  0.8f) },
            { "hipR",      ("kneeR",     0.082f,  5f) },
            { "kneeR",     ("ankleR",    0.056f,  2.4f) },
            { "ankleR",    ("toeR",      0.048f,  1.2f) },
            { "toeR",      (null,        0.040f,  0.8f) },
        };

    private static readonly Dictionary<string, string> ParentBone = new Dictionary<string, string>
    {
        { "spine", "root" }, { "chest", "spine" }, { "neck", "chest" }, { "head", "neck" },
        { "shoulderL", "chest" }, { "elbowL", "shoulderL" }, { "wristL", "elbowL" },
        { "shoulderR", "chest" }, { "elbowR", "shoulderR" }, { "wristR", "elbowR" },
        { "hipL", "root" }, { "kneeL", "hipL" }, { "ankleL", "kneeL" }, { "toeL", "ankleL" },
        { "hipR", "root" }, { "kneeR", "hipR" }, { "ankleR", "kneeR" }, { "toeR", "ankleR" },
    };

    public void Init(CharacterInstance c)
    {
        _c = c;
    }

    public void Enable(Vector3 impulseDir, float impulsePower)
    {
        if (Active || _c == null) return;
        Active = true;
        _c.Pose.Enabled = false;

        var rbs = new Dictionary<string, Rigidbody>();
        // 1) rigidbodies
        foreach (var kv in Segments)
        {
            Transform bone = _c.Bone(kv.Key);
            if (bone == null) continue;
            var rb = bone.gameObject.AddComponent<Rigidbody>();
            rb.mass = kv.Value.mass;
            rb.useGravity = true;
            rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
            rb.sleepThreshold = 0.12f;
            rb.solverIterations = 14;
            rbs[kv.Key] = rb;
            _created.Add(rb);
            if (kv.Key == "root") _rootRb = rb;
            if (kv.Key == "chest") _chestRb = rb;
            if (kv.Key == "head") _headRb = rb;
        }
        // 2) capsule colliders spanning to child bones
        var myColliders = new List<Collider>();
        foreach (var kv in Segments)
        {
            Transform bone = _c.Bone(kv.Key);
            if (bone == null) continue;
            Vector3 from = bone.position;
            Vector3 to;
            if (kv.Value.child != null)
            {
                Transform child = _c.Bone(kv.Value.child);
                to = child != null ? child.position : from + Vector3.down * 0.1f;
            }
            else
            {
                to = EndPoint(kv.Key, from);
            }
            Vector3 dirWorld = to - from;
            float len = dirWorld.magnitude;
            if (len < 0.01f) continue;
            var holder = new GameObject("col_" + kv.Key);
            holder.transform.SetParent(bone, false);
            Vector3 midLocal = bone.worldToLocalMatrix.MultiplyPoint(from + dirWorld * 0.5f);
            Vector3 dirLocal = bone.worldToLocalMatrix.MultiplyVector(dirWorld).normalized;
            holder.transform.localPosition = midLocal;
            holder.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dirLocal);
            var col = holder.AddComponent<CapsuleCollider>();
            col.radius = kv.Value.radius;
            col.height = len + kv.Value.radius * 1.1f;
            myColliders.Add(col);
            _colHolders.Add(holder);
        }
        // 3) joints to parents
        foreach (var kv in ParentBone)
        {
            Transform bone = _c.Bone(kv.Key);
            Transform parent = _c.Bone(kv.Value);
            if (bone == null || parent == null) continue;
            if (!rbs.TryGetValue(kv.Key, out Rigidbody rb) || !rbs.TryGetValue(kv.Value, out Rigidbody prb)) continue;
            var joint = bone.gameObject.AddComponent<CharacterJoint>();
            joint.anchor = Vector3.zero;
            joint.autoConfigureConnectedAnchor = false;
            joint.connectedAnchor = parent.worldToLocalMatrix.MultiplyPoint(bone.position);
            joint.connectedBody = prb;
            joint.axis = Vector3.right;
            joint.swingAxis = Vector3.up;
            joint.enablePreprocessing = true;
            joint.swing1Limit = new SoftJointLimit { limit = 58f, bounciness = 0.05f, contactDistance = 0.02f };
            joint.swing2Limit = new SoftJointLimit { limit = 58f, bounciness = 0.05f, contactDistance = 0.02f };
            joint.lowTwistLimit = new SoftJointLimit { limit = -28f, bounciness = 0.05f, contactDistance = 0.02f };
            joint.highTwistLimit = new SoftJointLimit { limit = 28f, bounciness = 0.05f, contactDistance = 0.02f };
            joint.breakForce = Mathf.Infinity;
            _created.Add(joint);
        }
        // 3b) own body parts must not collide with each other
        for (int i = 0; i < myColliders.Count; i++)
            for (int j = i + 1; j < myColliders.Count; j++)
                Physics.IgnoreCollision(myColliders[i], myColliders[j], true);
        // 4) blast impulse
        Vector3 imp = impulseDir.normalized * impulsePower;
        if (_rootRb != null)
        {
            _rootRb.velocity += imp * 0.55f + Vector3.up * impulsePower * 0.10f;
            _rootRb.angularVelocity += new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(-0.6f, 0.6f), Random.Range(-1f, 1f));
        }
        if (_chestRb != null) _chestRb.velocity += imp * 0.35f;
        if (_headRb != null)
        {
            _headRb.velocity += imp * 0.3f + Vector3.up * 0.4f;
            _headRb.angularVelocity += new Vector3(Random.Range(-3f, 3f), Random.Range(-2f, 2f), Random.Range(-2f, 2f));
        }
        foreach (var rb in rbs.Values) rb.WakeUp();
    }

    private Vector3 EndPoint(string bone, Vector3 from)
    {
        switch (bone)
        {
            case "head":
                return from + Vector3.up * 0.17f;
            case "wristL":
                {
                    Transform e = _c.Bone("elbowL");
                    Vector3 d = e != null ? (from - e.position) : Vector3.down;
                    return from + d.normalized * 0.14f;
                }
            case "wristR":
                {
                    Transform e = _c.Bone("elbowR");
                    Vector3 d = e != null ? (from - e.position) : Vector3.down;
                    return from + d.normalized * 0.14f;
                }
            case "toeL":
            case "toeR":
                return from + Vector3.forward * 0.09f;
            default:
                return from + Vector3.down * 0.05f;
        }
    }

    public bool IsSettled()
    {
        float s = 0f; int n = 0;
        if (_rootRb != null) { s += _rootRb.velocity.magnitude; n++; }
        if (_chestRb != null) { s += _chestRb.velocity.magnitude; n++; }
        if (_headRb != null) { s += _headRb.velocity.magnitude; n++; }
        return n > 0 && s / n < 0.45f;
    }

    public void Disable()
    {
        if (!Active) return;
        Active = false;
        foreach (var comp in _created)
        {
            if (comp != null) Destroy(comp);
        }
        _created.Clear();
        foreach (var holder in _colHolders)
        {
            if (holder != null) Destroy(holder);
        }
        _colHolders.Clear();
        _rootRb = _chestRb = _headRb = null;
        if (_c != null && _c.Pose != null) _c.Pose.Enabled = true;
    }
}
