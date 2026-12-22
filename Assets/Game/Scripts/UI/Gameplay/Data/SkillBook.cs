using System;
using System.Collections.Generic;
using UnityEngine;

namespace CrownCatacombs.Gameplay
{
    // Daftar skill pemain: 3 slot kartu skill aktif (tombol 1, 2, 3) dan 3 slot kartu pasif bertingkat. Pasang di objek Player.
    // Sistem kartu cukup mendengarkan OnCardUsed untuk menjalankan efek kartunya.
    [DisallowMultipleComponent]
    public class SkillBook : MonoBehaviour
    {
        public const int CardSlotCount = 3;
        public const int PassiveSlotCount = 3;
        public static readonly string[] CardSlotKeys = { "1", "2", "3" };

        [Serializable]
        public class PassiveSlot
        {
            public SkillData card;
            [Range(1, 3)] public int tier = 1;
            public bool IsEmpty => card == null;
        }

        [Tooltip("Serangan dasar: Slash (LMB), Dodge (Space), Parry (RMB).")]
        public List<SkillData> basicSkills = new List<SkillData>();
        [Tooltip("Semua kartu yang sudah dimiliki pemain.")]
        public List<SkillData> ownedCards = new List<SkillData>();
        [Tooltip("Kartu yang terpasang di slot 1, 2, 3.")]
        public SkillData[] equippedCards = new SkillData[CardSlotCount];
        [Tooltip("Berapa slot kartu skill yang sudah terbuka (1 di Stage 1, 2 di Stage 2, 3 di Stage 3). Diatur sistem kartu.")]
        [Range(0, CardSlotCount)] public int unlockedCardSlots = CardSlotCount;
        [Tooltip("Kartu pasif yang terpasang (efek otomatis).")]
        public PassiveSlot[] passives = new PassiveSlot[PassiveSlotCount];
        [Tooltip("Jumlah kotak 'Locked' yang ditampilkan di panel Skills.")]
        [Min(0)] public int lockedSlotsShown = 3;

        public event Action OnChanged;
        public event Action<int, SkillData> OnCardUsed;      // (indeks slot, kartu)

        readonly float[] cooldownEnd = new float[CardSlotCount];

        void Awake() { FixArray(); }
        void OnValidate() { FixArray(); }

        void FixArray()
        {
            if (equippedCards == null || equippedCards.Length != CardSlotCount)
            {
                var a = new SkillData[CardSlotCount];
                if (equippedCards != null) Array.Copy(equippedCards, a, Mathf.Min(equippedCards.Length, CardSlotCount));
                equippedCards = a;
            }
            if (passives == null || passives.Length != PassiveSlotCount)
            {
                var p = new PassiveSlot[PassiveSlotCount];
                if (passives != null) Array.Copy(passives, p, Mathf.Min(passives.Length, PassiveSlotCount));
                passives = p;
            }
            for (int i = 0; i < passives.Length; i++) if (passives[i] == null) passives[i] = new PassiveSlot();
        }

        public SkillData GetEquipped(int slot)
        {
            return slot >= 0 && slot < CardSlotCount ? equippedCards[slot] : null;
        }

        public int EquippedCount
        {
            get { int n = 0; foreach (var c in equippedCards) if (c != null) n++; return n; }
        }

        public int SlotOf(SkillData card)
        {
            if (card == null) return -1;
            for (int i = 0; i < CardSlotCount; i++) if (equippedCards[i] == card) return i;
            return -1;
        }

        public void Equip(int slot, SkillData card)
        {
            if (slot < 0 || slot >= CardSlotCount) return;
            int old = SlotOf(card);
            if (old >= 0) equippedCards[old] = null;
            equippedCards[slot] = card;
            cooldownEnd[slot] = 0f;
            Notify();
        }

        // Pasang ke slot kosong pertama. False kalau semua slot penuh.
        public bool EquipToFreeSlot(SkillData card)
        {
            if (card == null) return false;
            if (SlotOf(card) >= 0) return true;
            for (int i = 0; i < CardSlotCount; i++)
                if (equippedCards[i] == null) { Equip(i, card); return true; }
            return false;
        }

        public void Unequip(int slot)
        {
            if (slot < 0 || slot >= CardSlotCount || equippedCards[slot] == null) return;
            equippedCards[slot] = null;
            Notify();
        }

        // Panggil saat pemain mendapat kartu baru (misalnya dari chest).
        public void AddCard(SkillData card, bool autoEquip = true)
        {
            if (card == null) return;
            if (!ownedCards.Contains(card)) ownedCards.Add(card);
            if (autoEquip) EquipToFreeSlot(card);
            Notify();
        }

        public bool TryUseCard(int slot)
        {
            var card = GetEquipped(slot);
            if (card == null || Time.time < cooldownEnd[slot]) return false;
            cooldownEnd[slot] = card.IsOncePerStage ? float.MaxValue : Time.time + card.cooldown;
            OnCardUsed?.Invoke(slot, card);
            return true;
        }

        // Dipanggil saat stage dimulai / diulang: semua kartu siap dipakai lagi.
        public void ResetCooldown(int slot)
        {
            if (slot >= 0 && slot < cooldownEnd.Length) cooldownEnd[slot] = 0f;
        }

        public void ResetCooldowns()
        {
            for (int i = 0; i < cooldownEnd.Length; i++) cooldownEnd[i] = 0f;
        }

        // ---------- Pasif ----------

        public PassiveSlot GetPassive(int slot)
        {
            FixArray();
            return slot >= 0 && slot < PassiveSlotCount ? passives[slot] : null;
        }

        public int PassiveCount
        {
            get { FixArray(); int n = 0; foreach (var p in passives) if (!p.IsEmpty) n++; return n; }
        }

        // Tingkat kartu pasif dengan efek ini yang sedang terpasang (0 = tidak ada).
        public int PassiveTier(string effectId)
        {
            FixArray();
            foreach (var p in passives) if (!p.IsEmpty && p.card.effectId == effectId) return p.tier;
            return 0;
        }

        public int PassiveSlotOf(SkillData card)
        {
            FixArray();
            for (int i = 0; i < PassiveSlotCount; i++) if (passives[i].card == card) return i;
            return -1;
        }

        public void SetPassive(int slot, SkillData card, int tier)
        {
            FixArray();
            if (slot < 0 || slot >= PassiveSlotCount) return;
            passives[slot].card = card;
            passives[slot].tier = Mathf.Clamp(tier, 1, 3);
            Notify();
        }

        public int FirstFreePassiveSlot()
        {
            FixArray();
            for (int i = 0; i < PassiveSlotCount; i++) if (passives[i].IsEmpty) return i;
            return -1;
        }

        public int FirstFreeCardSlot()
        {
            for (int i = 0; i < CardSlotCount; i++) if (equippedCards[i] == null) return i;
            return -1;
        }

        // Kosongkan semua kartu (dipakai saat isi kartu diambil dari RunState).
        public void ClearCards()
        {
            FixArray();
            ownedCards.Clear();
            for (int i = 0; i < CardSlotCount; i++) equippedCards[i] = null;
            for (int i = 0; i < PassiveSlotCount; i++) { passives[i].card = null; passives[i].tier = 1; }
            ResetCooldowns();
            Notify();
        }

        // 1 = baru dipakai, 0 = siap dipakai.
        public float GetCooldown01(int slot)
        {
            var card = GetEquipped(slot);
            if (card == null || card.cooldown <= 0f) return 0f;
            return Mathf.Clamp01((cooldownEnd[slot] - Time.time) / card.cooldown);
        }

        public void Notify() { OnChanged?.Invoke(); }
    }
}
