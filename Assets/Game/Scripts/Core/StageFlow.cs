using System.Collections;
using CrownCatacombs.Gameplay;
using CrownCatacombs.Player;
using CrownCatacombs.Stage;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CrownCatacombs.Core
{
    // Menyambung stage: pasang di objek yang sama dengan StageController.
    // - Saat stage dibuka: layar judul ("Stage 1" + nama stage).
    // - Saat pemain masuk pintu keluar: pindah ke scene berikutnya (atau kembali ke main menu).
    // - Saat HP pemain habis: animasi death, layar hitam, stage diulang dengan HP penuh (sesuai GDD).
    // - F9 (hanya Editor / development build): langsung lompat ke scene berikutnya, untuk presentasi.
    [RequireComponent(typeof(StageController))]
    public class StageFlow : MonoBehaviour
    {
        [Header("Stage ini")]
        public string stageLabel = "Stage 1";
        public string stageName = "Ancient Temple";

        [Header("Setelah keluar")]
        [Tooltip("Scene berikutnya. Kosong = kembali ke main menu.")]
        public string nextScene = "Stage2";
        public string nextLabel = "Stage 2";
        public string nextName = "Shadow Fortress";
        public string menuScene = "MainMenu";

        [Header("Mati")]
        public float deathDelay = 1.6f;          // waktu untuk animasi death sebelum layar hitam

        [Header("Tampilan")]
        public Font titleFont;                    // diisi oleh Tools > Stage > Setup Stage Flow

        [Header("Presentasi")]
        public bool enableSkipKey = true;

        StageController stage;
        CharacterStats stats;
        CharacterSpriteAnimator anim;
        Rigidbody2D playerBody;
        int lastHP = -1;
        bool leaving, dying;

        void Awake()
        {
            stage = GetComponent<StageController>();
        }

        void Start()
        {
            stage.onExitReached.AddListener(GoNext);

            var player = stage.player != null ? stage.player : GameObject.FindWithTag("Player");
            if (player != null)
            {
                anim = player.GetComponentInChildren<CharacterSpriteAnimator>();
                playerBody = player.GetComponent<Rigidbody2D>();
            }
            TryBindStats();

            var flow = SceneFlow.Ensure(titleFont);
            if (!flow.IsTransitioning) flow.Intro(stageLabel, stageName);   // dibuka langsung dari Editor
        }

        void OnDestroy()
        {
            if (stats != null) { stats.OnDied -= HandleDeath; stats.OnChanged -= HandleHPChanged; }
        }

        // CharacterStats bisa dipasang oleh UI tim (UIPanelManager) setelah Start, jadi dicari terus sampai ketemu.
        void TryBindStats()
        {
            if (stats != null) return;
            var player = stage.player != null ? stage.player : GameObject.FindWithTag("Player");
            if (player != null) stats = player.GetComponent<CharacterStats>();
            if (stats == null) stats = FindAnyObjectByType<CharacterStats>();
            if (stats == null) return;
            stats.OnDied += HandleDeath;
            stats.OnChanged += HandleHPChanged;
            lastHP = stats.CurrentHP;
        }

        void Update()
        {
            if (stats == null) TryBindStats();
#if UNITY_EDITOR || DEBUG
            if (enableSkipKey && SkipPressed()) GoNext();
#endif
        }

        static bool SkipPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.F9);
#endif
        }

        // ---------- Keluar stage ----------

        // Dipanggil setelah pemain mati dan stage diulang (sebelum HP dipulihkan).
        public static event System.Action StageRestarted;

        // Nomor stage (1, 2, 3) dari stageLabel, misalnya "Stage 2" -> 2.
        public int StageNumber
        {
            get
            {
                string digits = "";
                foreach (char c in stageLabel ?? "") if (char.IsDigit(c)) digits += c;
                return int.TryParse(digits, out int n) ? n : 1;
            }
        }

        public void GoNext()
        {
            if (leaving || dying) return;
            leaving = true;
            var flow = SceneFlow.Ensure(titleFont);
            if (string.IsNullOrEmpty(nextScene)) flow.LoadScene(menuScene);
            else flow.LoadScene(nextScene, nextLabel, nextName);
        }

        // ---------- Kena damage / mati ----------

        void HandleHPChanged()
        {
            if (stats == null) return;
            if (CrownCatacombs.Cards.CardEffects.SilentHpChange) { lastHP = stats.CurrentHP; return; }   // HP dibayar kartu
            if (lastHP >= 0 && stats.CurrentHP < lastHP && stats.CurrentHP > 0 && anim != null && !anim.IsBusy)
                anim.PlayOnce("hurt");
            lastHP = stats.CurrentHP;
        }

        void HandleDeath()
        {
            if (dying || leaving) return;
            StartCoroutine(DeathRoutine());
        }

        IEnumerator DeathRoutine()
        {
            dying = true;
            CrownCatacombs.Audio.AudioManager.Play(CrownCatacombs.Audio.Sfx.PlayerDeath);
            CrownCatacombs.Audio.AudioManager.Play(CrownCatacombs.Audio.Sfx.GameOver);
            CrownCatacombs.Audio.AudioManager.DuckMusic(0.25f, deathDelay + 1.5f);
            if (playerBody != null) { playerBody.linearVelocity = Vector2.zero; playerBody.simulated = false; }   // pemain tidak bisa bergerak
            if (anim != null) anim.Die();
            yield return new WaitForSeconds(deathDelay);

            SceneFlow.Ensure(titleFont).BlackoutThen(() =>
            {
                stage.RestartStage();
                StageRestarted?.Invoke();                    // sistem kartu mengembalikan kartu ke kondisi awal stage
                if (stats != null) { stats.FullHeal(); lastHP = stats.CurrentHP; }
                if (anim != null) anim.Revive();
                if (playerBody != null) playerBody.simulated = true;
                dying = false;
            }, "Try Again");
        }
    }
}
