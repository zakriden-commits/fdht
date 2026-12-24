using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// All UI built in code: main menu, fighter select with live 3D portrait
/// cameras, HUD (label-less HP/stamina bars), knockdown counter, story
/// subtitles/letterbox, result screen, fades.
/// </summary>
public class UIManager : MonoBehaviour
{
    public event Action PlayPressed;
    public event Action StoryPressed;
    public event Action FightPressed;
    public event Action BackPressed;
    public event Action RematchPressed;
    public event Action MenuPressed;

    public string SelectedPlayer { get; private set; } = "seriy";
    public string SelectedEnemy { get; private set; } = "shram";
    public int RoundsChoice { get; private set; } = 3;
    public float RoundSeconds => RoundsChoice == 3 ? 60f : 90f;

    private Canvas _canvas;
    private Font _font;
    private Font _fontBold;
    private Sprite _rounded;
    private Sprite _circle;

    private GameObject _menuPanel, _selectPanel, _hudPanel, _resultPanel;
    private Image _fadeImg;
    private Image _letterTop, _letterBottom;
    private float _letterH;
    private float _letterTarget;

    // select cards
    private class Card { public GameObject Root; public Image Frame; public string Id; public bool IsPlayerSide; }
    private readonly List<Card> _cards = new List<Card>();
    private Button _rounds3Btn, _rounds5Btn;
    private Text _rounds3Txt, _rounds5Txt;

    // HUD
    private Image _hpP, _hpPGhost, _stP, _hpE, _hpEGhost, _stE;
    private Text _timerTxt;
    private readonly List<Image> _pips = new List<Image>();
    private Text _countTxt;
    private Image _getupFill;
    private GameObject _getupRoot;
    private Text _hintTxt;
    private float _ghostP = 1f, _ghostE = 1f;

    // result
    private Text _resultTitle, _resultSub;

    // subtitles
    private GameObject _subtitleRoot;
    private Text _subName, _subText;

    private Button _storySkipBtn;
    public event Action StorySkipPressed;

    private static readonly Color ColGold = new Color(1f, 0.78f, 0.25f);
    private static readonly Color ColRed = new Color(0.82f, 0.14f, 0.18f);
    private static readonly Color ColPanel = new Color(0.07f, 0.07f, 0.09f, 0.88f);
    private static readonly Color ColGreen = new Color(0.25f, 0.85f, 0.3f);
    private static readonly Color ColStamina = new Color(0.55f, 0.95f, 0.35f);

    public void Init()
    {
        _font = Resources.Load<Font>("Fonts/DejaVuSans");
        _fontBold = Resources.Load<Font>("Fonts/DejaVuSans-Bold");
        if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (_fontBold == null) _fontBold = _font;
        _rounded = MakeRoundedSprite();
        _circle = MakeCircleSprite();

        // EventSystem
        if (FindObjectOfType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        var canvasGo = new GameObject("Canvas");
        canvasGo.transform.SetParent(transform, false);
        _canvas = canvasGo.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 10;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        BuildMenu();
        BuildSelect();
        BuildHud();
        BuildResult();
        BuildOverlays();
        ShowScreen("none");
    }

    // ------------------------------------------------------------- sprites -
    private Sprite MakeRoundedSprite()
    {
        int s = 48;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        for (int y = 0; y < s; y++)
        for (int x = 0; x < s; x++)
        {
            float dx = Mathf.Min(x, s - 1 - x), dy = Mathf.Min(y, s - 1 - y);
            float d = Mathf.Min(dx, dy);
            float a = Mathf.Clamp01(d / 7f);
            tex.SetPixel(x, y, new Color(1, 1, 1, a));
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
    }

    private Sprite MakeCircleSprite()
    {
        int s = 48;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        for (int y = 0; y < s; y++)
        for (int x = 0; x < s; x++)
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(s / 2f, s / 2f));
            float a = Mathf.Clamp01((s / 2f - d) / 3f);
            tex.SetPixel(x, y, new Color(1, 1, 1, a));
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
    }

    // -------------------------------------------------------------- helpers -
    private RectTransform Rt(GameObject go, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
    {
        var rt = go.GetComponent<RectTransform>();
        if (rt == null) rt = go.AddComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    private RectTransform Centered(GameObject go, Transform parent, Vector2 pos, Vector2 size)
    {
        return Rt(go, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
    }

    private Text Txt(Transform parent, string text, int size, Color color, bool bold, TextAnchor align = TextAnchor.MiddleCenter)
    {
        var go = new GameObject("Text");
        var rt = Centered(go, parent, Vector2.zero, new Vector2(800, size * 1.5f));
        var t = go.AddComponent<Text>();
        t.font = bold ? _fontBold : _font;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.text = text;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.raycastTarget = false;
        return t;
    }

    private Image Img(Transform parent, Color color, Sprite spr = null)
    {
        var go = new GameObject("Img");
        var rt = Centered(go, parent, Vector2.zero, new Vector2(100, 100));
        var im = go.AddComponent<Image>();
        im.color = color;
        if (spr != null) im.sprite = spr;
        im.raycastTarget = false;
        return im;
    }

    private Button Btn(Transform parent, string label, Vector2 pos, Vector2 size, Color bg, Color fg, int fontSize, Action onClick, bool bold = true)
    {
        var go = new GameObject("Btn_" + label);
        var rt = Centered(go, parent, pos, size);
        var im = go.AddComponent<Image>();
        im.sprite = _rounded;
        im.color = bg;
        var btn = go.AddComponent<Button>();
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.18f, 1.18f, 1.18f);
        cb.pressedColor = new Color(0.78f, 0.78f, 0.78f);
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
        var txt = Txt(go.transform, label, fontSize, fg, bold);
        txt.rectTransform.anchorMin = Vector2.zero; txt.rectTransform.anchorMax = Vector2.one;
        txt.rectTransform.offsetMin = Vector2.zero; txt.rectTransform.offsetMax = Vector2.zero;
        btn.onClick.AddListener(() =>
        {
            if (Ctx.Audio != null) Ctx.Audio.PlayOneShot("ui_click", 0.8f);
            onClick?.Invoke();
        });
        return btn;
    }

    private GameObject Panel(string name, Transform parent, Color color)
    {
        var go = new GameObject(name);
        var rt = Centered(go, parent, Vector2.zero, new Vector2(1920, 1080));
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        var im = go.AddComponent<Image>();
        im.color = color;
        im.raycastTarget = true;
        return go;
    }

    // ---------------------------------------------------------------- menu -
    private void BuildMenu()
    {
        _menuPanel = Panel("MenuPanel", _canvas.transform, new Color(0, 0, 0, 0));
        var p = _menuPanel.transform;
        // bottom gradient shade
        var shade = Img(p, new Color(0, 0, 0, 0.35f));
        shade.rectTransform.anchorMin = new Vector2(0, 0); shade.rectTransform.anchorMax = new Vector2(1, 0.45f);
        shade.rectTransform.offsetMin = Vector2.zero; shade.rectTransform.offsetMax = Vector2.zero;

        var titleShadow = Txt(p, "NURMADOG", 168, new Color(0, 0, 0, 0.55f), true);
        titleShadow.rectTransform.anchoredPosition = new Vector2(6, 215);
        titleShadow.rectTransform.sizeDelta = new Vector2(1750, 300);
        var title = Txt(p, "NURMADOG", 168, new Color(0.93f, 0.93f, 0.95f), true);
        title.rectTransform.anchoredPosition = new Vector2(0, 225);
        title.rectTransform.sizeDelta = new Vector2(1750, 300);
        // red accent underline
        var line = Img(p, ColRed);
        line.rectTransform.anchoredPosition = new Vector2(0, 118);
        line.rectTransform.sizeDelta = new Vector2(620, 8);
        var sub = Txt(p, "3 D   F I G H T I N G", 34, new Color(0.75f, 0.77f, 0.82f), false);
        sub.rectTransform.anchoredPosition = new Vector2(0, 82);

        Btn(p, "ИГРАТЬ", new Vector2(0, -55), new Vector2(440, 100), ColRed, Color.white, 46, () => PlayPressed?.Invoke());
        Btn(p, "СЮЖЕТ", new Vector2(0, -185), new Vector2(330, 62), new Color(0.16f, 0.16f, 0.19f, 0.95f), new Color(0.9f, 0.9f, 0.92f), 26, () => StoryPressed?.Invoke());
        var ver = Txt(p, "Nurmadog • Unity 2022.3.62f2", 20, new Color(0.55f, 0.57f, 0.62f), false, TextAnchor.LowerLeft);
        ver.rectTransform.anchorMin = new Vector2(0, 0); ver.rectTransform.anchorMax = new Vector2(0, 0);
        ver.rectTransform.pivot = new Vector2(0, 0);
        ver.rectTransform.anchoredPosition = new Vector2(24, 16);
        ver.rectTransform.sizeDelta = new Vector2(600, 30);
    }

    // -------------------------------------------------------------- select -
    private void BuildSelect()
    {
        _selectPanel = Panel("SelectPanel", _canvas.transform, new Color(0.03f, 0.03f, 0.04f, 0.88f));
        var p = _selectPanel.transform;

        var head = Txt(p, "ВЫБОР БОЙЦА", 52, Color.white, true);
        head.rectTransform.anchoredPosition = new Vector2(0, 478);

        Btn(p, "‹ МЕНЮ", new Vector2(-800, 478), new Vector2(200, 56), new Color(0.16f, 0.16f, 0.19f), Color.white, 24, () => BackPressed?.Invoke(), false);

        var yourLbl = Txt(p, "ТВОЙ БОЕЦ", 30, ColGold, true);
        yourLbl.rectTransform.anchoredPosition = new Vector2(-650, 395);
        var enLbl = Txt(p, "СОПЕРНИК", 30, new Color(0.45f, 0.62f, 1f), true);
        enLbl.rectTransform.anchoredPosition = new Vector2(650, 395);

        string[] ids = { "belya", "shram", "seriy" };
        // your row (left), enemy row (right), two columns of triplets
        BuildCardsRow(p, ids, true, new Vector2(-655, 150));
        BuildCardsRow(p, ids, false, new Vector2(655, 150));

        // rounds choice
        var roundsLbl = Txt(p, "РАУНДЫ", 26, new Color(0.8f, 0.82f, 0.86f), true);
        roundsLbl.rectTransform.anchoredPosition = new Vector2(0, -335);
        _rounds3Btn = Btn(p, "3 × 1:00", new Vector2(-150, -395), new Vector2(270, 66), new Color(0.2f, 0.2f, 0.24f), Color.white, 30, () => SetRounds(3));
        _rounds5Btn = Btn(p, "5 × 1:30", new Vector2(150, -395), new Vector2(270, 66), new Color(0.2f, 0.2f, 0.24f), Color.white, 30, () => SetRounds(5));
        _rounds3Txt = _rounds3Btn.GetComponentInChildren<Text>();
        _rounds5Txt = _rounds5Btn.GetComponentInChildren<Text>();
        SetRounds(3);

        Btn(p, "В БОЙ!", new Vector2(0, -492), new Vector2(380, 78), ColRed, Color.white, 38, () => FightPressed?.Invoke());
        RefreshCardFrames();
    }

    private void BuildCardsRow(Transform parent, string[] ids, bool playerSide, Vector2 center)
    {
        for (int i = 0; i < ids.Length; i++)
        {
            string id = ids[i];
            Vector2 pos = center + new Vector2((i - 1) * 335f, 0);
            var root = new GameObject("Card_" + (playerSide ? "P" : "E") + "_" + id);
            Centered(root, parent, pos, new Vector2(300, 410));
            var frame = Img(root.transform, new Color(0.14f, 0.14f, 0.17f));
            frame.rectTransform.anchorMin = Vector2.zero; frame.rectTransform.anchorMax = Vector2.one;
            frame.rectTransform.offsetMin = Vector2.zero; frame.rectTransform.offsetMax = Vector2.zero;
            frame.raycastTarget = true;
            // portrait
            var portGo = new GameObject("Portrait");
            var prt = Centered(portGo, root.transform, new Vector2(0, 28), new Vector2(276, 330));
            prt.anchorMin = new Vector2(0.5f, 0.5f); prt.anchorMax = new Vector2(0.5f, 0.5f);
            var raw = portGo.AddComponent<RawImage>();
            raw.color = new Color(0.1f, 0.1f, 0.12f);
            // name
            var nameTxt = Txt(root.transform, FighterData.All[id].DisplayName.ToUpperInvariant(), 34, Color.white, true);
            nameTxt.rectTransform.anchoredPosition = new Vector2(0, -172);
            // desc small
            var desc = Txt(root.transform, FighterData.All[id].Description, 16, new Color(0.62f, 0.64f, 0.68f), false);
            desc.rectTransform.anchoredPosition = new Vector2(0, -195);
            desc.rectTransform.sizeDelta = new Vector2(280, 60);
            // click target
            var btn = root.AddComponent<Button>();
            btn.targetGraphic = frame;
            string capturedId = id; bool capturedSide = playerSide;
            btn.onClick.AddListener(() =>
            {
                if (Ctx.Audio != null) Ctx.Audio.PlayOneShot("ui_click", 0.8f);
                if (capturedSide) SelectedPlayer = capturedId; else SelectedEnemy = capturedId;
                RefreshCardFrames();
            });
            _cards.Add(new Card { Root = root, Frame = frame, Id = id, IsPlayerSide = playerSide });
        }
    }

    public void SetPortrait(bool playerSide, string fighterId, RenderTexture rt)
    {
        foreach (var c in _cards)
        {
            if (c.IsPlayerSide == playerSide && c.Id == fighterId)
            {
                var raw = c.Root.GetComponentInChildren<RawImage>();
                if (raw != null) raw.texture = rt;
            }
        }
    }

    private void RefreshCardFrames()
    {
        foreach (var c in _cards)
        {
            string sel = c.IsPlayerSide ? SelectedPlayer : SelectedEnemy;
            bool isSel = c.Id == sel;
            c.Frame.color = isSel ? (c.IsPlayerSide ? ColGold : new Color(0.4f, 0.6f, 1f)) : new Color(0.14f, 0.14f, 0.17f);
            c.Root.transform.localScale = isSel ? new Vector3(1.045f, 1.045f, 1f) : Vector3.one;
        }
    }

    private void SetRounds(int r)
    {
        RoundsChoice = r;
        if (_rounds3Btn != null)
        {
            _rounds3Btn.GetComponent<Image>().color = r == 3 ? ColRed : new Color(0.2f, 0.2f, 0.24f);
            _rounds5Btn.GetComponent<Image>().color = r == 5 ? ColRed : new Color(0.2f, 0.2f, 0.24f);
        }
    }

    // ----------------------------------------------------------------- HUD -
    private Image MakeBar(Transform parent, Vector2 anchorPos, bool fromRight, float w, float h, Color fillColor)
    {
        var root = new GameObject("Bar");
        var rt = Centered(root, parent, Vector2.zero, new Vector2(w, h));
        rt.anchorMin = fromRight ? new Vector2(1, 1) : new Vector2(0, 1);
        rt.anchorMax = rt.anchorMin;
        rt.pivot = fromRight ? new Vector2(1, 1) : new Vector2(0, 1);
        rt.anchoredPosition = anchorPos;
        var bg = root.AddComponent<Image>();
        bg.color = new Color(0.05f, 0.05f, 0.06f, 0.85f);
        bg.sprite = _rounded;
        // ghost (damage) layer
        var ghostGo = new GameObject("Ghost");
        var grt = Centered(ghostGo, root.transform, Vector2.zero, new Vector2(w - 6, h - 6));
        var ghost = ghostGo.AddComponent<Image>();
        ghost.color = new Color(0.92f, 0.9f, 0.85f);
        ghost.sprite = _rounded;
        ghost.type = Image.Type.Filled;
        ghost.fillMethod = Image.FillMethod.Horizontal;
        ghost.fillOrigin = fromRight ? (int)Image.OriginHorizontal.Right : (int)Image.OriginHorizontal.Left;
        ghost.fillAmount = 1f;
        ghost.raycastTarget = false;
        // fill layer
        var fillGo = new GameObject("Fill");
        var frt = Centered(fillGo, root.transform, Vector2.zero, new Vector2(w - 6, h - 6));
        var fill = fillGo.AddComponent<Image>();
        fill.color = fillColor;
        fill.sprite = _rounded;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = fromRight ? (int)Image.OriginHorizontal.Right : (int)Image.OriginHorizontal.Left;
        fill.fillAmount = 1f;
        fill.raycastTarget = false;
        // stash ghost ref into user data via name lookup later: store in list parallel
        _ghostImgs.Add(ghost);
        return fill;
    }

    private readonly List<Image> _ghostImgs = new List<Image>();

    private void BuildHud()
    {
        _hudPanel = Panel("HudPanel", _canvas.transform, new Color(0, 0, 0, 0));
        _hudPanel.GetComponent<Image>().raycastTarget = false;
        var p = _hudPanel.transform;

        _hpP = MakeBar(p, new Vector2(34, -26), false, 640, 30, ColGreen);
        _stP = MakeBar(p, new Vector2(34, -64), false, 640, 13, ColStamina);
        _hpE = MakeBar(p, new Vector2(-34, -26), true, 640, 30, ColGreen);
        _stE = MakeBar(p, new Vector2(-34, -64), true, 640, 13, ColStamina);
        _hpPGhost = _ghostImgs[0]; _hpEGhost = _ghostImgs[2];

        _timerTxt = Txt(p, "1:00", 46, Color.white, true);
        _timerTxt.rectTransform.anchorMin = new Vector2(0.5f, 1); _timerTxt.rectTransform.anchorMax = new Vector2(0.5f, 1);
        _timerTxt.rectTransform.pivot = new Vector2(0.5f, 1);
        _timerTxt.rectTransform.anchoredPosition = new Vector2(0, -18);
        _timerTxt.rectTransform.sizeDelta = new Vector2(220, 60);

        // round pips (max 5)
        for (int i = 0; i < 5; i++)
        {
            var pip = Img(p, new Color(0.35f, 0.36f, 0.4f), _circle);
            pip.rectTransform.anchorMin = new Vector2(0.5f, 1); pip.rectTransform.anchorMax = new Vector2(0.5f, 1);
            pip.rectTransform.pivot = new Vector2(0.5f, 1);
            pip.rectTransform.anchoredPosition = new Vector2((i - 2) * 26, -82);
            pip.rectTransform.sizeDelta = new Vector2(13, 13);
            _pips.Add(pip);
        }

        // knockdown count number (canvas-level so it also shows during the story)
        _countTxt = Txt(_canvas.transform, "", 200, Color.white, true);
        _countTxt.rectTransform.anchoredPosition = new Vector2(0, 90);
        _countTxt.rectTransform.sizeDelta = new Vector2(600, 260);
        _countTxt.gameObject.SetActive(false);

        // getup progress bar (no label)
        _getupRoot = new GameObject("GetupBar");
        var grt = Centered(_getupRoot, p, new Vector2(0, -430), new Vector2(480, 14));
        var gbg = _getupRoot.AddComponent<Image>();
        gbg.color = new Color(0.05f, 0.05f, 0.06f, 0.85f);
        gbg.sprite = _rounded;
        var gfillGo = new GameObject("Fill");
        Centered(gfillGo, _getupRoot.transform, Vector2.zero, new Vector2(468, 8));
        _getupFill = gfillGo.AddComponent<Image>();
        _getupFill.color = new Color(0.95f, 0.95f, 0.9f);
        _getupFill.sprite = _rounded;
        _getupFill.type = Image.Type.Filled;
        _getupFill.fillMethod = Image.FillMethod.Horizontal;
        _getupFill.fillAmount = 0f;
        _getupRoot.SetActive(false);

        _hintTxt = Txt(p, "1–6 — удары   •   A / D — движение   •   S — блок   •   ПРОБЕЛ (удерживать) — встать в нокдауне", 22, new Color(0.85f, 0.86f, 0.88f, 0.9f), false);
        _hintTxt.rectTransform.anchorMin = new Vector2(0.5f, 0); _hintTxt.rectTransform.anchorMax = new Vector2(0.5f, 0);
        _hintTxt.rectTransform.pivot = new Vector2(0.5f, 0);
        _hintTxt.rectTransform.anchoredPosition = new Vector2(0, 18);
        _hintTxt.rectTransform.sizeDelta = new Vector2(1100, 34);
        _hintTxt.gameObject.SetActive(false);
    }

    public void UpdateHud(float pHp, float pSt, float eHp, float eSt, float secondsLeft, int round, int totalRounds)
    {
        if (_hpP != null) _hpP.fillAmount = Mathf.Clamp01(pHp);
        if (_hpE != null) _hpE.fillAmount = Mathf.Clamp01(eHp);
        if (_stP != null) _stP.fillAmount = Mathf.Clamp01(pSt);
        if (_stE != null) _stE.fillAmount = Mathf.Clamp01(eSt);
        // ghost trails behind current hp
        _ghostP = Mathf.Max(pHp, _ghostP - Time.deltaTime * 0.12f);
        if (_ghostP < pHp) _ghostP = pHp;
        _ghostE = Mathf.Max(eHp, _ghostE - Time.deltaTime * 0.12f);
        if (_ghostE < eHp) _ghostE = eHp;
        if (_hpPGhost != null) _hpPGhost.fillAmount = Mathf.Clamp01(_ghostP);
        if (_hpEGhost != null) _hpEGhost.fillAmount = Mathf.Clamp01(_ghostE);

        if (_timerTxt != null)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(secondsLeft));
            _timerTxt.text = $"{s / 60}:{s % 60:00}";
            _timerTxt.color = secondsLeft < 10f ? ColRed : Color.white;
        }
        for (int i = 0; i < _pips.Count; i++)
        {
            if (i >= totalRounds) { _pips[i].gameObject.SetActive(false); continue; }
            _pips[i].gameObject.SetActive(true);
            _pips[i].color = i < round ? ColGold : i == round ? Color.white : new Color(0.35f, 0.36f, 0.4f);
        }
    }

    public void ResetGhosts()
    {
        _ghostP = 1f; _ghostE = 1f;
    }

    public void ShowHint(bool show)
    {
        if (_hintTxt != null) _hintTxt.gameObject.SetActive(show);
    }

    public void ShowCount(int n)
    {
        if (_countTxt == null) return;
        _countTxt.gameObject.SetActive(true);
        _countTxt.text = n >= 10 ? "10" : n.ToString();
        _countTxt.color = n >= 8 ? ColRed : Color.white;
        _countTxt.transform.localScale = new Vector3(1.5f, 1.5f, 1f);
        if (Ctx.Host != null) Ctx.Host.StartCoroutine(CountPop());
    }

    private IEnumerator CountPop()
    {
        float t = 0f;
        while (t < 0.22f && _countTxt != null && _countTxt.gameObject.activeInHierarchy)
        {
            t += Time.unscaledDeltaTime;
            float u = t / 0.22f;
            float s = Mathf.Lerp(1.5f, 1f, u);
            _countTxt.transform.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
    }

    public void HideCount()
    {
        if (_countTxt != null) _countTxt.gameObject.SetActive(false);
    }

    public void SetGetupProgress(float frac)
    {
        if (_getupRoot == null) return;
        if (frac < 0f) { _getupRoot.SetActive(false); return; }
        _getupRoot.SetActive(true);
        if (_getupFill != null) _getupFill.fillAmount = Mathf.Clamp01(frac);
    }

    // --------------------------------------------------------------- result -
    private void BuildResult()
    {
        _resultPanel = Panel("ResultPanel", _canvas.transform, new Color(0, 0, 0, 0.55f));
        var p = _resultPanel.transform;
        _resultTitle = Txt(p, "НОКАУТ", 110, Color.white, true);
        _resultTitle.rectTransform.anchoredPosition = new Vector2(0, 150);
        _resultTitle.rectTransform.sizeDelta = new Vector2(1200, 200);
        _resultSub = Txt(p, "", 40, ColGold, true);
        _resultSub.rectTransform.anchoredPosition = new Vector2(0, 40);
        Btn(p, "РЕВАНШ", new Vector2(-330, -110), new Vector2(300, 72), ColRed, Color.white, 32, () => RematchPressed?.Invoke());
        Btn(p, "БОЙЦЫ", new Vector2(0, -110), new Vector2(300, 72), new Color(0.16f, 0.16f, 0.19f), Color.white, 32, () => FightPressed?.Invoke());
        Btn(p, "МЕНЮ", new Vector2(330, -110), new Vector2(300, 72), new Color(0.16f, 0.16f, 0.19f), Color.white, 32, () => MenuPressed?.Invoke());
    }

    public void ShowResult(string title, string winnerName, string reason)
    {
        if (_resultPanel != null) _resultPanel.SetActive(true);
        if (_resultTitle != null) _resultTitle.text = title;
        if (_resultSub != null) _resultSub.text = winnerName + "  •  " + reason;
        HideCount();
        SetGetupProgress(-1f);
    }

    // -------------------------------------------------------------- overlays -
    private void BuildOverlays()
    {
        // letterbox bars
        _letterTop = Img(_canvas.transform, Color.black);
        _letterTop.rectTransform.anchorMin = new Vector2(0, 1); _letterTop.rectTransform.anchorMax = new Vector2(1, 1);
        _letterTop.rectTransform.pivot = new Vector2(0.5f, 1);
        _letterTop.rectTransform.sizeDelta = new Vector2(0, 0);
        _letterBottom = Img(_canvas.transform, Color.black);
        _letterBottom.rectTransform.anchorMin = new Vector2(0, 0); _letterBottom.rectTransform.anchorMax = new Vector2(1, 0);
        _letterBottom.rectTransform.pivot = new Vector2(0.5f, 0);
        _letterBottom.rectTransform.sizeDelta = new Vector2(0, 0);
        foreach (var im in new[] { _letterTop, _letterBottom }) im.raycastTarget = false;

        // subtitles
        _subtitleRoot = new GameObject("Subtitles");
        var srt = Centered(_subtitleRoot, _canvas.transform, new Vector2(0, -400), new Vector2(1400, 130));
        _subtitleRoot.SetActive(false);
        _subName = Txt(_subtitleRoot.transform, "", 26, ColGold, true);
        _subName.rectTransform.anchoredPosition = new Vector2(0, 38);
        _subName.rectTransform.sizeDelta = new Vector2(1200, 34);
        _subText = Txt(_subtitleRoot.transform, "", 36, Color.white, true);
        _subText.rectTransform.anchoredPosition = new Vector2(0, -12);
        _subText.rectTransform.sizeDelta = new Vector2(1300, 90);

        // story skip
        var skipGo = new GameObject("SkipBtn");
        Centered(skipGo, _canvas.transform, new Vector2(765, -470), new Vector2(270, 56));
        var simg = skipGo.AddComponent<Image>();
        simg.sprite = _rounded; simg.color = new Color(0.1f, 0.1f, 0.12f, 0.85f);
        _storySkipBtn = skipGo.AddComponent<Button>();
        var stxt = Txt(skipGo.transform, "ПРОПУСТИТЬ »", 24, Color.white, true);
        stxt.rectTransform.anchorMin = Vector2.zero; stxt.rectTransform.anchorMax = Vector2.one;
        stxt.rectTransform.offsetMin = Vector2.zero; stxt.rectTransform.offsetMax = Vector2.zero;
        _storySkipBtn.onClick.AddListener(() =>
        {
            if (Ctx.Audio != null) Ctx.Audio.PlayOneShot("ui_click", 0.8f);
            StorySkipPressed?.Invoke();
        });
        skipGo.SetActive(false);
        skipGo.name = "StorySkip";
        _storySkipGo = skipGo;

        // fade
        _fadeImg = Img(_canvas.transform, new Color(0, 0, 0, 0));
        _fadeImg.rectTransform.anchorMin = Vector2.zero; _fadeImg.rectTransform.anchorMax = Vector2.one;
        _fadeImg.rectTransform.offsetMin = Vector2.zero; _fadeImg.rectTransform.offsetMax = Vector2.zero;
        _fadeImg.raycastTarget = false;
    }

    private GameObject _storySkipGo;

    public void SetStorySkipVisible(bool v)
    {
        if (_storySkipGo != null) _storySkipGo.SetActive(v);
    }

    public void SetSubtitles(string speaker, string text)
    {
        if (_subtitleRoot == null) return;
        if (string.IsNullOrEmpty(text))
        {
            _subtitleRoot.SetActive(false);
            return;
        }
        _subtitleRoot.SetActive(true);
        if (_subName != null) _subName.text = speaker ?? "";
        if (_subText != null) _subText.text = text;
    }

    public void SetLetterbox(bool on)
    {
        _letterTarget = on ? 95f : 0f;
    }

    public void FadeTo(float alpha, float duration, Action onDone = null)
    {
        if (Ctx.Host != null) Ctx.Host.StartCoroutine(FadeRoutine(alpha, duration, onDone));
    }

    private IEnumerator FadeRoutine(float target, float duration, Action onDone)
    {
        if (_fadeImg == null) { onDone?.Invoke(); yield break; }
        float start = _fadeImg.color.a;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / duration);
            var c = _fadeImg.color;
            c.a = Mathf.Lerp(start, target, u);
            _fadeImg.color = c;
            yield return null;
        }
        var cc = _fadeImg.color; cc.a = target; _fadeImg.color = cc;
        onDone?.Invoke();
    }

    public void SetFadeImmediate(float a)
    {
        if (_fadeImg != null) { var c = _fadeImg.color; c.a = a; _fadeImg.color = c; }
    }

    // ---------------------------------------------------------------- state -
    public void ShowScreen(string screen)
    {
        if (_menuPanel != null) _menuPanel.SetActive(screen == "menu");
        if (_selectPanel != null) _selectPanel.SetActive(screen == "select");
        if (_hudPanel != null) _hudPanel.SetActive(screen == "hud" || screen == "hudResult");
        if (_resultPanel != null) _resultPanel.SetActive(screen == "result" || screen == "hudResult");
        if (screen == "hudResult" && _resultPanel != null && !_resultPanel.activeSelf)
        {
            // keep result visible state managed by ShowResult
        }
    }

    private void Update()
    {
        // letterbox animation (in canvas units approx via anchored sizeDelta)
        if (_letterTop != null)
        {
            _letterH = Mathf.Lerp(_letterH, _letterTarget, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 4f));
            _letterTop.rectTransform.sizeDelta = new Vector2(0, _letterH);
            _letterBottom.rectTransform.sizeDelta = new Vector2(0, _letterH);
        }
    }
}
