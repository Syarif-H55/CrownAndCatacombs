using CrownCatacombs.Cards;
using CrownCatacombs.Combat;
using CrownCatacombs.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace CrownCatacombs.UI
{
    // Tambahan hotbar untuk sistem kartu, dibuat saat game berjalan (tidak perlu build ulang prefab):
    // - kanan hotbar: 3 ikon kartu pasif dengan tingkat I / II / III
    // - kiri hotbar: 3 titik muatan dodge, titik yang sedang terisi ditampilkan setengah penuh
    // Hotbar juga dikecilkan otomatis bila prefab lama masih punya 4 slot.
    public class CardHudExtras : MonoBehaviour
    {
        const float PassiveW = 70f, PassiveH = 96f, PipSize = 30f;

        HotbarUI hotbar;
        SkillBook bound;
        PlayerCombat combat;
        Font font;

        Image[] passiveFrame = new Image[SkillBook.PassiveSlotCount];
        Image[] passiveArt = new Image[SkillBook.PassiveSlotCount];
        Text[] passiveTier = new Text[SkillBook.PassiveSlotCount];
        Text[] passiveName = new Text[SkillBook.PassiveSlotCount];
        Image[] pipBack, pipFill;
        static Sprite diamond, box;

        void Start()
        {
            hotbar = GetComponent<HotbarUI>();
            var dbf = CardDatabase.Load();
            font = dbf != null && dbf.uiFont != null ? dbf.uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (diamond == null) diamond = MakeDiamond();
            if (box == null) box = MakeBox();
            FitHotbar();
            BuildPassives();
            BuildPips();
            Refresh();
        }

        // Prefab lama dibuat dengan 4 slot: sesuaikan lebar ke jumlah slot sekarang.
        void FitHotbar()
        {
            var rt = transform as RectTransform;
            var hlg = GetComponent<HorizontalLayoutGroup>();
            if (rt == null || hlg == null || hotbar == null || hotbar.slots == null || hotbar.slots.Length == 0 || hotbar.slots[0] == null) return;
            float cell = ((RectTransform)hotbar.slots[0].transform).sizeDelta.x;
            int n = SkillBook.CardSlotCount;
            rt.sizeDelta = new Vector2(cell * n + hlg.spacing * (n - 1) + hlg.padding.left + hlg.padding.right, rt.sizeDelta.y);
        }

        void BuildPassives()
        {
            var root = NewRect("Passives", transform);
            root.anchorMin = root.anchorMax = new Vector2(1f, 0.5f);
            root.pivot = new Vector2(0f, 0.5f);
            root.anchoredPosition = new Vector2(16f, 0f);
            root.sizeDelta = new Vector2(PassiveW * 3 + 16f, PassiveH);
            var bg = root.gameObject.AddComponent<Image>();
            bg.sprite = box; bg.type = Image.Type.Sliced; bg.color = new Color(0.07f, 0.06f, 0.08f, 0.8f); bg.raycastTarget = false;

            for (int i = 0; i < SkillBook.PassiveSlotCount; i++)
            {
                var cell = NewRect("Passive_" + (i + 1), root);
                cell.anchorMin = cell.anchorMax = new Vector2(0f, 0.5f);
                cell.pivot = new Vector2(0f, 0.5f);
                cell.anchoredPosition = new Vector2(8f + i * PassiveW, 4f);
                cell.sizeDelta = new Vector2(PassiveW - 6f, PassiveH - 16f);

                passiveFrame[i] = cell.gameObject.AddComponent<Image>();
                passiveFrame[i].sprite = box; passiveFrame[i].type = Image.Type.Sliced; passiveFrame[i].raycastTarget = false;

                var art = NewRect("Art", cell);
                Stretch(art, 4f, 18f, 4f, 4f);
                passiveArt[i] = art.gameObject.AddComponent<Image>();
                passiveArt[i].preserveAspect = true; passiveArt[i].raycastTarget = false;

                passiveTier[i] = Label(cell, "Tier", 22, TextAnchor.MiddleCenter, FontStyle.Bold);
                var tr = passiveTier[i].rectTransform;
                tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0.5f); tr.sizeDelta = new Vector2(60f, 30f); tr.anchoredPosition = new Vector2(0f, 6f);
                var outline = passiveTier[i].gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0, 0, 0, 0.9f); outline.effectDistance = new Vector2(2f, -2f);

                passiveName[i] = Label(cell, "Name", 14, TextAnchor.LowerCenter, FontStyle.Normal);
                var nr = passiveName[i].rectTransform;
                nr.anchorMin = new Vector2(0f, 0f); nr.anchorMax = new Vector2(1f, 0f); nr.pivot = new Vector2(0.5f, 0f);
                nr.sizeDelta = new Vector2(0f, 18f); nr.anchoredPosition = new Vector2(0f, 1f);
                passiveName[i].horizontalOverflow = HorizontalWrapMode.Overflow;
            }

            var title = Label(root, "Title", 14, TextAnchor.LowerLeft, FontStyle.Bold);
            title.text = "PASSIVE";
            title.fontSize = 12;
            title.color = new Color(0.75f, 0.7f, 0.6f);
            var t = title.rectTransform;
            t.anchorMin = t.anchorMax = new Vector2(0f, 1f); t.pivot = new Vector2(0f, 0f); t.sizeDelta = new Vector2(120f, 20f); t.anchoredPosition = new Vector2(6f, 2f);
        }

        void BuildPips()
        {
            int n = 3;
            var root = NewRect("DodgeCharges", transform);
            root.anchorMin = root.anchorMax = new Vector2(0f, 0.5f);
            root.pivot = new Vector2(1f, 0.5f);
            root.anchoredPosition = new Vector2(-16f, 0f);
            root.sizeDelta = new Vector2(n * (PipSize + 8f) + 16f, PassiveH);
            var bg = root.gameObject.AddComponent<Image>();
            bg.sprite = box; bg.type = Image.Type.Sliced; bg.color = new Color(0.07f, 0.06f, 0.08f, 0.8f); bg.raycastTarget = false;

            pipBack = new Image[n]; pipFill = new Image[n];
            for (int i = 0; i < n; i++)
            {
                var p = NewRect("Pip_" + (i + 1), root);
                p.anchorMin = p.anchorMax = new Vector2(0f, 0.5f);
                p.pivot = new Vector2(0f, 0.5f);
                p.anchoredPosition = new Vector2(12f + i * (PipSize + 8f), 6f);
                p.sizeDelta = new Vector2(PipSize, PipSize);
                pipBack[i] = p.gameObject.AddComponent<Image>();
                pipBack[i].sprite = diamond; pipBack[i].color = new Color(0.16f, 0.17f, 0.24f); pipBack[i].raycastTarget = false;

                var f = NewRect("Fill", p);
                Stretch(f, 0f, 0f, 0f, 0f);
                pipFill[i] = f.gameObject.AddComponent<Image>();
                pipFill[i].sprite = diamond; pipFill[i].type = Image.Type.Filled;
                pipFill[i].fillMethod = Image.FillMethod.Vertical; pipFill[i].fillOrigin = 0;
                pipFill[i].color = new Color(0.55f, 0.8f, 1f); pipFill[i].raycastTarget = false;
            }

            var label = Label(root, "Key", 14, TextAnchor.LowerCenter, FontStyle.Bold);
            label.text = "DODGE";
            label.fontSize = 12;
            label.color = new Color(0.75f, 0.7f, 0.6f);
            var lr = label.rectTransform;
            lr.anchorMin = new Vector2(0f, 0f); lr.anchorMax = new Vector2(1f, 0f); lr.pivot = new Vector2(0.5f, 0f);
            lr.sizeDelta = new Vector2(0f, 22f); lr.anchoredPosition = new Vector2(0f, 6f);
        }

        void Update()
        {
            var sb = hotbar != null && hotbar.manager != null ? hotbar.manager.Skills : null;
            if (sb == null) sb = FindAnyObjectByType<SkillBook>();
            if (sb != bound)
            {
                if (bound != null) bound.OnChanged -= Refresh;
                bound = sb;
                if (bound != null) bound.OnChanged += Refresh;
                Refresh();
            }

            if (combat == null) combat = FindAnyObjectByType<PlayerCombat>();
            if (combat == null || pipBack == null) return;
            int left = combat.DodgeChargesLeft;
            float partial = combat.DodgeRecharge01;
            for (int i = 0; i < pipFill.Length; i++)
            {
                bool usable = i < combat.dodgeCharges;
                pipBack[i].enabled = usable;
                pipFill[i].enabled = usable;
                pipFill[i].fillAmount = i < left ? 1f : i == left ? partial : 0f;
                pipFill[i].color = i < left ? new Color(0.55f, 0.8f, 1f) : new Color(0.35f, 0.5f, 0.7f, 0.8f);
            }
        }

        void OnDestroy()
        {
            if (bound != null) bound.OnChanged -= Refresh;
        }

        void Refresh()
        {
            if (passiveFrame[0] == null) return;
            var db = CardDatabase.Load();
            for (int i = 0; i < SkillBook.PassiveSlotCount; i++)
            {
                var p = bound != null ? bound.GetPassive(i) : null;
                bool has = p != null && !p.IsEmpty;
                passiveFrame[i].color = has && db != null ? db.ElementColor(p.card.element) * 0.75f + new Color(0, 0, 0, 0.25f) : new Color(0.2f, 0.19f, 0.22f, 0.9f);
                passiveArt[i].enabled = has;
                if (has) passiveArt[i].sprite = p.card.icon != null ? p.card.icon : db != null ? db.Window(p.card.element) : null;
                passiveTier[i].text = has ? CardDatabase.Roman(p.tier) : "";
                passiveTier[i].color = has && p.tier >= 3 ? new Color(1f, 0.82f, 0.35f) : has && p.tier == 2 ? new Color(0.85f, 0.9f, 1f) : new Color(0.95f, 0.9f, 0.8f);
                passiveName[i].text = "";   // nama lengkap ada di panel C
                passiveName[i].color = has ? new Color(0.92f, 0.88f, 0.78f) : new Color(0.5f, 0.48f, 0.45f);
            }
        }

        // ---------- bantuan ----------

        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            var le = go.AddComponent<LayoutElement>();
            le.ignoreLayout = true;            // jangan ikut disusun HorizontalLayoutGroup hotbar
            return (RectTransform)go.transform;
        }

        static void Stretch(RectTransform r, float left, float top, float right, float bottom)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(left, bottom); r.offsetMax = new Vector2(-right, -top);
        }

        Text Label(Transform parent, string name, int size, TextAnchor anchor, FontStyle style)
        {
            var r = NewRect(name, parent);
            var t = r.gameObject.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.alignment = anchor; t.fontStyle = style;
            t.color = new Color(0.92f, 0.88f, 0.78f); t.raycastTarget = false;
            return t;
        }

        static Sprite MakeDiamond()
        {
            const int S = 16;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float d = Mathf.Abs(x + 0.5f - S / 2f) + Mathf.Abs(y + 0.5f - S / 2f);
                    tex.SetPixel(x, y, d <= S / 2f - 0.5f ? Color.white : new Color(1, 1, 1, 0));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 16f);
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
                    tex.SetPixel(x, y, corner ? new Color(1, 1, 1, 0) : edge ? new Color(0.78f, 0.7f, 0.55f) : Color.white);
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 16f, 0, SpriteMeshType.FullRect, new Vector4(3, 3, 3, 3));
        }
    }
}
