using System.Collections;
using CrownCatacombs.Audio;
using CrownCatacombs.Cards;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CrownCatacombs.Story
{
    // Kotak dialog: potret, nama, teks yang muncul huruf demi huruf. Dibuat lewat kode, tidak perlu prefab.
    // Spasi / Enter / E / klik kiri = tampilkan semua teks, lalu lanjut. Tahan Spasi = lewati adegan.
    // Semua waktu memakai unscaledTime karena game dijeda selama dialog (lihat StoryDirector).
    public class DialogueBox : MonoBehaviour
    {
        const float CharsPerSecond = 48f;
        const float HoldToSkip = 1f;
        const float PortraitSize = 210f;

        static readonly Color AlaricColor = new Color(0.95f, 0.82f, 0.5f);
        static readonly Color DemonColor = new Color(0.85f, 0.55f, 0.95f);
        static readonly Color PrincessColor = new Color(1f, 0.72f, 0.8f);

        CanvasGroup group;
        RectTransform portraitFrame, textArea;
        RawImage portrait;
        Text nameText, mainText, subText, hintText;
        Image skipFill;
        DialoguePortraits portraits;

        float held;
        bool holdArmed;

        public static DialogueBox Create(Transform parent)
        {
            var go = new GameObject("DialogueBox");
            go.transform.SetParent(parent, false);
            var box = go.AddComponent<DialogueBox>();
            box.Build();
            return box;
        }

        // inputDelay: tombol diabaikan sebentar di awal, supaya klik menyerang tidak langsung melewati baris pertama.
        public IEnumerator Run(DialogueLine[] lines, float inputDelay)
        {
            held = 0f; holdArmed = false;
            SetSkip(0f);
            float ignoreUntil = Time.unscaledTime + inputDelay;

            for (int i = 0; i < lines.Length; i++)
            {
                Show(lines[i]);
                string main = MainOf(lines[i]);
                string sub = DialogueScript.Language == DialogueLanguage.Both ? lines[i].indonesian : "";
                float shown = 0f;
                bool next = false;
                while (!next)
                {
                    float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                    group.alpha = Mathf.MoveTowards(group.alpha, 1f, dt * 6f);

                    bool done = shown >= main.Length;
                    if (!done)
                    {
                        shown += CharsPerSecond * dt;
                        Reveal(main, sub, shown / Mathf.Max(1, main.Length));
                    }
                    hintText.enabled = done;

                    if (Time.unscaledTime >= ignoreUntil)
                    {
                        if (SkipHeldLongEnough(dt)) { yield return Hide(); yield break; }
                        if (AdvancePressed())
                        {
                            if (done) next = true;
                            else { shown = main.Length; Reveal(main, sub, 1f); }
                        }
                    }
                    yield return null;
                }
                AudioManager.Play(Sfx.UiClick);
            }
            yield return Hide();
        }

        IEnumerator Hide()
        {
            while (group.alpha > 0f)
            {
                group.alpha = Mathf.MoveTowards(group.alpha, 0f, Mathf.Min(Time.unscaledDeltaTime, 0.1f) * 8f);
                yield return null;
            }
        }

        // ---------- isi ----------

        static string MainOf(DialogueLine line)
        {
            return DialogueScript.Language == DialogueLanguage.Indonesian ? line.indonesian : line.english;
        }

        void Show(DialogueLine line)
        {
            bool alaric = line.face <= Face.AlaricSurprised;
            nameText.text = DialogueScript.SpeakerName(line.face);
            nameText.color = alaric ? AlaricColor : line.face == Face.Princess ? PrincessColor : DemonColor;
            nameText.alignment = alaric ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
            Reveal(MainOf(line), "", 0f);

            Rect crop = new Rect(0f, 0f, 1f, 1f);
            Sprite sp = portraits != null ? portraits.Get(line.face, out crop) : null;
            bool has = sp != null;
            portraitFrame.gameObject.SetActive(has);
            if (has)
            {
                Rect r = sp.rect;
                float w = sp.texture.width, h = sp.texture.height;
                portrait.texture = sp.texture;
                portrait.uvRect = new Rect((r.x + crop.x * r.width) / w, (r.y + crop.y * r.height) / h,
                                           crop.width * r.width / w, crop.height * r.height / h);
                portrait.color = line.face == Face.DemonVoice ? new Color(0.09f, 0.04f, 0.13f) : Color.white;
            }

            // Alaric di kiri, lawan bicaranya di kanan.
            float side = alaric ? 0f : 1f;
            portraitFrame.anchorMin = portraitFrame.anchorMax = new Vector2(side, 0.5f);
            portraitFrame.anchoredPosition = new Vector2(alaric ? 135f : -135f, 0f);
            float near = has ? 265f : 45f;
            textArea.offsetMin = new Vector2(alaric ? near : 45f, 22f);
            textArea.offsetMax = new Vector2(alaric ? -45f : -near, -20f);
        }

        // Huruf yang belum muncul tetap ada tapi transparan, jadi kata tidak melompat ke baris baru di tengah ketikan.
        void Reveal(string main, string sub, float progress)
        {
            mainText.text = Partial(main, progress);
            subText.text = Partial(sub, progress);
        }

        static string Partial(string s, float progress)
        {
            int n = Mathf.Clamp(Mathf.FloorToInt(s.Length * progress), 0, s.Length);
            return n >= s.Length ? s : s.Substring(0, n) + "<color=#00000000>" + s.Substring(n) + "</color>";
        }

        // ---------- input ----------

        bool SkipHeldLongEnough(float dt)
        {
            if (SpacePressed()) holdArmed = true;
            if (!SpaceHeld()) holdArmed = false;
            held = holdArmed ? held + dt : 0f;
            SetSkip(held > 0.25f ? held / HoldToSkip : 0f);
            return held >= HoldToSkip;
        }

        void SetSkip(float v) { skipFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(v), 1f); }

#if ENABLE_INPUT_SYSTEM
        static bool SpacePressed() { return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame; }
        static bool SpaceHeld() { return Keyboard.current != null && Keyboard.current.spaceKey.isPressed; }
        static bool AdvancePressed()
        {
            var k = Keyboard.current;
            if (k != null && (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.eKey.wasPressedThisFrame)) return true;
            return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        }
#else
        static bool SpacePressed() { return Input.GetKeyDown(KeyCode.Space); }
        static bool SpaceHeld() { return Input.GetKey(KeyCode.Space); }
        static bool AdvancePressed()
        {
            return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.E) || Input.GetMouseButtonDown(0);
        }
#endif

        // ---------- susunan ----------

        void Build()
        {
            portraits = Resources.Load<DialoguePortraits>(DialoguePortraits.ResourceName);
            if (portraits == null) Debug.LogWarning("DialogueBox: aset DialoguePortraits tidak ditemukan di folder Resources, dialog tampil tanpa potret.");
            var db = CardDatabase.Load();
            var body = db != null && db.uiFont != null ? db.uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var title = db != null && db.titleFont != null ? db.titleFont : body;

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 420;                        // di atas HUD, bar boss, dan kartu; di bawah SceneFlow (1000)
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;

            var dim = Child("Dim", transform);
            Stretch(dim, 0f);
            Paint(dim, new Color(0.02f, 0.015f, 0.03f, 0.35f));

            var border = Child("Panel", transform);
            border.anchorMin = border.anchorMax = border.pivot = new Vector2(0.5f, 0f);
            border.anchoredPosition = new Vector2(0f, 48f);
            border.sizeDelta = new Vector2(1500f, 270f);
            Paint(border, new Color(0.6f, 0.46f, 0.24f));
            var panel = Child("Background", border);
            Stretch(panel, 4f);
            Paint(panel, new Color(0.07f, 0.05f, 0.09f));

            portraitFrame = Child("Portrait", panel);
            portraitFrame.sizeDelta = new Vector2(PortraitSize + 8f, PortraitSize + 8f);
            Paint(portraitFrame, new Color(0.6f, 0.46f, 0.24f));
            var back = Child("Back", portraitFrame);
            Stretch(back, 4f);
            Paint(back, new Color(0.16f, 0.11f, 0.2f));
            var pic = Child("Image", back);
            Stretch(pic, 0f);
            portrait = pic.gameObject.AddComponent<RawImage>();
            portrait.raycastTarget = false;

            textArea = Child("Text", panel);
            textArea.anchorMin = Vector2.zero; textArea.anchorMax = Vector2.one;
            nameText = Label(textArea, "Name", title, 44, Color.white, 0f, 50f);
            mainText = Label(textArea, "Line", body, DialogueScript.Language == DialogueLanguage.Both ? 34 : 40, new Color(0.95f, 0.92f, 0.86f), 58f, 84f);
            subText = Label(textArea, "Translation", body, 25, new Color(0.72f, 0.68f, 0.62f), 144f, 62f);
            subText.fontStyle = FontStyle.Italic;
            hintText = Label(textArea, "Hint", body, 19, new Color(0.62f, 0.56f, 0.48f), 206f, 24f);
            hintText.text = DialogueScript.Language == DialogueLanguage.English
                ? "Space / click: continue     Hold Space: skip"
                : "Spasi / klik: lanjut     Tahan Spasi: lewati";
            hintText.alignment = TextAnchor.MiddleRight;
            hintText.enabled = false;

            var bar = Child("SkipBar", panel);
            bar.anchorMin = Vector2.zero; bar.anchorMax = new Vector2(1f, 0f);
            bar.pivot = new Vector2(0.5f, 0f);
            bar.offsetMin = Vector2.zero; bar.offsetMax = new Vector2(0f, 5f);
            var fill = Child("Fill", bar);
            Stretch(fill, 0f);
            skipFill = Paint(fill, new Color(0.79f, 0.59f, 0.25f));
            SetSkip(0f);
        }

        static RectTransform Child(string name, Transform parent)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            return rt;
        }

        static void Stretch(RectTransform rt, float inset)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
        }

        static Image Paint(RectTransform rt, Color c)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.color = c; img.raycastTarget = false;
            return img;
        }

        // top = jarak dari atas area teks.
        static Text Label(RectTransform parent, string name, Font font, int size, Color c, float top, float height)
        {
            var rt = Child(name, parent);
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(0f, -top - height); rt.offsetMax = new Vector2(0f, -top);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.color = c;
            t.alignment = TextAnchor.UpperLeft;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.raycastTarget = false;
            return t;
        }
    }
}
