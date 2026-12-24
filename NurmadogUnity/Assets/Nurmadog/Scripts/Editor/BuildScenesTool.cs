#if UNITY_EDITOR
using Nurmadog;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nurmadog.EditorTools
{
    /// <summary>
    /// Editor-only scene builder: Menu, Select, Fight, Story, Hospital.
    /// Everything is created in code (ring, office, cameras, lights, spawn points)
    /// so the committed scenes match the runtime scene bootstrap exactly.
    /// Menu: "Nurmadog/Build All Scenes".
    /// </summary>
    public static class BuildScenesTool
    {
        const string SceneFolder = "Assets/Nurmadog/Scenes";

        [MenuItem("Nurmadog/Build All Scenes")]
        public static void BuildAll()
        {
            BuildMenu();
            BuildSelect();
            BuildFight();
            BuildStory();
            BuildHospital();
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Nurmadog/Build Ring/Office Scene")]
        public static void BuildOfficeOnly()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("OfficeRoot");
            EnvBuilder.BuildOffice(root.transform, 4.4f, 3.2f);
            EnvBuilder.BuildRing(root.transform, 4.4f, 3.2f);
            EditorSceneManager.SaveScene(scene, SceneFolder + "/Office.unity");
        }

        static Scene NewScene(string name)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, SceneFolder + "/" + name + ".unity");
            return scene;
        }

        static void AddAudioManager(GameObject root)
        {
            var go = new GameObject("AudioManager");
            go.transform.SetParent(root.transform, false);
            go.AddComponent<Nurmadog.AudioManager>();
        }

        static void AddSpawns(GameObject root, float gap = 1.6f)
        {
            var p = new GameObject("PlayerSpawn");
            p.transform.SetParent(root.transform, false);
            p.transform.localPosition = new Vector3(-gap, 0f, 0f);
            p.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            var o = new GameObject("OpponentSpawn");
            o.transform.SetParent(root.transform, false);
            o.transform.localPosition = new Vector3(gap, 0f, 0f);
            o.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            var r = new GameObject("RefereeSpot");
            r.transform.SetParent(root.transform, false);
            r.transform.localPosition = new Vector3(0f, 0f, -2.3f);
            r.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            var c = new GameObject("RingCenter");
            c.transform.SetParent(root.transform, false);
            c.transform.localPosition = Vector3.zero;
        }

        static void ConfigureFightManager(GameObject go, float gap)
        {
            var fm = go.GetComponent<Nurmadog.FightManager>();
            fm.playerSpawn = go.transform.parent.Find("PlayerSpawn");
            fm.opponentSpawn = go.transform.parent.Find("OpponentSpawn");
            fm.refereeSpot = go.transform.parent.Find("RefereeSpot");
            fm.ringCenter = go.transform.parent.Find("RingCenter");
            fm.fightCamera = Object.FindObjectOfType<Camera>();
            fm.roundCount = PlayerProfile.Rounds;
            fm.roundTime = PlayerProfile.RoundSeconds;
        }

        public static void BuildMenu()
        {
            var scene = NewScene("Menu");
            var root = new GameObject("MenuRoot");
            EnvBuilder.BuildOffice(root.transform, 4.4f, 3.2f);
            EnvBuilder.BuildRing(root.transform, 4.4f, 3.2f);
            var mcam = EnvBuilder.CreateCamera("MenuCamera", new Vector3(0f, 1.9f, -5.6f),
                new Vector3(0f, 1.25f, 0f), 52f, new Color(0.05f, 0.05f, 0.07f));
            mcam.gameObject.AddComponent<AudioListener>();

            var menuGo = new GameObject("MenuManager");
            menuGo.transform.SetParent(root.transform, false);
            menuGo.AddComponent<Nurmadog.MenuManager>();
            AddAudioManager(root);
        }

        public static void BuildSelect()
        {
            var scene = NewScene("Select");
            var root = new GameObject("SelectRoot");
            EnvBuilder.BuildOffice(root.transform, 4.4f, 3.2f);
            EnvBuilder.BuildRing(root.transform, 4.4f, 3.2f);
            var scam = EnvBuilder.CreateCamera("SelectCamera", new Vector3(0f, 1.75f, -3.1f),
                new Vector3(0f, 1.25f, 0.6f), 42f, new Color(0.05f, 0.05f, 0.07f));
            scam.gameObject.AddComponent<AudioListener>();

            var anchor = new GameObject("PortraitAnchor");
            anchor.transform.SetParent(root.transform, false);
            anchor.transform.localPosition = new Vector3(0f, 0f, 1.1f);

            var selGo = new GameObject("FighterSelect");
            selGo.transform.SetParent(root.transform, false);
            var sel = selGo.AddComponent<Nurmadog.FighterSelect>();
            sel.portraitCamera = Object.FindObjectOfType<Camera>();
            sel.portraitAnchor = anchor.transform;
            AddAudioManager(root);
        }

        public static void BuildFight()
        {
            var scene = NewScene("Fight");
            var root = new GameObject("FightRoot");
            EnvBuilder.BuildOffice(root.transform, 4.4f, 3.2f);
            EnvBuilder.BuildRing(root.transform, 4.4f, 3.2f);
            var fcam = EnvBuilder.CreateCamera("FightCamera", new Vector3(0f, 1.85f, -6.6f),
                new Vector3(0f, 1.15f, 0f), 44f, new Color(0.05f, 0.05f, 0.07f));
            fcam.gameObject.AddComponent<AudioListener>();

            var fmGo = new GameObject("FightManager");
            fmGo.transform.SetParent(root.transform, false);
            fmGo.AddComponent<Nurmadog.FightManager>();
            AddSpawns(root);
            ConfigureFightManager(fmGo, 1.6f);
            AddAudioManager(root);
        }

        public static void BuildStory()
        {
            var scene = NewScene("Story");
            var root = new GameObject("StoryRoot");
            EnvBuilder.BuildOffice(root.transform, 4.4f, 3.2f);
            EnvBuilder.BuildRing(root.transform, 4.4f, 3.2f);
            var stcam = EnvBuilder.CreateCamera("StoryCamera", new Vector3(0f, 1.9f, -6.2f),
                new Vector3(0f, 1.2f, 0f), 46f, new Color(0.05f, 0.05f, 0.07f));
            stcam.gameObject.AddComponent<AudioListener>();

            AddSpawns(root, 1.4f);
            var sdGo = new GameObject("StoryDirector");
            sdGo.transform.SetParent(root.transform, false);
            var sd = sdGo.AddComponent<Nurmadog.StoryDirector>();
            sd.serySpawn = root.transform.Find("PlayerSpawn");
            sd.shramSpawn = root.transform.Find("OpponentSpawn");
            sd.refereeSpawn = root.transform.Find("RefereeSpot");

            sd.shots = new System.Collections.Generic.List<Nurmadog.StoryDirector.CinematicShot>
            {
                new Nurmadog.StoryDirector.CinematicShot { name="Wide", position=new Vector3(0f,2.6f,-7.2f), lookAt=new Vector3(0f,1.2f,0f) },
                new Nurmadog.StoryDirector.CinematicShot { name="Low", position=new Vector3(0f,0.7f,-3.2f), lookAt=new Vector3(0f,1.2f,0f) },
                new Nurmadog.StoryDirector.CinematicShot { name="CloseSery", position=new Vector3(-1.9f,1.7f,-2.2f), lookAt=new Vector3(-0.8f,1.3f,0.2f) },
                new Nurmadog.StoryDirector.CinematicShot { name="CloseShram", position=new Vector3(1.9f,1.7f,-2.2f), lookAt=new Vector3(0.8f,1.3f,0.2f) },
                new Nurmadog.StoryDirector.CinematicShot { name="OverHead", position=new Vector3(0f,4.4f,-3.4f), lookAt=new Vector3(0f,0.6f,0f) },
                new Nurmadog.StoryDirector.CinematicShot { name="Count", position=new Vector3(1.4f,1.6f,-2.9f), lookAt=new Vector3(-1.2f,0.9f,-0.6f) },
                new Nurmadog.StoryDirector.CinematicShot { name="Slowmo", position=new Vector3(1.9f,1.5f,-1.6f), lookAt=new Vector3(0.6f,1.0f,0.2f) },
                new Nurmadog.StoryDirector.CinematicShot { name="Wake", position=new Vector3(-1.2f,1.9f,-1.8f), lookAt=new Vector3(-1.2f,0.9f,0f) },
                new Nurmadog.StoryDirector.CinematicShot { name="BackHit", position=new Vector3(1.2f,1.7f,-2.4f), lookAt=new Vector3(0.9f,1.4f,0.2f) },
            };

            var fmGo = new GameObject("FightManager");
            fmGo.transform.SetParent(root.transform, false);
            fmGo.AddComponent<Nurmadog.FightManager>();
            ConfigureFightManager(fmGo, 1.4f);
            var fm = fmGo.GetComponent<Nurmadog.FightManager>();
            fm.IsStoryMode = true;
            fm.roundCount = 1;
            fm.roundTime = 999f;
            AddAudioManager(root);
        }

        public static void BuildHospital()
        {
            var scene = NewScene("Hospital");
            var root = new GameObject("HospitalRoot");
            var hsGo = new GameObject("HospitalScene");
            hsGo.transform.SetParent(root.transform, false);
            hsGo.AddComponent<Nurmadog.HospitalScene>();
            AddAudioManager(root);
        }
    }
}
#endif
