using System.Collections.Generic;
using UnityEngine;

namespace Nurmadog
{
    /// <summary>
    /// Turns a humanoid into a physically simulated ragdoll for knockdowns.
    /// Built at runtime from the bone hierarchy: every "Ragdoll_*" bone gets a
    /// Rigidbody + CharacterJoint and an ImpulseReceiver script so punches and
    /// falls look physical.
    /// </summary>
    public class RagdollController : MonoBehaviour
    {
        [SerializeField] private float jointStrength = 900f;
        [SerializeField] private float massScale = 1f;
        [SerializeField] private float impactThreshold = 0.1f;
        [SerializeField] private float groundY = 0f;
        [SerializeField] private float settleSpeed = 3.5f;

        private readonly List<ImpulseReceiver> receivers = new List<ImpulseReceiver>();
        private Transform hips;
        private Animation anim;
        private Fighter fighter;
        private bool active;

        public bool IsActive => active;

        private void Awake()
        {
            anim = GetComponent<Animation>();
            fighter = GetComponent<Fighter>();
        }

        private void FixedUpdate()
        {
            if (!active) return;

            // keep the body inside the ring and above the floor
            Vector3 p = transform.position;
            if (p.y < groundY) { p.y = groundY; transform.position = p; }

            foreach (var r in receivers)
            {
                if (r == null) continue;
                Vector3 rp = r.transform.position;
                if (rp.y < groundY + 0.02f) r.transform.position = new Vector3(rp.x, groundY + 0.02f, rp.z);
            }

            // slow settle so the body does not jitter forever
            foreach (var rb in GetComponentsInChildren<Rigidbody>())
            {
                if (rb == null || rb.isKinematic) continue;
                if (rb.velocity.magnitude < settleSpeed * 0.25f) rb.velocity *= 0.92f;
            }
        }

        /// <summary>Collects every bone whose name starts with Ragdoll_ and wires physics to it.</summary>
        public void Prepare()
        {
            groundY = 0.12f;
            var bones = new List<Transform>();
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (t == transform) continue;
                if (t.name.StartsWith("Ragdoll_")) bones.Add(t);
            }
            if (bones.Count == 0)
            {
                hips = FindBone("Hips") ?? transform;
                BuildFallback();
                return;
            }

            Transform hipsBone = null;
            foreach (var b in bones)
            {
                if (b.name.EndsWith("Hips")) { hipsBone = b; break; }
            }
            hips = hipsBone != null ? hipsBone : transform;

            foreach (var bone in bones)
            {
                var rb = bone.gameObject.AddComponent<Rigidbody>();
                rb.mass = 1.2f * massScale;
                rb.drag = 0.4f;
                rb.angularDrag = 0.6f;
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

                var col = bone.GetComponent<CharacterJoint>();
                if (col == null)
                {
                    col = bone.gameObject.AddComponent<CharacterJoint>();
                    Transform parentBone = bone.parent;
                    Transform connected = null;
                    foreach (var other in bones)
                    {
                        if (other.name == parentBone.name) { connected = other; break; }
                    }
                    if (connected != null)
                    {
                        var crb = connected.GetComponent<Rigidbody>();
                        if (crb != null) col.connectedBody = crb;
                    }
                    col.autoConfigureConnectedAnchor = true;
                    col.anchor = Vector3.zero;
                    col.connectedAnchor = Vector3.zero;
                    col.swing1Limit = new SoftJointLimit { limit = 35f };
                    col.swing2Limit = new SoftJointLimit { limit = 35f };
                    col.twistLimit = new SoftJointLimit { limit = 25f };
                    col.swing1Spring = new SoftJointLimitSpring { spring = jointStrength * 0.25f, damper = 8f };
                    col.swing2Spring = new SoftJointLimitSpring { spring = jointStrength * 0.25f, damper = 8f };
                    col.twistSpring = new SoftJointLimitSpring { spring = jointStrength * 0.2f, damper = 6f };
                    col.lowTwistLimit = new SoftJointLimit { limit = -25f };
                    col.highTwistLimit = new SoftJointLimit { limit = 25f };
                }

                var ir = bone.gameObject.AddComponent<ImpulseReceiver>();
                ir.Owner = this;
                receivers.Add(ir);
            }
        }

        private void BuildFallback()
        {
            hips = FindBone("Hips");
            if (hips == null) hips = transform;
            var rb = hips.gameObject.AddComponent<Rigidbody>();
            rb.mass = 40f;
            rb.drag = 1f;
            rb.isKinematic = true;
            var ir = hips.gameObject.AddComponent<ImpulseReceiver>();
            ir.Owner = this;
            receivers.Add(ir);

            foreach (Transform child in hips)
            {
                if (child.name.StartsWith("Ragdoll_") || child.name.Contains("Leg") || child.name.Contains("Arm"))
                {
                    var crb = child.gameObject.AddComponent<Rigidbody>();
                    crb.mass = 4f;
                    crb.isKinematic = true;
                    var cj = child.gameObject.AddComponent<CharacterJoint>();
                    cj.connectedBody = rb;
                    var cir = child.gameObject.AddComponent<ImpulseReceiver>();
                    cir.Owner = this;
                    receivers.Add(cir);
                }
            }
        }

        private Transform FindBone(string name)
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name) return t;
            }
            return null;
        }

        /// <summary>Creates a ragdoll on every bone that carries an armature weight (mass ∝ bone length).</summary>
        public void PrepareFromRig(Fighter owner)
        {
            if (owner == null) return;
            groundY = 0.12f;
            var bones = CollectWeightedBones(owner);
            if (bones.Count < 4) { Prepare(); return; }

            hips = bones[0];
            var rootRb = EnsureRigidbody(hips, 6f);
            foreach (var bone in bones)
            {
                if (bone == hips) continue;
                var parent = bone.parent;
                Transform connected = null;
                foreach (var other in bones)
                    if (other != bone && other.name == parent.name) { connected = other; break; }
                if (connected == null) continue;
                float len = (bone.position - parent.position).magnitude;
                float mass = Mathf.Clamp(len * 3.2f, 0.8f, 6f);
                var rb = EnsureRigidbody(bone, mass);
                var cj = bone.GetComponent<CharacterJoint>();
                if (cj == null) cj = bone.gameObject.AddComponent<CharacterJoint>();
                var crb = connected.GetComponent<Rigidbody>();
                if (crb != null) cj.connectedBody = crb;
                cj.autoConfigureConnectedAnchor = true;
                cj.anchor = Vector3.zero;
                cj.connectedAnchor = Vector3.zero;
                cj.swing1Limit = new SoftJointLimit { limit = 40f };
                cj.swing2Limit = new SoftJointLimit { limit = 40f };
                cj.twistLimit = new SoftJointLimit { limit = 28f };
                cj.swing1Spring = new SoftJointLimitSpring { spring = 1200f, damper = 10f };
                cj.swing2Spring = new SoftJointLimitSpring { spring = 1200f, damper = 10f };
                cj.twistSpring = new SoftJointLimitSpring { spring = 900f, damper = 8f };
                cj.lowTwistLimit = new SoftJointLimit { limit = -28f };
                cj.highTwistLimit = new SoftJointLimit { limit = 28f };
                EnsureReceiver(bone);
            }
            EnsureReceiver(hips);
        }

        private List<Transform> CollectWeightedBones(Fighter owner)
        {
            var set = new Dictionary<string, Transform>();
            var renderers = owner.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var r in renderers)
            {
                if (r == null) continue;
                foreach (var b in r.bones)
                    if (b != null && !set.ContainsKey(b.name)) set[b.name] = b;
            }
            var list = new List<Transform>();
            foreach (var b in set.Values)
            {
                string n = b.name;
                if (n.Contains("Hand") || n.Contains("Foot") || n.Contains("Toe")) continue;
                list.Add(b);
            }
            list.Sort((a, b2) => a.name.CompareTo(b2.name));
            if (list.Count > 0 && list[0].name != "mixamorig:Hips")
            {
                var hips = FindBone("mixamorig:Hips");
                if (hips != null) { list.Remove(hips); list.Insert(0, hips); }
            }
            return list;
        }

        private Rigidbody EnsureRigidbody(Transform t, float mass)
        {
            var rb = t.GetComponent<Rigidbody>();
            if (rb == null) rb = t.gameObject.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.drag = 0.6f;
            rb.angularDrag = 0.7f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            rb.isKinematic = true;   // stays driven by the animation until a knockdown
            return rb;
        }

        private void EnsureReceiver(Transform t)
        {
            if (t.GetComponent<ImpulseReceiver>() != null) return;
            var ir = t.gameObject.AddComponent<ImpulseReceiver>();
            ir.Owner = this;
            receivers.Add(ir);
        }

        public void Enable()
        {
            if (receivers.Count == 0) Prepare();
            if (anim != null) anim.enabled = false;
            foreach (var rb in GetComponentsInChildren<Rigidbody>())
            {
                if (rb == null) continue;
                rb.isKinematic = false;
                rb.detectCollisions = true;
            }
            foreach (var col in GetComponentsInChildren<CharacterJoint>())
            {
                if (col != null) col.enableCollision = true;
            }
            active = true;
        }

        public void Disable()
        {
            active = false;
            foreach (var rb in GetComponentsInChildren<Rigidbody>())
            {
                if (rb == null) continue;
                rb.isKinematic = true;
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            if (anim != null) anim.enabled = true;
        }

        public void ApplyFallImpulse(Vector3 dir, float force)
        {
            if (!active || hips == null) return;
            var rb = hips.GetComponent<Rigidbody>();
            if (rb != null) rb.AddForce(dir * force, ForceMode.Impulse);
        }
    }

    /// <summary>Applied to each ragdoll bone; receives punch impulses.</summary>
    public class ImpulseReceiver : MonoBehaviour
    {
        public RagdollController Owner;
        [HideInInspector] public Transform Bone;

        private void Awake()
        {
            Bone = transform;
        }

        public void Apply(Vector3 point, Vector3 dir, float force)
        {
            var rb = GetComponent<Rigidbody>();
            if (rb == null || rb.isKinematic) return;
            rb.AddForceAtPosition(dir * force, point, ForceMode.Impulse);
        }
    }
}
