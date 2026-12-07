using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace CrownCatacombs.Stage
{
    // Alur satu stage: acak chest -> kunci pintu -> spawn musuh acak -> semua kalah -> kunci muncul -> pintu keluar terbuka.
    public class StageController : MonoBehaviour
    {
        [Header("Layout (diisi otomatis oleh builder)")]
        public Transform[] enemySpawns;
        public Transform[] chestSpots;
        public Transform playerSpawn;
        public RoomDoor entranceDoor;
        public RoomDoor exitDoor;

        [Header("Pengacakan")]
        public int minEnemies = 5;
        public int maxEnemies = 8;
        public int chestsActive = 1;
        [Tooltip("0 = acak setiap kali main. Isi angka lain untuk hasil yang sama terus (berguna saat testing).")]
        public int seed = 0;

        [Header("Prefab tim (opsional, kosong = pakai placeholder)")]
        public GameObject[] enemyPrefabs;
        public GameObject chestPrefab;
        public GameObject keyPrefab;

        [Header("Placeholder (diisi otomatis oleh builder)")]
        public Sprite enemyPlaceholder;
        public Sprite chestPlaceholder;
        public Sprite keyPlaceholder;

        [Header("Alur")]
        public GameObject player;               // opsional: dipindah ke playerSpawn saat mulai
        public bool autoStart = true;
        public float startDelay = 1f;
        public bool requireKey = true;

        [Header("Debug")]
        [Tooltip("Tampilkan tombol uji di tab Game (hanya di Editor atau development build).")]
        public bool showDebugButtons = true;

        [Header("Event")]
        public UnityEvent onStageStarted;
        public UnityEvent onStageCleared;
        public UnityEvent onExitReached;

        readonly List<GameObject> enemies = new List<GameObject>();
        readonly List<GameObject> chests = new List<GameObject>();
        GameObject keyObject;
        Vector3 lastEnemyPos;
        bool running;
        bool cleared;
        bool seeded;

        void Start()
        {
            if (exitDoor != null) exitDoor.onPlayerPassed.AddListener(HandleExitReached);
            if (player != null && playerSpawn != null) player.transform.position = playerSpawn.position;

            RandomizeChests();
            if (autoStart) Invoke(nameof(BeginStage), startDelay);
        }

        void HandleExitReached()
        {
            onExitReached.Invoke();
        }

        void Update()
        {
            if (!running || cleared) return;

            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                var e = enemies[i];
                if (e == null || !e.activeInHierarchy) enemies.RemoveAt(i);
                else lastEnemyPos = e.transform.position;
            }

            if (enemies.Count == 0) ClearStage();
        }

        // ---------- Alur ----------

        public void BeginStage()
        {
            if (running) return;
            running = true;
            cleared = false;

            if (entranceDoor != null) entranceDoor.Lock();
            if (exitDoor != null) exitDoor.Lock();

            SpawnEnemies();
            onStageStarted.Invoke();
        }

        void ClearStage()
        {
            cleared = true;
            running = false;
            onStageCleared.Invoke();

            if (requireKey) SpawnKey(lastEnemyPos);
            else UnlockExit();
        }

        public void CollectKey()
        {
            UnlockExit();
        }

        void UnlockExit()
        {
            if (exitDoor != null) exitDoor.Unlock();
        }

        // Panggil saat pemain mati: stage diulang dari awal dengan chest dan musuh yang diacak ulang.
        public void RestartStage()
        {
            CancelInvoke();
            foreach (var e in enemies) if (e != null) Destroy(e);
            enemies.Clear();
            if (keyObject != null) Destroy(keyObject);

            running = false;
            cleared = false;

            if (entranceDoor != null) entranceDoor.Unlock();
            if (exitDoor != null) exitDoor.Lock();
            if (player != null && playerSpawn != null) player.transform.position = playerSpawn.position;

            RandomizeChests();
            Invoke(nameof(BeginStage), startDelay);
        }

        // ---------- Pengacakan ----------

        void EnsureSeed()
        {
            if (seeded) return;
            seeded = true;
            if (seed != 0) Random.InitState(seed);
        }

        static void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }

        public void RandomizeChests()
        {
            EnsureSeed();
            foreach (var c in chests) if (c != null) Destroy(c);
            chests.Clear();
            if (chestSpots == null || chestSpots.Length == 0) return;

            var pool = new List<Transform>(chestSpots);
            Shuffle(pool);
            int count = Mathf.Clamp(chestsActive, 0, pool.Count);
            for (int i = 0; i < count; i++)
                chests.Add(CreateChest(pool[i]));
        }

        GameObject CreateChest(Transform spot)
        {
            GameObject go;
            if (chestPrefab != null)
            {
                go = Instantiate(chestPrefab, spot.position, Quaternion.identity);
            }
            else
            {
                go = new GameObject("Chest_" + spot.name);
                go.transform.position = spot.position;
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = chestPlaceholder;
                sr.sortingOrder = 1;

                // Chest padat: pemain tidak bisa menembusnya. Collider hanya menutupi bagian bawah (alas) peti.
                var box = go.AddComponent<BoxCollider2D>();
                box.size = new Vector2(0.5f, 0.25f);
                box.offset = new Vector2(0f, 0.05f);
            }
            return go;
        }

        void SpawnEnemies()
        {
            EnsureSeed();
            enemies.Clear();
            if (enemySpawns == null || enemySpawns.Length == 0) return;

            var pool = new List<Transform>(enemySpawns);
            Shuffle(pool);
            int count = Mathf.Clamp(Random.Range(minEnemies, maxEnemies + 1), 1, pool.Count);

            for (int i = 0; i < count; i++)
            {
                GameObject go;
                if (enemyPrefabs != null && enemyPrefabs.Length > 0)
                {
                    var prefab = enemyPrefabs[Random.Range(0, enemyPrefabs.Length)];
                    go = Instantiate(prefab, pool[i].position, Quaternion.identity);
                }
                else
                {
                    go = new GameObject("EnemyPlaceholder_" + i);
                    go.transform.position = pool[i].position;
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = enemyPlaceholder;
                    sr.sortingOrder = 1;
                }
                enemies.Add(go);
                lastEnemyPos = go.transform.position;
            }
        }

        void SpawnKey(Vector3 pos)
        {
            if (keyPrefab != null)
            {
                keyObject = Instantiate(keyPrefab, pos, Quaternion.identity);
                var pickup = keyObject.GetComponent<KeyPickup>();
                if (pickup != null) pickup.stage = this;
                return;
            }

            keyObject = new GameObject("Key");
            keyObject.transform.position = pos;
            var sr = keyObject.AddComponent<SpriteRenderer>();
            sr.sprite = keyPlaceholder;
            sr.sortingOrder = 2;
            var col = keyObject.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.35f;
            var kp = keyObject.AddComponent<KeyPickup>();
            kp.stage = this;
        }

        // ---------- Alat testing ----------

        [ContextMenu("Debug: kalahkan semua musuh")]
        void DebugKillAll()
        {
            foreach (var e in enemies) if (e != null) Destroy(e);
        }

        [ContextMenu("Debug: ulang stage")]
        void DebugRestart()
        {
            RestartStage();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        void OnGUI()
        {
            if (!showDebugButtons) return;
            if (GUI.Button(new Rect(10, 10, 190, 32), "Debug: ulang stage")) RestartStage();
            if (GUI.Button(new Rect(10, 48, 190, 32), "Debug: kalahkan musuh")) DebugKillAll();
        }
#endif
    }
}
