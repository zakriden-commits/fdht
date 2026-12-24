using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Safety net so the game always launches:
/// 1) When the editor loads with an empty Untitled scene open, the main
///    game scene (Assets/Scenes/Main.unity) is opened automatically.
///    A dirty (modified) scene is never touched.
/// 2) When Play is pressed in any scene that has no Bootstrap component,
///    one is auto-added for that play session (removed on stop).
/// The shipped Main scene already contains Bootstrap, so both hooks are
/// no-ops there.
/// </summary>
[InitializeOnLoad]
public static class NurmadogPlaySafety
{
    private const string MainScenePath = "Assets/Scenes/Main.unity";
    private static GameObject _autoBootstrap;

    static NurmadogPlaySafety()
    {
        EditorApplication.delayCall += TryOpenMainScene;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    private static void TryOpenMainScene()
    {
        try
        {
            var active = EditorSceneManager.GetActiveScene();
            if (!active.IsValid()) return;
            if (!string.IsNullOrEmpty(active.path)) return;
            if (active.isDirty) return;
            string fullPath = Path.Combine(Application.dataPath, "Scenes/Main.unity");
            if (!File.Exists(fullPath)) return;
            EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[Nurmadog] Auto-open of Main scene skipped: " + ex.Message);
        }
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange change)
    {
        try
        {
            if (change == PlayModeStateChange.ExitingEditMode)
            {
                EnsureBootstrapForPlay();
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                if (_autoBootstrap != null)
                {
                    UnityEngine.Object.DestroyImmediate(_autoBootstrap);
                    _autoBootstrap = null;
                }
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[Nurmadog] Play safety skipped: " + ex.Message);
        }
    }

    private static void EnsureBootstrapForPlay()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (!scene.IsValid()) return;
        var roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i].GetComponentInChildren<Bootstrap>(true) != null) return;
        }
        _autoBootstrap = new GameObject("Bootstrap (auto)");
        _autoBootstrap.AddComponent<Bootstrap>();
        Debug.Log("[Nurmadog] Bootstrap auto-added for this play session.");
    }
}
