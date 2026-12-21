using UnityEngine;

namespace CrownCatacombs.Gameplay
{
    public enum ItemCategory { Weapon, Card, Item }

    // Data satu jenis item. Buat lewat klik kanan di Project > Create > Crown & Catacombs > Item Data.
    [CreateAssetMenu(fileName = "Item_Baru", menuName = "Crown & Catacombs/Item Data")]
    public class ItemData : ScriptableObject
    {
        public string displayName = "New Item";
        [TextArea(2, 4)] public string description;
        public Sprite icon;
        public ItemCategory category = ItemCategory.Item;

        [Header("Tumpukan")]
        public bool stackable = true;
        [Min(1)] public int maxStack = 99;

        [Header("Bisa dipakai dari inventory (opsional)")]
        [Tooltip("Lebih dari 0 = item ini bisa dipakai (tombol Use) dan menyembuhkan sebanyak ini.")]
        [Min(0)] public int healAmount = 0;

        public int MaxStack => stackable ? Mathf.Max(1, maxStack) : 1;
        public bool IsUsable => healAmount > 0;
    }
}
