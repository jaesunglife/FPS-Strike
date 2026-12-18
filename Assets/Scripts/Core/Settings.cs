using UnityEngine;

namespace MobileFPS
{
    /// <summary>Player options, saved with PlayerPrefs.</summary>
    public static class Settings
    {
        public static float Sensitivity = 1f;
        public static float Volume = 0.8f;
        public static bool InvertY;

        public static void Load()
        {
            Sensitivity = PlayerPrefs.GetFloat("opt_sensitivity", 1f);
            Volume = PlayerPrefs.GetFloat("opt_volume", 0.8f);
            InvertY = PlayerPrefs.GetInt("opt_invert_y", 0) == 1;
        }

        public static void Save()
        {
            PlayerPrefs.SetFloat("opt_sensitivity", Sensitivity);
            PlayerPrefs.SetFloat("opt_volume", Volume);
            PlayerPrefs.SetInt("opt_invert_y", InvertY ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void Apply()
        {
            AudioListener.volume = Volume;
        }
    }
}
