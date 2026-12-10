using System.Collections.Generic;
using CrownCatacombs.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace CrownCatacombs.UI
{
    // Panel Skills dengan 2 tab:
    //  - Skills       : serangan dasar (LMB/Space/RMB), kartu yang dimiliki, dan kotak Locked.
    //  - Active Cards : 4 slot kartu aktif (1, 2, 3, Q). Klik kartu untuk memasang / melepas.
    public class SkillsPanel : UIPanel
    {
        public Button[] tabs;                  // 0 = Skills, 1 = Active Cards
        public GameObject skillsPage;
        public GameObject cardsPage;

        public Transform skillsGrid;
        public Transform equippedGrid;
        public Transform ownedGrid;
        public UISlot slotTemplate;

        public Text detailText;
        public Text slotsUsedText;
        public Sprite lockedIcon;

        const string DefaultDetail = "Click a skill to see its details.";

        readonly List<UISlot> skillsPool = new List<UISlot>();
        readonly List<UISlot> equippedPool = new List<UISlot>();
        readonly List<UISlot> ownedPool = new List<UISlot>();

        int tab;
        SkillBook bound;
        SkillData selected;

        SkillBook B => manager != null ? manager.Skills : null;

        protected override void Awake()
        {
            base.Awake();
            if (slotTemplate != null) slotTemplate.gameObject.SetActive(false);
            if (tabs != null)
                for (int i = 0; i < tabs.Length; i++)
                {
                    int idx = i;
                    if (tabs[i] != null) tabs[i].onClick.AddListener(() => SetTab(idx));
                }
        }

        protected override void OnOpened()
        {
            selected = null;
            var b = B;
            if (b != bound)
            {
                if (bound != null) bound.OnChanged -= Refresh;
                bound = b;
                if (bound != null) bound.OnChanged += Refresh;
            }
        }

        void OnDestroy()
        {
            if (bound != null) bound.OnChanged -= Refresh;
        }

        public void SetTab(int i)
        {
            tab = i;
            selected = null;
            Refresh();
        }

        public override void Refresh()
        {
            PaintTabs(tabs, tab);
            if (skillsPage != null) skillsPage.SetActive(tab == 0);
            if (cardsPage != null) cardsPage.SetActive(tab == 1);

            var b = B;
            if (b == null)
            {
                SetDetail("No SkillBook found on the player.");
                return;
            }

            if (tab == 0) FillSkillsPage(b);
            else FillCardsPage(b);

            if (slotsUsedText != null) slotsUsedText.text = "Card slots used: " + b.EquippedCount + "/" + SkillBook.CardSlotCount;
            if (selected == null) SetDetail(tab == 0 ? DefaultDetail : "Click an owned card to equip it. Click an active slot to remove it.");
        }

        void FillSkillsPage(SkillBook b)
        {
            var entries = new List<SkillData>();
            foreach (var s in b.basicSkills) if (s != null) entries.Add(s);
            foreach (var c in b.ownedCards) if (c != null) entries.Add(c);
            int total = entries.Count + b.lockedSlotsShown;

            var pool = Pool(skillsPool, skillsGrid, total, OnSkillClicked);
            for (int i = 0; i < pool.Count; i++)
            {
                var slot = pool[i];
                if (i < entries.Count)
                {
                    var s = entries[i];
                    slot.data = s;
                    slot.Set(s.icon, s.displayName, null, KeyFor(b, s));
                    slot.SetSelected(s == selected);
                }
                else
                {
                    slot.data = null;
                    slot.SetLocked(lockedIcon);
                }
            }
        }

        void FillCardsPage(SkillBook b)
        {
            var eq = Pool(equippedPool, equippedGrid, SkillBook.CardSlotCount, OnEquippedClicked);
            for (int i = 0; i < eq.Count; i++)
            {
                var card = b.GetEquipped(i);
                eq[i].index = i;
                eq[i].data = card;
                if (card != null) eq[i].Set(card.icon, card.displayName, null, SkillBook.CardSlotKeys[i]);
                else eq[i].Set(null, "Empty", null, SkillBook.CardSlotKeys[i]);
            }

            var owned = new List<SkillData>();
            foreach (var c in b.ownedCards) if (c != null) owned.Add(c);
            var op = Pool(ownedPool, ownedGrid, owned.Count, OnOwnedClicked);
            for (int i = 0; i < op.Count; i++)
            {
                var c = owned[i];
                op[i].data = c;
                op[i].Set(c.icon, c.displayName, null, KeyFor(b, c));
                op[i].SetSelected(b.SlotOf(c) >= 0);
            }
        }

        static string KeyFor(SkillBook b, SkillData s)
        {
            if (s.kind == SkillKind.Basic) return s.keyLabel;
            int slot = b.SlotOf(s);
            return slot >= 0 ? SkillBook.CardSlotKeys[slot] : null;
        }

        void OnSkillClicked(UISlot slot)
        {
            var s = slot.data as SkillData;
            if (s == null) { SetDetail("Locked. Unlock new skills as you clear each stage."); return; }
            selected = s;
            Refresh();
            ShowSkill(s);
        }

        void OnEquippedClicked(UISlot slot)
        {
            var b = B;
            if (b == null || slot.data == null) return;
            b.Unequip(slot.index);     // memicu OnChanged -> Refresh
        }

        void OnOwnedClicked(UISlot slot)
        {
            var b = B;
            var c = slot.data as SkillData;
            if (b == null || c == null) return;
            int at = b.SlotOf(c);
            if (at >= 0) { b.Unequip(at); return; }
            if (!b.EquipToFreeSlot(c))
            {
                selected = c;
                SetDetail("All card slots are full. Remove an active card first.");
            }
        }

        void ShowSkill(SkillData s)
        {
            string extra = s.kind == SkillKind.Card ? "   (Cooldown " + s.cooldown.ToString("0.#") + "s)" : "";
            SetDetail(s.displayName + extra + "\n" + s.description);
        }

        void SetDetail(string text)
        {
            if (detailText != null) detailText.text = text;
        }

        // Membuat (atau memakai ulang) slot sebanyak count di bawah parent.
        List<UISlot> Pool(List<UISlot> pool, Transform parent, int count, System.Action<UISlot> onClick)
        {
            if (parent == null || slotTemplate == null) return pool;
            while (pool.Count < count)
            {
                var s = Instantiate(slotTemplate, parent);
                s.name = "Slot_" + pool.Count;
                s.gameObject.SetActive(true);
                var captured = s;
                if (s.button != null) s.button.onClick.AddListener(() => onClick(captured));
                pool.Add(s);
            }
            for (int i = 0; i < pool.Count; i++) pool[i].gameObject.SetActive(i < count);
            return pool.GetRange(0, count);
        }
    }
}
