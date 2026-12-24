using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Nurmadog
{
    /// <summary>
    /// Story mode: Серый vs Шрам, cinematic cameras, referee count, slow-mo at 8,
    /// the back-of-the-head hit, hospital reconciliation, "Мы еще не закончили".
    /// </summary>
    public class StoryDirector : MonoBehaviour
    {
        public enum Act { Intro, BodyPunches, Jabs, Knockdown, Count, SlowmoCelebrate, WakeUp, BackHit, Hospital, End }

        [Header("Actors")]
        public Transform serySpawn;
        public Transform shramSpawn;
        public Transform refereeSpawn;

        [Header("Cinematic cameras")]
        public List<CinematicShot> shots = new List<CinematicShot>();

        [Header("Audio")]
        public string hospitalAmbience = "hospital_ambience";

        [System.Serializable]
        public class CinematicShot
        {
            public string name;
            public Vector3 position;
            public Vector3 lookAt;
        }

        private Act act = Act.Intro;
        private FightManager fm;
        private Fighter sery;
        private Fighter shram;
        private Fighter referee;
        private Camera cine;
        private Camera gameplayCam;
        private Canvas ui;
        private Text subtitle;
        private Image fadeImage;
        private bool shramDown;
        private bool seryDown;
        private bool hospitalLoaded;
        private float slowmoCount;

        private static readonly string[] CountClips = {
            "count_1","count_2","count_3","count_4","count_5","count_6","count_7","count_8","count_9","count_10"
        };

        private void Start()
        {
            fm = FindObjectOfType<FightManager>();
            if (fm != null) fm.IsStoryMode = true;
            gameplayCam = Camera.main;
            cine = EnvBuilder.CreateCamera("CinematicCamera", Vector3.back, Vector3.zero, 50f, Color.black);
            cine.tag = "Untagged";
            cine.depth = 5f;
            cine.gameObject.SetActive(false);
            BuildUi();
            StartCoroutine(WaitForFighters());
        }

        /// <summary>FightManager spawns the fighters; wait until they exist, then take over.</summary>
        private IEnumerator WaitForFighters()
        {
            while (fm == null || fm.Player == null || fm.Opponent == null) yield return null;
            sery = fm.Player;
            shram = fm.Opponent;
            referee = fm.Referee;

            sery.ResetForFight(1f);
            shram.ResetForFight(-1f);
            if (referee != null) referee.Play(Config.A_RefereeIdle, 0.1f);

            sery.enabled = false;
            shram.enabled = false;
            sery.canAct = false;
            shram.canAct = false;
            yield return StoryFlow();
        }

        private void BuildUi()
        {
            ui = UIFactory.CreateCanvas("StoryUI", 20);
            Transform t = ui.transform;
            UIFactory.CreatePanel("LetterTop", t, new Vector2(0f, 460f), new Vector2(1920f, 120f), Color.black);
            UIFactory.CreatePanel("LetterBottom", t, new Vector2(0f, -460f), new Vector2(1920f, 120f), Color.black);

            subtitle = UIFactory.CreateText("Subtitle", t, "", 24, TextAnchor.LowerCenter,
                new Vector2(0f, -400f), new Color(0.96f, 0.96f, 0.96f));

            var fadeGo = new GameObject("Fade", typeof(RectTransform), typeof(Image));
            fadeGo.transform.SetParent(t, false);
            var fi = fadeGo.GetComponent<Image>();
            fi.color = Color.black;
            fi.raycastTarget = false;
            var frt = (RectTransform)fadeGo.transform;
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
            frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
            fadeImage = fi;
        }

        private IEnumerator StoryFlow()
        {
            yield return Fade(1f, 0f, 1.4f);

            yield return ActIntro();
            yield return ActBodyPunches();
            yield return ActJabs();
            yield return ActKnockdown();
            yield return ActCount();
            yield return ActSlowmoCelebrate();
            yield return ActWakeUp();
            yield return ActBackHit();
            yield return ActHospitalTransition();
            yield return ActEnd();
        }

        // ------------------------------------------------------------ acts

        private IEnumerator ActIntro()
        {
            act = Act.Intro;
            SetShot(0);
            ShowSubtitle("story_intro");
            AudioManager.Instance?.StartCrowd(0.4f);
            yield return Wait(3.4f);
            SetShot(1);
            yield return Wait(2.2f);
        }

        private IEnumerator ActBodyPunches()
        {
            act = Act.BodyPunches;
            ShowSubtitle("story_body_punches");
            sery.enabled = true;
            shram.enabled = true;
            shram.canAct = false;
            for (int i = 0; i < 4; i++)
            {
                SetShot(2);
                sery.Play(i % 2 == 0 ? Config.U_PunchLeftHook : Config.U_PunchRightHook, 0.1f);
                shram.ReceiveHit(74f, MakeAttack(74f), sery, false);
                shram.stun = 0f;   // scripted beat: he must not fall yet
                AudioManager.Instance?.Play("punch_body_2", 0.95f, Random.Range(0.9f, 1.08f));
                fm?.HitStop(0.12f);
                yield return new WaitForSeconds(1.15f);
            }
            sery.hp = 840f;
            shram.hp = 620f;
            yield return new WaitForSeconds(0.5f);
        }

        private IEnumerator ActJabs()
        {
            act = Act.Jabs;
            ShowSubtitle("story_jabs");
            for (int i = 0; i < 2; i++)
            {
                SetShot(3);
                shram.Play(Config.U_PunchRightStraight, 0.1f);
                sery.ReceiveHit(118f, MakeAttack(118f), shram, false);
                sery.stun = 0f;    // two jabs, then the scripted knockdown
                AudioManager.Instance?.Play("punch_face_1", 1f, Random.Range(0.95f, 1.08f));
                fm?.HitStop(0.14f);
                yield return new WaitForSeconds(1.2f);
            }
            sery.hp = 600f;
            sery.stun = sery.maxStun * 0.9f;
            yield return new WaitForSeconds(0.5f);
        }

        private PunchSlot MakeAttack(float dmg)
        {
            return new PunchSlot {
                stateName = Config.U_PunchRightStraight, damage = dmg,
                staminaCost = 0f, reach = 2f, impactNormalizedTime = 0.4f,
                stun = dmg * 0.65f, pushback = 0.2f
            };
        }

        private IEnumerator ActKnockdown()
        {
            act = Act.Knockdown;
            ShowSubtitle("story_fall");
            SetShot(4);
            shram.Play(Config.U_PunchRightStraight, 0.08f);
            yield return new WaitForSeconds(0.35f);
            sery.ReceiveHit(300f, MakeAttack(300f), shram, false);
            sery.stun = 0f;
            sery.canAct = false;
            sery.TriggerKnockdown(300f);
            sery.EnableRagdoll(true);
            seryDown = true;
            AudioManager.Instance?.Play("body_fall_1", 1f, 0.9f);
            yield return new WaitForSeconds(1.6f);
            SetShot(5);
            yield return new WaitForSeconds(1.2f);
            if (referee != null) referee.FaceTowards(sery.transform.position);
        }

        private IEnumerator ActCount()
        {
            act = Act.Count;
            ShowSubtitle("story_count");
            if (fm != null) { fm.SetCountVisible(false); }
            // the count is driven by the director (voice + referee), not the fight manager
            for (int i = 1; i <= 8; i++)
            {
                SetShot(5);
                ShowCount(i);
                if (referee != null) referee.FaceTowards(sery.transform.position);
                AudioManager.Instance?.Play(CountClips[i - 1], 1f);
                if (i == 8)
                {
                    SetShot(6);
                    ShowSubtitle("story_slowmo");
                }
                yield return new WaitForSeconds(1.05f);
            }
            ShowCount(0);
        }

        private void ShowCount(int number)
        {
            if (subtitle == null) return;
            subtitle.text = number > 0 ? number.ToString() : "";
        }

        private IEnumerator ActSlowmoCelebrate()
        {
            act = Act.SlowmoCelebrate;
            Time.timeScale = 0.22f;
            SetShot(6);
            AudioManager.Instance?.Play("crowd_cheer", 0.9f);
            yield return new WaitForSecondsRealtime(1.5f);
            Time.timeScale = 1f;

            // Шрам jumps and celebrates over the fallen Серый
            shram.canAct = true;
            shram.PlayCelebrate();
            AudioManager.Instance?.Play("crowd_cheer", 1f);
            yield return new WaitForSeconds(2.4f);
        }

        private IEnumerator ActWakeUp()
        {
            act = Act.WakeUp;
            ShowSubtitle("story_wake");
            SetShot(7);
            sery.hp = 380f;
            sery.totalDamageTaken = 520f;
            sery.stun = 0f;
            yield return new WaitForSeconds(0.6f);
            sery.StartGetup(1f);
            yield return new WaitForSeconds(2.2f);
            ShowSubtitle("");
        }

        private IEnumerator ActBackHit()
        {
            act = Act.BackHit;
            ShowSubtitle("story_backhit");
            SetShot(8);
            yield return new WaitForSeconds(0.7f);
            shram.isCelebrating = false;
            sery.FaceTowards(shram.transform.position);
            sery.Play(Config.U_PunchRightStraight, 0.05f);
            yield return new WaitForSeconds(0.3f);
            AudioManager.Instance?.Play("punch_face_2", 1f, 0.85f);
            AudioManager.Instance?.Play("bone_break", 0.9f);
            shram.ReceiveHit(999f, MakeAttack(999f), sery, false);
            shram.TriggerKO();
            shram.EnableRagdoll(true);
            fm?.HitStop(0.3f);
            yield return new WaitForSeconds(1.4f);
            ShowSubtitle("story_hospital_go");
            yield return new WaitForSeconds(2.4f);
        }

        private IEnumerator ActHospitalTransition()
        {
            act = Act.Hospital;
            if (hospitalLoaded) yield break;
            hospitalLoaded = true;
            AudioManager.Instance?.StopCrowd(0.6f);
            yield return Fade(0f, 1f, 1.2f);
            UnityEngine.SceneManagement.SceneManager.LoadScene("Hospital");
            yield return null;
        }

        private IEnumerator ActEnd()
        {
            act = Act.End;
            yield return Wait(0.1f);
        }

        // ------------------------------------------------------------ helpers

        private void SetShot(int index)
        {
            if (cine == null || shots == null || shots.Count == 0) return;
            if (index < 0 || index >= shots.Count) return;
            var s = shots[index];
            cine.transform.position = s.position;
            cine.transform.LookAt(s.lookAt);
            if (!cine.gameObject.activeSelf)
            {
                cine.gameObject.SetActive(true);
                if (gameplayCam != null) gameplayCam.enabled = false;
            }
        }

        private void ShowSubtitle(string key)
        {
            if (subtitle == null) return;
            subtitle.text = string.IsNullOrEmpty(key) ? "" : SubtitleBank.Get(key);
        }

        private IEnumerator Wait(float t) { yield return new WaitForSeconds(t); }

        private IEnumerator Fade(float from, float to, float time)
        {
            if (fadeImage == null) yield break;
            float t = 0f;
            while (t < time)
            {
                t += Time.unscaledDeltaTime;
                fadeImage.color = Color.Lerp(Color.black, Color.clear, Mathf.InverseLerp(from, to, t / time));
                yield return null;
            }
            fadeImage.color = to <= 0.5f ? Color.black : Color.clear;
        }

        public void OnKO(Fighter winner)
        {
            if (act == Act.BackHit) ShowSubtitle("story_hospital_go");
        }

        private void OnDestroy()
        {
            if (Time.timeScale < 1f) Time.timeScale = 1f;
        }
    }

    /// <summary>Localized story lines.</summary>
    public static class SubtitleBank
    {
        public static string Get(string key)
        {
            switch (key)
            {
                case "story_intro": return "Подпольный турнир. Первый бой.";
                case "story_body_punches": return "Серый работает по корпусу.";
                case "story_jabs": return "Шрам дважды достаёт до головы.";
                case "story_fall": return "Серый падает.";
                case "story_count": return "Судя ведёт отсчёт.";
                case "story_slowmo": return "Восьмая секунда. Шрам празднует.";
                case "story_wake": return "Серый видит это. Он встаёт.";
                case "story_backhit": return "Удар по затылку.";
                case "story_hospital_go": return "На следующий день.";
                case "story_hospital_sit": return "Брат, прости меня за это. Я знаю, это спорт — так нельзя было.";
                case "story_hospital_reply": return "Мы ещё не закончили.";
                case "story_end": return "";
                default: return "";
            }
        }
    }
}
