using System;
using System.Collections;
using System.Collections.Generic;
using CrownCatacombs.Gameplay;
using CrownCatacombs.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using CrownCatacombs.Audio;

namespace CrownCatacombs.Cards
{
    // Layar kartu yang menghentikan game:
    //  - ShowPick  : pilih 1 dari 3 kartu skill (awal game, setelah Stage 1, setelah Stage 2). Tidak ada reroll.
    //  - ShowChest : kartu pasif dari chest. Ambil / Reroll (1x) / Buang. Kalau slot pasif penuh, pilih yang diganti.
    // Kanvas dibuat lewat kode saat dibutuhkan, jadi tidak perlu prefab.
    public class CardChoiceUI : MonoBehaviour
    {
        public static bool IsOpen => instance != null;
        static CardChoiceUI instance;

        public struct Rolled { public SkillData card; public int tier; }

        // Ukuran kartu dihitung supaya setiap texel gambar kartu (160x240) jatuh tepat di 1, 2, 3, ... piksel layar.
        // Kalau tidak bulat (misalnya 1.4 piksel), huruf piksel jadi tebal-tipis tidak rata dan terlihat "burik".
        float CardScale = 4f;       // unit UI per piksel kartu (80x120)
        float SmallScale = 3f;      // kartu kecil saat memilih slot pasif yang diganti

        void ComputePixelScale()
        {
            float sw = Mathf.Max(1, Screen.width), sh = Mathf.Max(1, Screen.height);
            // sama dengan CanvasScaler: ScaleWithScreenSize, referensi 1920x1080, match 0.5
            float canvasScale = Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(sw / 1920f, 2f), Mathf.Log(sh / 1080f, 2f), 0.5f));
            float texelPx = 2f * canvasScale;                         // piksel layar per texel pada ukuran ideal
            int n = Mathf.Max(1, Mathf.FloorToInt(texelPx + 0.25f));  // dibulatkan ke bawah (sedikit toleransi)
            // texel = setengah piksel kartu, jadi 1 piksel kartu = 2n piksel layar = 2n / canvasScale unit UI
            CardScale = Mathf.Min(2f * n / canvasScale, 4.6f);
            int m = Mathf.Max(1, n - 1);
            SmallScale = n > 1 ? 2f * m / canvasScale : CardScale;
        }
        Font font, titleFont;
        RectTransform root, cardRow, buttonRow, extraRow;
        Text titleText, subText, infoText;
        float prevTimeScale = 1f;
        static Sprite box;

        // ---------- API ----------

        public static void ShowPick(List<SkillData> options, string title, string subtitle, Action<SkillData> onPicked)
        {
            var ui = Open(title, subtitle);
            ui.StartCoroutine(ui.PickRoutine(options, onPicked));
        }

        public static void ShowChest(Func<Rolled> roll, SkillBook book, Action onDone)
        {
            var ui = Open("Peti Harta", "Kartu pasif ditemukan");
            ui.StartCoroutine(ui.ChestRoutine(roll, book, onDone));
        }

        // ---------- buka / tutup ----------

        static CardChoiceUI Open(string title, string subtitle)
        {
            if (instance != null) Destroy(instance.gameObject);
            UIPanelManager.EnsureEventSystem();
            var go = new GameObject("CardChoiceUI");
            var ui = go.AddComponent<CardChoiceUI>();
            instance = ui;
            ui.Build(title, subtitle);
            ui.prevTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            AudioManager.Play(Sfx.CardDeal);
            Time.timeScale = 0f;
            UIPanelManager.ModalOpen = true;
            return ui;
        }

        void Close()
        {
            Time.timeScale = prevTimeScale;
            UIPanelManager.ModalOpen = false;
            if (instance == this) instance = null;
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
                UIPanelManager.ModalOpen = false;
                Time.timeScale = prevTimeScale;
            }
        }

        // ---------- susunan layar ----------

        void Build(string title, string subtitle)
        {
            var db = CardDatabase.Load();
            font = db != null && db.uiFont != null ? db.uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            titleFont = db != null && db.titleFont != null ? db.titleFont : font;
            if (box == null) box = MakeBox();

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 400;          // di atas HUD, di bawah layar hitam SceneFlow
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            canvas.pixelPerfect = true;          // posisi gambar dibulatkan ke piksel layar
            ComputePixelScale();

            root = Rect("Root", transform);
            Stretch(root);
            var dim = root.gameObject.AddComponent<Image>();
            dim.color = new Color(0.02f, 0.015f, 0.03f, 0.82f);

            titleText = Label(root, "Title", title, titleFont, 68, new Color(0.95f, 0.85f, 0.6f), new Vector2(0f, 460f), new Vector2(1400f, 90f));
            subText = Label(root, "Subtitle", subtitle, font, 24, new Color(0.85f, 0.8f, 0.7f), new Vector2(0f, 398f), new Vector2(1400f, 44f));

            cardRow = Rect("Cards", root);
            cardRow.anchoredPosition = new Vector2(0f, 30f);
            cardRow.sizeDelta = new Vector2(1700f, CardFace.H * CardScale);

            infoText = Label(root, "Info", "", font, 22, new Color(0.9f, 0.85f, 0.75f), new Vector2(0f, -275f), new Vector2(1500f, 44f));

            buttonRow = Rect("Buttons", root);
            buttonRow.anchoredPosition = new Vector2(0f, -360f);
            buttonRow.sizeDelta = new Vector2(1200f, 70f);

            extraRow = Rect("Extra", root);
            extraRow.anchoredPosition = new Vector2(0f, -40f);
            extraRow.sizeDelta = new Vector2(1600f, 400f);
        }

        // ---------- pilih 1 dari 3 ----------

        IEnumerator PickRoutine(List<SkillData> options, Action<SkillData> onPicked)
        {
            float spacing = CardFace.W * CardScale + 60f;
            var faces = new List<CardFace>();
            SkillData chosen = null;
            for (int i = 0; i < options.Count; i++)
            {
                var f = CardFace.Create(cardRow, options[i], 1, CardScale);
                f.Root.anchoredPosition = new Vector2((i - (options.Count - 1) / 2f) * spacing, 0f);
                f.ShowBack(true);
                var card = options[i];
                AddHover(f.gameObject, () => { if (chosen == null) { chosen = card; AudioManager.Play(Sfx.CardPick); } });
                faces.Add(f);
            }
            infoText.text = "";

            // masuk dari bawah lalu dibalik satu per satu
            yield return SlideIn(faces);
            AudioManager.Play(Sfx.CardFan);
            for (int i = 0; i < faces.Count; i++)
            {
                StartCoroutine(Flip(faces[i]));
                yield return new WaitForSecondsRealtime(0.18f);
            }
            yield return new WaitForSecondsRealtime(0.3f);
            infoText.text = "Klik kartu untuk memilih";

            chosen = null;
            while (chosen == null) yield return null;

            infoText.text = "";
            foreach (var f in faces)
                if (f.Card != chosen) StartCoroutine(Fade(f.gameObject, 0.25f));
            var picked = faces.Find(f => f.Card == chosen);
            yield return Pulse(picked.Root);
            yield return new WaitForSecondsRealtime(0.35f);
            Close();
            onPicked?.Invoke(chosen);
        }

        // ---------- chest ----------

        IEnumerator ChestRoutine(Func<Rolled> roll, SkillBook book, Action onDone)
        {
            bool rerollUsed = false;
            Rolled current = roll();
            CardFace face = null;

            while (true)
            {
                if (face != null) Destroy(face.gameObject);
                ClearChildren(buttonRow); ClearChildren(extraRow);
                face = CardFace.Create(cardRow, current.card, current.tier, CardScale);
                face.ShowBack(true);
                yield return SlideIn(new List<CardFace> { face });
                yield return Flip(face);

                // keadaan kartu ini terhadap slot pasif
                int ownedSlot = RunState.PassiveSlotOf(current.card);
                int ownedTier = ownedSlot >= 0 ? RunState.GetPassive(ownedSlot).tier : 0;
                bool upgrade = ownedSlot >= 0 && current.tier > ownedTier;
                bool useless = ownedSlot >= 0 && !upgrade;
                int free = RunState.FreePassiveSlot();

                if (upgrade) infoText.text = $"Kamu punya {current.card.displayName} {CardDatabase.Roman(ownedTier)}: ambil untuk naik ke tingkat {CardDatabase.Roman(current.tier)}";
                else if (useless) infoText.text = $"Kamu sudah punya {current.card.displayName} {CardDatabase.Roman(ownedTier)} (tingkat sama atau lebih tinggi)";
                else if (free < 0) infoText.text = "Slot pasif penuh: ambil berarti mengganti salah satu kartu";
                else infoText.text = $"Slot pasif kosong: {SkillBook.PassiveSlotCount - RunState.FreePassiveSlotCount()} / {SkillBook.PassiveSlotCount} terisi";

                int choice = -1;   // 0 ambil, 1 reroll, 2 buang
                var take = MakeButton(buttonRow, upgrade ? "Naikkan" : "Ambil", () => { choice = 0; AudioManager.Play(upgrade ? Sfx.PassiveUpgrade : Sfx.CardPick); }, !useless);
                var re = MakeButton(buttonRow, rerollUsed ? "Reroll (habis)" : "Reroll (1x)", () => { choice = 1; AudioManager.Play(Sfx.Reroll); }, !rerollUsed);
                var drop = MakeButton(buttonRow, "Buang", () => { choice = 2; AudioManager.Play(Sfx.Discard); }, true);
                LayoutRow(buttonRow, new[] { take, re, drop }, 260f, 30f);

                while (choice < 0) yield return null;

                if (choice == 1)
                {
                    rerollUsed = true;
                    yield return Fade(face.gameObject, 0.2f);
                    current = roll();
                    continue;
                }
                if (choice == 2) { yield return Fade(face.gameObject, 0.25f); break; }

                // ambil
                if (upgrade) { RunState.SetPassive(ownedSlot, current.card, current.tier, book); yield return Pulse(face.Root); break; }
                if (free >= 0) { RunState.SetPassive(free, current.card, current.tier, book); yield return Pulse(face.Root); break; }

                // slot penuh: pilih yang diganti
                int replace = -2;   // -2 menunggu, -1 batal
                yield return ReplacePicker(face, r => replace = r);
                while (replace == -2) yield return null;
                if (replace == -1) { cardRow.gameObject.SetActive(true); continue; }   // kembali ke pilihan awal
                AudioManager.Play(Sfx.CardReplace);
                RunState.SetPassive(replace, current.card, current.tier, book);
                cardRow.gameObject.SetActive(true);
                ClearChildren(extraRow);
                yield return Pulse(face.Root);
                break;
            }

            yield return new WaitForSecondsRealtime(0.25f);
            Close();
            onDone?.Invoke();
        }

        IEnumerator ReplacePicker(CardFace incoming, Action<int> onPick)
        {
            ClearChildren(buttonRow);
            cardRow.gameObject.SetActive(false);
            infoText.text = $"Pilih kartu pasif yang diganti dengan {incoming.Card.displayName} {CardDatabase.Roman(incoming.Tier)}";
            float small = SmallScale;
            float spacing = CardFace.W * small + 50f;
            var list = new List<CardFace>();
            for (int i = 0; i < SkillBook.PassiveSlotCount; i++)
            {
                var p = RunState.GetPassive(i);
                var f = CardFace.Create(extraRow, p.card, p.tier, small);
                f.Root.anchoredPosition = new Vector2((i - 1) * spacing, 20f);
                int idx = i;
                AddHover(f.gameObject, () => { AudioManager.Play(Sfx.CardPick); onPick(idx); });
                list.Add(f);
            }
            var cancel = MakeButton(buttonRow, "Batal", () => { AudioManager.Play(Sfx.UiBack); onPick(-1); }, true);
            LayoutRow(buttonRow, new[] { cancel }, 260f, 0f);
            yield return SlideIn(list);
        }

        // ---------- animasi (waktu tidak terpengaruh pause) ----------

        IEnumerator SlideIn(List<CardFace> faces)
        {
            var groups = new List<CanvasGroup>();
            var starts = new List<Vector2>();
            foreach (var f in faces)
            {
                var g = Group(f.gameObject);
                g.alpha = 0f; groups.Add(g); starts.Add(f.Root.anchoredPosition);
            }
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.35f)
            {
                float e = 1f - Mathf.Pow(1f - t, 3f);
                for (int i = 0; i < faces.Count; i++)
                {
                    if (faces[i] == null) continue;
                    groups[i].alpha = e;
                    faces[i].Root.anchoredPosition = starts[i] + new Vector2(0f, -120f * (1f - e));
                }
                yield return null;
            }
            for (int i = 0; i < faces.Count; i++)
                if (faces[i] != null) { groups[i].alpha = 1f; faces[i].Root.anchoredPosition = starts[i]; }
        }

        IEnumerator Flip(CardFace f)
        {
            AudioManager.Play(Sfx.CardFlip);
            const float half = 0.16f;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / half)
            {
                if (f == null) yield break;
                f.Root.localScale = new Vector3(Mathf.Lerp(1f, 0f, t), 1f + 0.06f * t, 1f);
                yield return null;
            }
            f.ShowBack(false);
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / half)
            {
                if (f == null) yield break;
                f.Root.localScale = new Vector3(Mathf.Lerp(0f, 1f, t), 1.06f - 0.06f * t, 1f);
                yield return null;
            }
            f.Root.localScale = Vector3.one;
        }

        IEnumerator Pulse(RectTransform r)
        {
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.3f)
            {
                if (r == null) yield break;
                r.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(t * Mathf.PI));
                yield return null;
            }
            if (r != null) r.localScale = Vector3.one;
        }

        IEnumerator Fade(GameObject go, float time)
        {
            var g = Group(go);
            g.blocksRaycasts = false;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / time)
            {
                if (go == null) yield break;
                g.alpha = 1f - t;
                yield return null;
            }
            if (go != null) Destroy(go);
        }

        // ---------- bantuan UI ----------

        static CanvasGroup Group(GameObject go)
        {
            var g = go.GetComponent<CanvasGroup>();
            return g != null ? g : go.AddComponent<CanvasGroup>();
        }

        static void AddHover(GameObject go, Action onClick)
        {
            var h = go.AddComponent<CardHover>();
            h.onClick = onClick;
        }

        RectTransform MakeButton(RectTransform parent, string text, Action onClick, bool interactable)
        {
            var r = Rect(text, parent);
            r.sizeDelta = new Vector2(240f, 62f);
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = box; img.type = Image.Type.Sliced;
            img.color = interactable ? new Color(0.24f, 0.19f, 0.16f) : new Color(0.14f, 0.13f, 0.14f);
            var b = r.gameObject.AddComponent<Button>();
            b.targetGraphic = img; b.interactable = interactable;
            var colors = b.colors;
            colors.highlightedColor = new Color(1.35f, 1.25f, 1.1f); colors.pressedColor = new Color(0.8f, 0.75f, 0.7f);
            colors.disabledColor = Color.white; colors.fadeDuration = 0.05f;
            b.colors = colors;
            b.onClick.AddListener(() => onClick());
            var t = Label(r, "Text", text, font, 20, interactable ? new Color(0.95f, 0.88f, 0.72f) : new Color(0.5f, 0.47f, 0.45f), Vector2.zero, r.sizeDelta);
            return r;
        }

        static void LayoutRow(RectTransform parent, RectTransform[] items, float width, float gap)
        {
            float total = items.Length * width + (items.Length - 1) * gap;
            for (int i = 0; i < items.Length; i++)
                items[i].anchoredPosition = new Vector2(-total / 2f + width / 2f + i * (width + gap), 0f);
        }

        Text Label(RectTransform parent, string name, string text, Font f, int size, Color color, Vector2 pos, Vector2 sizeDelta)
        {
            var r = Rect(name, parent);
            r.anchoredPosition = pos; r.sizeDelta = sizeDelta;
            var t = r.gameObject.AddComponent<Text>();
            t.text = text; t.font = f; t.fontSize = size; t.color = color; t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.raycastTarget = false;
            var o = r.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0, 0, 0, 0.8f); o.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        }

        static void ClearChildren(RectTransform r)
        {
            for (int i = r.childCount - 1; i >= 0; i--) Destroy(r.GetChild(i).gameObject);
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
                    tex.SetPixel(x, y, corner ? new Color(1, 1, 1, 0) : edge ? new Color(0.85f, 0.7f, 0.42f) : Color.white);
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 16f, 0, SpriteMeshType.FullRect, new Vector4(3, 3, 3, 3));
        }
    }

    // Kartu yang bisa diklik: sedikit terangkat saat kursor di atasnya.
    // (Tidak diperbesar, supaya piksel kartu tetap pas dengan piksel layar.)
    public class CardHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public Action onClick;
        bool over;
        RectTransform face;
        Image faceImage;
        float lift;

        public void OnPointerEnter(PointerEventData e) { over = true; AudioManager.Play(Sfx.UiHover); }
        public void OnPointerExit(PointerEventData e) { over = false; }
        public void OnPointerClick(PointerEventData e) { onClick?.Invoke(); }

        void Update()
        {
            if (face == null)
            {
                var t = transform.Find("Face");
                if (t == null) return;
                face = (RectTransform)t;
                faceImage = t.GetComponent<Image>();
            }
            lift = Mathf.MoveTowards(lift, over ? 14f : 0f, Time.unscaledDeltaTime * 120f);
            face.anchoredPosition = new Vector2(0f, Mathf.Round(lift));
            if (faceImage != null) faceImage.color = over ? new Color(1f, 1f, 0.92f) : Color.white;
        }
    }
}
