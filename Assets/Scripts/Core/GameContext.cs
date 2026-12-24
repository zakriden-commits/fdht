using UnityEngine;

/// <summary>Global service locator wired by Bootstrap.</summary>
public static class Ctx
{
    public static MonoBehaviour Host;          // coroutine host (Bootstrap)
    public static FightCamera Cam;
    public static AudioManager Audio;
    public static UIManager UI;
    public static ArenaBuilder Arena;
    public static Bootstrap Boot;
    public static PoseEngineHost PoseHost;
    public static Referee Ref;

    public static float UnscaledTime => Time.unscaledTime;
}

/// <summary>Drives every registered PoseEngine each frame.</summary>
public class PoseEngineHost : MonoBehaviour
{
    private readonly System.Collections.Generic.List<PoseEngine> _engines = new System.Collections.Generic.List<PoseEngine>();

    public void Register(PoseEngine e)
    {
        if (e != null && !_engines.Contains(e)) _engines.Add(e);
    }

    public void Unregister(PoseEngine e) { _engines.Remove(e); }

    private void Update()
    {
        for (int i = _engines.Count - 1; i >= 0; i--)
        {
            var e = _engines[i];
            if (e == null) { _engines.RemoveAt(i); continue; }
            e.Update(Time.deltaTime);
        }
    }
}
