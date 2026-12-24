using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Nurmadog
{
    /// <summary>Title screen: big "Nurmadog" logo, Play button, round format, controls, quit.</summary>
    public class MenuManager : MonoBehaviour
    {
        private Canvas canvas;
        private GameObject mainPanel, settingsPanel, controlsPanel;
        private Text controlsLabel, roundsLabel;

        private void Start()
        {
            BuildUi();
            AudioManager.Instance?.StartMenuMusic(0.2f);
        }

        private void BuildUi()
        {
            canvas = UIFactory.CreateCanvas("MenuUI", 10);
            Transform t = canvas.transform;
            var bg = UIFactory.CreateImage("Backdrop", t, Vector2.zero, new Vector2(1920, 1080),
                UIFactory.CreateSolidSprite(), new Color(0.05f, 0.055f, 0.07f));

            UIFactory.CreateText("Title", t, Config.GameTitle, 120, TextAnchor.MiddleCenter,
                new Vector2(0f, 190f), new Color(0.92f, 0.94f, 0.92f));
            UIFactory.CreateText("Subtitle", t, "БОЙЦОВСКИЙ КЛУБ", 30, TextAnchor.MiddleCenter,
                new Vector2(0f, 110f), new Color(0.72f, 0.24f, 0.22f));

            mainPanel = new GameObject("MainPanel", typeof(RectTransform));
            mainPanel.transform.SetParent(t, false);

            UIFactory.CreateButton("Play", mainPanel.transform, "ИГРАТЬ", Vector2.zero, new Vector2(320f, 76f), OnPlay, 40);
            UIFactory.CreateButton("Rounds", mainPanel.transform, RoundLabel(), new Vector2(0f, -96f), new Vector2(320f, 60f), OnToggleRounds, 26);
            UIFactory.CreateButton("Controls", mainPanel.transform, "УПРАВЛЕНИЕ", new Vector2(0f, -166f), new Vector2(320f, 54f), OnControls, 24);
            UIFactory.CreateButton("Quit", mainPanel.transform, "ВЫХОД", new Vector2(0f, -230f), new Vector2(320f, 54f), OnQuit, 24);

            roundsLabel = UIFactory.CreateText("RoundsLabel", t, "", 22, TextAnchor.MiddleCenter,
                new Vector2(0f, -290f), new Color(0.75f, 0.78f, 0.8f));

            settingsPanel = new GameObject("ControlsPanel", typeof(RectTransform));
            settingsPanel.transform.SetParent(t, false);
            var sp = (RectTransform)settingsPanel.transform;
            sp.anchorMin = Vector2.zero; sp.anchorMax = Vector2.one;
            sp.offsetMin = Vector2.zero; sp.offsetMax = Vector2.zero;
            UIFactory.CreatePanel("ControlsBg", settingsPanel.transform, Vector2.zero, new Vector2(680f, 430f),
                new Color(0.03f, 0.03f, 0.04f, 0.9f));
            controlsLabel = UIFactory.CreateText("ControlsText", settingsPanel.transform,
                "1 — левый прямой\n2 — левый боковой\n3 — левый апперкот\n4 — правый прямой\n5 — правый боковой\n6 — правый апперкот\nShift — блок\nПробел (удерживать) — встать\nA/D или стрелки — движение",
                20, TextAnchor.MiddleCenter, new Vector2(0f, 20f), new Color(0.9f, 0.9f, 0.9f));
            UIFactory.CreateButton("Back", settingsPanel.transform, "НАЗАД", new Vector2(0f, -220f), new Vector2(200f, 52f), OnBack, 22);
            settingsPanel.SetActive(false);
        }

        private string RoundLabel()
        {
            return PlayerProfile.RoundSeconds >= 90f ? "РАУНДЫ: 5 × 1:30" : "РАУНДЫ: 3 × 1:00";
        }

        public void OnPlay()
        {
            AudioManager.Instance?.Play("ui_click", 0.8f);
            AudioManager.Instance?.StopMenuMusic(0.4f);
            if (!PlayerProfile.StoryWatched)
            {
                PlayerProfile.StoryWatched = true;
                PlayerProfile.Save();
                SceneManager.LoadScene("Story");
            }
            else
            {
                SceneManager.LoadScene("Select");
            }
        }

        public void OnToggleRounds()
        {
            if (PlayerProfile.RoundSeconds >= 90f)
            {
                PlayerProfile.Rounds = 3;
                PlayerProfile.RoundSeconds = 60f;
            }
            else
            {
                PlayerProfile.Rounds = 5;
                PlayerProfile.RoundSeconds = 90f;
            }
            PlayerProfile.Save();
            AudioManager.Instance?.Play("ui_click", 0.6f);
            RefreshRoundLabels();
        }

        private void RefreshRoundLabels()
        {
            var play = mainPanel.transform.Find("Rounds");
            if (play != null)
            {
                var txt = play.GetComponentInChildren<Text>();
                if (txt != null) txt.text = RoundLabel();
            }
            if (roundsLabel != null)
                roundsLabel.text = "Формат: " + (PlayerProfile.RoundSeconds >= 90f ? "5 раундов по 1:30" : "3 раунда по 1:00");
        }

        public void OnControls()
        {
            AudioManager.Instance?.Play("ui_click", 0.6f);
            mainPanel.SetActive(false);
            settingsPanel.SetActive(true);
        }

        public void OnBack()
        {
            AudioManager.Instance?.Play("ui_click", 0.6f);
            settingsPanel.SetActive(false);
            mainPanel.SetActive(true);
            RefreshRoundLabels();
        }

        public void OnQuit()
        {
            AudioManager.Instance?.Play("ui_click", 0.6f);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
