using System.Collections.Generic;
using CrownCatacombs.Gameplay;
using UnityEngine;

namespace CrownCatacombs.Cards
{
    // Kartu pemain selama satu kali main (Stage 1 sampai kembali ke Main Menu).
    // Player dibuat ulang di setiap scene stage, jadi isi kartu disimpan di sini lalu dipasang lagi ke SkillBook.
    // Saat pemain mati dan stage diulang, isi kartu dikembalikan ke kondisi awal stage (kartu dari chest stage itu hilang).
    public static class RunState
    {
        public struct Passive { public SkillData card; public int tier; }

        class Data
        {
            public List<SkillData> owned = new List<SkillData>();
            public SkillData[] equipped = new SkillData[SkillBook.CardSlotCount];
            public Passive[] passives = new Passive[SkillBook.PassiveSlotCount];

            public Data Clone()
            {
                var d = new Data();
                d.owned.AddRange(owned);
                System.Array.Copy(equipped, d.equipped, equipped.Length);
                System.Array.Copy(passives, d.passives, passives.Length);
                return d;
            }
        }

        static Data now = new Data();
        static Data snapshot = new Data();
        static bool applying;

        public static int Stage { get; private set; }
        public static IReadOnlyList<SkillData> Owned => now.owned;
        public static int OwnedCount => now.owned.Count;
        public static Passive GetPassive(int i) => now.passives[i];

        // Mulai permainan baru (dari Stage 1).
        public static void Reset()
        {
            now = new Data();
            snapshot = new Data();
            Stage = 0;
        }

        public static void BeginStage(int stage) { Stage = stage; Snapshot(); }
        public static void Snapshot() { snapshot = now.Clone(); }
        public static void RestoreSnapshot() { now = snapshot.Clone(); }

        // ---------- SkillBook <-> RunState ----------

        public static void ApplyTo(SkillBook book)
        {
            if (book == null) return;
            applying = true;
            book.ClearCards();
            book.ownedCards.AddRange(now.owned);
            for (int i = 0; i < SkillBook.CardSlotCount; i++) book.equippedCards[i] = now.equipped[i];
            for (int i = 0; i < SkillBook.PassiveSlotCount; i++)
                if (now.passives[i].card != null) book.SetPassive(i, now.passives[i].card, now.passives[i].tier);
            applying = false;
            book.Notify();
        }

        // Pemain mengubah susunan kartu di panel Skills: simpan susunan baru.
        public static void CaptureFrom(SkillBook book)
        {
            if (applying || book == null) return;
            now.owned.Clear();
            foreach (var c in book.ownedCards) if (c != null && !now.owned.Contains(c)) now.owned.Add(c);
            for (int i = 0; i < SkillBook.CardSlotCount; i++) now.equipped[i] = book.GetEquipped(i);
            for (int i = 0; i < SkillBook.PassiveSlotCount; i++)
            {
                var p = book.GetPassive(i);
                now.passives[i] = p == null || p.IsEmpty ? default : new Passive { card = p.card, tier = p.tier };
            }
        }

        // ---------- Perubahan dari layar kartu ----------

        public static void AddActive(SkillData card, SkillBook book)
        {
            if (card == null || now.owned.Contains(card)) return;
            now.owned.Add(card);
            for (int i = 0; i < now.equipped.Length; i++)
                if (now.equipped[i] == null) { now.equipped[i] = card; break; }
            ApplyTo(book);
        }

        public static void SetPassive(int slot, SkillData card, int tier, SkillBook book)
        {
            if (slot < 0 || slot >= now.passives.Length) return;
            now.passives[slot] = card == null ? default : new Passive { card = card, tier = Mathf.Clamp(tier, 1, 3) };
            ApplyTo(book);
        }

        public static int PassiveSlotOf(SkillData card)
        {
            if (card == null) return -1;
            for (int i = 0; i < now.passives.Length; i++) if (now.passives[i].card == card) return i;
            return -1;
        }

        public static int FreePassiveSlotCount()
        {
            int n = 0;
            for (int i = 0; i < now.passives.Length; i++) if (now.passives[i].card == null) n++;
            return n;
        }

        public static int FreePassiveSlot()
        {
            for (int i = 0; i < now.passives.Length; i++) if (now.passives[i].card == null) return i;
            return -1;
        }
    }
}
