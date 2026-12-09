using UnityEngine;
using UnityEngine.UI;

namespace CrownCatacombs.UI
{
    // Panel Options: slider volume dan pilihan fullscreen. Nilai disimpan lewat GameSettings.
    public class OptionsMenu : MonoBehaviour
    {
        public Slider masterSlider;
        public Slider musicSlider;
        public Slider sfxSlider;
        public Toggle fullscreenToggle;
        public Text masterValue;
        public Text musicValue;
        public Text sfxValue;

        bool hooked;

        void OnEnable()
        {
            if (!hooked)
            {
                hooked = true;
                if (masterSlider != null) masterSlider.onValueChanged.AddListener(v => { GameSettings.MasterVolume = v; Refresh(); });
                if (musicSlider != null) musicSlider.onValueChanged.AddListener(v => { GameSettings.MusicVolume = v; Refresh(); });
                if (sfxSlider != null) sfxSlider.onValueChanged.AddListener(v => { GameSettings.SfxVolume = v; Refresh(); });
                if (fullscreenToggle != null) fullscreenToggle.onValueChanged.AddListener(v => { GameSettings.Fullscreen = v; });
            }
            if (masterSlider != null) masterSlider.SetValueWithoutNotify(GameSettings.MasterVolume);
            if (musicSlider != null) musicSlider.SetValueWithoutNotify(GameSettings.MusicVolume);
            if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(GameSettings.SfxVolume);
            if (fullscreenToggle != null) fullscreenToggle.SetIsOnWithoutNotify(GameSettings.Fullscreen);
            Refresh();
        }

        void OnDisable()
        {
            GameSettings.Save();
        }

        void Refresh()
        {
            Set(masterValue, masterSlider);
            Set(musicValue, musicSlider);
            Set(sfxValue, sfxSlider);
        }

        static void Set(Text t, Slider s)
        {
            if (t != null && s != null) t.text = Mathf.RoundToInt(s.value * 100f) + "%";
        }
    }
}
