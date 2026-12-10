using System;
using System.Collections.Generic;
using UnityEngine;

namespace CrownCatacombs.Gameplay
{
    [Serializable]
    public class InventorySlot
    {
        public ItemData item;
        public int count;

        public InventorySlot() { }
        public InventorySlot(ItemData item, int count) { this.item = item; this.count = count; }

        public bool IsEmpty => item == null || count <= 0;
        public void Clear() { item = null; count = 0; }
    }

    // Isi tas pemain. Pasang di objek Player.
    // Contoh dari script lain: GetComponent<Inventory>().AddItem(potionData, 1);
    [DisallowMultipleComponent]
    public class Inventory : MonoBehaviour
    {
        [Min(1)] public int capacity = 40;
        public int gold = 0;

        [Tooltip("Item yang langsung ada di tas saat game mulai.")]
        public List<InventorySlot> startingItems = new List<InventorySlot>();

        readonly List<InventorySlot> slots = new List<InventorySlot>();

        public event Action OnChanged;

        public IReadOnlyList<InventorySlot> Slots { get { EnsureSize(); return slots; } }

        public int UsedSlots
        {
            get
            {
                EnsureSize();
                int n = 0;
                foreach (var s in slots) if (!s.IsEmpty) n++;
                return n;
            }
        }

        void Awake()
        {
            EnsureSize();
            foreach (var s in startingItems)
                if (s != null && !s.IsEmpty) AddItem(s.item, s.count, false);
        }

        void EnsureSize()
        {
            while (slots.Count < capacity) slots.Add(new InventorySlot());
            if (slots.Count > capacity) slots.RemoveRange(capacity, slots.Count - capacity);
        }

        // Mengembalikan sisa yang tidak muat (0 = semua masuk).
        public int AddItem(ItemData item, int amount = 1) { return AddItem(item, amount, true); }

        int AddItem(ItemData item, int amount, bool notify)
        {
            if (item == null || amount <= 0) return amount;
            EnsureSize();
            int max = item.MaxStack;

            for (int i = 0; i < slots.Count && amount > 0; i++)
            {
                var s = slots[i];
                if (s.item != item || s.count >= max) continue;
                int add = Mathf.Min(max - s.count, amount);
                s.count += add;
                amount -= add;
            }
            for (int i = 0; i < slots.Count && amount > 0; i++)
            {
                var s = slots[i];
                if (!s.IsEmpty) continue;
                int add = Mathf.Min(max, amount);
                s.item = item;
                s.count = add;
                amount -= add;
            }
            if (notify) Notify();
            return amount;
        }

        public bool RemoveItem(ItemData item, int amount = 1)
        {
            if (item == null || amount <= 0 || CountOf(item) < amount) return false;
            for (int i = slots.Count - 1; i >= 0 && amount > 0; i--)
            {
                var s = slots[i];
                if (s.item != item) continue;
                int take = Mathf.Min(s.count, amount);
                s.count -= take;
                amount -= take;
                if (s.count <= 0) s.Clear();
            }
            Notify();
            return true;
        }

        public bool RemoveAt(int slotIndex, int amount = 1)
        {
            EnsureSize();
            if (slotIndex < 0 || slotIndex >= slots.Count) return false;
            var s = slots[slotIndex];
            if (s.IsEmpty || amount <= 0) return false;
            s.count -= Mathf.Min(amount, s.count);
            if (s.count <= 0) s.Clear();
            Notify();
            return true;
        }

        public int CountOf(ItemData item)
        {
            int n = 0;
            foreach (var s in Slots) if (s.item == item) n += s.count;
            return n;
        }

        public bool Has(ItemData item, int amount = 1) { return CountOf(item) >= amount; }

        public void AddGold(int amount)
        {
            gold = Mathf.Max(0, gold + amount);
            Notify();
        }

        public bool SpendGold(int amount)
        {
            if (amount < 0 || gold < amount) return false;
            gold -= amount;
            Notify();
            return true;
        }

        public void Notify() { OnChanged?.Invoke(); }
    }
}
