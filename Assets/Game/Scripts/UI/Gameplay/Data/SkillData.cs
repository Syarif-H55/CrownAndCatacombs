using UnityEngine;

namespace CrownCatacombs.Gameplay
{
    public enum SkillKind { Basic, Card }
    public enum CardElement { None, Bara, Darah, Bayangan, Mahkota }

    // Data satu skill. Basic = serangan dasar (LMB, Space, RMB). Card = kartu yang dipasang di slot 1, 2, 3, Q.
    // Buat lewat klik kanan di Project > Create > Crown & Catacombs > Skill Data.
    [CreateAssetMenu(fileName = "Skill_Baru", menuName = "Crown & Catacombs/Skill Data")]
    public class SkillData : ScriptableObject
    {
        public string displayName = "New Skill";
        [TextArea(2, 4)] public string description;
        public Sprite icon;
        public SkillKind kind = SkillKind.Card;

        [Tooltip("Hanya untuk Basic: tulisan tombolnya, misalnya LMB, Space, RMB.")]
        public string keyLabel;

        [Tooltip("Hanya untuk Card: jeda (detik) sebelum kartu bisa dipakai lagi. 999 atau lebih = sekali per stage.")]
        [Min(0f)] public float cooldown = 3f;

        [Header("Sistem kartu (diisi Tools > Cards > Build Card Data)")]
        public CardElement element = CardElement.None;
        [Tooltip("Kartu pasif: efeknya otomatis selama terpasang, punya tingkat I / II / III.")]
        public bool passive;
        [Tooltip("Kunci efek yang dijalankan CardEffects, misalnya ember_shot atau iron_veins.")]
        public string effectId;
        [Tooltip("Nilai per tingkat (pasif) atau nilai utama (aktif). Dipakai di efek dan di teks {0}.")]
        public float[] values = new float[0];
        [Tooltip("Gambar kartu utuh (tanpa teks) untuk layar pilih kartu.")]
        public Sprite cardArt;
        [Tooltip("Kartu pasif: gambar kartu utuh untuk tingkat I, II, III.")]
        public Sprite[] tierFaces = new Sprite[0];
        [Tooltip("Gambar kartu sudah berisi teks (dibuat oleh tim art), jadi UI tidak menulis teks di atasnya.")]
        public bool faceHasText;

        public Sprite FaceFor(int tier)
        {
            if (passive && tierFaces != null && tierFaces.Length > 0)
                return tierFaces[Mathf.Clamp(tier - 1, 0, tierFaces.Length - 1)];
            return cardArt;
        }

        public bool IsOncePerStage => kind == SkillKind.Card && !passive && cooldown >= 999f;

        public float Value(int tier)
        {
            if (values == null || values.Length == 0) return 0f;
            return values[Mathf.Clamp(tier - 1, 0, values.Length - 1)];
        }

        // Deskripsi dengan angka tingkat tertentu, misalnya "Pulih {0} HP" -> "Pulih 4 HP".
        public string DescriptionFor(int tier)
        {
            if (string.IsNullOrEmpty(description)) return "";
            float v = Value(tier);
            string num = Mathf.Approximately(v, Mathf.Round(v)) ? Mathf.RoundToInt(v).ToString() : v.ToString("0.##");
            return description.Replace("{0}", num);
        }
    }
}
