using System.Collections;
using System.Collections.Generic;
using CrownCatacombs.Combat;
using CrownCatacombs.Core;
using CrownCatacombs.Stage;
using CrownCatacombs.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrownCatacombs.Audio
{
    // Pusat semua suara game. Dibuat otomatis saat game mulai (tidak perlu dipasang di scene) dan bertahan antar-scene.
    //
    //  AudioManager.Play(Sfx.HitEnemy, posisi)   -> efek suara (volume ikut slider Sound Effects)
    //  AudioManager.PlayMusic(Music.Boss)         -> ganti musik dengan crossfade (volume ikut slider Music)
    //
    // Musik stage diputar otomatis di scene yang punya StageFlow (Stage 1/2/3). Main Menu dan Opening
    // tetap memakai musiknya sendiri (Audio Source di scene), jadi AudioManager diam di sana.
    // File suara diatur di Resources/SoundLibrary (Tools > Audio > Build Sound Library). Slot yang kosong
    // tidak error, hanya tidak berbunyi.
    public class AudioManager : MonoBehaviour
    {
        const int Voices = 20;

        static AudioManager instance;
        SoundLibrary lib;
        readonly List<AudioSource> pool = new List<AudioSource>();
        readonly Dictionary<Sfx, float> lastPlayed = new Dictionary<Sfx, float>();
        AudioSource musicA, musicB;
        Music currentMusic = Music.None;
        float currentMusicVolume = 0.6f;
        Coroutine fade;
        float duck = 1f, duckTarget = 1f;
        Camera cam;

        // ---------- API ----------

        public static void Play(Sfx id) { if (Ensure()) instance.PlayInternal(id, null, 1f); }
        public static void Play(Sfx id, Vector3 worldPos) { if (Ensure()) instance.PlayInternal(id, worldPos, 1f); }
        public static void Play(Sfx id, Vector3 worldPos, float volumeScale) { if (Ensure()) instance.PlayInternal(id, worldPos, volumeScale); }

        public static void PlayMusic(Music id, float fadeTime = 1.2f) { if (Ensure()) instance.SwitchMusic(id, fadeTime, false); }
        public static void RestartMusic(Music id, float fadeTime = 0.8f) { if (Ensure()) instance.SwitchMusic(id, fadeTime, true); }
        public static void StopMusic(float fadeTime = 1.5f) { if (Ensure()) instance.SwitchMusic(Music.None, fadeTime, false); }
        public static Music CurrentMusic => instance != null ? instance.currentMusic : Music.None;

        // Kecilkan musik sementara (misalnya saat layar kalah).
        public static void DuckMusic(float level, float seconds)
        {
            if (!Ensure()) return;
            instance.StartCoroutine(instance.DuckRoutine(level, seconds));
        }

        public static bool HasMusic(Music id)
        {
            return Ensure() && instance.lib != null && instance.lib.Get(id) != null && instance.lib.Get(id).clip != null;
        }

        // ---------- dibuat otomatis ----------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            KeyPickup.Collected -= OnKey;
            KeyPickup.Collected += OnKey;
            StageFlow.StageRestarted -= OnRestart;
            StageFlow.StageRestarted += OnRestart;
        }

        static bool Ensure()
        {
            if (instance != null) return true;
            if (!Application.isPlaying) return false;
            var go = new GameObject("AudioManager");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<AudioManager>();
            return true;
        }

        void Awake()
        {
            lib = Resources.Load<SoundLibrary>("SoundLibrary");
            if (lib == null) Debug.LogWarning("AudioManager: SoundLibrary belum dibuat. Jalankan Tools > Audio > Build Sound Library.");
            for (int i = 0; i < Voices; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false; s.spatialBlend = 0f;
                pool.Add(s);
            }
            musicA = gameObject.AddComponent<AudioSource>();
            musicB = gameObject.AddComponent<AudioSource>();
            foreach (var m in new[] { musicA, musicB }) { m.playOnAwake = false; m.loop = true; m.volume = 0f; m.priority = 0; }
            GameSettings.Changed += ApplyMusicVolume;
        }

        void OnDestroy()
        {
            GameSettings.Changed -= ApplyMusicVolume;
            if (instance == this) instance = null;
        }

        // ---------- efek suara ----------

        void PlayInternal(Sfx id, Vector3? worldPos, float volumeScale)
        {
            if (lib == null) return;
            var e = lib.Get(id);
            if (e == null || e.clips == null || e.clips.Length == 0) return;
            float now = Time.unscaledTime;
            if (lastPlayed.TryGetValue(id, out float last) && now - last < e.minInterval) return;
            lastPlayed[id] = now;

            var clip = e.clips[Random.Range(0, e.clips.Length)];
            if (clip == null) return;

            float vol = e.volume * volumeScale * GameSettings.SfxVolume;
            float pan = 0f;
            if (worldPos.HasValue)
            {
                if (cam == null) cam = Camera.main;
                if (cam != null)
                {
                    Vector2 d = worldPos.Value - cam.transform.position;
                    float halfW = cam.orthographic ? cam.orthographicSize * cam.aspect : 8f;
                    pan = Mathf.Clamp(d.x / Mathf.Max(1f, halfW), -1f, 1f) * 0.55f;
                    float dist = d.magnitude;
                    float reach = halfW * 1.4f;
                    vol *= Mathf.Clamp01(1f - Mathf.Max(0f, dist - reach * 0.6f) / reach);   // jauh di luar layar = pelan / tidak terdengar
                }
            }
            if (vol <= 0.01f) return;

            var src = FreeVoice();
            src.clip = clip;
            src.volume = vol;
            src.pitch = 1f + Random.Range(-e.pitchVariation, e.pitchVariation);
            src.panStereo = pan;
            src.Play();
        }

        AudioSource FreeVoice()
        {
            AudioSource oldest = pool[0];
            float oldestTime = float.MaxValue;
            foreach (var s in pool)
            {
                if (!s.isPlaying) return s;
                float remaining = s.clip != null ? s.clip.length - s.time : 0f;
                if (remaining < oldestTime) { oldestTime = remaining; oldest = s; }
            }
            return oldest;   // semua sibuk: pakai yang paling dekat selesai
        }

        // ---------- musik ----------

        void SwitchMusic(Music id, float fadeTime, bool restart)
        {
            if (id == currentMusic && !restart && (id == Music.None || musicA.isPlaying)) return;
            var e = id != Music.None && lib != null ? lib.Get(id) : null;
            if (id != Music.None && (e == null || e.clip == null))
            {
                // musik belum ada: fase 2 boss pakai musik boss biasa, lainnya tetap memutar yang sekarang
                if (id == Music.BossPhase2) { SwitchMusic(Music.Boss, fadeTime, false); return; }
                if (id == Music.Victory) { SwitchMusic(Music.None, fadeTime, false); return; }
                return;
            }
            currentMusic = id;
            if (fade != null) StopCoroutine(fade);
            fade = StartCoroutine(Crossfade(e, fadeTime));
        }

        IEnumerator Crossfade(SoundLibrary.MusicEntry e, float time)
        {
            // musicA = yang sedang berbunyi, musicB = yang baru
            (musicA, musicB) = (musicB, musicA);
            var incoming = musicA; var outgoing = musicB;
            float outStart = outgoing.volume;
            if (e != null)
            {
                incoming.clip = e.clip; incoming.loop = e.loop; incoming.volume = 0f;
                incoming.Play();
                currentMusicVolume = e.volume;
            }
            else incoming.Stop();

            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(0.01f, time))
            {
                outgoing.volume = outStart * (1f - t);
                if (e != null) incoming.volume = TargetMusicVolume() * t;
                yield return null;
            }
            outgoing.Stop(); outgoing.volume = 0f;
            if (e != null) incoming.volume = TargetMusicVolume();
            fade = null;
        }

        float TargetMusicVolume() => currentMusicVolume * GameSettings.MusicVolume * duck;

        void ApplyMusicVolume()
        {
            if (fade == null && musicA != null && musicA.isPlaying) musicA.volume = TargetMusicVolume();
        }

        IEnumerator DuckRoutine(float level, float seconds)
        {
            duckTarget = level;
            yield return new WaitForSecondsRealtime(seconds);
            duckTarget = 1f;
        }

        void Update()
        {
            if (!Mathf.Approximately(duck, duckTarget))
            {
                duck = Mathf.MoveTowards(duck, duckTarget, Time.unscaledDeltaTime * 1.5f);
                ApplyMusicVolume();
            }
        }

        // ---------- per scene ----------

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            var flow = Object.FindAnyObjectByType<StageFlow>();
            Ensure();
            instance.cam = null;
            if (flow != null)
            {
                RestartMusic(StageMusic(flow.StageNumber), 1.5f);
                instance.StartCoroutine(instance.HookScene());
            }
            else
            {
                StopMusic(0.8f);     // Main Menu / Opening memakai musiknya sendiri
                instance.StartCoroutine(instance.AttachLater());
            }
        }

        IEnumerator AttachLater()
        {
            yield return new WaitForSecondsRealtime(0.3f);
            AttachButtonSounds();
        }

        static Music StageMusic(int n) => n <= 1 ? Music.Stage1 : n == 2 ? Music.Stage2 : Music.Stage3;

        IEnumerator HookScene()
        {
            yield return null;   // UI gameplay dan Player dibuat di frame pertama
            var player = GameObject.FindWithTag("Player");
            if (player != null && player.GetComponent<PlayerAudio>() == null) player.AddComponent<PlayerAudio>();

            var stage = FindAnyObjectByType<StageController>();
            if (stage != null) stage.onExitReached.AddListener(() => Play(Sfx.DoorOpen));
            foreach (var cage in FindObjectsByType<PrincessCage>(FindObjectsSortMode.None))
                cage.OnPrincessFreed.AddListener(() => { Play(Sfx.PrincessFreed); PlayMusic(Music.Victory, 2f); });

            yield return new WaitForSecondsRealtime(0.4f);
            Play(Sfx.StageStart);
            AttachButtonSounds();
        }

        static void OnKey(StageController stage) { Play(Sfx.KeyPickup); }

        static void OnRestart()
        {
            var flow = FindAnyObjectByType<StageFlow>();
            RestartMusic(StageMusic(flow != null ? flow.StageNumber : 1), 1f);
        }

        // Tombol UI di scene (panel C / I / K dan lainnya) berbunyi saat disorot dan diklik.
        public static void AttachButtonSounds()
        {
            foreach (var b in FindObjectsByType<Selectable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (b.GetComponent<UIButtonSound>() == null) b.gameObject.AddComponent<UIButtonSound>();
        }
    }

    // Bunyi sorot / klik untuk tombol UI.
    public class UIButtonSound : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
    {
        Selectable sel;
        void Awake() { sel = GetComponent<Selectable>(); }
        public void OnPointerEnter(PointerEventData e) { if (sel == null || sel.interactable) AudioManager.Play(Sfx.UiHover); }
        public void OnPointerClick(PointerEventData e)
        {
            if (sel != null && !sel.interactable) { AudioManager.Play(Sfx.UiDenied); return; }
            AudioManager.Play(Sfx.UiClick);
        }
    }

    // Suara milik Player: langkah kaki, dodge, parry, terkena serangan.
    public class PlayerAudio : MonoBehaviour
    {
        public float stepDistance = 0.42f;
        PlayerCombat combat;
        Vector3 last;
        float travelled;

        void Awake()
        {
            combat = GetComponent<PlayerCombat>();
            last = transform.position;
        }

        void OnEnable()
        {
            if (combat == null) return;
            combat.OnDodge += Dodge;
            combat.OnParrySuccess += Parry;
            combat.OnDamageTaken += Hurt;
        }

        void OnDisable()
        {
            if (combat == null) return;
            combat.OnDodge -= Dodge;
            combat.OnParrySuccess -= Parry;
            combat.OnDamageTaken -= Hurt;
        }

        void Dodge() { AudioManager.Play(Sfx.Dodge, transform.position); }
        void Parry() { AudioManager.Play(Sfx.ParrySuccess, transform.position); }
        void Hurt(int dmg) { if (dmg > 0) AudioManager.Play(Sfx.PlayerHurt, transform.position); }

        void Update()
        {
            if (Time.timeScale <= 0f) { last = transform.position; return; }
            Vector3 p = transform.position;
            Vector2 flat = GameInput.ScreenToFlat(p - last);
            last = p;
            float d = flat.magnitude;
            if (d > 0.5f) { travelled = 0f; return; }          // teleport / blink, bukan langkah
            if (d < 0.0005f) { travelled = stepDistance * 0.6f; return; }
            travelled += d;
            if (travelled >= stepDistance)
            {
                travelled = 0f;
                AudioManager.Play(Sfx.Footstep, p, 0.8f);
            }
        }
    }
}
