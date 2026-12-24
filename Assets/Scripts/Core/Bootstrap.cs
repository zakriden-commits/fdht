using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Entry point. Builds the whole game at runtime from the generated mesh /
/// texture / audio assets: menu over the live ring, fighter select with
/// animated 3D portraits, story mode and fights. Single scene workflow.
/// </summary>
public class Bootstrap : MonoBehaviour
{
    private enum UiState { Menu, Select, Story, Fight, Result }

    private UiState _state = UiState.Menu;
    private FightManager _fight;
    private StoryDirector _story;
    private CharacterInstance _menuSeriy, _menuShram;
    private CharacterInstance _refChar;
    private readonly List<FighterBrain> _portraitBrains = new List<FighterBrain>();
    private readonly List<CharacterInstance> _portraitChars = new List<CharacterInstance>();
    private float[] _portraitTimers = new float[3];
    private int[] _portraitPhase = new int[3];
    private bool _booted;

    private static readonly (string clip, float secs)[] PortraitSeq =
    {
        ("idle", 2.6f), ("jabL", 0.55f), ("idle", 0.35f), ("crossR", 0.6f),
        ("idle", 0.35f), ("hookL", 0.65f), ("idle", 0.35f), ("hookR", 0.65f), ("idle", 0.5f),
    };

    private void Awake()
    {
        if (_booted) return;
        _booted = true;
        Ctx.Host = this;
        Ctx.Boot = this;

        // pose driver
        var poseHostGo = new GameObject("PoseHost");
        poseHostGo.transform.SetParent(transform, false);
        Ctx.PoseHost = poseHostGo.AddComponent<PoseEngineHost>();

        // audio
        Ctx.Audio = gameObject.AddComponent<AudioManager>();
        Ctx.Audio.Init();

        // camera
        var cam = Camera.main;
        if (cam == null)
        {
            var camGo = new GameObject("Main Camera");
            cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
        }
        if (cam.GetComponent<AudioListener>() == null && FindObjectsOfType<AudioListener>().Length == 0)
            cam.gameObject.AddComponent<AudioListener>();
        cam.gameObject.tag = "MainCamera";
        var fc = cam.gameObject.AddComponent<FightCamera>();
        fc.Init(cam);
        Ctx.Cam = fc;

        // global soft key light so portraits/menus read well everywhere
        var sunGo = new GameObject("SoftKeyLight");
        sunGo.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 0.32f;
        sun.color = new Color(1f, 0.95f, 0.88f);
        sun.shadows = LightShadows.Soft;

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.32f, 0.33f, 0.38f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.012f;
        RenderSettings.fogColor = new Color(0.06f, 0.06f, 0.07f);

        // arena + hospital
        var arenaGo = new GameObject("Arena");
        Ctx.Arena = arenaGo.AddComponent<ArenaBuilder>();
        Ctx.Arena.Build();

        // referee (bald, bearded, "Судья" suit)
        _refChar = CreateChar("referee", new Vector3(2.7f, ArenaBuilder.PlatformTopY, -1.5f), 180f);
        var referee = new Referee();
        referee.Init(_refChar);
        Ctx.Ref = referee;

        // fight manager
        _fight = gameObject.AddComponent<FightManager>();
        _fight.Init(referee);

        // story director
        _story = gameObject.AddComponent<StoryDirector>();

        // UI
        var uiGo = new GameObject("UI");
        Ctx.UI = uiGo.AddComponent<UIManager>();
        Ctx.UI.Init();

        // menu background pair inside the ring
        _menuSeriy = CreateChar("seriy", new Vector3(-1.3f, ArenaBuilder.PlatformTopY, 0), 63f);
        _menuShram = CreateChar("shram", new Vector3(1.3f, ArenaBuilder.PlatformTopY, 0), -63f);

        // portrait studio for the select screen
        SetupPortraitStudio();

        // wire UI events
        Ctx.UI.PlayPressed += OnPlayPressed;
        Ctx.UI.StoryPressed += OnStoryPressed;
        Ctx.UI.FightPressed += OnFightPressed;
        Ctx.UI.BackPressed += OnBackToMenu;
        Ctx.UI.RematchPressed += OnRematchPressed;
        Ctx.UI.MenuPressed += QuitFightToMenu;
        Ctx.UI.StorySkipPressed += () => _story.SkipStory();

        SetupMenuBackground();
        GoToMenu();
    }

    private CharacterInstance CreateChar(string id, Vector3 pos, float yawDeg)
    {
        var ch = CharacterInstance.Create(id, transform, pos, Quaternion.Euler(0, yawDeg, 0));
        Ctx.PoseHost.Register(ch.Pose);
        return ch;
    }

    private void SetupPortraitStudio()
    {
        string[] ids = { "belya", "shram", "seriy" };
        float[] xs = { -3.2f, 0f, 3.2f };
        // backdrops + lights
        for (int i = 0; i < 3; i++)
        {
            var backdrop = GameObject.CreatePrimitive(PrimitiveType.Plane);
            backdrop.name = "PortraitBackdrop";
            backdrop.transform.SetParent(transform, false);
            backdrop.transform.position = new Vector3(xs[i], -28.4f, 1.3f);
            backdrop.transform.rotation = Quaternion.Euler(90, 180, 0);
            backdrop.transform.localScale = new Vector3(2.6f, 3.4f, 1f);
            var bm = new Material(Shader.Find("Standard"));
            bm.color = new Color(0.16f, 0.07f, 0.09f);
            bm.SetFloat("_Glossiness", 0.85f);
            backdrop.GetComponent<Renderer>().sharedMaterial = bm;

            var spotGo = new GameObject("PortraitLight");
            spotGo.transform.SetParent(transform, false);
            spotGo.transform.position = new Vector3(xs[i] - 0.8f, -27.6f, -1.6f);
            spotGo.transform.LookAt(new Vector3(xs[i], -28.55f, 0));
            var lt = spotGo.AddComponent<Light>();
            lt.type = LightType.Spot;
            lt.spotAngle = 38f; lt.range = 9f; lt.intensity = 2.6f;
            lt.color = new Color(1f, 0.94f, 0.86f);
        }
        for (int i = 0; i < 3; i++)
        {
            var ch = CreateChar(ids[i], new Vector3(xs[i], -30f, 0), 180f);
            _portraitChars.Add(ch);
            ch.Pose.Play("idle", 0.1f);
            ch.Pose.BreathAmp = 0.5f;
            _portraitTimers[i] = PortraitSeq[0].secs * (0.4f + i * 0.35f);

            var camGo = new GameObject("PortraitCam_" + ids[i]);
            camGo.transform.position = new Vector3(xs[i], -28.52f, -2.25f);
            camGo.transform.LookAt(new Vector3(xs[i], -28.62f, 0));
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 34f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 30f;
            cam.backgroundColor = new Color(0.06f, 0.05f, 0.06f);
            var rt = new RenderTexture(512, 640, 16, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            Ctx.UI.SetPortrait(true, ids[i], rt);
            Ctx.UI.SetPortrait(false, ids[i], rt);
        }
    }

    private void Update()
    {
        // referee movement/posing (plain class driven from here)
        if (Ctx.Ref != null) Ctx.Ref.Update(Time.deltaTime);
        // hospital ECG scroll
        if (Ctx.Arena != null) Ctx.Arena.AnimateEcg(Time.unscaledDeltaTime);
        UpdatePortraits(Time.unscaledDeltaTime);
    }

    private void UpdatePortraits(float dt)
    {
        if (_state != UiState.Select && _portraitChars.Count == 0) return;
        for (int i = 0; i < _portraitChars.Count; i++)
        {
            _portraitTimers[i] -= dt;
            if (_portraitTimers[i] <= 0f)
            {
                _portraitPhase[i] = (_portraitPhase[i] + 1) % PortraitSeq.Length;
                var step = PortraitSeq[_portraitPhase[i]];
                var ch = _portraitChars[i];
                float speed = step.clip == "idle" ? 1f : 1f / Mathf.Max(0.3f, step.secs);
                ch.Pose.Play(step.clip, 0.12f, speed);
                _portraitTimers[i] = step.secs;
            }
        }
    }

    // ------------------------------------------------------------- screens -
    private void SetupMenuBackground()
    {
        float top = ArenaBuilder.PlatformTopY;
        if (_menuSeriy != null)
        {
            _menuSeriy.gameObject.SetActive(true);
            if (_menuSeriy.Ragdoll.Active) _menuSeriy.Ragdoll.Disable();
            _menuSeriy.Pose.Enabled = true;
            _menuSeriy.SetExpression("base");
            _menuSeriy.transform.position = new Vector3(-1.3f, top, 0);
            _menuSeriy.transform.rotation = Quaternion.Euler(0, 63f, 0);
            _menuSeriy.Pose.Play("idle", 0.2f);
        }
        if (_menuShram != null)
        {
            _menuShram.gameObject.SetActive(true);
            if (_menuShram.Ragdoll.Active) _menuShram.Ragdoll.Disable();
            _menuShram.Pose.Enabled = true;
            _menuShram.SetExpression("base");
            _menuShram.transform.position = new Vector3(1.3f, top, 0);
            _menuShram.transform.rotation = Quaternion.Euler(0, -63f, 0);
            _menuShram.Pose.Play("idle", 0.2f);
        }
        if (Ctx.Ref != null)
        {
            Ctx.Ref.Char.gameObject.SetActive(true);
            Ctx.Ref.Teleport(new Vector3(2.8f, top, -1.6f), new Vector3(0, top, 0));
            Ctx.Ref.SetPoseMode("idle");
        }
    }

    private void HideMenuPair()
    {
        if (_menuSeriy != null) _menuSeriy.gameObject.SetActive(false);
        if (_menuShram != null) _menuShram.gameObject.SetActive(false);
    }

    public void GoToMenu()
    {
        _state = UiState.Menu;
        _fight.DisposeFighters();
        SetupMenuBackground();
        Ctx.Cam.MenuDrift();
        Ctx.UI.ShowScreen("menu");
        Ctx.UI.SetLetterbox(false);
        Ctx.Audio.SetCrowd("crowd_loop_1", 0.16f);
        Ctx.Audio.SetMusic("music_menu", 0.5f);
    }

    public void GoToSelect()
    {
        _state = UiState.Select;
        _fight.DisposeFighters();
        SetupMenuBackground();
        Ctx.Cam.MenuDrift();
        Ctx.UI.ShowScreen("select");
        Ctx.UI.SetLetterbox(false);
        Ctx.Audio.SetCrowd("crowd_loop_1", 0.14f);
        Ctx.Audio.SetMusic("music_menu", 0.45f);
    }

    private void StartStory()
    {
        _state = UiState.Story;
        _fight.DisposeFighters();
        Ctx.UI.ShowScreen("none");
        SetupMenuBackground();
        _story.Play(_menuSeriy, _menuShram);
    }

    private void StartFight(bool reuse)
    {
        _state = UiState.Fight;
        HideMenuPair();
        // hide referee char handled by FightManager positions (same instance)
        Ctx.UI.ShowScreen("hud");
        _fight.StartMatch(Ctx.UI.SelectedPlayer, Ctx.UI.SelectedEnemy, Ctx.UI.RoundsChoice, Ctx.UI.RoundSeconds, reuse);
    }

    public void QuitFightToMenu()
    {
        Ctx.Cam.ResetTime();
        GoToMenu();
    }

    // ------------------------------------------------------------- events --
    private void OnPlayPressed()
    {
        bool seen = PlayerPrefs.GetInt("NurmadogStorySeen", 0) == 1;
        if (!seen) StartStory();
        else GoToSelect();
    }

    private void OnStoryPressed()
    {
        StartStory();
    }

    private void OnFightPressed()
    {
        // "БОЙЦЫ" on the result screen routes back to select
        if (_state == UiState.Result) { GoToSelect(); return; }
        StartFight(false);
    }

    private void OnRematchPressed()
    {
        _state = UiState.Fight;
        Ctx.UI.ShowScreen("hud");
        _fight.StartMatch(Ctx.UI.SelectedPlayer, Ctx.UI.SelectedEnemy, Ctx.UI.RoundsChoice, Ctx.UI.RoundSeconds, true);
    }

    private void OnBackToMenu()
    {
        GoToMenu();
    }

    public void NotifyResultShown()
    {
        _state = UiState.Result;
    }
}
