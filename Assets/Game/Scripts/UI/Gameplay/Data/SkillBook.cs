using System;
using System.Collections.Generic;
using UnityEngine;

namespace CrownCatacombs.Gameplay
{
    // Daftar skill pemain dan 4 slot kartu aktif (tombol 1, 2, 3, Q). Pasang di objek Player.
    // Sistem kartu cukup mendengarkan OnCardUsed untuk menjalankan efek kartunya.
    [DisallowMultipleComponent]
    public class SkillBook : MonoBehaviour
    {
        public const int CardSlotCount = 4;
        public static readonly string[] CardSlotKeys = { "1", "2", "3", "Q" };

        [Tooltip("Serangan dasar: Slash (LMB), Dodge (Space), Parry (RMB).")]
        public List<SkillData> basicSkills = new List<SkillData>();
        [Tooltip("Semua kartu yang sudah dimiliki pemain.")]
        public List<SkillData> ownedCards = new List<SkillData>();
        [Tooltip("Kartu yang terpasang di slot 1, 2, 3, Q.")]
        public SkillData[] equippedCards = new SkillData[CardSlotCount];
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
            cooldownEnd[slot] = Time.time + card.cooldown;
            OnCardUsed?.Invoke(slot, card);
            return true;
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
