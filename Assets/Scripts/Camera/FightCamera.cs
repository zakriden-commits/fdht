using UnityEngine;

/// <summary>
/// Side-view fight camera (2D framing of a real 3D scene) with follow,
/// menu drift, cinematic story shots, trauma shake, hitstop and slow-mo.
/// </summary>
public class FightCamera : MonoBehaviour
{
    public Camera Cam { get; private set; }

    public enum Mode { FollowFight, MenuDrift, StoryShot, Locked }

    public Mode CurrentMode { get; private set; } = Mode.MenuDrift;

    private Vector3 _focusA = new Vector3(-1.2f, 1f, 0f);
    private Vector3 _focusB = new Vector3(1.2f, 1f, 0f);
    private float _zoom = 1f;
    private float _zoomTarget = 1f;

    private Vector3 _shotPos = new Vector3(0f, 1.8f, -7.6f);
    private Vector3 _shotLook = new Vector3(0f, 1.2f, 0f);
    private float _shotFov = 40f;
    private bool _shotSnap;

    private float _trauma;
    private float _baseScale = 1f;
    private float _hitstopUntil = -1f;
    private float _slowmoUntil = -1f;
    private float _slowmoScale = 1f;
    private float _menuTime;

    public void Init(Camera cam)
    {
        Cam = cam;
        Cam.fieldOfView = 40f;
        Cam.nearClipPlane = 0.1f;
        Cam.farClipPlane = 120f;
        Cam.backgroundColor = new Color(0.05f, 0.05f, 0.06f);
    }

    public void SetFightFocus(Vector3 a, Vector3 b)
    {
        _focusA = a; _focusB = b;
        float dist = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
        // closer fighters -> camera pushes in a little
        _zoomTarget = Mathf.Clamp(1.18f - dist * 0.06f, 0.9f, 1.12f);
    }

    public void GoToShot(Vector3 pos, Vector3 look, float fov = 40f, bool snap = false)
    {
        CurrentMode = Mode.StoryShot;
        _shotPos = pos; _shotLook = look; _shotFov = fov; _shotSnap = snap;
    }

    public void ResumeFollowFight()
    {
        CurrentMode = Mode.FollowFight;
    }

    public void MenuDrift()
    {
        CurrentMode = Mode.MenuDrift;
        _menuTime = 0f;
    }

    public void AddShake(float amount)
    {
        _trauma = Mathf.Clamp01(_trauma + amount);
    }

    public void Hitstop(float realSeconds)
    {
        _hitstopUntil = Time.unscaledTime + realSeconds;
    }

    public void Slowmo(float scale, float realSeconds)
    {
        _slowmoScale = scale;
        _slowmoUntil = Time.unscaledTime + realSeconds;
    }

    public void SetBaseScale(float s) { _baseScale = s; }

    public void ResetTime()
    {
        _baseScale = 1f; _hitstopUntil = -1f; _slowmoUntil = -1f;
        ApplyScale(1f);
    }

    private float _appliedScale = 1f;
    private void ApplyScale(float s)
    {
        if (Mathf.Approximately(s, _appliedScale)) return;
        _appliedScale = s;
        Time.timeScale = s;
        Time.fixedDeltaTime = 0.02f * Mathf.Max(0.05f, s);
    }

    private void Update()
    {
        float now = Time.unscaledTime;
        float scale = _baseScale;
        if (now < _slowmoUntil) scale = Mathf.Min(scale, _slowmoScale);
        if (now < _hitstopUntil) scale = 0.05f;
        ApplyScale(scale);

        _trauma = Mathf.Max(0f, _trauma - Time.unscaledDeltaTime * 1.8f);
        float shake = _trauma * _trauma;
        Vector3 shakeOff = new Vector3(
            Mathf.Sin(now * 67f) * 0.10f + Mathf.Sin(now * 41f) * 0.05f,
            Mathf.Sin(now * 53f + 1.3f) * 0.07f,
            0f) * shake;

        _zoom = Mathf.Lerp(_zoom, _zoomTarget, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 3f));

        Vector3 desiredPos, desiredLook;
        float desiredFov;
        float dampK = 5f;

        if (CurrentMode == Mode.StoryShot)
        {
            desiredPos = _shotPos;
            desiredLook = _shotLook;
            desiredFov = _shotFov;
            dampK = _shotSnap ? 1000f : 3.2f;
            _shotSnap = false;
        }
        else if (CurrentMode == Mode.MenuDrift)
        {
            _menuTime += Time.unscaledDeltaTime;
            float sway = Mathf.Sin(_menuTime * 0.12f) * 1.1f;
            desiredPos = new Vector3(sway, 1.95f + Mathf.Sin(_menuTime * 0.21f) * 0.12f, -7.8f);
            desiredLook = new Vector3(sway * 0.3f, 1.25f, 0f);
            desiredFov = 40f;
            dampK = 2.2f;
        }
        else if (CurrentMode == Mode.FollowFight)
        {
            Vector3 mid = (_focusA + _focusB) * 0.5f;
            float dist = Vector3.Distance(_focusA, _focusB);
            float z = -(7.9f - Mathf.Clamp(dist * 0.28f, 0f, 1.5f)) * _zoom;
            desiredPos = new Vector3(mid.x * 0.62f, 1.78f, z);
            desiredLook = new Vector3(mid.x * 0.78f, 1.18f, 0f);
            desiredFov = 40f;
            dampK = 6f;
        }
        else
        {
            desiredPos = _shotPos; desiredLook = _shotLook; desiredFov = _shotFov;
        }

        float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * dampK);
        transform.position = Vector3.Lerp(transform.position, desiredPos + shakeOff, k);
        Vector3 lookTarget = Vector3.Lerp(_shotLook, desiredLook, 1f); // direct target below
        if (CurrentMode == Mode.StoryShot || CurrentMode == Mode.Locked)
        {
            transform.LookAt(desiredLook + shakeOff * 0.5f);
        }
        else
        {
            // smooth look: store smoothed look point in _shotLook reuse
            _shotLook = Vector3.Lerp(_shotLook, desiredLook, k);
            transform.LookAt(_shotLook + shakeOff * 0.5f);
        }
        Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, desiredFov, k);
    }
}
