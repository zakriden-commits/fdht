using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Nurmadog
{
    /// <summary>Hospital reconciliation: Серый visits Шрам with groceries, sits and apologizes;
    /// Шрам answers "Мы ещё не закончили" and smiles. Then the story ends and select unlocks.</summary>
    public class HospitalScene : MonoBehaviour
    {
        private Fighter sery;
        private Fighter shram;
        private Canvas ui;
        private Text subtitle;
        private Image fadeImage;
        private bool ended;
        private Camera cam;

        private void Start()
        {
            cam = Camera.main;
            BuildUi();
            SpawnActors();
            AudioManager.Instance?.StartMenuMusic(0.12f);
            StartCoroutine(Director());
        }

        private void BuildUi()
        {
            ui = UIFactory.CreateCanvas("HospitalUI", 10);
            Transform t = ui.transform;
            UIFactory.CreatePanel("LetterTop", t, new Vector2(0f, 460f), new Vector2(1920f, 120f), Color.black);
            UIFactory.CreatePanel("LetterBottom", t, new Vector2(0f, -460f), new Vector2(1920f, 120f), Color.black);

            subtitle = UIFactory.CreateText("Subtitle", t, "", 24, TextAnchor.LowerCenter,
                new Vector2(0f, -400f), new Color(0.95f, 0.95f, 0.95f));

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

        private void SpawnActors()
        {
            EnvBuilder.BuildHospitalRoom(transform, 4f, 4f);
            Camera c = Camera.main;
            if (c == null)
            {
                c = EnvBuilder.CreateCamera("HospitalCamera", new Vector3(0.6f, 1.7f, 3.6f), new Vector3(1.2f, 0.9f, 0.2f), 45f, new Color(0.1f, 0.11f, 0.13f));
            }
            c.transform.position = new Vector3(0.4f, 1.7f, 3.8f);
            c.transform.LookAt(new Vector3(1.2f, 0.8f, 0.2f));

            shram = FighterSpawn.Spawn(Config.Shram, new Vector3(1.6f, 0.75f, 0.6f), Quaternion.Euler(0f, -90f, 0f), false);
            shram.ResetForFight(-1f);
            shram.canAct = false;
            shram.isKnockedDown = false;
            shram.Play(Config.A_Lying, 0.3f);

            sery = FighterSpawn.Spawn(Config.Sery, new Vector3(-1.1f, 0f, 0.4f), Quaternion.Euler(0f, 80f, 0f), true);
            sery.ResetForFight(1f);
            sery.canAct = false;
        }

        private IEnumerator Director()
        {
            yield return Fade(1f, 0f, 2.2f);

            yield return Say("story_hospital_go", 2.4f);

            // Серый садится
            sery.FaceTowards(shram.bodyCenter.position);
            yield return Wait(0.8f);
            sery.PlaySit();
            sery.transform.position = new Vector3(0.55f, 0.35f, 0.55f);
            yield return Wait(1.6f);

            yield return Say("story_hospital_sit", 4.4f);

            yield return Say("story_hospital_reply", 3.6f);

            // Шрам улыбается — лёгкий поворот головы к Серому
            shram.FaceTowards(sery.bodyCenter.position);
            yield return Wait(2.0f);

            yield return Say("", 1.2f);
            yield return Fade(0f, 1f, 3.2f);

            ended = true;
            PlayerProfile.StoryWatched = true;
            PlayerProfile.Save();
            yield return Wait(1.0f);
            UnityEngine.SceneManagement.SceneManager.LoadScene("Select");
        }

        private IEnumerator Say(string key, float hold)
        {
            if (subtitle != null) subtitle.text = SubtitleBank.Get(key);
            yield return Wait(hold);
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
    }
}
