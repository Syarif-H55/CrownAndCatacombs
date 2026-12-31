using System.Collections.Generic;
using CrownCatacombs.Cards;
using CrownCatacombs.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace CrownCatacombs.UI
{
    // Panel Inventory: tab All / Weapons / Cards / Items, grid slot, detail item, dan jumlah slot terpakai.
    // (Gold dihapus dari game: baris gold disembunyikan.)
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
        SkillBook boundBook;

        // Kartu dari sistem kartu (SkillBook), ditampilkan di tab All dan Cards.
        struct CardEntry { public SkillData card; public int tier; public string key; }
        readonly List<CardEntry> cardEntries = new List<CardEntry>();
        int selectedCard = -1;
        const int CardIndexBase = -1000;     // cell.index untuk kartu: CardIndexBase - nomor kartu

        Inventory Inv => manager != null ? manager.PlayerInventory : null;

        protected override void Awake()
        {
            base.Awake();
            if (slotTemplate != null) slotTemplate.gameObject.SetActive(false);
            if (tabs != null)
                for (int i = 0; i < tabs.Length; i++)
                {
                    int idx = i;
                    if (tabs[i] != null) tabs[i].onClick.AddListener(() => { tab = idx; selectedIndex = -1; selectedCard = -1; Refresh(); });
                }
            if (useButton != null) useButton.onClick.AddListener(UseSelected);
            FixDetailLayout();
            HideGold();
        }

        // Teks detail diletakkan ulang di dalam kotak Detail: kanan ikon, kiri tombol Use, membungkus ke bawah.
        // Mencegah teks deskripsi keluar dari panel sebagai satu kolom huruf.
        void FixDetailLayout()
        {
            if (detailDescription == null) return;
            var box = detailDescription.rectTransform.parent as RectTransform;
            if (box == null) return;
            const float left = 116f, right = 168f;
            if (detailName != null && detailName.rectTransform.parent == box)
            {
                var n = detailName.rectTransform;
                n.anchorMin = new Vector2(0f, 1f); n.anchorMax = new Vector2(1f, 1f); n.pivot = new Vector2(0f, 1f);
                n.offsetMin = new Vector2(left, -50f); n.offsetMax = new Vector2(-right, -14f);
                detailName.horizontalOverflow = HorizontalWrapMode.Wrap;
                detailName.verticalOverflow = VerticalWrapMode.Truncate;
            }
            var d = detailDescription.rectTransform;
            d.anchorMin = new Vector2(0f, 0f); d.anchorMax = new Vector2(1f, 1f); d.pivot = new Vector2(0f, 1f);
            d.offsetMin = new Vector2(left, 10f); d.offsetMax = new Vector2(-right, -52f);
            detailDescription.horizontalOverflow = HorizontalWrapMode.Wrap;
            detailDescription.verticalOverflow = VerticalWrapMode.Truncate;
            detailDescription.resizeTextForBestFit = true;
            detailDescription.resizeTextMinSize = 14;
            detailDescription.resizeTextMaxSize = Mathf.Max(14, detailDescription.fontSize);
            detailDescription.alignment = TextAnchor.UpperLeft;
        }

        void HideGold()
        {
            if (goldText == null) return;
            var parent = goldText.transform.parent;
            goldText.gameObject.SetActive(false);
            var coin = parent != null ? parent.Find("Coin") : null;
            if (coin != null) coin.gameObject.SetActive(false);
            goldText = null;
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
            var book = manager != null ? manager.Skills : null;
            if (book != boundBook)
            {
                if (boundBook != null) boundBook.OnChanged -= Refresh;
                boundBook = book;
                if (boundBook != null) boundBook.OnChanged += Refresh;
            }
            if (selectedIndex < 0 && selectedCard < 0) selectedIndex = FirstFilledIndex(inv);
        }

        void OnDestroy()
        {
            if (bound != null) bound.OnChanged -= Refresh;
            if (boundBook != null) boundBook.OnChanged -= Refresh;
        }

        bool PassesFilter(ItemData item)
        {
            switch (tab)
            {
                case 1: return item.category == ItemCategory.Weapon;
                case 2: return false;          // tab Cards berisi kartu dari sistem kartu, bukan item
                case 3: return item.category == ItemCategory.Item;
                default: return true;
            }
        }

        int FirstFilledIndex(Inventory inv)
        {
            if (inv == null) return -1;
            var slots = inv.Slots;
            for (int i = 0; i < slots.Count; i++)
                if (!slots[i].IsEmpty && PassesFilter(slots[i].item) && slots[i].item.category != ItemCategory.Card) return i;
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
            // Item (tanpa item kartu lama dari data demo), lalu kartu dari sistem kartu.
            var order = new List<int>();
            if (tab != 2)
                for (int i = 0; i < slots.Count; i++)
                    if (!slots[i].IsEmpty && slots[i].item.category != ItemCategory.Card && (tab == 0 || PassesFilter(slots[i].item))) order.Add(i);
            CollectCards();
            bool showCards = tab == 0 || tab == 2;

            if (selectedIndex >= 0 && !order.Contains(selectedIndex)) selectedIndex = -1;
            if (selectedCard >= 0 && (!showCards || selectedCard >= cardEntries.Count)) selectedCard = -1;
            if (selectedIndex < 0 && selectedCard < 0)
            {
                if (order.Count > 0) selectedIndex = order[0];
                else if (showCards && cardEntries.Count > 0) selectedCard = 0;
            }

            var cells = Pool(inv.capacity);
            int c = 0;
            foreach (int i in order)
            {
                if (c >= cells.Count) break;
                var s = slots[i];
                var cell = cells[c++];
                cell.index = i;
                cell.Set(s.item.icon, null, s.count > 1 ? "x" + s.count : null);
                cell.SetSelected(i == selectedIndex);
            }
            if (showCards)
                for (int k = 0; k < cardEntries.Count && c < cells.Count; k++)
                {
                    var e = cardEntries[k];
                    var cell = cells[c++];
                    cell.index = CardIndexBase - k;
                    cell.Set(CardIcon(e), null, e.tier > 0 ? CardDatabase.Roman(e.tier) : null, e.key);
                    cell.SetSelected(k == selectedCard);
                }
            for (; c < cells.Count; c++) { cells[c].index = -1; cells[c].SetEmpty(); }

            if (selectedCard >= 0) ShowCard(cardEntries[selectedCard]);
            else ShowDetail(selectedIndex >= 0 ? slots[selectedIndex].item : null);
            if (goldText != null) goldText.text = inv.gold + " Gold";
            if (slotsText != null) slotsText.text = order.Count + " item, " + cardEntries.Count + " kartu";
        }

        void CollectCards()
        {
            cardEntries.Clear();
            var book = manager != null ? manager.Skills : null;
            if (book == null) return;
            var seen = new HashSet<SkillData>();
            for (int i = 0; i < SkillBook.CardSlotCount; i++)
            {
                var card = book.GetEquipped(i);
                if (card == null || !seen.Add(card)) continue;
                cardEntries.Add(new CardEntry { card = card, tier = 0, key = SkillBook.CardSlotKeys[i] });
            }
            foreach (var card in book.ownedCards)
                if (card != null && card.kind == SkillKind.Card && !card.passive && seen.Add(card))
                    cardEntries.Add(new CardEntry { card = card, tier = 0, key = null });
            for (int i = 0; i < SkillBook.PassiveSlotCount; i++)
            {
                var p = book.GetPassive(i);
                if (p == null || p.IsEmpty) continue;
                cardEntries.Add(new CardEntry { card = p.card, tier = p.tier, key = null });
            }
        }

        static Sprite CardIcon(CardEntry e)
        {
            if (e.card.icon != null) return e.card.icon;
            var db = CardDatabase.Load();
            return db != null ? db.Window(e.card.element) : e.card.FaceFor(e.tier);
        }

        void ShowCard(CardEntry e)
        {
            if (detailIcon != null) { detailIcon.sprite = CardIcon(e); detailIcon.enabled = detailIcon.sprite != null; }
            if (detailName != null)
                detailName.text = e.card.displayName + (e.tier > 0 ? " " + CardDatabase.Roman(e.tier) : "");
            if (detailDescription != null)
            {
                string info = e.tier > 0 ? "Kartu pasif " + CardDatabase.ElementName(e.card.element)
                            : (e.key != null ? "Tombol " + e.key + ", " : "") + (e.card.IsOncePerStage ? "1x per stage" : "cooldown " + e.card.cooldown.ToString("0") + " dtk");
                detailDescription.text = (e.tier > 0 ? e.card.DescriptionFor(e.tier) : e.card.description) + "\n" + info;
            }
            if (useButton != null) useButton.gameObject.SetActive(false);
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
            if (cell.index <= CardIndexBase) { selectedCard = CardIndexBase - cell.index; selectedIndex = -1; Refresh(); return; }
            if (cell.index < 0) return;
            selectedIndex = cell.index;
            selectedCard = -1;
            Refresh();
        }

        void UseSelected()
        {
            var inv = Inv;
            if (inv == null || selectedIndex < 0) return;
            CrownCatacombs.Audio.AudioManager.Play(CrownCatacombs.Audio.Sfx.UseItem);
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
