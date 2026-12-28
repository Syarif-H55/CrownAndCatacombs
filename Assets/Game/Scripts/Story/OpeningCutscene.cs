using System.Collections;
using CrownCatacombs.Core;
using CrownCatacombs.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CrownCatacombs.Story
{
    // Adegan pembuka: New Game -> video opening -> transisi judul "Stage 1" -> Stage 1.
    // Pasang lewat Tools > Story > Pasang Opening. Semua tampilan dibuat otomatis saat scene dibuka.
    // - Transisi ke Stage 1 memakai SceneFlow, sama seperti perpindahan Stage 1 ke Stage 2.
    // - Tahan Spasi untuk melewati. Petunjuknya muncul saat pemain menekan tombol apa pun.
    // - Volume mengikuti slider Music dan Master di panel Options.
    // - Kalau video gagal diputar atau macet, game tetap lanjut ke Stage 1.
    public class OpeningCutscene : MonoBehaviour
    {
        [Header("Video")]
        public VideoClip clip;

        [Header("Setelah opening")]
        public string nextScene = "Stage1";
        public string nextLabel = "Stage 1";
        public string nextName = "Ancient Temple";
        public string menuScene = "MainMenu";

        [Header("Tampilan")]
        public Font titleFont;                   // font judul stage, sama dengan StageFlow
        public string skipHint = "Hold Space to skip";

        [Header("Lewati")]
        public float holdToSkip = 1f;
        public float hintTime = 3f;

        [Header("Pengaman")]
        [Tooltip("Kalau video tidak bergerak selama ini (detik), langsung lanjut ke stage.")]
        public float stuckTimeout = 8f;

        VideoPlayer player;
        AudioSource source;
        RenderTexture texture;
        RawImage screen;
        CanvasGroup hintGroup;
        Image hintFill;

        float held, hintTimer, stuckTimer, volumeScale = 1f;
        long lastFrame = -1;
        bool leaving;

        void Awake()
        {
            Time.timeScale = 1f;                 // jaga-jaga kalau scene sebelumnya meninggalkan game dalam keadaan pause
            BuildScreen();
            BuildPlayer();
        }

        void Start()
        {
            if (clip == null)
            {
                Debug.LogError("OpeningCutscene: Video Clip kosong. Jalankan Tools > Story > Pasang Opening.");
                Leave();
                return;
            }
            player.Prepare();
        }

        void OnDestroy()
        {
            if (player != null)
            {
                player.prepareCompleted -= OnPrepared;
                player.loopPointReached -= OnFinished;
                player.errorReceived -= OnError;
                player.targetTexture = null;
            }
            if (texture != null) { texture.Release(); Destroy(texture); }
        }

        void Update()
        {
            source.volume = GameSettings.MusicVolume * volumeScale;
            if (leaving) return;

            // Dibatasi supaya jeda panjang (misalnya jendela game sempat ditinggal) tidak dihitung sebagai macet.
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);

            if (player.frame > 0) screen.enabled = true;       // baru ditampilkan setelah ada gambar
            if (player.frame != lastFrame) { lastFrame = player.frame; stuckTimer = 0f; }
            else stuckTimer += dt;
            if (stuckTimer > stuckTimeout)
            {
                Debug.LogWarning("OpeningCutscene: video tidak berjalan, opening dilewati.");
                Leave();
                return;
            }

            UpdateSkip(dt);
        }

        // ---------- Lewati ----------

        void UpdateSkip(float dt)
        {
            if (AnyPressed()) hintTimer = hintTime;
            else hintTimer -= dt;

            held = SkipHeld() ? held + dt : 0f;
            if (held > 0f) hintTimer = Mathf.Max(hintTimer, 0.5f);

            hintGroup.alpha = Mathf.MoveTowards(hintGroup.alpha, hintTimer > 0f ? 1f : 0f, dt * 5f);
            hintFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(held / Mathf.Max(0.01f, holdToSkip)), 1f);
            if (held >= holdToSkip) Leave();
        }

        static bool SkipHeld()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.spaceKey.isPressed;
#else
            return Input.GetKey(KeyCode.Space);
#endif
        }

        static bool AnyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
                || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
#else
            return Input.anyKeyDown;
#endif
        }

        // ---------- Pindah ke stage ----------

        void OnPrepared(VideoPlayer p) { if (!leaving) p.Play(); }
        void OnFinished(VideoPlayer p) { Leave(); }

        void OnError(VideoPlayer p, string message)
        {
            Debug.LogError("OpeningCutscene: " + message);
            Leave();
        }

        void Leave()
        {
            if (leaving) return;
            leaving = true;
            StartCoroutine(LeaveRoutine());
        }

        IEnumerator LeaveRoutine()
        {
            hintGroup.alpha = 0f;
            var flow = SceneFlow.Ensure(titleFont);
            while (flow.IsTransitioning) yield return null;

            if (!Application.CanStreamedLevelBeLoaded(nextScene))
            {
                Debug.LogError("OpeningCutscene: scene '" + nextScene + "' tidak ada di File > Build Profiles > Scene List.");
                SceneManager.LoadScene(menuScene);
                yield break;
            }

            flow.LoadScene(nextScene, nextLabel, nextName);
            float start = volumeScale;
            for (float t = 0f; t < flow.fadeTime; t += Time.unscaledDeltaTime)
            {
                volumeScale = Mathf.Lerp(start, 0f, t / flow.fadeTime);
                yield return null;
            }
            volumeScale = 0f;
            player.Pause();
        }

        // ---------- Membangun tampilan ----------

        void BuildPlayer()
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = GameSettings.MusicVolume;

            // Render Texture + RawImage dipakai karena hasilnya sama di URP (2D Renderer) maupun Built-in.
            texture = new RenderTexture(1920, 1080, 0);
            texture.Create();
            screen.texture = texture;

            player = gameObject.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.isLooping = false;
            player.skipOnDrop = true;
            player.source = VideoSource.VideoClip;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.targetTexture = texture;
            player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            player.controlledAudioTrackCount = 1;
            player.clip = clip;
            player.EnableAudioTrack(0, true);
            player.SetTargetAudioSource(0, source);
            player.prepareCompleted += OnPrepared;
            player.loopPointReached += OnFinished;
            player.errorReceived += OnError;
        }

        void BuildScreen()
        {
            var canvasGO = new GameObject("OpeningCanvas", typeof(RectTransform));
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 0;                          // di bawah SceneFlow (1000)
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            var black = Stretch("Black", canvasGO.transform);
            black.gameObject.AddComponent<Image>().color = Color.black;

            var video = Stretch("Video", canvasGO.transform);
            screen = video.gameObject.AddComponent<RawImage>();
            screen.raycastTarget = false;
            screen.enabled = false;
            var fit = video.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectRatio = 16f / 9f;
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;

            var hint = new GameObject("SkipHint", typeof(RectTransform)).GetComponent<RectTransform>();
            hint.SetParent(canvasGO.transform, false);
            hint.anchorMin = hint.anchorMax = hint.pivot = new Vector2(1f, 1f);
            hint.anchoredPosition = new Vector2(-48f, -40f);
            hint.sizeDelta = new Vector2(460f, 60f);
            hintGroup = hint.gameObject.AddComponent<CanvasGroup>();
            hintGroup.alpha = 0f;
            hintGroup.blocksRaycasts = false;

            var label = Stretch("Label", hint).gameObject.AddComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 30;
            label.alignment = TextAnchor.UpperRight;
            label.color = new Color32(230, 220, 192, 255);
            label.text = skipHint;
            label.raycastTarget = false;

            var bar = new GameObject("Bar", typeof(RectTransform)).GetComponent<RectTransform>();
            bar.SetParent(hint, false);
            bar.anchorMin = Vector2.zero;
            bar.anchorMax = new Vector2(1f, 0f);
            bar.pivot = new Vector2(0.5f, 0f);
            bar.sizeDelta = new Vector2(0f, 6f);
            bar.gameObject.AddComponent<Image>().color = new Color32(255, 255, 255, 40);

            hintFill = Stretch("Fill", bar).gameObject.AddComponent<Image>();
            hintFill.color = new Color32(201, 151, 63, 255);
            hintFill.rectTransform.anchorMax = new Vector2(0f, 1f);
        }

        static RectTransform Stretch(string name, Transform parent)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }
    }
}
