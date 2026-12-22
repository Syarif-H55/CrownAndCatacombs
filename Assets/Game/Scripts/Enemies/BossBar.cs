using CrownCatacombs.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace CrownCatacombs.Enemies
{
    // Bar HP boss di atas layar + kotak dialog dengan potret di kiri bawah. Dibuat lewat kode, tidak perlu prefab.
    public class BossBar : MonoBehaviour
    {
        static BossBar instance;

        Image fill, fillLag;
        Text nameText;
        CanvasGroup barGroup, dialogGroup;
        Image portrait;
        Text speakerText, lineText;
        float target = 1f, lag = 1f, dialogUntil, hideAt = -1f;
        bool barVisible;
        static Sprite box;

        public static BossBar Show(string bossName)
        {
            var b = Ensure();
            b.nameText.text = bossName;
            b.barVisible = true;
            b.hideAt = -1f;
            b.target = b.lag = 1f;
            return b;
        }

        public static void Say(Sprite face, string speaker, string line, float seconds = 3.5f)
        {
            var b = Ensure();
            b.portrait.sprite = face;
            b.portrait.enabled = face != null;
            b.speakerText.text = speaker;
            b.lineText.text = line;
            b.dialogUntil = Time.unscaledTime + seconds;
        }

        public void Set(int current, int max)
        {
            target = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
        }

        public void Hide(float delay)
        {
            if (delay <= 0f) { barVisible = false; return; }
            hideAt = Time.unscaledTime + delay;
        }

        static BossBar Ensure()
        {
            if (instance != null) return instance;
            var go = new GameObject("BossUI");
            instance = go.AddComponent<BossBar>();
            instance.Build();
            return instance;
        }

        void OnDestroy() { if (instance == this) instance = null; }

        void Update()
        {
            if (hideAt > 0f && Time.unscaledTime >= hideAt) { barVisible = false; hideAt = -1f; }
            barGroup.alpha = Mathf.MoveTowards(barGroup.alpha, barVisible ? 1f : 0f, Time.unscaledDeltaTime * 3f);
            lag = Mathf.MoveTowards(lag, target, Time.unscaledDeltaTime * (lag > target ? 0.35f : 2f));
            fill.fillAmount = target;
            fillLag.fillAmount = Mathf.Max(lag, target);
            bool talking = Time.unscaledTime < dialogUntil;
            dialogGroup.alpha = Mathf.MoveTowards(dialogGroup.alpha, talking ? 1f : 0f, Time.unscaledDeltaTime * 4f);
            if (!barVisible && barGroup.alpha <= 0f && !talking && dialogGroup.alpha <= 0f) Destroy(gameObject);
        }

        // ---------- susunan ----------

        void Build()
        {
            var db = CardDatabase.Load();
            var body = db != null && db.uiFont != null ? db.uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var title = db != null && db.titleFont != null ? db.titleFont : body;
            if (box == null) box = MakeBox();

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 300;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // bar HP
            var bar = Rect("Bar", transform, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(900f, 90f));
            barGroup = bar.gameObject.AddComponent<CanvasGroup>();
            barGroup.alpha = 0f; barGroup.blocksRaycasts = false;
            nameText = Label(bar, title, 46, new Color(0.92f, 0.82f, 0.95f), new Vector2(0f, 22f), new Vector2(900f, 56f));
            var frame = Rect("Frame", bar, new Vector2(0.5f, 0.5f), new Vector2(0f, -24f), new Vector2(880f, 30f));
            var fi = frame.gameObject.AddComponent<Image>();
            fi.sprite = box; fi.type = Image.Type.Sliced; fi.color = new Color(0.08f, 0.05f, 0.1f, 0.95f);
            fillLag = Fill(frame, new Color(0.95f, 0.85f, 0.85f));
            fill = Fill(frame, new Color(0.62f, 0.12f, 0.55f));

            // dialog
            var dlg = Rect("Dialog", transform, new Vector2(0.5f, 0f), new Vector2(0f, 190f), new Vector2(1000f, 150f));
            dialogGroup = dlg.gameObject.AddComponent<CanvasGroup>();
            dialogGroup.alpha = 0f; dialogGroup.blocksRaycasts = false;
            var bg = dlg.gameObject.AddComponent<Image>();
            bg.sprite = box; bg.type = Image.Type.Sliced; bg.color = new Color(0.07f, 0.05f, 0.09f, 0.92f);
            var pr = Rect("Portrait", dlg, new Vector2(0f, 0.5f), new Vector2(76f, 0f), new Vector2(128f, 128f));
            portrait = pr.gameObject.AddComponent<Image>();
            portrait.preserveAspect = true;
            speakerText = Label(dlg, body, 22, new Color(0.85f, 0.55f, 0.95f), new Vector2(110f, 40f), new Vector2(760f, 34f));
            speakerText.alignment = TextAnchor.MiddleLeft;
            lineText = Label(dlg, body, 24, new Color(0.93f, 0.9f, 0.85f), new Vector2(110f, -14f), new Vector2(760f, 80f));
            lineText.alignment = TextAnchor.UpperLeft;
            lineText.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        Image Fill(RectTransform parent, Color c)
        {
            var r = Rect("Fill", parent, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(4f, 4f); r.offsetMax = new Vector2(-4f, -4f);
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = box; img.color = c;
            img.type = Image.Type.Filled; img.fillMethod = Image.FillMethod.Horizontal; img.fillOrigin = 0;
            return img;
        }

        static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = new Vector2(0.5f, anchor.y);
            r.anchoredPosition = pos; r.sizeDelta = size;
            return r;
        }

        static Text Label(RectTransform parent, Font f, int size, Color c, Vector2 pos, Vector2 sz)
        {
            var r = Rect("Text", parent, new Vector2(0.5f, 0.5f), pos, sz);
            r.pivot = new Vector2(0.5f, 0.5f);
            var t = r.gameObject.AddComponent<Text>();
            t.font = f; t.fontSize = size; t.color = c; t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var o = r.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.85f); o.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        static Sprite MakeBox()
        {
            const int S = 12;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    bool edge = x < 2 || y < 2 || x >= S - 2 || y >= S - 2;
                    bool corner = (x < 1 || x >= S - 1) && (y < 1 || y >= S - 1);
                    tex.SetPixel(x, y, corner ? new Color(1, 1, 1, 0) : edge ? new Color(0.75f, 0.6f, 0.85f) : Color.white);
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 16f, 0, SpriteMeshType.FullRect, new Vector4(3, 3, 3, 3));
        }
    }
}
