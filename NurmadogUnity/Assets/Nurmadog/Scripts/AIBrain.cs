using UnityEngine;

namespace Nurmadog
{
    /// <summary>Medium-strength opponent AI: keeps range, mixes punches, blocks sometimes, tires out.</summary>
    [RequireComponent(typeof(Fighter))]
    public class AIBrain : MonoBehaviour
    {
        [HideInInspector] public bool Enabled = true;

        [Range(0f, 1f)] public float Reaction = 0.4f;
        [Range(0f, 1f)] public float Aggression = 0.55f;
        [Range(0f, 1f)] public float BlockChance = 0.42f;
        [Range(0f, 1f)] public float ComboChance = 0.28f;

        private Fighter self;
        private Fighter target;
        private float thinkTimer;
        private float moveInput;
        private bool blockHeld;

        public void SetTarget(Fighter t) { target = t; }

        private void Awake()
        {
            self = GetComponent<Fighter>();
            self.SetAI(1);
        }

        private void Update()
        {
            if (!Enabled || self == null || target == null) return;
            if (self.IsBusy || self.isKO) return;
            if (FightManager.Instance != null && FightManager.Instance.IsStoryMode) return;

            thinkTimer -= Time.deltaTime;
            float dist = Vector3.Distance(self.transform.position, target.transform.position);
            self.FaceTowards(target.transform.position);

            if (thinkTimer <= 0f)
            {
                thinkTimer = Mathf.Lerp(0.8f, 0.3f, Aggression) * Random.Range(0.85f, 1.2f);

                bool targetAttacking = target.IsBusy;
                bool wantBlock = targetAttacking && Random.value < BlockChance;
                if (wantBlock && !blockHeld) { blockHeld = true; self.SetBlock(true); }
                else if (!wantBlock && blockHeld) { blockHeld = false; self.SetBlock(false); }

                if (!self.isTired && self.stamina > 22f && dist < Config.PunchRange && Random.value < Aggression)
                {
                    int punch = ChoosePunch(dist);
                    self.QueuePunch(punch);
                    if (Random.value < ComboChance)
                    {
                        int second = punch <= 3 ? punch + 3 : punch - 3;
                        self.QueuePunch(second);
                    }
                }
            }

            // locomotion: approach or give ground, with a little lateral drift
            float want;
            if (dist > 1.5f) want = 1f;
            else if (dist < 0.85f) want = -0.7f;
            else want = Mathf.Sin(Time.time * 0.7f) * 0.25f;
            moveInput = Mathf.Lerp(moveInput, want, Time.deltaTime * 3f);
            self.SetLocomotion(moveInput * self.walkSpeed * (self.isTired ? 0.7f : 1f));
            Vector3 delta = new Vector3(moveInput, 0f, 0f) * Time.deltaTime * self.walkSpeed * 0.85f;
            self.transform.position += delta;
        }

        private int ChoosePunch(float dist)
        {
            float r = Random.value;
            if (dist < 1.05f)
            {
                if (r < 0.3f) return 2;
                if (r < 0.6f) return 5;
                if (r < 0.8f) return 3;
                return 6;
            }
            if (r < 0.35f) return 1;
            if (r < 0.7f) return 4;
            if (r < 0.85f) return 2;
            return 5;
        }

        public void ForcePunch(int id) => self.QueuePunch(id);
    }
}
