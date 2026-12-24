using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Nurmadog
{
    /// <summary>Live portrait carousel: each fighter is animated looking at camera and punching.</summary>
    public class FighterSelect : MonoBehaviour
    {
        public static readonly string[] Roster = { Config.Beliy, Config.Shram, Config.Sery };

        [SerializeField] public Camera portraitCamera;
        [SerializeField] public Transform portraitAnchor;
        [SerializeField] private float portraitDistance = 2.6f;

        private Canvas canvas;
        private readonly List<Fighter> previews = new List<Fighter>();
        private int index;
        private int phase = 1;
        private float phaseTimer;
        private Text nameLabel, hintLabel;

        private void Start()
        {
            if (portraitCamera == null) portraitCamera = Camera.main;
            BuildUi();
            SpawnPreviews();
            Select(0);
        }

        private void BuildUi()
        {
            canvas = UIFactory.CreateCanvas("SelectUI", 10);
            Transform t = canvas.transform;

            UIFactory.CreateText("Title", t, "ВЫБОР БОЙЦА", 54, TextAnchor.MiddleCenter,
                new Vector2(0f, 300f), new Color(0.92f, 0.94f, 0.92f));
            nameLabel = UIFactory.CreateText("Name", t, "", 44, TextAnchor.MiddleCenter,
                new Vector2(0f, -250f), new Color(0.95f, 0.95f, 0.92f));
            hintLabel = UIFactory.CreateText("Hint", t,
                "A/D или стрелки — сменить бойца\nEnter — подтвердить", 24, TextAnchor.MiddleCenter,
                new Vector2(0f, -300f), new Color(0.7f, 0.72f, 0.75f));

            UIFactory.CreateButton("Prev", t, "<", new Vector2(-260f, -250f), new Vector2(90f, 70f), () => Move(-1), 40);
            UIFactory.CreateButton("Next", t, ">", new Vector2(260f, -250f), new Vector2(90f, 70f), () => Move(1), 40);
            UIFactory.CreateButton("Confirm", t, "В БОЙ", Vector2.zero, new Vector2(280f, 72f), Confirm, 34);
            UIFactory.CreateButton("Back", t, "МЕНЮ", new Vector2(0f, -340f), new Vector2(200f, 52f),
                () => UnityEngine.SceneManagement.SceneManager.LoadScene("Menu"), 22);
        }

        private void SpawnPreviews()
        {
            Vector3 pos = portraitAnchor != null
                ? portraitAnchor.position
                : (portraitCamera != null ? portraitCamera.transform.position + portraitCamera.transform.forward * portraitDistance : Vector3.zero);
            for (int i = 0; i < Roster.Length; i++)
            {
                var f = FighterSpawn.Spawn(Roster[i], pos + new Vector3(i * 0.01f, 0f, 0f),
                    Quaternion.LookRotation(portraitCamera != null ? -portraitCamera.transform.forward : Vector3.forward), false);
                f.gameObject.SetActive(false);
                previews.Add(f);
            }
        }

        private void Select(int i)
        {
            index = i % previews.Count;
            if (index < 0) index += previews.Count;
            for (int k = 0; k < previews.Count; k++) previews[k].gameObject.SetActive(k == index);
            var f = previews[index];
            FaceCamera(f);
            phase = 1;
            phaseTimer = Random.Range(0.4f, 0.9f);
            f.Play(Config.A_IdleNormal, 0.2f);
            if (nameLabel != null) nameLabel.text = Config.FighterName(Roster[index]);
            AudioManager.Instance?.Play("ui_click", 0.4f, 1.1f);
        }

        private void Move(int d) => Select(index + d);

        private void FaceCamera(Fighter f)
        {
            if (f == null) return;
            Vector3 target = portraitCamera != null
                ? portraitCamera.transform.position
                : new Vector3(0f, 1.6f, 6f);
            Vector3 d = target - f.transform.position;
            if (d.sqrMagnitude > 0.0001f)
                f.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }

        private void Confirm()
        {
            PlayerProfile.LastPlayerId = Roster[index];
            PlayerProfile.Save();
            AudioManager.Instance?.Play("ui_click", 0.7f);
            UnityEngine.SceneManagement.SceneManager.LoadScene("Fight");
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) Move(-1);
            if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) Move(1);
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) Confirm();
            if (Input.GetKeyDown(KeyCode.Escape)) UnityEngine.SceneManagement.SceneManager.LoadScene("Menu");

            if (previews.Count == 0) return;
            var f = previews[index];
            if (f == null || !f.gameObject.activeSelf) return;

            phaseTimer -= Time.deltaTime;
            if (phaseTimer > 0f) return;

            if (phase == 1)
            {
                FaceCamera(f);
                f.Play(phase % 2 == 1 ? Config.U_PunchRightStraight : Config.U_PunchLeftHook, 0.12f);
                phase = 2;
                phaseTimer = f.ClipLength(Config.U_PunchRightStraight) + Random.Range(0.3f, 0.8f);
            }
            else
            {
                f.Play(Config.A_IdleNormal, 0.25f);
                phase = 1;
                phaseTimer = Random.Range(0.5f, 1.1f);
            }
        }
    }
}
