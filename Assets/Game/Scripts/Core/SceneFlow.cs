using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrownCatacombs.Core
{
    // Layar transisi antar scene: memudar hitam, menampilkan judul stage, lalu memudar masuk.
    // Hidup terus antar scene (DontDestroyOnLoad). Dibuat otomatis saat pertama kali dibutuhkan.
    public class SceneFlow : MonoBehaviour
    {
        public static SceneFlow Instance { get; private set; }

        public float fadeTime = 0.6f;
        public float titleTime = 2f;

        public bool IsTransitioning { get; private set; }

        Canvas canvas;
        CanvasGroup group;
        Text title;
        Text subtitle;

        public static SceneFlow Ensure(Font font = null)
        {
            if (Instance == null)
            {
                var go = new GameObject("SceneFlow");
                Instance = go.AddComponent<SceneFlow>();
                Instance.Build(font);
            }
            else if (font != null) Instance.SetFont(font);
            return Instance;
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Build(Font font)
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;                       // di atas HUD dan panel
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;

            var bg = new GameObject("Black", typeof(RectTransform)).GetComponent<RectTransform>();
            bg.SetParent(transform, false);
            bg.anchorMin = Vector2.zero; bg.anchorMax = Vector2.one; bg.offsetMin = bg.offsetMax = Vector2.zero;
            bg.gameObject.AddComponent<Image>().color = Color.black;

            title = MakeText("Title", 110, new Vector2(0f, 30f), new Color32(230, 220, 192, 255));
            subtitle = MakeText("Subtitle", 44, new Vector2(0f, -70f), new Color32(184, 174, 159, 255));
            SetFont(font);
        }

        Text MakeText(string name, int size, Vector2 pos, Color col)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(transform, false);
            rt.sizeDelta = new Vector2(1600f, 160f);
            rt.anchoredPosition = pos;
            var t = rt.gameObject.AddComponent<Text>();
            t.alignment = TextAnchor.MiddleCenter;
            t.fontSize = size;
            t.color = col;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var o = rt.gameObject.AddComponent<Outline>();
            o.effectColor = new Color32(13, 11, 16, 255);
            o.effectDistance = new Vector2(3f, -3f);
            return t;
        }

        void SetFont(Font font)
        {
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (title != null) title.font = font;
            if (subtitle != null) subtitle.font = font;
        }

        void SetText(string main, string sub)
        {
            title.text = main ?? "";
            subtitle.text = sub ?? "";
            title.enabled = !string.IsNullOrEmpty(main);
            subtitle.enabled = !string.IsNullOrEmpty(sub);
        }

        // ---------- API ----------

        // Pindah scene: hitam -> muat scene -> (judul) -> terang. Waktu game dihentikan selama layar hitam.
        public void LoadScene(string sceneName, string titleText = null, string subText = null)
        {
            if (IsTransitioning) return;
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError("Scene '" + sceneName + "' tidak ada di Build Profiles > Scene List.");
                return;
            }
            StartCoroutine(LoadRoutine(sceneName, titleText, subText));
        }

        // Dipakai saat stage dibuka langsung dari Editor: mulai dari hitam, tampilkan judul, lalu terang.
        public void Intro(string titleText, string subText)
        {
            if (IsTransitioning) return;
            StartCoroutine(IntroRoutine(titleText, subText));
        }

        // Layar hitam sebentar (misalnya saat pemain mati dan stage diulang). 'during' dipanggil saat layar hitam penuh.
        public void BlackoutThen(System.Action during, string titleText = null)
        {
            if (IsTransitioning) return;
            StartCoroutine(BlackoutRoutine(during, titleText));
        }

        IEnumerator LoadRoutine(string sceneName, string t, string s)
        {
            IsTransitioning = true;
            SetText(null, null);
            yield return Fade(group.alpha, 1f);
            Time.timeScale = 0f;
            var op = SceneManager.LoadSceneAsync(sceneName);
            while (!op.isDone) yield return null;
            yield return null;                                   // beri satu frame untuk Start() di scene baru
            if (!string.IsNullOrEmpty(t)) yield return ShowTitle(t, s);
            Time.timeScale = 1f;
            yield return Fade(1f, 0f);
            IsTransitioning = false;
        }

        IEnumerator IntroRoutine(string t, string s)
        {
            IsTransitioning = true;
            group.alpha = 1f; group.blocksRaycasts = true;
            Time.timeScale = 0f;
            yield return ShowTitle(t, s);
            Time.timeScale = 1f;
            yield return Fade(1f, 0f);
            IsTransitioning = false;
        }

        IEnumerator BlackoutRoutine(System.Action during, string t)
        {
            IsTransitioning = true;
            SetText(null, null);
            yield return Fade(group.alpha, 1f);
            if (during != null) during();
            if (!string.IsNullOrEmpty(t)) { SetText(t, null); yield return Wait(1f); SetText(null, null); }
            else yield return Wait(0.3f);
            yield return Fade(1f, 0f);
            IsTransitioning = false;
        }

        IEnumerator ShowTitle(string t, string s)
        {
            SetText(t, s);
            float a0 = 0f;
            for (float x = 0f; x < 0.4f; x += Time.unscaledDeltaTime) { SetTextAlpha(Mathf.Lerp(a0, 1f, x / 0.4f)); yield return null; }
            SetTextAlpha(1f);
            yield return Wait(titleTime);
            for (float x = 0f; x < 0.4f; x += Time.unscaledDeltaTime) { SetTextAlpha(1f - x / 0.4f); yield return null; }
            SetText(null, null);
            SetTextAlpha(1f);
        }

        void SetTextAlpha(float a)
        {
            var c = title.color; c.a = a; title.color = c;
            c = subtitle.color; c.a = a; subtitle.color = c;
        }

        IEnumerator Fade(float from, float to)
        {
            group.blocksRaycasts = true;
            for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
            {
                group.alpha = Mathf.Lerp(from, to, t / fadeTime);
                yield return null;
            }
            group.alpha = to;
            group.blocksRaycasts = to > 0.5f;
        }

        static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
        }
    }
}
