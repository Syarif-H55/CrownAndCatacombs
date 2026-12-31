using System.Collections.Generic;
using CrownCatacombs.Gameplay;
using CrownCatacombs.Stage;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

namespace CrownCatacombs.UI
{
    // Pusat UI gameplay: buka/tutup panel dengan tombol keyboard, jeda game saat panel terbuka,
    // dan mencari data pemain (CharacterStats, Inventory, SkillBook) secara otomatis.
    public class UIPanelManager : MonoBehaviour
    {
        public static UIPanelManager Instance { get; private set; }

        // Dipakai script lain, misalnya supaya pemain tidak menyerang saat inventory terbuka:
        // if (UIPanelManager.IsAnyPanelOpen) return;
        public static bool IsAnyPanelOpen => ModalOpen || (Instance != null && Instance.current != null);

        // Layar lain yang menghentikan game (misalnya layar pilih kartu / chest). Panel C/I/K tidak bisa dibuka selama ini true.
        public static bool ModalOpen;

        [Header("Panel")]
        public CharacterStatsPanel statsPanel;
        public InventoryPanel inventoryPanel;
        public SkillsPanel skillsPanel;

        [Header("Tombol keyboard")]
        public KeyCode statsKey = KeyCode.C;
        public KeyCode inventoryKey = KeyCode.I;
        public KeyCode skillsKey = KeyCode.K;
        public KeyCode closeKey = KeyCode.Escape;

        [Tooltip("Layar gelap di belakang panel (opsional).")]
        public GameObject dimBackground;

        [Header("Opsi")]
        [Tooltip("Game berhenti (Time.timeScale = 0) selama ada panel terbuka.")]
        public bool pauseWhileOpen = true;

        [Tooltip("Dipanggil saat Esc ditekan dan tidak ada panel terbuka. Sambungkan ke pause menu tim.")]
        public UnityEvent onEscapeWithoutPanel;

        [Header("Data pemain (boleh kosong, nanti dicari otomatis)")]
        public CharacterStats playerStats;
        public Inventory playerInventory;
        public SkillBook playerSkills;

        [Header("Data awal untuk Player yang belum punya CharacterStats / Inventory / SkillBook")]
        [Tooltip("Pasang komponen data ke objek bertag Player secara otomatis saat game mulai.")]
        public bool autoAddPlayerData = true;
        public List<InventorySlot> defaultStartingItems = new List<InventorySlot>();
        public List<SkillData> defaultBasicSkills = new List<SkillData>();
        public List<SkillData> defaultCards = new List<SkillData>();

        [Header("Kunci stage")]
        [Tooltip("Item yang masuk ke Inventory saat kunci stage diambil, lalu dipakai saat lewat pintu keluar.")]
        public ItemData keyItem;

        UIPanel current;
        float prevTimeScale = 1f;
        float nextSearch;

        public CharacterStats Stats { get { Search(); return playerStats; } }
        public Inventory PlayerInventory { get { Search(); return playerInventory; } }
        public SkillBook Skills { get { Search(); return playerSkills; } }

        void Awake()
        {
            Instance = this;
            foreach (var p in new UIPanel[] { statsPanel, inventoryPanel, skillsPanel })
                if (p != null) p.manager = this;
            EnsureEventSystem();
            if (autoAddPlayerData) EnsurePlayerData();
            if (dimBackground != null) dimBackground.SetActive(false);
        }

        void OnEnable() { KeyPickup.Collected += OnKeyCollected; }
        void OnDisable() { KeyPickup.Collected -= OnKeyCollected; }

        void Start()
        {
            var stage = FindAnyObjectByType<StageController>();
            if (stage != null) stage.onExitReached.AddListener(OnExitReached);
        }

        void OnKeyCollected(StageController stage)
        {
            var inv = PlayerInventory;
            if (inv != null && keyItem != null) inv.AddItem(keyItem, 1);
        }

        void OnExitReached()
        {
            var inv = PlayerInventory;
            if (inv != null && keyItem != null) inv.RemoveItem(keyItem, 1);   // kunci dipakai di pintu keluar
        }

        void OnDestroy()
        {
            if (Instance != this) return;
            if (current != null && pauseWhileOpen) Time.timeScale = prevTimeScale;
            Instance = null;
        }

        void Search()
        {
            if (playerStats != null && playerInventory != null && playerSkills != null) return;
            if (Time.unscaledTime < nextSearch) return;
            nextSearch = Time.unscaledTime + 0.5f;
            if (playerStats == null) playerStats = FindAnyObjectByType<CharacterStats>();
            if (playerInventory == null) playerInventory = FindAnyObjectByType<Inventory>();
            if (playerSkills == null) playerSkills = FindAnyObjectByType<SkillBook>();
        }

        void Update()
        {
            if (ModalOpen) return;
            if (UIInput.GetKeyDown(closeKey))
            {
                if (current != null) Close(current);
                else onEscapeWithoutPanel?.Invoke();
                return;
            }
            if (UIInput.GetKeyDown(statsKey)) Toggle(statsPanel);
            else if (UIInput.GetKeyDown(inventoryKey)) Toggle(inventoryPanel);
            else if (UIInput.GetKeyDown(skillsKey)) Toggle(skillsPanel);
        }

        public void Toggle(UIPanel p)
        {
            if (p == null) return;
            if (current == p) Close(p);
            else Open(p);
        }

        public void Open(UIPanel p)
        {
            if (p == null) return;
            CrownCatacombs.Audio.AudioManager.Play(CrownCatacombs.Audio.Sfx.PanelOpen);
            if (current != null) current.Hide();
            else if (pauseWhileOpen) { prevTimeScale = Time.timeScale; Time.timeScale = 0f; }
            current = p;
            if (dimBackground != null) dimBackground.SetActive(true);
            p.Show();
        }

        public void Close(UIPanel p)
        {
            if (p == null || current != p) return;
            CrownCatacombs.Audio.AudioManager.Play(CrownCatacombs.Audio.Sfx.PanelClose);
            p.Hide();
            current = null;
            if (dimBackground != null) dimBackground.SetActive(false);
            if (pauseWhileOpen) Time.timeScale = prevTimeScale;
        }

        public void CloseAll() { if (current != null) Close(current); }

        // Bisa dipanggil dari tombol / UnityEvent.
        public void ToggleStats() { Toggle(statsPanel); }
        public void ToggleInventory() { Toggle(inventoryPanel); }
        public void ToggleSkills() { Toggle(skillsPanel); }

        // Kalau Player (tag "Player") belum punya data, pasang CharacterStats, Inventory, dan SkillBook berisi data awal.
        void EnsurePlayerData()
        {
            GameObject host = null;
            try { host = GameObject.FindGameObjectWithTag("Player"); } catch (UnityException) { host = null; }
            if (host == null) return;

            if (host.GetComponent<CharacterStats>() == null && FindAnyObjectByType<CharacterStats>() == null)
                host.AddComponent<CharacterStats>();

            if (host.GetComponent<Inventory>() == null && FindAnyObjectByType<Inventory>() == null)
            {
                var inv = host.AddComponent<Inventory>();
                foreach (var s in defaultStartingItems)
                    if (s != null && !s.IsEmpty) inv.AddItem(s.item, s.count);
            }

            if (host.GetComponent<SkillBook>() == null && FindAnyObjectByType<SkillBook>() == null)
            {
                var sb = host.AddComponent<SkillBook>();
                sb.basicSkills = new List<SkillData>(defaultBasicSkills);
                foreach (var c in defaultCards) sb.AddCard(c, true);
            }
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            go.AddComponent<StandaloneInputModule>();
#endif
        }
    }
}
