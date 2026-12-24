using UnityEngine;

namespace Nurmadog
{
    /// <summary>Persisted player choices (story flag, round format, chosen fighters, volume).</summary>
    public static class PlayerProfile
    {
        public static bool StoryWatched
        {
            get => PlayerPrefs.GetInt("Nurmadog.StoryWatched", 0) == 1;
            set => PlayerPrefs.SetInt("Nurmadog.StoryWatched", value ? 1 : 0);
        }

        public static int Rounds
        {
            get => PlayerPrefs.GetInt("Nurmadog.Rounds", Config.RoundCountShort);
            set => PlayerPrefs.SetInt("Nurmadog.Rounds", value);
        }

        public static float RoundSeconds
        {
            get => PlayerPrefs.GetFloat("Nurmadog.RoundSeconds", Config.RoundTimeShort);
            set => PlayerPrefs.SetFloat("Nurmadog.RoundSeconds", value);
        }

        public static string LastPlayerId
        {
            get => PlayerPrefs.GetString("Nurmadog.Player", Config.Sery);
            set => PlayerPrefs.SetString("Nurmadog.Player", value);
        }

        public static string LastOpponentId
        {
            get => PlayerPrefs.GetString("Nurmadog.Opponent", Config.Shram);
            set => PlayerPrefs.SetString("Nurmadog.Opponent", value);
        }

        public static int Wins
        {
            get => PlayerPrefs.GetInt("Nurmadog.Wins", 0);
            set => PlayerPrefs.SetInt("Nurmadog.Wins", value);
        }

        public static int Losses
        {
            get => PlayerPrefs.GetInt("Nurmadog.Losses", 0);
            set => PlayerPrefs.SetInt("Nurmadog.Losses", value);
        }

        public static float Volume
        {
            get => PlayerPrefs.GetFloat("Nurmadog.Volume", 0.85f);
            set => PlayerPrefs.SetFloat("Nurmadog.Volume", value);
        }

        public static void Save() => PlayerPrefs.Save();
    }
}
