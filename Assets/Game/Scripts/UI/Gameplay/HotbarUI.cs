using CrownCatacombs.Gameplay;
using UnityEngine;

namespace CrownCatacombs.UI
{
    // Hotbar bawah: 4 slot kartu (1, 2, 3, Q) dengan tampilan cooldown.
    public class HotbarUI : MonoBehaviour
    {
        public UIPanelManager manager;
        public UISlot[] slots = new UISlot[SkillBook.CardSlotCount];
        public KeyCode[] keys = { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Q };

        [Tooltip("Matikan kalau sistem kartu tim sudah membaca tombol 1/2/3/Q sendiri.")]
        public bool readKeys = true;

        SkillBook bound;

        void Start()
        {
            if (manager == null) manager = GetComponentInParent<UIPanelManager>();
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null || slots[i].button == null) continue;
                int idx = i;
                slots[i].button.onClick.AddListener(() => Use(idx));
            }
            Refresh();
        }

        void Update()
        {
            var sb = manager != null ? manager.Skills : null;
            if (sb != bound)
            {
                if (bound != null) bound.OnChanged -= Refresh;
                if (bound != null) bound.OnCardUsed -= OnUsed;
                bound = sb;
                if (bound != null) { bound.OnChanged += Refresh; bound.OnCardUsed += OnUsed; }
                Refresh();
            }
            if (bound == null) return;

            if (readKeys && !UIPanelManager.IsAnyPanelOpen)
                for (int i = 0; i < keys.Length && i < slots.Length; i++)
                    if (UIInput.GetKeyDown(keys[i])) Use(i);

            for (int i = 0; i < slots.Length; i++)
                if (slots[i] != null) slots[i].SetCooldown(bound.GetCooldown01(i));
        }

        void OnDestroy()
        {
            if (bound == null) return;
            bound.OnChanged -= Refresh;
            bound.OnCardUsed -= OnUsed;
        }

        void Use(int i)
        {
            if (bound != null && !UIPanelManager.IsAnyPanelOpen) bound.TryUseCard(i);
        }

        void OnUsed(int slot, SkillData card)
        {
            if (slot >= 0 && slot < slots.Length && slots[slot] != null) slots[slot].Flash();
        }

        void Refresh()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null) continue;
                string key = i < SkillBook.CardSlotKeys.Length ? SkillBook.CardSlotKeys[i] : "";
                var card = bound != null ? bound.GetEquipped(i) : null;
                if (card != null) slots[i].Set(card.icon, null, null, key);
                else slots[i].SetEmpty(key);
            }
        }
    }
}
