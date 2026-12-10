using System.Collections.Generic;
using CrownCatacombs.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace CrownCatacombs.UI
{
    // Panel Inventory: tab All / Weapons / Cards / Items, grid slot, detail item, gold, dan jumlah slot terpakai.
    public class InventoryPanel : UIPanel
    {
        public Button[] tabs;                  // 0 = All, 1 = Weapons, 2 = Cards, 3 = Items
        public Transform grid;
        public UISlot slotTemplate;

        [Header("Detail")]
        public Image detailIcon;
        public Text detailName;
        public Text detailDescription;
        public Button useButton;

        [Header("Bawah")]
        public Text goldText;
        public Text slotsText;

        readonly List<UISlot> pool = new List<UISlot>();
        int tab;
        int selectedIndex = -1;
        Inventory bound;

        Inventory Inv => manager != null ? manager.PlayerInventory : null;

        protected override void Awake()
        {
            base.Awake();
            if (slotTemplate != null) slotTemplate.gameObject.SetActive(false);
            if (tabs != null)
                for (int i = 0; i < tabs.Length; i++)
                {
                    int idx = i;
                    if (tabs[i] != null) tabs[i].onClick.AddListener(() => { tab = idx; selectedIndex = -1; Refresh(); });
                }
            if (useButton != null) useButton.onClick.AddListener(UseSelected);
        }

        protected override void OnOpened()
        {
            var inv = Inv;
            if (inv != bound)
            {
                if (bound != null) bound.OnChanged -= Refresh;
                bound = inv;
                if (bound != null) bound.OnChanged += Refresh;
            }
            if (selectedIndex < 0) selectedIndex = FirstFilledIndex(inv);
        }

        void OnDestroy()
        {
            if (bound != null) bound.OnChanged -= Refresh;
        }

        bool PassesFilter(ItemData item)
        {
            switch (tab)
            {
                case 1: return item.category == ItemCategory.Weapon;
                case 2: return item.category == ItemCategory.Card;
                case 3: return item.category == ItemCategory.Item;
                default: return true;
            }
        }

        int FirstFilledIndex(Inventory inv)
        {
            if (inv == null) return -1;
            var slots = inv.Slots;
            for (int i = 0; i < slots.Count; i++)
                if (!slots[i].IsEmpty && PassesFilter(slots[i].item)) return i;
            return -1;
        }

        public override void Refresh()
        {
            PaintTabs(tabs, tab);
            var inv = Inv;
            if (inv == null)
            {
                ShowDetail(null);
                if (detailDescription != null) detailDescription.text = "No Inventory found on the player.";
                return;
            }

            var slots = inv.Slots;
            // Tab "All": semua slot sesuai urutan. Tab lain: item yang cocok dulu, sisanya kotak kosong.
            var order = new List<int>();
            for (int i = 0; i < slots.Count; i++)
                if (tab == 0 || (!slots[i].IsEmpty && PassesFilter(slots[i].item))) order.Add(i);

            if (selectedIndex >= 0 && (selectedIndex >= slots.Count || slots[selectedIndex].IsEmpty || !order.Contains(selectedIndex)))
                selectedIndex = -1;

            var cells = Pool(inv.capacity);
            for (int c = 0; c < cells.Count; c++)
            {
                var cell = cells[c];
                if (c < order.Count && !slots[order[c]].IsEmpty)
                {
                    var s = slots[order[c]];
                    cell.index = order[c];
                    cell.Set(s.item.icon, null, s.count > 1 ? "x" + s.count : null);
                    cell.SetSelected(order[c] == selectedIndex);
                }
                else
                {
                    cell.index = -1;
                    cell.SetEmpty();
                }
            }

            ShowDetail(selectedIndex >= 0 ? slots[selectedIndex].item : null);
            if (goldText != null) goldText.text = inv.gold + " Gold";
            if (slotsText != null) slotsText.text = inv.UsedSlots + "/" + inv.capacity + " Slots";
        }

        void ShowDetail(ItemData item)
        {
            if (detailIcon != null) { detailIcon.sprite = item != null ? item.icon : null; detailIcon.enabled = item != null && item.icon != null; }
            if (detailName != null) detailName.text = item != null ? item.displayName : "";
            if (detailDescription != null) detailDescription.text = item != null ? item.description : "Select an item to see its details.";
            if (useButton != null) useButton.gameObject.SetActive(item != null && item.IsUsable);
        }

        void OnCellClicked(UISlot cell)
        {
            if (cell.index < 0) return;
            selectedIndex = cell.index;
            Refresh();
        }

        void UseSelected()
        {
            var inv = Inv;
            if (inv == null || selectedIndex < 0) return;
            var slot = inv.Slots[selectedIndex];
            if (slot.IsEmpty || !slot.item.IsUsable) return;
            var stats = manager != null ? manager.Stats : null;
            if (stats != null)
            {
                if (stats.CurrentHP >= stats.MaxHP) { if (detailDescription != null) detailDescription.text = "HP is already full."; return; }
                stats.Heal(slot.item.healAmount);
            }
            inv.RemoveAt(selectedIndex, 1);     // memicu OnChanged -> Refresh
        }

        List<UISlot> Pool(int count)
        {
            if (grid == null || slotTemplate == null) return pool;
            while (pool.Count < count)
            {
                var s = Instantiate(slotTemplate, grid);
                s.name = "Slot_" + pool.Count;
                s.gameObject.SetActive(true);
                var captured = s;
                if (s.button != null) s.button.onClick.AddListener(() => OnCellClicked(captured));
                pool.Add(s);
            }
            for (int i = 0; i < pool.Count; i++) pool[i].gameObject.SetActive(i < count);
            return pool.GetRange(0, count);
        }
    }
}
