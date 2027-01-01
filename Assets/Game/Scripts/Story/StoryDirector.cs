using System.Collections;
using System.Collections.Generic;
using CrownCatacombs.Audio;
using CrownCatacombs.Cards;
using CrownCatacombs.Core;
using CrownCatacombs.Gameplay;
using CrownCatacombs.Stage;
using CrownCatacombs.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrownCatacombs.Story
{
    // Menentukan kapan dialog diputar. Dibuat otomatis di setiap scene stage (tidak perlu dipasang di scene).
    // Kalimatnya ada di DialogueScript, tampilannya di DialogueBox.
    //
    // Stage 1 : judul -> pilih kartu -> dialog masuk -> pintu terkunci -> suara Demon King -> monster muncul -> Alaric -> bertarung.
    // Stage 3 : Demon King selesai bangkit -> dialog -> bertarung; HP setengah -> dialog; kalah -> dialog; putri sampai di Alaric -> dialog.
    //
    // Selama dialog game dijeda dan pemain dikunci. Tiap adegan hanya diputar sekali per stage: kalau pemain mati dan
    // mengulang, dialog yang sudah dilihat tidak diputar lagi.
    public class StoryDirector : MonoBehaviour
    {
        const float BattleInputDelay = 0.6f;     // di tengah pertarungan pemain masih menekan tombol serang
        const float NormalInputDelay = 0.25f;

        static StoryDirector instance;

        StageFlow flow;
        StageController stage;
        PrincessCage cage;
        DialogueBox box;
        Coroutine defeatRoutine;
        bool introPending, locked;
        readonly HashSet<string> seen = new HashSet<string>();
        readonly List<Renderer> hiddenCage = new List<Renderer>();

        // ---------- dipanggil dari gameplay ----------

        public static void BossAwakened()
        {
            if (instance != null) instance.StartCoroutine(instance.PlayOnce("before", DialogueScript.BossBefore, BattleInputDelay));
        }

        public static void BossHalfHp()
        {
            if (instance != null) instance.StartCoroutine(instance.PlayOnce("half", DialogueScript.BossHalfHp, BattleInputDelay));
        }

        public static void BossDefeated(GameObject boss)
        {
            if (instance != null) instance.defeatRoutine = instance.StartCoroutine(instance.DefeatRoutine(boss));
        }

        public static void PrincessReunited()
        {
            if (instance != null) instance.StartCoroutine(instance.PlayOnce("freed", DialogueScript.PrincessFreed, NormalInputDelay));
        }

        // ---------- pemasangan ----------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            var stageFlow = FindAnyObjectByType<StageFlow>();
            if (stageFlow == null) return;
            var d = new GameObject("StoryDirector").AddComponent<StoryDirector>();
            d.flow = stageFlow;
            d.stage = stageFlow.GetComponent<StageController>();
            // sceneLoaded dipanggil sebelum Start(), jadi monster bisa ditahan sampai dialog pembuka selesai.
            if (stageFlow.StageNumber == 1 && d.stage != null && d.stage.autoStart)
            {
                d.stage.autoStart = false;
                d.introPending = true;
            }
        }

        void Awake() { instance = this; }
        void OnEnable() { StageFlow.StageRestarted += HandleRestart; }
        void OnDisable() { StageFlow.StageRestarted -= HandleRestart; }

        void OnDestroy()
        {
            Unlock();
            if (instance == this) instance = null;
        }

        IEnumerator Start()
        {
            yield return null;
            if (introPending) yield return Stage1Intro();
            else if (flow.StageNumber == 3 && DialogueScript.Scenario == Stage3Scenario.CageHidden) HideCage();
        }

        // ---------- Stage 1 ----------

        IEnumerator Stage1Intro()
        {
            var cards = FindAnyObjectByType<CardRunDirector>();
            while (cards != null && !cards.StartupDone) yield return null;

            yield return Play(DialogueScript.Stage1Enter, NormalInputDelay, true);

            if (stage.entranceDoor != null) stage.entranceDoor.Lock();
            AudioManager.Play(Sfx.DoorOpen);
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Play(DialogueScript.Stage1DoorSealed, NormalInputDelay, true);

            stage.BeginStage();
            yield return new WaitForSecondsRealtime(0.5f);      // monster terlihat dulu
            yield return Play(DialogueScript.Stage1Fight, NormalInputDelay, false);
        }

        // ---------- Stage 3 ----------

        IEnumerator DefeatRoutine(GameObject boss)
        {
            yield return new WaitForSeconds(1f);                // animasi roboh
            yield return PlayOnce("defeated", DialogueScript.BossDefeated, BattleInputDelay);

            if (hiddenCage.Count > 0)
            {
                while (boss != null) yield return null;         // lenyap menjadi abu
                RevealCage();
                yield return new WaitForSeconds(0.9f);
                yield return PlayOnce("revealed", DialogueScript.HiddenRevealed, NormalInputDelay);
            }
            defeatRoutine = null;
        }

        void HideCage()
        {
            cage = FindAnyObjectByType<PrincessCage>();
            if (cage == null || cage.IsOpen) return;
            hiddenCage.Clear();
            AddRenderers(cage.gameObject);
            if (cage.cageRenderer != null) AddRenderers(cage.cageRenderer.gameObject);
            foreach (var r in hiddenCage) r.enabled = false;
            cage.OnPrincessFreed.RemoveListener(RevealCage);
            cage.OnPrincessFreed.AddListener(RevealCage);       // pengaman kalau sangkar dibuka lewat tombol debug
        }

        void AddRenderers(GameObject root)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                if (r.enabled && !hiddenCage.Contains(r)) hiddenCage.Add(r);
        }

        void RevealCage()
        {
            if (hiddenCage.Count == 0) return;
            foreach (var r in hiddenCage) if (r != null) r.enabled = true;
            hiddenCage.Clear();
            Vector3 p = cage.transform.position + Vector3.up * 0.5f;
            CardVfx.Wisps(p, 16, 0.6f);
            CardVfx.LightFlash(p, new Color(0.7f, 0.4f, 1f), 3.5f, 2f, 0.9f);
        }

        void HandleRestart()
        {
            // Pemain mati bersamaan dengan Demon King: adegan kemenangan dibatalkan dan boleh diputar lagi nanti.
            if (defeatRoutine != null) { StopCoroutine(defeatRoutine); defeatRoutine = null; }
            seen.Remove("defeated");
            seen.Remove("revealed");
            if (flow.StageNumber == 3 && DialogueScript.Scenario == Stage3Scenario.CageHidden && hiddenCage.Count == 0) HideCage();
        }

        // ---------- pemutar ----------

        IEnumerator PlayOnce(string id, DialogueLine[] lines, float inputDelay)
        {
            if (seen.Contains(id) || !PlayerAlive()) yield break;
            seen.Add(id);
            yield return Play(lines, inputDelay, false);
        }

        // keepLocked: pemain tetap dikunci setelahnya karena adegannya masih berlanjut.
        IEnumerator Play(DialogueLine[] lines, float inputDelay, bool keepLocked)
        {
            while (Transitioning || (!locked && UIPanelManager.IsAnyPanelOpen)) yield return null;
            locked = true;
            UIPanelManager.ModalOpen = true;
            Time.timeScale = 0f;
            if (box == null) box = DialogueBox.Create(transform);

            yield return box.Run(lines, inputDelay);

            yield return null;                                  // tombol "lanjut" terakhir tidak ikut jadi serangan / dodge
            if (keepLocked) Time.timeScale = 1f;
            else Unlock();
        }

        void Unlock()
        {
            if (!locked) return;
            locked = false;
            UIPanelManager.ModalOpen = false;
            if (!Transitioning) Time.timeScale = 1f;            // saat pindah scene, waktu diatur SceneFlow
        }

        static bool Transitioning { get { return SceneFlow.Instance != null && SceneFlow.Instance.IsTransitioning; } }

        static bool PlayerAlive()
        {
            var p = GameObject.FindWithTag("Player");
            var stats = p != null ? p.GetComponent<CharacterStats>() : null;
            return stats == null || stats.CurrentHP > 0;
        }
    }
}
