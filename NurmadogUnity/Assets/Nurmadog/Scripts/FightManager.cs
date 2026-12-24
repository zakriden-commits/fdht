using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Nurmadog
{
    /// <summary>Owns the fight: rounds, timers, HP/stamina, ten-count, KO and victory.</summary>
    public class FightManager : MonoBehaviour
    {
        public static FightManager Instance { get; private set; }

        [Header("Rules")]
        [SerializeField] public int roundCount = Config.RoundCountShort;
        [SerializeField] public float roundTime = Config.RoundTimeShort;
        [SerializeField] public float breakTime = 8f;

        [Header("Difficulty (medium)")]
        [Range(0f, 1f)] [SerializeField] private float aiReaction = 0.38f;
        [Range(0f, 1f)] [SerializeField] private float aiAggression = 0.55f;
        [Range(0f, 1f)] [SerializeField] private float aiBlockChance = 0.42f;
        [Range(0f, 1f)] [SerializeField] private float aiComboChance = 0.28f;

        [Header("Slomo")]
        [SerializeField] private float slowmoScale = 0.22f;
        [SerializeField] private float slowmoDuration = 1.8f;

        [Header("Scene references")]
        public Transform playerSpawn;
        public Transform opponentSpawn;
        public Transform refereeSpot;
        public Transform ringCenter;
        public Camera fightCamera;

        public readonly List<Fighter> Fighters = new List<Fighter>();
        public Fighter Player { get; private set; }
        public Fighter Opponent { get; private set; }
        public Fighter Referee { get; private set; }
        public bool IsStoryMode { get; set; }
        public bool IsPaused { get; private set; }
        public bool Counting => counting;
        public int CurrentCount => countNumber;

        private int currentRound = 1;
        private float timeLeft;
        private float countTimer;
        private int countNumber;
        private bool counting;
        private bool roundOver;
        private bool fightEnded;
        private string playerId;
        private string opponentId;
        private int playerRoundsWon;
        private int opponentRoundsWon;
        private Coroutine slowmoRoutine;

        private Canvas uiCanvas;
        private Slider hpPlayer, hpOpponent, stPlayer, stOpponent;
        private Text timerLabel, roundLabel, countLabel, getupLabel, resultLabel;
        private GameObject resultPanel;
        private Camera defaultCamera;

        private readonly string[] countClips = {
            "count_1","count_2","count_3","count_4","count_5","count_6","count_7","count_8","count_9","count_10"
        };

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            if (IsStoryMode)
            {
                playerId = Config.Sery;
                opponentId = Config.Shram;
                roundCount = 1;
                roundTime = 999f;
                StoryDirector director = FindObjectOfType<StoryDirector>();
                if (director != null) director.Configure(this);
            }
            else
            {
                playerId = string.IsNullOrEmpty(PlayerProfile.LastPlayerId) ? Config.Sery : PlayerProfile.LastPlayerId;
                // the AI may use any of the three fighters except the player's pick
                var options = new List<string>(Config.FighterIds);
                options.Remove(playerId);
                opponentId = options.Count > 0 ? options[Random.Range(0, options.Count)] : Config.Shram;
                PlayerProfile.LastOpponentId = opponentId;
            }

            defaultCamera = Camera.main;
            BuildUi();
            SpawnFighters();
            AttachSideCamera();
            if (refereeSpot != null) SpawnReferee();
            UpdateRoundLabel();
            timeLeft = roundTime;
            AudioManager.Instance?.StartCrowd(IsStoryMode ? 0.45f : 0.3f);
        }

        // ---------------------------------------------------------------- UI

        private void BuildUi()
        {
            uiCanvas = UIFactory.CreateCanvas("FightUI", 10);
            uiCanvas.transform.SetParent(transform, false);
            Transform t = uiCanvas.transform;

            UIFactory.CreatePanel("Dimmer", t, Vector2.zero, new Vector2(1920, 1080), new Color(0f, 0f, 0f, 0.25f));

            // player bars top-left
            UIFactory.CreateBar("HpPlayer", t, new Vector2(-430f, 330f), new Vector2(240f, 14f),
                new Color(0.28f, 0.85f, 0.3f), new Color(0.1f, 0.14f, 0.1f));
            UIFactory.CreateBar("StPlayer", t, new Vector2(-430f, 308f), new Vector2(200f, 9f),
                new Color(0.4f, 0.9f, 0.45f), new Color(0.1f, 0.14f, 0.1f));
            hpPlayer = t.Find("HpPlayer").GetComponent<Slider>();
            stPlayer = t.Find("StPlayer").GetComponent<Slider>();

            // opponent bars top-right
            UIFactory.CreateBar("HpOpponent", t, new Vector2(430f, 330f), new Vector2(240f, 14f),
                new Color(0.28f, 0.85f, 0.3f), new Color(0.1f, 0.14f, 0.1f));
            UIFactory.CreateBar("StOpponent", t, new Vector2(430f, 308f), new Vector2(200f, 9f),
                new Color(0.4f, 0.9f, 0.45f), new Color(0.1f, 0.14f, 0.1f));
            hpOpponent = t.Find("HpOpponent").GetComponent<Slider>();
            stOpponent = t.Find("StOpponent").GetComponent<Slider>();

            timerLabel = UIFactory.CreateText("Timer", t, "1:00", 44, TextAnchor.MiddleCenter,
                Vector2.zero, new Color(0.95f, 0.95f, 0.95f));
            roundLabel = UIFactory.CreateText("Round", t, "ROUND 1/3", 26, TextAnchor.MiddleCenter,
                new Vector2(0f, 42f), new Color(0.85f, 0.85f, 0.88f));
            countLabel = UIFactory.CreateText("Count", t, "", 180, TextAnchor.MiddleCenter,
                new Vector2(0f, 30f), new Color(1f, 0.35f, 0.3f));
            getupLabel = UIFactory.CreateText("Getup", t, "ДЕРЖИ ПРОБЕЛ", 24, TextAnchor.MiddleCenter,
                new Vector2(0f, -160f), new Color(0.5f, 0.95f, 0.6f));

            resultPanel = new GameObject("ResultPanel", typeof(RectTransform));
            resultPanel.transform.SetParent(t, false);
            var rp = (RectTransform)resultPanel.transform;
            rp.anchorMin = Vector2.zero; rp.anchorMax = Vector2.one;
            rp.offsetMin = Vector2.zero; rp.offsetMax = Vector2.zero;
            UIFactory.CreatePanel("ResultBg", resultPanel.transform, Vector2.zero, new Vector2(560f, 190f),
                new Color(0.02f, 0.02f, 0.03f, 0.85f));
            resultLabel = UIFactory.CreateText("ResultText", resultPanel.transform, "", 52,
                TextAnchor.MiddleCenter, Vector2.zero, new Color(0.9f, 0.95f, 0.9f));
            resultPanel.SetActive(false);

            SetCountVisible(false);
            getupLabel.gameObject.SetActive(false);
        }

        private void SetCountVisible(bool v)
        {
            countLabel.gameObject.SetActive(v);
        }

        // -------------------------------------------------------------- spawns

        private void SpawnFighters()
        {
            Vector3 pp = playerSpawn != null ? playerSpawn.position : new Vector3(-1.6f, 0f, 0f);
            Vector3 po = opponentSpawn != null ? opponentSpawn.position : new Vector3(1.6f, 0f, 0f);
            Quaternion rp = Quaternion.Euler(0f, 90f, 0f);

            Player = FighterSpawn.Spawn(playerId, pp, rp, true);
            Opponent = FighterSpawn.Spawn(opponentId, po, Quaternion.Euler(0f, -90f, 0f), false);
            Fighters.Add(Player);
            Fighters.Add(Opponent);

            Player.ResetForFight(1f);
            Opponent.ResetForFight(-1f);

            Player.OnKnockedDown += OnFighterKnockedDown;
            Player.OnKO += OnFighterKO;
            Player.OnRecovered += OnFighterRecovered;
            Opponent.OnKnockedDown += OnFighterKnockedDown;
            Opponent.OnKO += OnFighterKO;
            Opponent.OnRecovered += OnFighterRecovered;

            var ai = Opponent.gameObject.GetComponent<AIBrain>();
            if (ai == null) ai = Opponent.gameObject.AddComponent<AIBrain>();
            ai.Reaction = aiReaction;
            ai.Aggression = aiAggression;
            ai.BlockChance = aiBlockChance;
            ai.ComboChance = aiComboChance;
            ai.SetTarget(Player);

            if (!IsStoryMode)
            {
                var pc = Player.gameObject.GetComponent<PlayerController>();
                if (pc == null) pc = Player.gameObject.AddComponent<PlayerController>();
                pc.SetMoveEnabled(true);
            }
        }

        private void AttachSideCamera()
        {
            if (fightCamera == null) return;
            var side = fightCamera.gameObject.GetComponent<SideCamera>();
            if (side == null) side = fightCamera.gameObject.AddComponent<SideCamera>();
            side.SetFighters(Player.transform, Opponent.transform);
        }

        private void SpawnReferee()
        {
            Referee = FighterSpawn.Spawn(Config.Referee, refereeSpot.position, refereeSpot.rotation, false);
            Referee.isReferee = true;
            Referee.countsForVictory = false;
            Referee.Play(Config.A_RefereeIdle, 0.1f);
        }

        // -------------------------------------------------------------- update

        private void Update()
        {
            if (fightEnded || IsPaused) return;
            if (Player == null || Opponent == null) return;

            if (!roundOver && !IsStoryMode)
            {
                timeLeft -= Time.deltaTime;
                if (timeLeft <= 0f) { timeLeft = 0f; EndRound(); }
            }

            foreach (var f in Fighters)
            {
                if (f != null && !f.isReferee) f.UpdateStamina(Time.deltaTime);
            }

            SeparateFighters();
            if (counting) UpdateCount();
            UpdateUi();
        }

        private void SeparateFighters()
        {
            Vector3 a = Player.transform.position;
            Vector3 b = Opponent.transform.position;
            Vector3 d = b - a;
            d.y = 0f;
            float dist = d.magnitude;
            float min = Mathf.Max(Player.minSeparation, Opponent.minSeparation);
            if (dist < min && dist > 0.0001f)
            {
                Vector3 push = d.normalized * (min - dist) * 0.5f;
                if (!Player.IsBusy) Player.transform.position -= push;
                if (!Opponent.IsBusy) Opponent.transform.position += push;
            }
        }

        private void UpdateUi()
        {
            if (timerLabel != null)
            {
                if (IsStoryMode) { timerLabel.text = "--:--"; }
                else
                {
                    int total = Mathf.CeilToInt(timeLeft);
                    timerLabel.text = string.Format("{0}:{1:00}", total / 60, total % 60);
                }
            }
            if (hpPlayer != null) hpPlayer.value = Player.HpRatio;
            if (hpOpponent != null) hpOpponent.value = Opponent.HpRatio;
            if (stPlayer != null) stPlayer.value = Player.StaminaRatio;
            if (stOpponent != null) stOpponent.value = Opponent.StaminaRatio;
            if (getupLabel != null)
                getupLabel.gameObject.SetActive(counting && Player != null && Player.isKnockedDown && !Player.isKO);
        }

        private void UpdateRoundLabel()
        {
            if (roundLabel != null) roundLabel.text = "ROUND " + currentRound + "/" + roundCount;
        }

        private void UpdateCount()
        {
            countTimer += Time.deltaTime;
            if (countTimer < 1f) return;
            countTimer = 0f;
            countNumber++;

            if (countNumber <= Config.CountSeconds)
            {
                if (countLabel != null)
                {
                    countLabel.gameObject.SetActive(true);
                    countLabel.text = countNumber.ToString();
                }
                int idx = countNumber - 1;
                if (idx >= 0 && idx < countClips.Length)
                    AudioManager.Instance?.Play(countClips[idx], 0.95f, 1f);

                if (IsStoryMode && countNumber >= 8 && slowmoRoutine == null)
                    slowmoRoutine = StartCoroutine(Slowmo(slowmoScale, slowmoDuration));
            }

            var downed = GetDownedFighter();
            if (downed == null)
            {
                counting = false;
                countNumber = 0;
                SetCountVisible(false);
                return;
            }

            if (downed.isPlayer && countNumber >= 2 && countNumber < Config.CountSeconds)
            {
                if (Input.GetKey(KeyCode.Space))
                {
                    float chance = GetupChance(downed);
                    if (Random.value < chance * 0.75f)
                    {
                        FinishCount(false);
                        downed.StartGetup(chance);
                        return;
                    }
                }
            }

            if (countNumber >= Config.CountSeconds)
            {
                if (downed.isKO) { FinishCount(true); return; }

                if (!downed.isPlayer)
                {
                    float chance = GetupChance(downed);
                    if (Random.value < chance) { FinishCount(false); downed.StartGetup(chance); return; }
                }
                FinishCount(true);
            }
        }

        private float GetupChance(Fighter f)
        {
            float chance = Config.GetupBaseChance
                         - f.lastDamageTaken * 0.012f
                         - f.totalDamageTaken * 0.0022f;
            return Mathf.Clamp01(chance);
        }

        private void FinishCount(bool ko)
        {
            counting = false;
            countNumber = 0;
            SetCountVisible(false);
            var downed = GetDownedFighter();
            if (ko && downed != null) FinishKO(downed);
        }

        private Fighter GetDownedFighter()
        {
            foreach (var f in Fighters)
            {
                if (f != null && !f.isReferee && f.isKnockedDown) return f;
            }
            return null;
        }

        private IEnumerator Slowmo(float scale, float duration)
        {
            Time.timeScale = scale;
            yield return new WaitForSecondsRealtime(duration);
            Time.timeScale = 1f;
            slowmoRoutine = null;
        }

        private void OnFighterKnockedDown(Fighter f)
        {
            if (IsStoryMode)
            {
                // the story director owns the count, the slow-mo and the cameras
                f.EnableRagdoll(true);
                return;
            }
            counting = true;
            countTimer = 0f;
            countNumber = 0;
            SetCountVisible(false);
            f.EnableRagdoll(true);
            StartCoroutine(CameraFocus(f.transform, 1.1f));
        }

        private void OnFighterKO(Fighter f)
        {
            if (fightEnded) return;
            FinishKO(f);
        }

        private void OnFighterRecovered(Fighter f)
        {
            if (f.isPlayer && getupLabel != null) getupLabel.gameObject.SetActive(false);
            f.EnableRagdoll(false);
        }

        private IEnumerator CameraFocus(Transform target, float time)
        {
            Camera cam = fightCamera != null ? fightCamera : defaultCamera;
            if (cam == null) yield break;
            Vector3 start = cam.transform.position;
            Vector3 end = target.position + new Vector3(0f, 1.5f, -5.0f);
            float t = 0f;
            while (t < time)
            {
                t += Time.deltaTime;
                cam.transform.position = Vector3.Lerp(start, end, Mathf.SmoothStep(0f, 1f, t / time));
                yield return null;
            }
        }

        private void FinishKO(Fighter loser)
        {
            if (fightEnded) return;
            fightEnded = true;
            counting = false;
            SetCountVisible(false);
            var winner = loser == Player ? Opponent : Player;
            if (winner != null && !IsStoryMode) winner.PlayCelebrate();
            AudioManager.Instance?.Play("bell", 1f);
            AudioManager.Instance?.StopCrowd(1.2f);

            if (IsStoryMode)
            {
                var director = FindObjectOfType<StoryDirector>();
                if (director != null) director.OnKO(winner);
            }
            else
            {
                if (winner == Player) playerRoundsWon++; else opponentRoundsWon++;
                ShowResult(winner == Player ? "ПОБЕДА" : "ПОРАЖЕНИЕ");
                StartCoroutine(ReturnToMenuAfter(4f));
            }
        }

        private void EndRound()
        {
            roundOver = true;
            var lead = Player.HpRatio >= Opponent.HpRatio ? Player : Opponent;
            if (lead == Player) playerRoundsWon++; else opponentRoundsWon++;
            AudioManager.Instance?.Play("bell", 1f);

            bool decided = currentRound >= roundCount || playerRoundsWon > roundCount / 2 || opponentRoundsWon > roundCount / 2;
            if (decided)
            {
                fightEnded = true;
                var winner = playerRoundsWon >= opponentRoundsWon ? Player : Opponent;
                if (playerRoundsWon == opponentRoundsWon)
                    winner = Player.HpRatio >= Opponent.HpRatio ? Player : Opponent;
                winner.PlayCelebrate();
                ShowResult(winner == Player ? "ПОБЕДА" : "ПОРАЖЕНИЕ");
                StartCoroutine(ReturnToMenuAfter(4f));
                return;
            }

            StartCoroutine(NextRound());
        }

        private IEnumerator NextRound()
        {
            yield return new WaitForSeconds(breakTime);
            currentRound++;
            UpdateRoundLabel();
            timeLeft = roundTime;
            roundOver = false;

            Player.transform.position = playerSpawn.position;
            Opponent.transform.position = opponentSpawn.position;
            Player.ResetForFight(1f);
            Opponent.ResetForFight(-1f);
            yield return new WaitForSeconds(1.2f);
        }

        private void ShowResult(string text)
        {
            if (resultPanel != null) resultPanel.SetActive(true);
            if (resultLabel != null) resultLabel.text = text;
        }

        private IEnumerator ReturnToMenuAfter(float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            UnityEngine.SceneManagement.SceneManager.LoadScene("Menu");
        }

        // ------------------------------------------------------------ story API

        public void ForceStoryKnockdown(Fighter f)
        {
            f.stun = f.maxStun;
            f.TriggerKnockdown(0f);
        }

        public void ForceGetup(Fighter f, float chance)
        {
            if (f.isKnockedDown) f.StartGetup(chance);
        }

        public void SetRefereeIdle(string state)
        {
            if (Referee != null) Referee.Play(state, 0.2f);
        }

        public void SetRefereeVisible(bool v)
        {
            if (Referee != null) Referee.gameObject.SetActive(v);
        }

        public void ResetFightTimer()
        {
            timeLeft = roundTime;
            fightEnded = false;
            counting = false;
            SetCountVisible(false);
            if (resultPanel != null) resultPanel.SetActive(false);
        }

        public void PauseGame(bool paused)
        {
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
        }

        public void HitStop(float duration)
        {
            StartCoroutine(HitStopRoutine(duration));
        }

        private IEnumerator HitStopRoutine(float duration)
        {
            Time.timeScale = 0.05f;
            yield return new WaitForSecondsRealtime(duration);
            Time.timeScale = 1f;
        }
    }
}
