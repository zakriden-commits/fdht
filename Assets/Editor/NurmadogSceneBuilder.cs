using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor utilities (menu: Nurmadog).
/// - Build Main Scene: rebuilds Assets/Scenes/Main.unity with a proper
///   camera + Bootstrap object (the shipped scene already works; this is
///   for users who want to restructure it).
/// - Create Fighter Prefabs: generates editable prefabs from the NMESH
///   skinned meshes (same data the runtime uses) under Assets/Prefabs.
/// - Create Arena Prefab: saves the office ring set as a prefab.
/// All operations are defensive: failures log an error but never break the
/// runtime-built game (Bootstrap reconstructs everything at Play).
/// </summary>
public static class NurmadogSceneBuilder
{
    [MenuItem("Nurmadog/Build Main Scene")]
    public static void BuildMainScene()
    {
        try
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var camGo = GameObject.FindObjectOfType<Camera>()?.gameObject;
            if (camGo == null) camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0, 1.9f, -7.8f);
            var cam = camGo.GetComponent<Camera>();
            if (cam == null) cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 40f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 120f;
            if (camGo.GetComponent<AudioListener>() == null) camGo.AddComponent<AudioListener>();
            camGo.name = "Main Camera";

            var boot = new GameObject("Bootstrap");
            boot.AddComponent<Bootstrap>();

            Directory.CreateDirectory("Assets/Scenes");
            string path = "Assets/Scenes/Main.unity";
            EditorSceneManager.SaveScene(scene, path);
            Debug.Log("[Nurmadog] Main scene rebuilt at " + path);
        }
        catch (System.Exception ex)
        {
            Debug.LogError("[Nurmadog] Build Main Scene failed: " + ex);
        }
    }

    [MenuItem("Nurmadog/Open Main Scene")]
    public static void OpenMainScene()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
    }

    [MenuItem("Nurmadog/Create Fighter Prefabs")]
    public static void CreateFighterPrefabs()
    {
        try
        {
            Directory.CreateDirectory("Assets/Prefabs");
            Directory.CreateDirectory("Assets/Prefabs/Meshes");
            Directory.CreateDirectory("Assets/Prefabs/Materials");
            foreach (string id in new[] { "belya", "shram", "seriy", "referee" })
            {
                var root = new GameObject("TmpHolder_" + id);
                var ch = CharacterInstance.Create(id, root.transform, Vector3.zero, Quaternion.identity);
                PersistCharacterAssets(ch, id);
                string path = "Assets/Prefabs/Fighter_" + id + ".prefab";
                PrefabUtility.SaveAsPrefabAsset(ch.gameObject, path);
                Object.DestroyImmediate(root);
                Debug.Log("[Nurmadog] Prefab created: " + path);
            }
            AssetDatabase.Refresh();
        }
        catch (System.Exception ex)
        {
            Debug.LogError("[Nurmadog] Create Fighter Prefabs failed: " + ex);
        }
    }

    private static void PersistCharacterAssets(CharacterInstance ch, string id)
    {
        var smr = ch.Renderer;
        if (smr == null) return;
        if (smr.sharedMesh != null && AssetDatabase.GetAssetPath(smr.sharedMesh) == "")
        {
            string mp = "Assets/Prefabs/Meshes/" + id + ".mesh";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(mp) == null)
                AssetDatabase.CreateAsset(smr.sharedMesh, mp);
            else
                smr.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(mp);
        }
        if (smr.sharedMaterial != null && AssetDatabase.GetAssetPath(smr.sharedMaterial) == "")
        {
            string tp = "Assets/Prefabs/Materials/" + id + ".mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(tp) == null)
            {
                AssetDatabase.CreateAsset(smr.sharedMaterial, tp);
            }
            else
            {
                smr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(tp);
            }
        }
    }

    private static void PersistMaterials(GameObject root)
    {
        Directory.CreateDirectory("Assets/Prefabs/Materials");
        var done = new System.Collections.Generic.HashSet<int>();
        int idx = 0;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            var m = r.sharedMaterial;
            if (m == null) continue;
            if (!done.Add(m.GetInstanceID())) continue;
            if (AssetDatabase.GetAssetPath(m) != "") continue;
            string mp = "Assets/Prefabs/Materials/arena_" + idx + ".mat";
            idx++;
            AssetDatabase.CreateAsset(m, mp);
        }
    }

    [MenuItem("Nurmadog/Create Arena Prefab")]
    public static void CreateArenaPrefab()
    {
        try
        {
            Directory.CreateDirectory("Assets/Prefabs");
            var holder = new GameObject("TmpArenaHolder");
            var arena = holder.AddComponent<ArenaBuilder>();
            arena.Build();
            PersistMaterials(holder);
            string path = "Assets/Prefabs/Arena_OfficeRing.prefab";
            PrefabUtility.SaveAsPrefabAsset(arena.gameObject, path);
            Object.DestroyImmediate(holder);
            AssetDatabase.Refresh();
            Debug.Log("[Nurmadog] Arena prefab created: " + path);
        }
        catch (System.Exception ex)
        {
            Debug.LogError("[Nurmadog] Create Arena Prefab failed: " + ex);
        }
    }
}
