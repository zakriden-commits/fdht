using System.Collections.Generic;
using UnityEngine;

namespace Nurmadog
{
    /// <summary>
    /// Loads every AnimationClip that lives in Resources/Animations (one FBX per clip,
    /// authored in Blender) and indexes them by their short state name.
    /// </summary>
    public static class ClipLibrary
    {
        static readonly Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
        static bool loaded;

        public static bool Loaded => loaded;

        public static void Load()
        {
            if (loaded) return;
            loaded = true;

            var all = Resources.LoadAll<AnimationClip>(Config.AnimationPath);
            foreach (var c in all)
            {
                if (c == null) continue;
                string key = c.name;
                int bar = key.LastIndexOf('|');
                if (bar >= 0) key = key.Substring(bar + 1);
                key = key.Trim();
                if (key.Length == 0) continue;
                if (!clips.ContainsKey(key)) clips[key] = c;
            }

            // looping states
            foreach (var key in new List<string>(clips.Keys))
            {
                var c = clips[key];
                bool loop = key.Contains("idle") || key.Contains("walk") || key.Contains("run")
                          || key.Contains("block") || key.Contains("sit") || key.Contains("tired")
                          || key.Contains("lying");
                c.wrapMode = loop ? WrapMode.Loop : WrapMode.ClampForever;
            }
        }

        public static AnimationClip Get(string stateName)
        {
            Load();
            return clips.TryGetValue(stateName, out var c) ? c : null;
        }

        public static bool Has(string stateName)
        {
            Load();
            return clips.ContainsKey(stateName);
        }

        public static IEnumerable<string> AllNames()
        {
            Load();
            return clips.Keys;
        }
    }
}
