using CrownCatacombs.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace CrownCatacombs.Cards
{
    // Menyusun tampilan satu kartu (UI) dari gambar kartu 80x120 piksel + teks nama dan efek.
    // Kartu aktif memakai gambar utuhnya (cardArt). Kartu pasif belum punya gambar: sementara disusun dari
    // bingkai + jendela elemen + angka tingkat (I / II / III) + permata sesuai tingkat.
    public class CardFace : MonoBehaviour
    {
        public const int W = 80, H = 120;

        public RectTransform Root { get; private set; }
        Image back, faceRoot;
        GameObject face;
        float scale;

        public SkillData Card { get; private set; }
        public int Tier { get; private set; }

        public static CardFace Create(Transform parent, SkillData card, int tier, float scale)
        {
            var go = new GameObject("Card_" + (card != null ? card.effectId : "empty"), typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var cf = go.AddComponent<CardFace>();
            cf.Build(card, tier, scale);
            return cf;
        }

        void Build(SkillData card, int tier, float s)
        {
            Card = card; Tier = tier; scale = s;
            Root = (RectTransform)transform;
            Root.sizeDelta = new Vector2(W * s, H * s);
            var db = CardDatabase.Load();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var title = db != null && db.titleFont != null ? db.titleFont : font;
            var elem = card != null ? card.element : CardElement.Bara;

            // muka kartu
            face = new GameObject("Face", typeof(RectTransform));
            face.transform.SetParent(transform, false);
            Stretch((RectTransform)face.transform);
            faceRoot = face.AddComponent<Image>();
            faceRoot.raycastTarget = true;

            var baked = card != null && card.faceHasText ? card.FaceFor(tier) : null;
            if (baked != null)
            {
                // gambar kartu sudah lengkap dengan teks piksel: cukup ditampilkan
                faceRoot.sprite = baked;
            }
            else if (card != null && !card.passive && card.cardArt != null)
            {
                faceRoot.sprite = card.cardArt;
            }
            else
            {
                faceRoot.sprite = db != null ? db.Frame(elem) : null;
                var win = PixelImage("Window", db != null ? db.Window(elem) : null, 10, 9, 60, 49);
                if (card != null && card.icon != null && card.passive) PixelImage("Art", card.icon, 10, 9, 60, 49).preserveAspect = true;
                if (card != null && card.passive)
                {
                    var numeral = PixelText("Tier", CardDatabase.Roman(tier), title, Mathf.RoundToInt(22 * s), 10, 12, 60, 44, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.7f));
                    var o = numeral.gameObject.AddComponent<Outline>();
                    o.effectColor = new Color(0.05f, 0.04f, 0.06f, 1f); o.effectDistance = new Vector2(s, -s);
                    var gem = db != null && db.gems != null && db.gems.Length >= 3 ? db.gems[Mathf.Clamp(tier - 1, 0, 2)] : null;
                    if (gem != null) PixelImage("Gem", gem, W / 2 - gem.rect.width / 2f, 64 - 2, gem.rect.width, gem.rect.height);
                }
                if (win != null) win.raycastTarget = false;
            }
            faceRoot.preserveAspect = false;

            if (card != null && baked == null)
            {
                var name = PixelText("Name", card.displayName, title, Mathf.RoundToInt(6.2f * s), 4, 56, 72, 10, TextAnchor.MiddleCenter, new Color(0.9f, 0.86f, 0.75f));
                name.resizeTextForBestFit = true; name.resizeTextMinSize = Mathf.RoundToInt(3.5f * s); name.resizeTextMaxSize = Mathf.RoundToInt(6.2f * s);
                var o = name.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0.05f, 0.04f, 0.06f, 1f); o.effectDistance = new Vector2(s * 0.6f, -s * 0.6f);

                var desc = PixelText("Desc", card.passive ? card.DescriptionFor(tier) : card.description, font, Mathf.RoundToInt(4.6f * s), 12, 76, 56, 28, TextAnchor.MiddleCenter, new Color(0.14f, 0.12f, 0.14f));
                desc.resizeTextForBestFit = true; desc.resizeTextMinSize = Mathf.RoundToInt(3f * s); desc.resizeTextMaxSize = Mathf.RoundToInt(4.6f * s);
                desc.fontStyle = FontStyle.Bold;
                desc.lineSpacing = 0.9f;

                string sub = card.passive ? $"PASSIVE  {CardDatabase.Roman(tier)}" : card.IsOncePerStage ? "1x per stage" : $"Cooldown {card.cooldown:0}s";
                PixelText("Sub", sub, font, Mathf.RoundToInt(3.4f * s), 12, 103, 56, 7, TextAnchor.MiddleCenter, new Color(0.3f, 0.26f, 0.24f)).fontStyle = FontStyle.Bold;
            }

            // punggung kartu (dipakai animasi balik kartu)
            var b = new GameObject("Back", typeof(RectTransform));
            b.transform.SetParent(transform, false);
            Stretch((RectTransform)b.transform);
            back = b.AddComponent<Image>();
            back.sprite = db != null ? db.Back(elem) : null;
            if (back.sprite == null) back.color = new Color(0.15f, 0.12f, 0.16f);
            back.raycastTarget = false;
            ShowBack(false);
        }

        public void ShowBack(bool on)
        {
            if (back != null) back.gameObject.SetActive(on);
            if (face != null) face.SetActive(!on);
        }

        // ---------- bantuan tata letak dalam koordinat piksel kartu (0,0 = kiri atas) ----------

        Image PixelImage(string name, Sprite sprite, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(face.transform, false);
            PlacePixel((RectTransform)go.transform, x, y, w, h);
            var img = go.AddComponent<Image>();
            img.sprite = sprite; img.raycastTarget = false;
            if (sprite == null) img.color = new Color(0, 0, 0, 0);
            return img;
        }

        Text PixelText(string name, string text, Font font, int size, float x, float y, float w, float h, TextAnchor anchor, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(face.transform, false);
            PlacePixel((RectTransform)go.transform, x, y, w, h);
            var t = go.AddComponent<Text>();
            t.text = text; t.font = font; t.fontSize = Mathf.Max(8, size); t.alignment = anchor; t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            return t;
        }

        void PlacePixel(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x * scale, -y * scale);
            r.sizeDelta = new Vector2(w * scale, h * scale);
        }

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        }
    }
}
