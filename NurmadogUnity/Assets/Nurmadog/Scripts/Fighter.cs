using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Nurmadog
{
    [Serializable]
    public class AttackData
    {
        public string stateName;
        public float damage;
        public float staminaCost;
        public float reach;
        public float impactNormalizedTime;
        public float stun;
        public float pushback;
    }

    /// <summary>One of the six punch slots (keyboard 1..6).</summary>
    [Serializable]
    public class PunchSlot
    {
        public string stateName;
        public float damage;
        public float staminaCost;
        public float reach;
        public float impactNormalizedTime;
        public float stun;
        public float pushback;
    }

    public class Fighter : MonoBehaviour
    {
        [Header("Identity")]
        public string fighterId = Config.Sery;
        public bool isPlayer;
        public bool isReferee;

        [Header("Stats")]
        public float maxHp = Config.MaxHP;
        public float maxStamina = Config.MaxStamina;
        public float maxStun = Config.MaxStun;
        public float hp;
        public float stamina;
        public float stun;
        public float powerScale = 1f;
        public int facing = 1;
        public float minSeparation = 0.72f;
        public float walkSpeed = Config.WalkSpeed;

        [Header("Punches (index 0..5 = keys 1..6)")]
        public PunchSlot[] punches = new PunchSlot[6];

        [Header("Parts")]
        public Transform head;
        public Transform chest;
        public Transform hips;
        public Transform handL;
        public Transform handR;
        public Transform bodyCenter;

        [Header("Effects")]
        public GameObject sweatParticles;

        [HideInInspector] public Animation anim;
        [HideInInspector] public bool isBlocking;
        [HideInInspector] public bool isTired;
        [HideInInspector] public bool isKnockedDown;
        [HideInInspector] public bool isKO;
        [HideInInspector] public bool isRagdoll;
        [HideInInspector] public bool canAct = true;
        [HideInInspector] public bool isCelebrating;
        [HideInInspector] public bool isSitting;
        [HideInInspector] public bool countsForVictory = true;
        [HideInInspector] public float lastDamageTaken;
        [HideInInspector] public float totalDamageTaken;
        [HideInInspector] public float knockedDownAt;
        [HideInInspector] public string currentState = "";
        [HideInInspector] public float stateTime;

        private readonly Queue<int> inputQueue = new Queue<int>();
        private bool comboOpen;
        private bool punchBusy;
        private float punchEndTime;
        private float animFinishTime;
        private float regenHold;
        private int aiBreathIndex;
        private bool breathStarted;
        private Coroutine breatheRoutine;
        private RagdollController ragdoll;
        private RagdollController Ragdoll { get { if (ragdoll == null) ragdoll = GetComponent<RagdollController>(); return ragdoll; } }

        public event Action<int, float, Vector3> OnPunchLanded;
        public event Action<Fighter> OnKnockedDown;
        public event Action<Fighter> OnKO;
        public event Action<Fighter> OnRecovered;

        private static readonly string[] DefaultPunchStates =
        {
            Config.U_PunchLeftStraight, Config.U_PunchLeftHook, Config.U_PunchLeftUppercut,
            Config.U_PunchRightStraight, Config.U_PunchRightHook, Config.U_PunchRightUppercut
        };

        private void Awake()
        {
            anim = GetComponent<Animation>();
            if (anim == null) anim = gameObject.AddComponent<Animation>();
            anim.playAutomatically = false;
            anim.cullingType = AnimationCullingType.BasedOnRenderers;
            ragdoll = GetComponent<RagdollController>();
            hp = maxHp;
            stamina = maxStamina;
            if (punches == null || punches.Length != 6) punches = new PunchSlot[6];
        }

        public void SetAI(int index) { aiBreathIndex = index; }

        public void EnsureClips()
        {
            if (anim == null) return;
            for (int i = 0; i < 6; i++)
            {
                if (punches[i] == null) punches[i] = new PunchSlot();
                if (string.IsNullOrEmpty(punches[i].stateName)) punches[i].stateName = DefaultPunchStates[i];
                AddClip(punches[i].stateName);
            }
            AddClip(Config.A_IdleFight);
            AddClip(Config.A_IdleNormal);
            AddClip(Config.A_TiredIdle);
            AddClip(Config.A_WalkForward);
            AddClip(Config.A_WalkBackward);
            AddClip(Config.A_RunForward);
            AddClip(Config.A_RunBackward);
            AddClip(Config.A_Block);
            AddClip(Config.A_HitHead);
            AddClip(Config.A_HitHeavy);
            AddClip(Config.A_Knockdown);
            AddClip(Config.A_Lying);
            AddClip(Config.A_Getup);
            AddClip(Config.A_GetupQuick);
            AddClip(Config.A_Celebrate);
            AddClip(Config.A_Sit);
            AddClip(Config.A_KO);
        }

        private void AddClip(string key)
        {
            if (string.IsNullOrEmpty(key) || anim == null) return;
            var clip = ClipLibrary.Get(key);
            if (clip == null) return;
            if (anim[key] == null) anim.AddClip(clip, key);
        }

        /// <summary>Cross-fades to a named clip. Returns the clip length in seconds (0 if missing).</summary>
        public float Play(string name, float fade = 0.12f, float time = 0f)
        {
            if (anim == null) return 0f;
            var clip = ClipLibrary.Get(name);
            if (clip == null) return 0f;
            AddClip(name);
            anim.CrossFade(name, fade, PlayMode.StopAll);
            if (time > 0f)
            {
                var st = anim[name];
                if (st != null) st.normalizedTime = time;
            }
            currentState = name;
            stateTime = 0f;
            return clip.length;
        }

        public float ClipLength(string name)
        {
            var clip = ClipLibrary.Get(name);
            return clip != null ? clip.length : 0f;
        }

        public void SetSpeed(string name, float speed)
        {
            if (anim == null) return;
            var st = anim[name];
            if (st != null) st.speed = speed;
        }

        public void Sample()
        {
            if (anim != null && anim.enabled) anim.Sample();
        }

        private void Update()
        {
            stateTime += Time.deltaTime;

            if (isReferee || isKO) return;

            if (isKnockedDown && breatheRoutine == null && AudioManager.Instance != null)
            {
                breatheRoutine = StartCoroutine(KnockdownBreathing());
            }

            float exertion = 1f - (stamina / Mathf.Max(1f, maxStamina));
            if (AudioManager.Instance != null && !isKO && !isKnockedDown)
            {
                float target = Mathf.Lerp(0.05f, 0.8f, Mathf.Clamp01(exertion));
                bool tired = exertion > 0.45f;
                if (tired && !breathStarted)
                {
                    AudioManager.Instance.StartBreathing(aiBreathIndex, 0.05f);
                    breathStarted = true;
                }
                if (breathStarted)
                {
                    AudioManager.Instance.SetBreathing(aiBreathIndex, tired ? target : target * 0.35f,
                        Mathf.Lerp(0.9f, 1.45f, exertion));
                    if (!tired && exertion < 0.2f)
                    {
                        AudioManager.Instance.StopBreathing(aiBreathIndex, 0.3f);
                        breathStarted = false;
                    }
                }
            }

            if (!canAct || punchBusy || isKnockedDown || isCelebrating || isSitting) return;

            if (comboOpen)
            {
                if (Time.time > punchEndTime + 0.45f) comboOpen = false;
                else if (inputQueue.Count > 0 && Time.time > punchEndTime)
                {
                    int queued = inputQueue.Dequeue();
                    TryPunch(queued);
                }
            }
        }

        private IEnumerator KnockdownBreathing()
        {
            while (isKnockedDown && !isKO)
            {
                yield return new WaitForSeconds(1.6f);
                if (AudioManager.Instance != null)
                    AudioManager.Instance.Play("breath_loop", 0.45f, UnityEngine.Random.Range(0.9f, 1.15f));
            }
            breatheRoutine = null;
        }

        public void SetAnimationState(string stateName, float normalizedTime = 0f)
        {
            Play(stateName, 0.1f, normalizedTime);
        }

        public void SetBlock(bool on)
        {
            if (isKnockedDown || isKO) return;
            isBlocking = on;
            if (on) Play(Config.A_Block, 0.1f);
            else Play(Config.A_IdleFight, 0.15f);
        }

        public void QueuePunch(int id)
        {
            if (isKnockedDown || isKO || !canAct) return;
            if (id < 1 || id > 6) return;
            if (inputQueue.Count > 0) inputQueue.Dequeue();
            inputQueue.Enqueue(id);
            if (!punchBusy && !comboOpen) TryPunch(id);
        }

        public void TryPunch(int id)
        {
            if (isKnockedDown || isKO || !canAct || isCelebrating || isSitting) return;
            if (id < 1 || id > 6) return;
            PunchSlot p = punches != null && id - 1 < punches.Length ? punches[id - 1] : null;
            if (p == null || string.IsNullOrEmpty(p.stateName)) return;

            if (stamina < p.staminaCost)
            {
                AudioManager.Instance?.Play("whoosh_1", 0.4f, UnityEngine.Random.Range(0.95f, 1.1f));
                regenHold = 0.4f;
                return;
            }
            if (punchBusy && !comboOpen)
            {
                inputQueue.Enqueue(id);
                return;
            }

            stamina = Mathf.Max(0f, stamina - p.staminaCost);
            regenHold = 0.55f;
            punchBusy = true;
            isBlocking = false;

            float len = Play(p.stateName, 0.06f);
            if (len <= 0f) len = 0.5f;
            punchEndTime = Time.time + len * 0.88f;
            animFinishTime = Time.time + len;

            AudioManager.Instance?.Play("whoosh_2", 0.35f, UnityEngine.Random.Range(0.92f, 1.1f));
            StartCoroutine(PunchImpactRoutine(p, len));
        }

        private IEnumerator PunchImpactRoutine(PunchSlot p, float len)
        {
            float impactAt = len * (p.impactNormalizedTime > 0f ? p.impactNormalizedTime : 0.4f);
            if (impactAt > 0.01f) yield return new WaitForSeconds(impactAt);

            Vector3 origin = bodyCenter != null ? bodyCenter.position : transform.position;
            Vector3 dir = transform.forward;
            Fighter best = null;
            float bestDist = float.MaxValue;

            var fighters = FightManager.Instance != null ? FightManager.Instance.Fighters : new System.Collections.Generic.List<Fighter>();
            foreach (var other in fighters)
            {
                if (other == this || other.isKO || other.isReferee || other.isKnockedDown) continue;
                Vector3 to = (other.bodyCenter != null ? other.bodyCenter.position : other.transform.position) - origin;
                Vector3 flat = new Vector3(to.x, 0f, to.z);
                float d = flat.magnitude;
                if (d > p.reach) continue;
                if (Vector3.Dot(flat.normalized, dir) < 0.3f) continue;
                if (d < bestDist) { bestDist = d; best = other; }
            }

            if (best != null)
            {
                Vector3 hitPoint = best.chest != null ? best.chest.position : origin + dir * p.reach;
                bool blocked = best.isBlocking;
                float damage = p.damage * powerScale * (blocked ? Config.BlockDamageScale : 1f);
                best.ReceiveHit(damage, p, this, blocked);
                string snd = blocked ? "punch_block_1" : (Random.value < 0.5f ? "punch_hit_1" : "punch_hit_2");
                AudioManager.Instance?.Play(snd, blocked ? 0.55f : 0.95f, Random.Range(0.9f, 1.12f));
                if (!blocked && AudioManager.Instance != null)
                    AudioManager.Instance.PlayAt("punch_body_1", hitPoint, 0.5f, Random.Range(0.9f, 1.1f));
                if (sweatParticles != null)
                {
                    sweatParticles.transform.position = hitPoint;
                    sweatParticles.SetActive(true);
                }
                OnPunchLanded?.Invoke(0, damage, hitPoint);
            }

            float wait = animFinishTime - Time.time;
            if (wait > 0f) yield return new WaitForSeconds(wait);
            punchBusy = false;
            Play(Config.A_IdleFight, 0.14f);
            comboOpen = true;
            if (inputQueue.Count > 0 && Time.time > punchEndTime - 0.05f)
            {
                int next = inputQueue.Dequeue();
                TryPunch(next);
            }
        }

        public void ReceiveHit(float damage, PunchSlot attack, Fighter attacker, bool blocked)
        {
            if (isKO || isKnockedDown) return;
            float stunGain = attack != null ? attack.stun : damage * 0.4f;
            stun += stunGain;
            hp -= damage;
            lastDamageTaken = damage;
            totalDamageTaken += damage;
            regenHold = 0.8f;

            if (blocked)
            {
                stamina -= Config.BlockStaminaDrain;
                AudioManager.Instance?.Play("punch_block_2", 0.55f);
            }
            else
            {
                AudioManager.Instance?.Play("grunt_1", 0.45f, Random.Range(0.9f, 1.1f));
            }

            if (hp <= 0f) { hp = 0f; TriggerKO(); return; }
            if (stun >= maxStun) { stun = 0f; TriggerKnockdown(damage); return; }

            Play(Config.A_HitHead, 0.06f);
            if (attack != null && attack.pushback > 0f && attacker != null)
            {
                Vector3 dir = transform.position - attacker.transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.0001f) ApplyExternalPush(dir.normalized * attack.pushback);
            }
        }

        public void ApplyExternalPush(Vector3 impulse)
        {
            if (isRagdoll) return;
            StartCoroutine(PushRoutine(impulse));
        }

        private IEnumerator PushRoutine(Vector3 impulse)
        {
            float t = 0f;
            float dur = 0.16f;
            Vector3 start = transform.position;
            Vector3 target = start + impulse;
            while (t < dur)
            {
                t += Time.deltaTime;
                transform.position = Vector3.Lerp(start, target, t / dur);
                yield return null;
            }
        }

        public void TriggerKnockdown(float lastHitDamage)
        {
            if (isKnockedDown || isKO) return;
            isKnockedDown = true;
            knockedDownAt = Time.time;
            canAct = false;
            isBlocking = false;
            Play(Config.A_Knockdown, 0.08f);
            AudioManager.Instance?.Play("body_fall_1", 0.85f, Random.Range(0.92f, 1.08f));
            if (breathStarted) { AudioManager.Instance?.StopBreathing(aiBreathIndex, 0.4f); breathStarted = false; }
            AudioManager.Instance?.SetBreathing(aiBreathIndex, 0.15f, 0.7f);
            OnKnockedDown?.Invoke(this);
        }

        public void TriggerKO()
        {
            if (isKO) return;
            hp = 0f;
            isKO = true;
            isKnockedDown = true;
            canAct = false;
            Play(Config.A_KO, 0.08f);
            AudioManager.Instance?.Play("body_fall_2", 1f, Random.Range(0.85f, 1f));
            if (breathStarted) { AudioManager.Instance?.StopBreathing(aiBreathIndex, 0.4f); breathStarted = false; }
            OnKO?.Invoke(this);
        }

        private bool quickGetup;

        public void StartGetup(float chance)
        {
            if (!isKnockedDown || isKO) return;
            chance = Mathf.Clamp01(chance);
            quickGetup = chance > 0.5f;
            Play(quickGetup ? Config.A_GetupQuick : Config.A_Getup, 0.15f);
            StartCoroutine(GetupRoutine());
        }

        private IEnumerator GetupRoutine()
        {
            float wait = ClipLength(quickGetup ? Config.A_GetupQuick : Config.A_Getup);
            if (wait <= 0f) wait = 1.2f;
            yield return new WaitForSeconds(wait * 0.85f);
            OnGetupFinished();
        }

        public void OnGetupFinished()
        {
            isKnockedDown = false;
            canAct = true;
            isTired = stamina < Config.TiredThreshold;
            stun = 0f;
            hp = Mathf.Max(hp, maxHp * 0.18f);
            Ragdoll?.Disable();
            Play(Config.A_IdleFight, 0.2f);
            OnRecovered?.Invoke(this);
        }

        public void EnableRagdoll(bool enable)
        {
            if (isKO || isReferee) return;
            var r = Ragdoll;
            if (r == null) return;
            isRagdoll = enable;
            if (enable) r.Enable();
            else r.Disable();
        }

        public void UpdateStamina(float dt)
        {
            regenHold -= dt;
            if (regenHold <= 0f && !punchBusy && !isKnockedDown && !isKO)
                stamina = Mathf.Min(maxStamina, stamina + Config.StaminaRegen * dt);
            stun = Mathf.Max(0f, stun - dt * 26f);
            isTired = stamina < Config.TiredThreshold;
        }

        public void SetLocomotion(float forwardSpeed)
        {
            if (isKnockedDown || isKO || punchBusy || isCelebrating || isSitting) return;
            string want;
            float speed = Mathf.Abs(forwardSpeed);
            if (speed < 0.12f) want = isTired ? Config.A_TiredIdle : (isBlocking ? Config.A_Block : Config.A_IdleFight);
            else if (speed < 2.2f) want = forwardSpeed > 0f ? Config.A_WalkForward : Config.A_WalkBackward;
            else want = forwardSpeed > 0f ? Config.A_RunForward : Config.A_RunBackward;

            if (want != currentState)
            {
                float spd = speed > 2.2f ? Mathf.Clamp(speed / 4.5f, 0.8f, 1.6f) : 1f;
                Play(want, 0.18f);
                SetSpeed(want, isTired ? spd * 0.6f : spd);
            }
        }

        public float HpRatio => hp / Mathf.Max(1f, maxHp);
        public float StaminaRatio => stamina / Mathf.Max(1f, maxStamina);
        public bool IsBusy => punchBusy || isKnockedDown || isKO || isCelebrating || isSitting;

        public void ResetForFight(float facingValue)
        {
            hp = maxHp;
            stamina = maxStamina;
            stun = 0f;
            facing = facingValue > 0f ? 1 : -1;
            isKnockedDown = false;
            isKO = false;
            isRagdoll = false;
            canAct = true;
            isCelebrating = false;
            isSitting = false;
            isBlocking = false;
            punchBusy = false;
            comboOpen = false;
            inputQueue.Clear();
            lastDamageTaken = 0f;
            totalDamageTaken = 0f;
            EnsureClips();
            Ragdoll?.Disable();
            if (anim != null) anim.enabled = true;
            transform.rotation = facing > 0 ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.Euler(0f, -90f, 0f);
            Play(Config.A_IdleFight, 0.05f);
        }

        public void FaceTowards(Vector3 target)
        {
            Vector3 d = target - transform.position;
            if (Mathf.Abs(d.x) > 0.05f)
            {
                int want = d.x >= 0f ? 1 : -1;
                if (want != facing)
                {
                    facing = want;
                    transform.rotation = want > 0 ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.Euler(0f, -90f, 0f);
                }
            }
        }

        public void PlayCelebrate()
        {
            isCelebrating = true;
            canAct = false;
            Play(Config.A_Celebrate, 0.15f);
        }

        public void PlaySit()
        {
            isSitting = true;
            canAct = false;
            Play(Config.A_Sit, 0.25f);
        }

        public void PlayHitReaction()
        {
            if (isKnockedDown || isKO) return;
            Play(Config.A_HitHead, 0.06f);
        }
    }
}
