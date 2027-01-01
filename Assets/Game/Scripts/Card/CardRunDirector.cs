using System.Collections;
using System.Collections.Generic;
using CrownCatacombs.Combat;
using CrownCatacombs.Core;
using CrownCatacombs.Gameplay;
using CrownCatacombs.Stage;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrownCatacombs.Cards
{
    // Mengatur sistem kartu di setiap scene stage. Dibuat otomatis (tidak perlu dipasang di scene).
    // - Main Menu dibuka: kartu direset (permainan baru).
    // - Stage dimulai: kartu dari stage sebelumnya dipasang lagi ke Player, slot skill terbuka sesuai stage,
    //   lalu setelah judul stage hilang pemain memilih kartu skill bila jumlahnya masih kurang dari nomor stage.
    // - Pemain mati: kartu dikembalikan ke kondisi awal stage.
    public class CardRunDirector : MonoBehaviour
    {
        StageFlow flow;
        SkillBook book;
        CardEffects effects;
        int stageNumber = 1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            StageController.ChestCreated -= OnChestCreated;
            StageController.ChestCreated += OnChestCreated;
        }

        static void OnChestCreated(GameObject chest, StageController stage)
        {
            if (chest != null && chest.GetComponent<CardChest>() == null) chest.AddComponent<CardChest>();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            var stageFlow = Object.FindAnyObjectByType<StageFlow>();
            if (stageFlow == null)
            {
                if (Object.FindAnyObjectByType<StageController>() == null) RunState.Reset();   // Main Menu: permainan baru
                return;
            }
            if (Object.FindAnyObjectByType<CardRunDirector>() != null) return;
            var go = new GameObject("CardRunDirector");
            go.AddComponent<CardRunDirector>().flow = stageFlow;
        }

        void OnEnable() { StageFlow.StageRestarted += HandleRestart; }
        void OnDisable()
        {
            StageFlow.StageRestarted -= HandleRestart;
            if (book != null) book.OnChanged -= HandleBookChanged;
        }

        // true setelah pilihan kartu di awal stage selesai. Dialog pembuka (StoryDirector) menunggu ini.
        public bool StartupDone { get; private set; }

        IEnumerator Start()
        {
            yield return Setup();
            StartupDone = true;
        }

        IEnumerator Setup()
        {
            if (flow == null) flow = FindAnyObjectByType<StageFlow>();
            stageNumber = flow != null ? Mathf.Clamp(flow.StageNumber, 1, 3) : 1;
            if (stageNumber == 1 && RunState.Stage != 1) RunState.Reset();

            // tunggu Player beserta SkillBook (dipasang oleh UI tim)
            GameObject player = null;
            for (float t = 0f; t < 5f; t += Time.unscaledDeltaTime)
            {
                player = GameObject.FindWithTag("Player");
                if (player != null && player.GetComponent<SkillBook>() != null) break;
                yield return null;
            }
            if (player == null) { Debug.LogWarning("CardRunDirector: Player tidak ditemukan."); yield break; }

            book = player.GetComponent<SkillBook>();
            if (book == null) book = player.AddComponent<SkillBook>();
            if (player.GetComponent<CharacterStats>() == null) player.AddComponent<CharacterStats>();
            effects = player.GetComponent<CardEffects>();
            if (effects == null && player.GetComponent<PlayerCombat>() != null) effects = player.AddComponent<CardEffects>();

            RunState.BeginStage(stageNumber);
            book.unlockedCardSlots = stageNumber;
            RunState.ApplyTo(book);
            book.OnChanged += HandleBookChanged;
            if (effects != null) effects.OnStageStart();
            FullHeal(player);

            var db = CardDatabase.Load();
            if (db == null) { Debug.LogWarning("CardRunDirector: CardDatabase belum dibuat. Jalankan Tools > Cards > Build Card Data."); yield break; }

            // tunggu judul stage selesai
            yield return null;
            while (SceneFlow.Instance != null && SceneFlow.Instance.IsTransitioning) yield return null;
            yield return new WaitForSecondsRealtime(0.25f);

            while (RunState.OwnedCount < stageNumber)
            {
                var options = RollActives(db, 3);
                if (options.Count == 0) break;
                int slot = RunState.OwnedCount + 1;
                bool done = false;
                string sub = stageNumber == 1 && slot == 1
                    ? "Your first card. Press 1 to use it"
                    : $"Skill slot {slot} unlocked. Press {slot} to use this card";
                CardChoiceUI.ShowPick(options, "Choose a Skill Card", sub, card => { RunState.AddActive(card, book); done = true; });
                while (!done) yield return null;
            }
            RunState.Snapshot();   // pilihan di awal stage tidak hilang kalau pemain mati
        }

        // 3 kartu skill acak dari elemen yang berbeda, belum dimiliki.
        static List<SkillData> RollActives(CardDatabase db, int count)
        {
            var byElement = new Dictionary<CardElement, List<SkillData>>();
            foreach (var c in db.actives)
            {
                if (c == null || Contains(RunState.Owned, c)) continue;
                if (!byElement.TryGetValue(c.element, out var list)) byElement[c.element] = list = new List<SkillData>();
                list.Add(c);
            }
            var elements = new List<CardElement>(byElement.Keys);
            Shuffle(elements);
            var result = new List<SkillData>();
            foreach (var e in elements)
            {
                if (result.Count >= count) break;
                var list = byElement[e];
                result.Add(list[Random.Range(0, list.Count)]);
            }
            return result;
        }

        static bool Contains(IReadOnlyList<SkillData> list, SkillData c)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == c) return true;
            return false;
        }

        static void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        void HandleBookChanged() { RunState.CaptureFrom(book); }

        void HandleRestart()
        {
            if (book == null) return;
            if (CardChoiceUI.IsOpen) Destroy(FindAnyObjectByType<CardChoiceUI>().gameObject);
            RunState.RestoreSnapshot();
            RunState.ApplyTo(book);
            if (effects != null) effects.OnStageStart();
        }

        static void FullHeal(GameObject player)
        {
            var stats = player.GetComponent<CharacterStats>();
            if (stats != null) stats.FullHeal();
        }
    }
}
