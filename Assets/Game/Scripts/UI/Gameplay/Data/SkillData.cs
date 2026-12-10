using UnityEngine;

namespace CrownCatacombs.Gameplay
{
    public enum SkillKind { Basic, Card }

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

        [Tooltip("Hanya untuk Card: jeda (detik) sebelum kartu bisa dipakai lagi.")]
        [Min(0f)] public float cooldown = 3f;
    }
}
