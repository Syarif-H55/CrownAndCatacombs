using System;
using System.Collections.Generic;
using UnityEngine;

namespace CrownCatacombs.Audio
{
    // Daftar file suara untuk setiap Sfx dan Music. Dibuat / diisi otomatis oleh Tools > Audio > Build Sound Library,
    // lalu bisa diubah manual di Inspector (seret AudioClip ke slot yang diinginkan).
    // Disimpan di folder Resources supaya AudioManager bisa memuatnya dari scene mana pun.
    [CreateAssetMenu(menuName = "Crown & Catacombs/Sound Library", fileName = "SoundLibrary")]
    public class SoundLibrary : ScriptableObject
    {
        [Serializable]
        public class SfxEntry
        {
            public Sfx id;
            [Tooltip("Satu dipilih acak setiap kali diputar (variasi).")]
            public AudioClip[] clips = new AudioClip[0];
            [Range(0f, 1.5f)] public float volume = 0.8f;
            [Tooltip("Variasi nada acak, misalnya 0.08 = +-8%.")]
            [Range(0f, 0.3f)] public float pitchVariation = 0.05f;
            [Tooltip("Jeda minimal antar-putar (detik), mencegah suara menumpuk.")]
            [Min(0f)] public float minInterval = 0.04f;
            [Tooltip("Diisi otomatis oleh builder. Kosongkan kalau mau diatur manual dan tidak ditimpa lagi.")]
            public bool autoFilled = true;
        }

        [Serializable]
        public class MusicEntry
        {
            public Music id;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 0.6f;
            public bool loop = true;
            public bool autoFilled = true;
        }

        public List<SfxEntry> sfx = new List<SfxEntry>();
        public List<MusicEntry> music = new List<MusicEntry>();

        Dictionary<Sfx, SfxEntry> sfxMap;
        Dictionary<Music, MusicEntry> musicMap;

        public SfxEntry Get(Sfx id)
        {
            if (sfxMap == null) { sfxMap = new Dictionary<Sfx, SfxEntry>(); foreach (var e in sfx) if (e != null) sfxMap[e.id] = e; }
            sfxMap.TryGetValue(id, out var r);
            return r;
        }

        public MusicEntry Get(Music id)
        {
            if (musicMap == null) { musicMap = new Dictionary<Music, MusicEntry>(); foreach (var e in music) if (e != null) musicMap[e.id] = e; }
            musicMap.TryGetValue(id, out var r);
            return r;
        }

        void OnValidate() { sfxMap = null; musicMap = null; }
    }
}
