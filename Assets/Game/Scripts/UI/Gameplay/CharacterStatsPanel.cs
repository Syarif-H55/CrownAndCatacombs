using System;
using System.Collections.Generic;
using System.Text;
using CrownCatacombs.Cards;
using CrownCatacombs.Combat;
using CrownCatacombs.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace CrownCatacombs.UI
{
    // Panel Character Stats (tombol C).
    // Sistem level / XP / poin stat sudah dihapus: kekuatan pemain sekarang datang dari kartu.
    // Panel ini menampilkan HP, kartu skill, kartu pasif beserta tingkatnya, efek yang sedang aktif, dan muatan dodge.
    public class CharacterStatsPanel : UIPanel
    {
        // Masih disimpan supaya prefab lama tidak error. Barisnya disembunyikan saat game berjalan.
        [Serializable]
        public class StatRow
        {
            public StatType stat;
            public Text valueText;
            public Button minusButton;
            public Button plusButton;
        }

        [Header("Lama (disembunyikan)")]
        public Text levelLabel;
        public Text levelValue;
        public UIBar levelBar;
        public StatRow[] rows;
        public Text pointsText;
        public Button applyButton;

        [Header("Dipakai")]
        public Text healthValue;
        public UIBar healthBar;
        [Tooltip("Daftar kartu dan efek. Kalau kosong, dibuat otomatis di bawah baris Health.")]
        public Text cardsText;

        CharacterStats bound;
        float nextRefresh;
        readonly List<string> effectLines = new List<string>();

        CharacterStats S => manager != null ? manager.Stats : null;

        protected override void Awake()
        {
            base.Awake();
            HideLegacy();
            if (cardsText == null) cardsText = CreateCardsText();
            // font piksel supaya tajam dan senada dengan kartu
            var db = CardDatabase.Load();
            if (db != null && db.uiFont != null) { cardsText.font = db.uiFont; cardsText.fontSize = 24; cardsText.lineSpacing = 1.1f; }
        }

        void HideLegacy()
        {
            if (levelLabel != null && levelLabel.transform.parent != transform) levelLabel.transform.parent.gameObject.SetActive(false);
            if (rows != null)
                foreach (var r in rows)
                    if (r != null && r.valueText != null)
                    {
                        // valueText -> kotak nilai -> baris stat
                        var row = r.valueText.transform.parent != null ? r.valueText.transform.parent.parent : null;
                        if (row != null && row != transform) row.gameObject.SetActive(false);
                    }
            if (pointsText != null && pointsText.transform.parent != transform) pointsText.transform.parent.gameObject.SetActive(false);
            if (applyButton != null) applyButton.gameObject.SetActive(false);
        }

        Text CreateCardsText()
        {
            var go = new GameObject("CardsText", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var le = go.AddComponent<LayoutElement>();
            le.minHeight = 380f; le.flexibleWidth = 1f;
            var t = go.AddComponent<Text>();
            t.font = healthValue != null ? healthValue.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = 22;
            t.color = new Color32(230, 220, 192, 255);
            t.alignment = TextAnchor.UpperLeft;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        protected override void OnOpened()
        {
            var s = S;
            if (s == bound) return;
            if (bound != null) bound.OnChanged -= Refresh;
            bound = s;
            if (bound != null) bound.OnChanged += Refresh;
        }

        void OnDestroy()
        {
            if (bound != null) bound.OnChanged -= Refresh;
        }

        void Update()
        {
            if (!IsOpen || Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.25f;
            Refresh();
        }

        public override void Refresh()
        {
            var s = S;
            if (s == null)
            {
                if (healthValue != null) healthValue.text = "-";
                if (cardsText != null) cardsText.text = "Data pemain tidak ditemukan";
                return;
            }
            if (healthValue != null) healthValue.text = s.CurrentHP + "/" + s.MaxHP;
            if (healthBar != null) healthBar.SetValue((float)s.CurrentHP / s.MaxHP);
            if (cardsText == null) return;

            var sb = new StringBuilder();
            var book = s.GetComponent<SkillBook>();

            sb.AppendLine("<color=#E8C878>KARTU SKILL</color>");
            for (int i = 0; i < SkillBook.CardSlotCount; i++)
            {
                string key = SkillBook.CardSlotKeys[i];
                var c = book != null ? book.GetEquipped(i) : null;
                if (book != null && i >= book.unlockedCardSlots) sb.AppendLine($"<color=#6E6A66>[{key}]  terkunci, terbuka di Stage {i + 1}</color>");
                else if (c == null) sb.AppendLine($"<color=#8E8880>[{key}]  kosong</color>");
                else
                {
                    string cd = c.IsOncePerStage ? "1x per stage" : $"{c.cooldown:0} dtk";
                    sb.AppendLine($"[{key}]  {c.displayName}  <color=#9E968A>({cd})</color>");
                    sb.AppendLine($"      <size=16><color=#B8AE9E>{c.description}</color></size>");
                }
            }

            sb.AppendLine();
            sb.AppendLine("<color=#E8C878>KARTU PASIF</color>");
            bool any = false;
            for (int i = 0; i < SkillBook.PassiveSlotCount; i++)
            {
                var p = book != null ? book.GetPassive(i) : null;
                if (p == null || p.IsEmpty) continue;
                any = true;
                sb.AppendLine($"{p.card.displayName} {CardDatabase.Roman(p.tier)}");
                sb.AppendLine($"      <size=16><color=#B8AE9E>{p.card.DescriptionFor(p.tier)}</color></size>");
            }
            if (!any) sb.AppendLine("<color=#8E8880>Belum ada. Buka chest (tombol E) untuk mendapat kartu pasif.</color>");

            effectLines.Clear();
            var fx = s.GetComponent<CardEffects>();
            if (fx != null) fx.DescribeActive(effectLines);
            var combat = s.GetComponent<PlayerCombat>();
            if (combat != null) effectLines.Add($"Dodge  {combat.DodgeChargesLeft}/{combat.dodgeCharges} muatan, isi ulang {combat.dodgeRecharge * combat.dodgeRechargeMultiplier:0.##} dtk");

            sb.AppendLine();
            sb.AppendLine("<color=#E8C878>EFEK SAAT INI</color>");
            foreach (var line in effectLines) sb.AppendLine("<size=16>" + line + "</size>");

            cardsText.text = sb.ToString();
        }
    }
}
