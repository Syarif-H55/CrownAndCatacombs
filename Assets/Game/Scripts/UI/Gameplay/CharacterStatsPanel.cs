using System;
using CrownCatacombs.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace CrownCatacombs.UI
{
    // Panel Character Stats: level, HP, 4 stat dengan tombol - / +, sisa poin, dan tombol Apply.
    public class CharacterStatsPanel : UIPanel
    {
        [Serializable]
        public class StatRow
        {
            public StatType stat;
            public Text valueText;
            public Button minusButton;
            public Button plusButton;
        }

        public Text levelLabel;
        public Text levelValue;
        public UIBar levelBar;
        public Text healthValue;
        public UIBar healthBar;
        public StatRow[] rows;
        public Text pointsText;
        public Button applyButton;

        public Color normalValueColor = new Color32(230, 220, 192, 255);
        public Color pendingValueColor = new Color32(120, 220, 120, 255);

        readonly int[] pending = new int[CharacterStats.StatCount];
        CharacterStats bound;

        CharacterStats S => manager != null ? manager.Stats : null;

        protected override void Awake()
        {
            base.Awake();
            if (rows != null)
                foreach (var row in rows)
                {
                    var r = row;
                    if (r.minusButton != null) r.minusButton.onClick.AddListener(() => Change(r.stat, -1));
                    if (r.plusButton != null) r.plusButton.onClick.AddListener(() => Change(r.stat, +1));
                }
            if (applyButton != null) applyButton.onClick.AddListener(Apply);
        }

        protected override void OnOpened()
        {
            Array.Clear(pending, 0, pending.Length);
            var s = S;
            if (s == bound) return;
            if (bound != null) bound.OnChanged -= Refresh;
            bound = s;
            if (bound != null) bound.OnChanged += Refresh;
        }

        protected override void OnClosed()
        {
            Array.Clear(pending, 0, pending.Length);   // poin yang belum di-Apply dibatalkan
        }

        void OnDestroy()
        {
            if (bound != null) bound.OnChanged -= Refresh;
        }

        int PendingTotal
        {
            get { int n = 0; foreach (var p in pending) n += p; return n; }
        }

        void Change(StatType t, int delta)
        {
            var s = S;
            if (s == null) return;
            int i = (int)t;
            if (delta > 0 && PendingTotal >= s.unspentPoints) return;
            if (delta < 0 && pending[i] <= 0) return;
            pending[i] += delta;
            Refresh();
        }

        void Apply()
        {
            var s = S;
            if (s == null || PendingTotal == 0) return;
            var copy = (int[])pending.Clone();
            Array.Clear(pending, 0, pending.Length);
            if (!s.ApplyPoints(copy)) Array.Copy(copy, pending, pending.Length);
            Refresh();
        }

        public override void Refresh()
        {
            var s = S;
            if (s == null)
            {
                if (levelLabel != null) levelLabel.text = "Level -";
                if (pointsText != null) pointsText.text = "No CharacterStats found";
                return;
            }

            if (levelLabel != null) levelLabel.text = "Level " + s.level;
            if (levelValue != null) levelValue.text = s.currentXP + "/" + s.XPToNextLevel;
            if (levelBar != null) levelBar.SetValue((float)s.currentXP / s.XPToNextLevel);
            if (healthValue != null) healthValue.text = s.CurrentHP + "/" + s.MaxHP;
            if (healthBar != null) healthBar.SetValue((float)s.CurrentHP / s.MaxHP);

            int left = s.unspentPoints - PendingTotal;
            if (rows != null)
                foreach (var r in rows)
                {
                    int p = pending[(int)r.stat];
                    if (r.valueText != null)
                    {
                        r.valueText.text = (s.GetStat(r.stat) + p).ToString();
                        r.valueText.color = p > 0 ? pendingValueColor : normalValueColor;
                    }
                    if (r.minusButton != null) r.minusButton.interactable = p > 0;
                    if (r.plusButton != null) r.plusButton.interactable = left > 0;
                }

            if (pointsText != null) pointsText.text = "Points Left: " + left;
            if (applyButton != null) applyButton.interactable = PendingTotal > 0;
        }
    }
}
