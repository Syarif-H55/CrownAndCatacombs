using System;
using UnityEngine;

namespace CrownCatacombs.Gameplay
{
    public enum StatType { Strength = 0, Agility = 1, Defense = 2, Vitality = 3 }

    // Level, XP, HP, dan 4 stat pemain. Pasang di objek Player.
    // Script lain cukup memanggil TakeDamage / Heal / AddXP, UI akan ikut berubah sendiri.
    [DisallowMultipleComponent]
    public class CharacterStats : MonoBehaviour
    {
        public const int StatCount = 4;

        [Header("Identitas")]
        public string characterName = "Prince Alaric";

        [Header("Level")]
        [Min(1)] public int level = 1;
        [Min(0)] public int currentXP = 0;
        [Tooltip("XP yang dibutuhkan dari level 1 ke level 2.")]
        public int baseXPToNext = 100;
        [Tooltip("Tambahan XP yang dibutuhkan untuk setiap level berikutnya.")]
        public int xpGrowthPerLevel = 100;
        [Tooltip("Poin stat yang didapat setiap naik level.")]
        public int pointsPerLevel = 3;

        [Header("Stat")]
        public int strength = 5;
        public int agility = 5;
        public int defense = 5;
        public int vitality = 5;
        [Min(0)] public int unspentPoints = 0;

        [Header("HP")]
        public int baseMaxHP = 50;
        [Tooltip("Setiap 1 Vitality menambah Max HP sebanyak ini.")]
        public int hpPerVitality = 10;
        [Tooltip("-1 = mulai dengan HP penuh.")]
        [SerializeField] int currentHP = -1;

        // Dipasang oleh PlayerCombat: menyaring damage yang masuk (dodge = kebal, parry = dibatalkan, kartu = dikurangi).
        // Mengembalikan damage akhir; 0 berarti serangan dibatalkan.
        [NonSerialized] public Func<int, int> incomingDamageFilter;

        public event Action OnChanged;
        public event Action OnLevelUp;
        public event Action OnDied;

        public int XPToNextLevel => Mathf.Max(1, baseXPToNext + xpGrowthPerLevel * (level - 1));
        public int MaxHP => Mathf.Max(1, baseMaxHP + vitality * hpPerVitality + bonusMaxHP);

        // Tambahan / pengurangan HP maksimal dari kartu (Iron Veins, Oath of the Crown). Diatur oleh CardEffects.
        [NonSerialized] public int bonusMaxHP;

        public void SetBonusMaxHP(int value)
        {
            int oldMax = MaxHP;
            bonusMaxHP = value;
            int diff = MaxHP - oldMax;
            currentHP = Mathf.Clamp(currentHP + Mathf.Max(0, diff), 0, MaxHP);   // naik: HP ikut naik, turun: dipotong
            Notify();
        }
        public int CurrentHP => currentHP;
        public bool IsDead => currentHP <= 0;

        void Awake()
        {
            if (currentHP < 0 || currentHP > MaxHP) currentHP = MaxHP;
        }

        public int GetStat(StatType t)
        {
            switch (t)
            {
                case StatType.Strength: return strength;
                case StatType.Agility: return agility;
                case StatType.Defense: return defense;
                default: return vitality;
            }
        }

        void AddToStat(StatType t, int amount)
        {
            switch (t)
            {
                case StatType.Strength: strength += amount; break;
                case StatType.Agility: agility += amount; break;
                case StatType.Defense: defense += amount; break;
                default: vitality += amount; break;
            }
        }

        public void TakeDamage(int amount)
        {
            if (amount <= 0 || IsDead) return;
            if (incomingDamageFilter != null) amount = incomingDamageFilter(amount);
            if (amount <= 0) return;
            currentHP = Mathf.Max(0, currentHP - amount);
            Notify();
            if (currentHP == 0) OnDied?.Invoke();
        }

        public void Heal(int amount)
        {
            if (amount <= 0 || IsDead) return;
            currentHP = Mathf.Min(MaxHP, currentHP + amount);
            Notify();
        }

        public void SetHealth(int value)
        {
            currentHP = Mathf.Clamp(value, 0, MaxHP);
            Notify();
        }

        public void FullHeal() { SetHealth(MaxHP); }

        public void AddXP(int amount)
        {
            if (amount <= 0) return;
            currentXP += amount;
            while (currentXP >= XPToNextLevel)
            {
                currentXP -= XPToNextLevel;
                level++;
                unspentPoints += pointsPerLevel;
                OnLevelUp?.Invoke();
            }
            Notify();
        }

        // Dipanggil tombol Apply di panel Character Stats.
        // added[i] = jumlah poin untuk StatType i. Mengembalikan false kalau poinnya tidak cukup.
        public bool ApplyPoints(int[] added)
        {
            if (added == null || added.Length < StatCount) return false;
            int total = 0;
            for (int i = 0; i < StatCount; i++)
            {
                if (added[i] < 0) return false;
                total += added[i];
            }
            if (total == 0 || total > unspentPoints) return false;

            int oldMax = MaxHP;
            for (int i = 0; i < StatCount; i++) AddToStat((StatType)i, added[i]);
            unspentPoints -= total;
            currentHP = Mathf.Min(MaxHP, currentHP + Mathf.Max(0, MaxHP - oldMax));
            Notify();
            return true;
        }

        public void Notify() { OnChanged?.Invoke(); }

        // Tombol uji: klik kanan komponen CharacterStats di Inspector saat Play.
        [ContextMenu("Debug: Tambah 100 XP")] void DebugAddXP() { AddXP(100); }
        [ContextMenu("Debug: Kena damage 20")] void DebugDamage() { TakeDamage(20); }
        [ContextMenu("Debug: HP penuh")] void DebugFullHeal() { FullHeal(); }

        void OnValidate()
        {
            if (Application.isPlaying) Notify();
        }
    }
}
