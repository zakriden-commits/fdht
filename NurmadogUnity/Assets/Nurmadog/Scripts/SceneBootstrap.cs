using UnityEngine;

namespace Nurmadog
{
    /// <summary>
    /// One component per scene that builds that scene's environment and wires the
    /// manager references the editor tool would have set. Scenes stay minimal.
    /// </summary>
    public class SceneBootstrap : MonoBehaviour
    {
        public enum SceneKind { Menu, Select, Fight, Story, Hospital }

        [SerializeField] private SceneKind kind = SceneKind.Menu;
        [SerializeField] private float ringHalfX = 4.4f;
        [SerializeField] private float ringHalfZ = 3.2f;

        private void Awake()
        {
            switch (kind)
            {
                case SceneKind.Menu: BuildMenu(); break;
                case SceneKind.Select: BuildSelect(); break;
                case SceneKind.Fight: BuildFight(); break;
                case SceneKind.Story: BuildStory(); break;
                case SceneKind.Hospital: BuildHospital(); break;
            }
        }

        private void BuildMenu()
        {
            EnvBuilder.BuildOffice(transform, ringHalfX, ringHalfZ);
            EnvBuilder.BuildRing(transform, ringHalfX, ringHalfZ);
            var mcam = EnvBuilder.CreateCamera("MenuCamera", new Vector3(0f, 1.9f, -5.6f),
                new Vector3(0f, 1.25f, 0f), 52f, new Color(0.05f, 0.05f, 0.07f));
            mcam.gameObject.AddComponent<AudioListener>();
            Ensure<MenuManager>("MenuManager");
            EnsureAudio();
        }

        private void BuildSelect()
        {
            EnvBuilder.BuildOffice(transform, ringHalfX, ringHalfZ);
            EnvBuilder.BuildRing(transform, ringHalfX, ringHalfZ);
            var cam = EnvBuilder.CreateCamera("SelectCamera", new Vector3(0f, 1.75f, -3.1f),
                new Vector3(0f, 1.25f, 0.6f), 42f, new Color(0.05f, 0.05f, 0.07f));
            cam.gameObject.AddComponent<AudioListener>();

            var anchor = new GameObject("PortraitAnchor");
            anchor.transform.SetParent(transform, false);
            anchor.transform.localPosition = new Vector3(0f, 0f, 1.1f);

            var sel = Ensure<FighterSelect>("FighterSelect");
            sel.portraitCamera = cam;
            sel.portraitAnchor = anchor.transform;
            EnsureAudio();
        }

        private void BuildFight()
        {
            EnvBuilder.BuildOffice(transform, ringHalfX, ringHalfZ);
            EnvBuilder.BuildRing(transform, ringHalfX, ringHalfZ);
            var cam = EnvBuilder.CreateCamera("FightCamera", new Vector3(0f, 1.85f, -6.6f),
                new Vector3(0f, 1.15f, 0f), 44f, new Color(0.05f, 0.05f, 0.07f));
            cam.gameObject.AddComponent<AudioListener>();

            var fm = Ensure<FightManager>("FightManager");
            fm.playerSpawn = MakeSpawn("PlayerSpawn", new Vector3(-1.6f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f));
            fm.opponentSpawn = MakeSpawn("OpponentSpawn", new Vector3(1.6f, 0f, 0f), Quaternion.Euler(0f, -90f, 0f));
            fm.refereeSpot = MakeSpawn("RefereeSpot", new Vector3(0f, 0f, -2.3f), Quaternion.Euler(0f, 90f, 0f));
            fm.ringCenter = MakeSpawn("RingCenter", Vector3.zero, Quaternion.identity);
            fm.fightCamera = cam;
            fm.roundCount = PlayerProfile.Rounds;
            fm.roundTime = PlayerProfile.RoundSeconds;
            EnsureAudio();
        }

        private void BuildStory()
        {
            EnvBuilder.BuildOffice(transform, ringHalfX, ringHalfZ);
            EnvBuilder.BuildRing(transform, ringHalfX, ringHalfZ);
            var cam = EnvBuilder.CreateCamera("StoryCamera", new Vector3(0f, 1.9f, -6.2f),
                new Vector3(0f, 1.2f, 0f), 46f, new Color(0.05f, 0.05f, 0.07f));
            cam.gameObject.AddComponent<AudioListener>();

            var ps = MakeSpawn("PlayerSpawn", new Vector3(-1.4f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f));
            var os = MakeSpawn("OpponentSpawn", new Vector3(1.4f, 0f, 0f), Quaternion.Euler(0f, -90f, 0f));
            var rs = MakeSpawn("RefereeSpot", new Vector3(0f, 0f, -2.3f), Quaternion.Euler(0f, 90f, 0f));

            var sd = Ensure<StoryDirector>("StoryDirector");
            sd.serySpawn = ps;
            sd.shramSpawn = os;
            sd.refereeSpawn = rs;
            sd.shots = new System.Collections.Generic.List<StoryDirector.CinematicShot>
            {
                new StoryDirector.CinematicShot { name="Wide", position=new Vector3(0f,2.6f,-7.2f), lookAt=new Vector3(0f,1.2f,0f) },
                new StoryDirector.CinematicShot { name="Low", position=new Vector3(0f,0.7f,-3.2f), lookAt=new Vector3(0f,1.2f,0f) },
                new StoryDirector.CinematicShot { name="CloseSery", position=new Vector3(-1.9f,1.7f,-2.2f), lookAt=new Vector3(-0.8f,1.3f,0.2f) },
                new StoryDirector.CinematicShot { name="CloseShram", position=new Vector3(1.9f,1.7f,-2.2f), lookAt=new Vector3(0.8f,1.3f,0.2f) },
                new StoryDirector.CinematicShot { name="OverHead", position=new Vector3(0f,4.4f,-3.4f), lookAt=new Vector3(0f,0.6f,0f) },
                new StoryDirector.CinematicShot { name="Count", position=new Vector3(1.4f,1.6f,-2.9f), lookAt=new Vector3(-1.2f,0.9f,-0.6f) },
                new StoryDirector.CinematicShot { name="Slowmo", position=new Vector3(1.9f,1.5f,-1.6f), lookAt=new Vector3(0.6f,1.0f,0.2f) },
                new StoryDirector.CinematicShot { name="Wake", position=new Vector3(-1.2f,1.9f,-1.8f), lookAt=new Vector3(-1.2f,0.9f,0f) },
                new StoryDirector.CinematicShot { name="BackHit", position=new Vector3(1.2f,1.7f,-2.4f), lookAt=new Vector3(0.9f,1.4f,0.2f) },
            };

            var fm = Ensure<FightManager>("FightManager");
            fm.IsStoryMode = true;
            fm.playerSpawn = ps;
            fm.opponentSpawn = os;
            fm.refereeSpot = rs;
            fm.ringCenter = MakeSpawn("RingCenter", Vector3.zero, Quaternion.identity);
            fm.fightCamera = cam;
            fm.roundCount = 1;
            fm.roundTime = 999f;
            EnsureAudio();
        }

        private void BuildHospital()
        {
            Ensure<HospitalScene>("HospitalScene");
            EnsureAudio();
        }

        private Transform MakeSpawn(string name, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            return go.transform;
        }

        private T Ensure<T>(string name) where T : MonoBehaviour
        {
            var go = GameObject.Find(name);
            if (go == null) go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var comp = go.GetComponent<T>();
            if (comp == null) comp = go.AddComponent<T>();
            return comp;
        }

        private void EnsureAudio()
        {
            var go = GameObject.Find("AudioManager");
            if (go == null) go = new GameObject("AudioManager");
            go.transform.SetParent(transform, false);
            if (go.GetComponent<AudioManager>() == null) go.AddComponent<AudioManager>();
        }
    }
}
