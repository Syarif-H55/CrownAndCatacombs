using CrownCatacombs.UI;
using UnityEngine;

namespace CrownCatacombs.Audio
{
    // Pasang di objek yang punya Audio Source (misalnya BGM).
    // Volume Audio Source mengikuti slider Music atau Sound Effects di panel Options, dan langsung
    // berubah saat slider digeser. Master Volume tetap mengatur seluruh suara di atasnya.
    [RequireComponent(typeof(AudioSource))]
    public class VolumeFollower : MonoBehaviour
    {
        public enum Channel { Music, SoundEffects }

        [Tooltip("Slider mana yang mengatur volume Audio Source ini.")]
        public Channel channel = Channel.Music;

        [Tooltip("Volume saat slider di 100%. Pakai ini untuk menyeimbangkan lagu yang terlalu keras.")]
        [Range(0f, 1f)] public float maxVolume = 1f;

        AudioSource source;

        void Awake()
        {
            source = GetComponent<AudioSource>();
            Apply();   
        }

        void OnEnable() { GameSettings.Changed += Apply; Apply(); }
        void OnDisable() { GameSettings.Changed -= Apply; }

        void Apply()
        {
            if (source == null) return;
            float v = channel == Channel.Music ? GameSettings.MusicVolume : GameSettings.SfxVolume;
            source.volume = maxVolume * v;
        }
    }
}