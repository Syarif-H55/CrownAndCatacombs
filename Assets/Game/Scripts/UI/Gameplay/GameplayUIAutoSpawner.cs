using CrownCatacombs.Stage;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrownCatacombs.UI
{
    // Memunculkan Gameplay UI secara otomatis di setiap scene yang punya StageController (Stage 1, 2, 3, ...),
    // jadi scene milik teman tidak perlu diedit. Prefab diambil dari folder Resources:
    // Assets/Game/Prefabs/UI/Resources/GameplayUI.prefab (dibuat oleh menu Tools > Gameplay UI > Build).
    // Kalau sebuah scene sudah punya GameplayUI sendiri, scene itu dilewati.
    public static class GameplayUIAutoSpawner
    {
        public const string ResourcePath = "GameplayUI";

        // Set false dari script lain kalau tidak mau UI muncul otomatis.
        public static bool Enabled = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TrySpawn();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { TrySpawn(); }

        static void TrySpawn()
        {
            if (!Enabled) return;
            if (Object.FindAnyObjectByType<UIPanelManager>(FindObjectsInactive.Include) != null) return;
            if (Object.FindAnyObjectByType<StageController>() == null) return;

            var prefab = Resources.Load<GameObject>(ResourcePath);
            if (prefab == null)
            {
                Debug.LogWarning("GameplayUI belum dibuat. Jalankan menu Tools > Gameplay UI > Build Gameplay UI (HUD + Panels) sekali.");
                return;
            }
            var go = Object.Instantiate(prefab);
            go.name = prefab.name;
        }
    }
}
