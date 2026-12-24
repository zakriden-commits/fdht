using System.Collections.Generic;
using UnityEngine;

namespace Nurmadog
{
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [SerializeField] private int poolSize = 14;
        private readonly List<AudioSource> pool = new List<AudioSource>();
        private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private AudioSource crowdSource;
        private AudioSource menuMusicSource;
        private AudioSource breathSourceA;
        private AudioSource breathSourceB;
        private AudioSource hospitalSource;

        public float MasterVolume = 1f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            BuildPool();
            LoadClips();
            SetMasterVolume(PlayerProfile.Volume);
        }

        private void BuildPool()
        {
            for (int i = 0; i < poolSize; i++)
            {
                var go = new GameObject("AudioPool_" + i);
                go.transform.SetParent(transform);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                pool.Add(src);
            if (i == 0) src.transform.SetAsFirstSibling();
            }
        }

        private void LoadClips()
        {
            var all = Resources.LoadAll<AudioClip>(Config.AudioPath);
            foreach (var c in all)
            {
                if (c != null) clips[c.name] = c;
            }
        }

        public bool HasClip(string name)
        {
            return !string.IsNullOrEmpty(name) && clips.ContainsKey(name);
        }

        private AudioSource GetFreeSource()
        {
            foreach (var s in pool)
            {
                if (!s.isPlaying) return s;
            }
            return pool[0];
        }

        public void Play(string name, float volume = 1f, float pitch = 1f, float pan = 0f)
        {
            if (!HasClip(name)) return;
            var s = GetFreeSource();
            s.clip = clips[name];
            s.volume = Mathf.Clamp01(volume) * MasterVolume;
            s.pitch = Mathf.Clamp(pitch, 0.01f, 4f);
            s.panStereo = Mathf.Clamp(pan, -1f, 1f);
            s.spatialBlend = 0f;
            s.loop = false;
            s.Play();
        }

        public void PlayAt(string name, Vector3 position, float volume = 1f, float pitch = 1f)
        {
            if (!HasClip(name)) return;
            var s = GetFreeSource();
            s.clip = clips[name];
            s.volume = Mathf.Clamp01(volume) * MasterVolume;
            s.pitch = Mathf.Clamp(pitch, 0.01f, 4f);
            s.spatialBlend = 1f;
            s.transform.position = position;
            s.loop = false;
            s.Play();
        }

        public void StartCrowd(float volume = 0.35f)
        {
            if (!HasClip("crowd_ambience")) return;
            if (crowdSource == null)
            {
                var go = new GameObject("CrowdLoop");
                go.transform.SetParent(transform);
                crowdSource = go.AddComponent<AudioSource>();
                crowdSource.playOnAwake = false;
                crowdSource.loop = true;
            }
            crowdSource.clip = clips["crowd_ambience"];
            crowdSource.volume = volume * MasterVolume;
            crowdSource.loop = true;
            if (!crowdSource.isPlaying) crowdSource.Play();
        }

        public void StopCrowd(float fade = 0.5f)
        {
            if (crowdSource == null) return;
            StartCoroutine(FadeStop(crowdSource, fade));
        }

        public void StartMenuMusic(float volume = 0.25f)
        {
            if (!HasClip("menu_ambient")) return;
            if (menuMusicSource == null)
            {
                var go = new GameObject("MenuMusic");
                go.transform.SetParent(transform);
                menuMusicSource = go.AddComponent<AudioSource>();
                menuMusicSource.playOnAwake = false;
                menuMusicSource.loop = true;
            }
            menuMusicSource.clip = clips["menu_ambient"];
            menuMusicSource.volume = volume * MasterVolume;
            if (!menuMusicSource.isPlaying) menuMusicSource.Play();
        }

        public void StopMenuMusic(float fade = 0.5f)
        {
            if (menuMusicSource == null) return;
            StartCoroutine(FadeStop(menuMusicSource, fade));
        }

        public void StartHospitalAmbience(float volume = 0.25f)
        {
            if (!HasClip("hospital_ambience")) return;
            if (hospitalSource == null)
            {
                var go = new GameObject("HospitalAmbience");
                go.transform.SetParent(transform);
                hospitalSource = go.AddComponent<AudioSource>();
                hospitalSource.playOnAwake = false;
                hospitalSource.loop = true;
            }
            hospitalSource.clip = clips["hospital_ambience"];
            hospitalSource.volume = volume * MasterVolume;
            if (!hospitalSource.isPlaying) hospitalSource.Play();
        }

        public void StopHospitalAmbience(float fade = 0.5f)
        {
            if (hospitalSource == null) return;
            StartCoroutine(FadeStop(hospitalSource, fade));
        }

        public void StartBreathing(int index, float volume = 0f)
        {
            AudioSource src = index == 0 ? breathSourceA : breathSourceB;
            if (src == null)
            {
                var go = new GameObject("Breath_" + index);
                go.transform.SetParent(transform);
                src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = true;
                if (index == 0) breathSourceA = src; else breathSourceB = src;
            }
            if (HasClip("breath_loop"))
            {
                src.clip = clips["breath_loop"];
                src.loop = true;
                src.volume = volume * MasterVolume;
                if (!src.isPlaying) src.Play();
            }
        }

        public void SetBreathing(int index, float volume, float pitch = 1f)
        {
            AudioSource src = index == 0 ? breathSourceA : breathSourceB;
            if (src == null) return;
            src.volume = Mathf.Clamp01(volume) * MasterVolume;
            src.pitch = Mathf.Clamp(pitch, 0.4f, 2.5f);
        }

        public void StopBreathing(int index, float fade = 0.3f)
        {
            AudioSource src = index == 0 ? breathSourceA : breathSourceB;
            if (src == null) return;
            StartCoroutine(FadeStop(src, fade));
        }

        public void StopAllLoops()
        {
            StopCrowd(0.2f);
            StopMenuMusic(0.2f);
            StopHospitalAmbience(0.2f);
            StopBreathing(0, 0.2f);
            StopBreathing(1, 0.2f);
        }

        private System.Collections.IEnumerator FadeStop(AudioSource src, float time)
        {
            if (src == null) yield break;
            float start = src.volume;
            float t = 0f;
            while (t < time)
            {
                t += Time.unscaledDeltaTime;
                if (src != null) src.volume = Mathf.Lerp(start, 0f, t / time);
                yield return null;
            }
            if (src != null) src.Stop();
        }

        public void SetMasterVolume(float v)
        {
            MasterVolume = Mathf.Clamp01(v);
        }
    }
}
