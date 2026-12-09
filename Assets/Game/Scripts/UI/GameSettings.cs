using UnityEngine;

namespace CrownCatacombs.UI
{
    // Pengaturan game yang disimpan di PlayerPrefs dan berlaku di semua scene.
    // Audio manager tim bisa membaca MusicVolume / SfxVolume dan mendengarkan event Changed.
    public static class GameSettings
    {
        const string KMaster = "CC_MasterVolume";
        const string KMusic = "CC_MusicVolume";
        const string KSfx = "CC_SfxVolume";
        const string KFull = "CC_Fullscreen";

        public static event System.Action Changed;

        public static float MasterVolume
        {
            get { return PlayerPrefs.GetFloat(KMaster, 1f); }
            set { PlayerPrefs.SetFloat(KMaster, Mathf.Clamp01(value)); Apply(); }
        }

        public static float MusicVolume
        {
            get { return PlayerPrefs.GetFloat(KMusic, 0.8f); }
            set { PlayerPrefs.SetFloat(KMusic, Mathf.Clamp01(value)); Apply(); }
        }

        public static float SfxVolume
        {
            get { return PlayerPrefs.GetFloat(KSfx, 0.8f); }
            set { PlayerPrefs.SetFloat(KSfx, Mathf.Clamp01(value)); Apply(); }
        }

        public static bool Fullscreen
        {
            get { return PlayerPrefs.GetInt(KFull, Screen.fullScreen ? 1 : 0) == 1; }
            set { PlayerPrefs.SetInt(KFull, value ? 1 : 0); Apply(); }
        }

        // Volume master langsung dipakai lewat AudioListener; musik dan SFX diteruskan ke audio manager lewat event.
        public static void Apply()
        {
            AudioListener.volume = MasterVolume;
            if (Screen.fullScreen != Fullscreen) Screen.fullScreen = Fullscreen;
            if (Changed != null) Changed();
        }

        public static void Save()
        {
            PlayerPrefs.Save();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void ApplyOnStartup()
        {
            Apply();
        }
    }
}
