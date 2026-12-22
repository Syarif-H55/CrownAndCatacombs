using System.Collections.Generic;
using CrownCatacombs.Gameplay;
using UnityEngine;

namespace CrownCatacombs.Cards
{
    // Semua kartu dan gambar pendukungnya. Dibuat oleh Tools > Cards > Build Card Data dan disimpan di folder Resources
    // supaya bisa dimuat dari scene mana pun dengan CardDatabase.Load().
    [CreateAssetMenu(menuName = "Crown & Catacombs/Card Database", fileName = "CardDatabase")]
    public class CardDatabase : ScriptableObject
    {
        public List<SkillData> actives = new List<SkillData>();
        public List<SkillData> passives = new List<SkillData>();

        [Header("Gambar per elemen: Bara, Darah, Bayangan, Mahkota")]
        public Sprite[] cardBacks = new Sprite[4];
        public Sprite[] frames = new Sprite[4];
        public Sprite[] windows = new Sprite[4];
        [Tooltip("Permata tingkat I, II, III (gem_common, gem_uncommon, gem_rare).")]
        public Sprite[] gems = new Sprite[3];
        public Color[] elementColors =
        {
            new Color(0.95f, 0.45f, 0.15f), new Color(0.8f, 0.15f, 0.2f),
            new Color(0.55f, 0.35f, 0.85f), new Color(0.95f, 0.8f, 0.3f)
        };
        public Font titleFont;
        [Tooltip("Font piksel untuk teks UI kartu (Silkscreen).")]
        public Font uiFont;

        [Header("Efek visual (Art/VFX, diisi builder)")]
        public Material vfxMaterial;                  // Sprite-Unlit-Default: efek tetap terang di dungeon gelap
        public Sprite[] fireball, flame, wisp, bloodFlame, goldFlame, explosion, smoke, shield, rune, star;
        public Sprite spark, ember, heal, blood;

        static CardDatabase cached;
        public static CardDatabase Load()
        {
            if (cached == null) cached = Resources.Load<CardDatabase>("CardDatabase");
            return cached;
        }

        public static int ElementIndex(CardElement e) => Mathf.Clamp((int)e - 1, 0, 3);

        public Sprite Back(CardElement e) => Pick(cardBacks, e);
        public Sprite Frame(CardElement e) => Pick(frames, e);
        public Sprite Window(CardElement e) => Pick(windows, e);
        public Color ElementColor(CardElement e) => elementColors != null && elementColors.Length == 4 ? elementColors[ElementIndex(e)] : Color.white;

        static Sprite Pick(Sprite[] arr, CardElement e)
        {
            if (arr == null || arr.Length < 4) return null;
            return arr[ElementIndex(e)];
        }

        public static string Roman(int tier) => tier <= 1 ? "I" : tier == 2 ? "II" : "III";

        public static string ElementName(CardElement e)
        {
            switch (e)
            {
                case CardElement.Bara: return "Bara";
                case CardElement.Darah: return "Darah";
                case CardElement.Bayangan: return "Bayangan";
                case CardElement.Mahkota: return "Mahkota";
                default: return "";
            }
        }
    }
}
