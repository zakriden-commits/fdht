using System.Collections;
using UnityEngine;

/// <summary>
/// The opening story (first run): Серый vs Шрам with cinematic camera work.
/// Body shots from Серый, two jabs from Шрам, scripted knockdown, referee
/// count to 8 in slow motion, angry comeback strike to the back of the head,
/// then the hospital visit the next day. Fully skippable.
/// </summary>
public class StoryDirector : MonoBehaviour
{
    private CharacterInstance _seriy, _shram;
    private FighterBrain _seriyBrain, _shramBrain;
    private Referee _ref;
    private Coroutine _routine;
    private GameObject _groceryBag;
    private bool _running;

    public bool Running => _running;

    public void Play(CharacterInstance seriy, CharacterInstance shram)
    {
        StopInternal(false);
        _seriy = seriy; _shram = shram;
        _ref = Ctx.Ref;
        _seriyBrain = GetOrAddBrain(_seriy);
        _shramBrain = GetOrAddBrain(_shram);
        _seriyBrain.EnterStoryMode();
        _shramBrain.EnterStoryMode();
        _running = true;
        Ctx.UI.SetStorySkipVisible(true);
        _routine = StartCoroutine(StoryRoutine());
    }

    public void Stop()
    {
        StopInternal(true);
    }

    private void StopInternal(bool restore)
    {
        if (_routine != null) StopCoroutine(_routine);
        _routine = null;
        _running = false;
        if (restore) RestoreScene();
    }

    private FighterBrain GetOrAddBrain(CharacterInstance ch)
    {
        var b = ch.GetComponent<FighterBrain>();
        if (b == null) b = ch.gameObject.AddComponent<FighterBrain>();
        b.Init(ch, FighterData.All[ch.Id], ch.Id == "seriy", false);
        return b;
    }

    private void RestoreScene()
    {
        Ctx.Cam.ResetTime();
        Ctx.UI.SetLetterbox(false);
        Ctx.UI.SetSubtitles("", "");
        Ctx.UI.SetStorySkipVisible(false);
        Ctx.UI.HideCount();
        Ctx.UI.SetFadeImmediate(0f);
        Ctx.Audio.StopCrowd();
        Ctx.Audio.StopMusic();
        Ctx.Arena.SetHospitalVisible(false);
        if (_groceryBag != null) { Destroy(_groceryBag); _groceryBag = null; }
        float top = ArenaBuilder.PlatformTopY;
        if (_seriy != null)
        {
            if (_seriy.Ragdoll.Active) _seriy.Ragdoll.Disable();
            _seriy.Pose.Enabled = true;
            _seriy.SetExpression("base");
            _seriy.transform.position = new Vector3(-1.3f, top, 0);
            _seriy.transform.rotation = Quaternion.Euler(0, 63f, 0);
            _seriy.Pose.Play("idle", 0.1f);
            if (_seriyBrain != null) _seriyBrain.ExitStoryMode(_seriy.transform.position, 63f);
        }
        if (_shram != null)
        {
            if (_shram.Ragdoll.Active) _shram.Ragdoll.Disable();
            _shram.Pose.Enabled = true;
            _shram.SetExpression("base");
            _shram.transform.position = new Vector3(1.3f, top, 0);
            _shram.transform.rotation = Quaternion.Euler(0, -63f, 0);
            _shram.Pose.Play("idle", 0.1f);
            if (_shramBrain != null) _shramBrain.ExitStoryMode(_shram.transform.position, -63f);
        }
        if (_ref != null)
        {
            if (_ref.Char != null) _ref.Char.gameObject.SetActive(true);
            _ref.Teleport(new Vector3(2.7f, top, -1.5f), new Vector3(0, top, 0));
            _ref.SetPoseMode("idle");
        }
        Ctx.Cam.MenuDrift();
    }

    // ------------------------------------------------------------- helpers -
    private IEnumerator WaitR(float s)
    {
        yield return new WaitForSecondsRealtime(s);
    }

    private IEnumerator WaitS(float s)
    {
        yield return new WaitForSeconds(s);
    }

    private IEnumerator Shot(Vector3 pos, Vector3 look, float fov, float dur)
    {
        Ctx.Cam.GoToShot(pos, look, fov);
        yield return WaitR(dur);
    }

    private void SetChar(CharacterInstance ch, Vector3 pos, float yawDeg)
    {
        if (ch.Ragdoll.Active) ch.Ragdoll.Disable();
        ch.Pose.Enabled = true;
        ch.transform.position = pos;
        ch.transform.rotation = Quaternion.Euler(0, yawDeg, 0);
    }

    private IEnumerator WalkTo(CharacterInstance ch, Vector3 to, float speed, float? finalYaw = null, string clip = "walkLoose")
    {
        ch.Pose.Play(clip, 0.18f);
        float guard = 12f;
        while (guard > 0f)
        {
            guard -= Time.unscaledDeltaTime;
            Vector3 p = ch.transform.position;
            Vector3 delta = to - p; delta.y = 0f;
            float d = delta.magnitude;
            if (d < 0.05f) break;
            float targetYaw = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
            ch.transform.rotation = Quaternion.Slerp(ch.transform.rotation, Quaternion.Euler(0, targetYaw, 0), 1f - Mathf.Exp(-Time.unscaledDeltaTime * 6f));
            Vector3 step = delta.normalized * Mathf.Min(d, speed * Time.unscaledDeltaTime);
            ch.transform.position = p + step;
            yield return null;
        }
        if (finalYaw.HasValue)
        {
            Quaternion target = Quaternion.Euler(0, finalYaw.Value, 0);
            float t = 0f;
            while (t < 0.5f)
            {
                t += Time.unscaledDeltaTime;
                ch.transform.rotation = Quaternion.Slerp(ch.transform.rotation, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 7f));
                yield return null;
            }
        }
    }

    private IEnumerator PunchHit(CharacterInstance attacker, string clip, float dur, System.Action onContact)
    {
        attacker.Pose.Play(clip, 0.05f, 1f / dur);
        Ctx.Audio.PlaySwing(0.9f);
        yield return WaitS(dur * 0.5f);
        onContact?.Invoke();
        yield return WaitS(dur * 0.55f);
    }

    private void AddReactionHit(CharacterInstance victim, bool head)
    {
        victim.Pose.Play(head ? "hitHead" : "hitBody", 0.05f, 1.2f);
    }

    private GameObject BuildGroceryBag(Transform wristBone)
    {
        var bag = new GameObject("GroceryBag");
        bag.transform.SetParent(wristBone, false);
        bag.transform.localPosition = new Vector3(0.02f, -0.26f, 0.06f);
        bag.transform.localRotation = Quaternion.Euler(0, 0, 8);
        var paper = new Material(Shader.Find("Standard"));
        paper.color = new Color(0.72f, 0.6f, 0.42f);
        paper.SetFloat("_Glossiness", 0.9f);
        var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "BagBody";
        body.transform.SetParent(bag.transform, false);
        body.transform.localScale = new Vector3(0.3f, 0.36f, 0.2f);
        body.GetComponent<Renderer>().sharedMaterial = paper;
        // groceries peeking out: bread + fruits
        var bread = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        bread.name = "Bread";
        bread.transform.SetParent(bag.transform, false);
        bread.transform.localPosition = new Vector3(-0.06f, 0.22f, 0);
        bread.transform.localScale = new Vector3(0.12f, 0.2f, 0.12f);
        var breadMat = new Material(Shader.Find("Standard"));
        breadMat.color = new Color(0.82f, 0.62f, 0.34f);
        bread.GetComponent<Renderer>().sharedMaterial = breadMat;
        var fruitCols = new[] { new Color(0.9f, 0.45f, 0.12f), new Color(0.75f, 0.15f, 0.12f), new Color(0.45f, 0.7f, 0.2f) };
        for (int i = 0; i < 3; i++)
        {
            var fr = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            fr.name = "Fruit";
            fr.transform.SetParent(bag.transform, false);
            fr.transform.localPosition = new Vector3(0.05f + (i - 1) * 0.08f, 0.2f, (i % 2 == 0 ? 0.04f : -0.04f));
            fr.transform.localScale = Vector3.one * 0.1f;
            var fm = new Material(Shader.Find("Standard"));
            fm.color = fruitCols[i];
            fm.SetFloat("_Glossiness", 0.35f);
            fr.GetComponent<Renderer>().sharedMaterial = fm;
        }
        return bag;
    }

    // -------------------------------------------------------------- routine -
    private IEnumerator StoryRoutine()
    {
        float top = ArenaBuilder.PlatformTopY;
        Ctx.Cam.ResetTime();
        Ctx.UI.SetLetterbox(true);
        Ctx.UI.SetFadeImmediate(1f);
        Ctx.Audio.StopMusic();
        Ctx.Audio.SetCrowd("crowd_loop_1", 0.0f);
        Ctx.UI.FadeTo(0f, 1.4f);

        // cast positions
        SetChar(_seriy, new Vector3(-3.4f, top, -2.1f), 90f);
        SetChar(_shram, new Vector3(3.4f, top, -2.1f), -90f);
        _seriy.SetExpression("base");
        _shram.SetExpression("base");
        _seriy.Pose.Play("idle", 0.1f);
        _shram.Pose.Play("idle", 0.1f);
        _ref.Teleport(new Vector3(0, top, -1.8f), new Vector3(0, top, 0));

        Ctx.Audio.SetCrowd("crowd_loop_1", 0.42f);
        yield return Shot(new Vector3(0, 2.1f, -8.6f), new Vector3(0, 1.15f, 0), 42f, 1.6f);

        // ---- Серый entrance ----
        yield return Shot(new Vector3(-2.6f, 1.75f, -4.4f), new Vector3(-2.4f, 1.25f, -1.4f), 38f, 0.4f);
        yield return WalkTo(_seriy, new Vector3(-1.5f, top, -0.8f), 1.7f);
        yield return WalkTo(_seriy, new Vector3(-0.9f, top, 0), 1.5f, 63f);
        _seriy.Pose.Play("idle", 0.3f);
        Ctx.Audio.PlayOneShot("crowd_cheer", 0.5f);

        // ---- Шрам entrance ----
        Ctx.Audio.SetCrowd("crowd_loop_2", 0.45f);
        Ctx.Audio.SetMusic("music_tension", 0.4f);
        yield return Shot(new Vector3(3.0f, 1.1f, -3.6f), new Vector3(2.2f, 1.5f, -1.2f), 36f, 0.3f);
        yield return WalkTo(_shram, new Vector3(1.5f, top, -0.8f), 1.7f);
        yield return WalkTo(_shram, new Vector3(0.9f, top, 0), 1.5f, -63f);
        _shram.Pose.Play("idle", 0.3f);

        // ---- referee instructions ----
        _ref.Teleport(new Vector3(0, top, -0.75f), new Vector3(-0.9f, top, 0));
        _ref.SetPoseMode("instruct");
        yield return Shot(new Vector3(0, 1.85f, -6.4f), new Vector3(0, 1.15f, 0), 40f, 2.0f);
        _ref.SetPoseMode("idle");
        _ref.GoTo(new Vector3(0, top, -1.7f), 2.6f);
        Ctx.Audio.PlayBell(false);
        yield return WaitR(0.5f);
        _seriy.Pose.Play("idle", 0.2f);
        _shram.Pose.Play("idle", 0.2f);

        // ---- Серый works the body (3 shots) ----
        yield return Shot(new Vector3(0.2f, 1.55f, -3.1f), new Vector3(0.1f, 1.1f, 0), 34f, 0.6f);
        string[] seriyShots = { "hookL", "hookR", "jabL" };
        for (int i = 0; i < 3; i++)
        {
            SetChar(_seriy, new Vector3(_shram.transform.position.x - 0.92f, top, 0), 68f);
            yield return PunchHit(_seriy, seriyShots[i], 0.52f, () =>
            {
                var kind = i == 2 ? "power" : "body";
                Ctx.Audio.PlayHit(kind, 0.7f + i * 0.15f);
                Ctx.Audio.PlayGrunt();
                Ctx.Cam.AddShake(0.22f + i * 0.08f);
                AddReactionHit(_shram, false);
            });
            _shram.transform.position += new Vector3(0.14f, 0, 0);
            Ctx.Audio.PlayOneShot("crowd_gasp", 0.45f);
            yield return WaitS(0.35f);
        }
        _shram.SetExpression("angry");
        _seriy.Pose.Play("idle", 0.2f);

        // ---- Шрам recovers: exactly two jabs to the head ----
        yield return Shot(new Vector3(1.4f, 1.8f, -2.2f), new Vector3(0.4f, 1.45f, 0), 32f, 0.5f);
        SetChar(_shram, new Vector3(_seriy.transform.position.x + 0.95f, top, 0), -68f);
        for (int i = 0; i < 2; i++)
        {
            yield return PunchHit(_shram, "jabL", 0.46f, () =>
            {
                Ctx.Audio.PlayHit("head", 0.85f);
                Ctx.Audio.PlayGrunt();
                Ctx.Cam.AddShake(0.38f);
                Ctx.Cam.Hitstop(0.06f);
                AddReactionHit(_seriy, true);
                if (i == 1) _seriy.SetExpression("hurt");
            });
            _seriy.transform.position += new Vector3(-0.16f, 0, 0);
            yield return WaitS(0.3f);
            if (i == 0)
            {
                // cut to the impact side
                yield return Shot(new Vector3(-1.6f, 1.6f, -1.9f), new Vector3(-0.8f, 1.4f, 0), 30f, 0.45f);
            }
        }

        // ---- knockdown ----
        Ctx.Audio.PlayCrowdGasp();
        _seriyBrain.ScriptedFall(new Vector3(-1f, 0.25f, 0.2f).normalized, 2.7f);
        yield return Shot(new Vector3(0, 2.0f, -6.8f), new Vector3(-0.7f, 0.9f, 0), 40f, 1.3f);

        Vector3 headW = _seriy.HeadWorld();
        _ref.GoTo(new Vector3(Mathf.Clamp(headW.x + 0.5f, -3.3f, 3.3f), top, Mathf.Clamp(headW.z - 0.8f, -2.3f, 2.3f)), 3.8f);
        _ref.Face(_seriy.HeadWorld());
        float tw = 0f;
        while (!_ref.Arrived && tw < 1.6f) { tw += Time.unscaledDeltaTime; _ref.Face(_seriy.HeadWorld()); yield return null; }

        _shram.Pose.Play("idle", 0.3f);
        for (int n = 1; n <= 7; n++)
        {
            _ref.Face(_seriy.HeadWorld());
            _ref.GestureCount(n);
            Ctx.UI.ShowCount(n);
            if (n == 5) _ref.SetPoseMode("kneel");
            else if (n > 1) _ref.SetPoseMode("pointHold");
            yield return WaitS(1f);
        }

        // ---- count 8: slow motion, Серый sees the celebration and snaps ----
        Ctx.Cam.Slowmo(0.2f, 9f);
        _ref.GestureCount(8);
        Ctx.UI.ShowCount(8);
        _ref.SetPoseMode("pointHold");
        _shram.SetExpression("smile");
        _shram.Pose.Play("celebrate", 0.3f);
        Vector3 sHead = _seriy.HeadWorld();
        Vector3 faceCamPos = new Vector3(sHead.x - 0.55f, sHead.y + 0.75f, sHead.z - 1.35f);
        Ctx.Cam.GoToShot(faceCamPos, sHead + new Vector3(0.25f, 0.05f, 0), 30f);
        yield return WaitR(2.4f);
        _seriy.SetExpression("angry");
        yield return WaitR(0.7f);

        // he rises — time snaps back
        Ctx.Cam.ResetTime();
        _seriyBrain.ScriptedStandAngry();
        Ctx.UI.HideCount();
        _ref.SetPoseMode("handsOff");
        Ctx.Audio.PlayCrowdCheer();
        yield return Shot(new Vector3(0, 1.9f, -6.2f), new Vector3(0, 1.15f, 0), 40f, 1.5f);
        _seriy.Pose.Play("idle", 0.2f);
        Ctx.Audio.SetMusic("music_tension", 0.5f);

        // ---- behind Шрам: the forbidden strike ----
        _shram.Pose.Play("celebrate", 0.2f);
        Vector3 behind = new Vector3(_shram.transform.position.x + 0.95f, top, 0.55f);
        yield return WalkTo(_seriy, new Vector3(_shram.transform.position.x + 0.35f, top, 0.75f), 2.3f);
        SetChar(_seriy, new Vector3(_shram.transform.position.x + 0.78f, top, 0), -72f);
        yield return WaitR(0.35f);
        yield return PunchHit(_seriy, "upperR", 0.5f, () =>
        {
            Ctx.Audio.PlayHit("power", 1f);
            Ctx.Audio.PlayOneShot("knockdown", 1f);
            Ctx.Cam.AddShake(0.55f);
            Ctx.Cam.Hitstop(0.09f);
            _shram.SetExpression("hurt");
        });
        _shramBrain.ScriptedFall(new Vector3(-1f, 0.3f, 0.25f).normalized, 3.1f);
        Ctx.Audio.PlayCrowdGasp();
        yield return WaitR(0.5f);
        Ctx.Audio.PlayCrowdCheer();
        _ref.SetPoseMode("handsOff");
        Ctx.Audio.PlayBell(true);
        _seriy.SetExpression("hurt");
        yield return Shot(new Vector3(2.4f, 1.1f, -3.2f), new Vector3(1.5f, 0.8f, 0), 36f, 2.2f);
        _ref.GoTo(new Vector3(_shram.HeadWorld().x + 0.5f, top, _shram.HeadWorld().z - 0.8f), 3.2f);
        yield return WaitR(1.2f);

        // ---- fade to the hospital: next day ----
        Ctx.UI.SetSubtitles("", "");
        Ctx.Audio.SetCrowd("crowd_loop_1", 0.05f);
        Ctx.Audio.StopMusic();
        Ctx.UI.FadeTo(1f, 1.4f);
        yield return WaitR(1.6f);
        yield return HospitalScene();

        // ---- outro ----
        yield return WaitR(1.4f);
        Ctx.UI.SetSubtitles("", "");
        Ctx.UI.FadeTo(1f, 1.8f);
        yield return WaitR(2.0f);
        FinishStory();
    }

    private IEnumerator HospitalScene()
    {
        Ctx.Arena.SetHospitalVisible(true);
        Ctx.Audio.SetMusic("hospital_loop", 0.55f);
        float top = ArenaBuilder.PlatformTopY;

        // Шрам in bed
        SetChar(_shram, new Vector3(16.28f, 0.06f, 2.0f), 90f);
        _shram.SetExpression("hurt");
        _shram.Pose.Play("lyingBed", 0.05f);
        _shramBrain.EnterStoryMode();
        _ref.Teleport(new Vector3(19.5f, top, -3f), new Vector3(16, 1, 2));

        // Серый enters with groceries
        _groceryBag = BuildGroceryBag(_seriy.Bone("wristR"));
        SetChar(_seriy, new Vector3(19.0f, 0f, 4.6f), -120f);
        _seriy.SetExpression("base");
        _seriy.Pose.Play("walkLoose", 0.2f);
        yield return Shot(new Vector3(13.2f, 1.8f, -0.8f), new Vector3(16.6f, 0.9f, 2.6f), 40f, 0.3f);
        yield return WalkTo(_seriy, new Vector3(17.6f, 0f, 3.6f), 1.5f, null, "walkLoose");
        yield return WalkTo(_seriy, new Vector3(16.42f, 0f, 3.34f), 1.1f, 168f, "walkLoose");
        _seriy.Pose.Play("sitting", 0.45f);
        Ctx.UI.FadeTo(0f, 1.2f);
        yield return WaitR(0.8f);

        // dialogue — Серый
        yield return Shot(new Vector3(14.7f, 1.5f, 0.3f), new Vector3(16.35f, 0.85f, 2.3f), 36f, 0.5f);
        Ctx.UI.SetSubtitles("СЕРЫЙ", "«Брат, прости меня за это. Я знаю, это спорт — так нельзя было»");
        Ctx.Audio.PlayOneShot("line_seriy", 1f);
        Vector3 seriyHead = _seriy.HeadWorld();
        Ctx.Cam.GoToShot(new Vector3(seriyHead.x - 0.7f, seriyHead.y + 0.25f, seriyHead.z - 1.15f), seriyHead, 30f);
        yield return WaitR(7.8f);

        // Шрам answers, then smiles
        _shram.SetExpression("base");
        Vector3 shramHead = _shram.HeadWorld();
        Ctx.Cam.GoToShot(new Vector3(shramHead.x - 0.6f, shramHead.y + 0.55f, shramHead.z - 1.5f), shramHead, 30f);
        Ctx.UI.SetSubtitles("ШРАМ", "«Мы ещё не закончили»");
        Ctx.Audio.PlayOneShot("line_shram", 1f);
        yield return WaitR(1.7f);
        _shram.SetExpression("smile");
        yield return WaitR(1.6f);
        _seriy.SetExpression("smile");
        yield return WaitR(1.6f);
    }

    private void FinishStory()
    {
        _running = false;
        _routine = null;
        PlayerPrefs.SetInt("NurmadogStorySeen", 1);
        PlayerPrefs.Save();
        RestoreScene();
        Ctx.Boot.GoToSelect();
    }

    public void SkipStory()
    {
        if (!_running) return;
        if (_routine != null) StopCoroutine(_routine);
        _routine = null;
        _running = false;
        PlayerPrefs.SetInt("NurmadogStorySeen", 1);
        PlayerPrefs.Save();
        Ctx.UI.FadeTo(1f, 0.5f, () =>
        {
            RestoreScene();
            Ctx.Boot.GoToSelect();
        });
    }
}
