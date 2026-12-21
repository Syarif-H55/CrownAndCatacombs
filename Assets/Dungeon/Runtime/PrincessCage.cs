using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace CrownCatacombs.Stage
{
    // Sangkar Tuan Putri di atas dais NE stage 3 (dibuat otomatis oleh DungeonStage3Builder).
    //
    // Alur:
    //   1. Awal stage: sprite cage_closed, PrincessVisual (anak) nonaktif.
    //   2. Boss kalah -> StageController memanggil NotifyBossDefeated() (lewat event onStageCleared) dan menjatuhkan kunci.
    //   3. Kunci diambil (objek KeyPickup hilang) -> sangkar siap dibuka.
    //   4. Player mendekat (openRadius) -> sprite jadi cage_open, putri berjalan keluar ke bawah tangga,
    //      percikan cahaya, pesan "Tuan Putri berhasil dibebaskan!", lalu OnPrincessFreed dipanggil.
    //   5. Beberapa detik kemudian stage.onExitReached dipanggil, jadi StageFlow menutup stage (ke main menu / ending).
    // Kalau pemain mati dan stage diulang, StageController memanggil ResetProgress() (lewat onStageStarted).
    // Skrip lain (misalnya sistem inventori kunci tim) juga boleh memanggil GiveKey() atau Open() langsung.
    public class PrincessCage : MonoBehaviour
    {
        [Header("Sprite (diisi otomatis oleh builder)")]
        public SpriteRenderer cageRenderer;
        public Sprite closedSprite;
        public Sprite openSprite;
        public Sprite sparkleSprite;
        public Material glowMaterial;            // material unlit untuk percikan (kosong = ikut material sangkar)

        [Header("Putri")]
        public GameObject princessVisual;        // objek anak "PrincessVisual"
        public Transform walkTarget;             // titik di bawah tangga dais
        public float walkDuration = 2.5f;

        [Header("Syarat buka")]
        public float openRadius = 1.5f;
        [Tooltip("Harus mengambil kunci dulu. Kalau mati, cukup boss dikalahkan.")]
        public bool requireKey = true;
        public string playerTag = "Player";

        [Header("Akhir stage")]
        [Tooltip("Diisi otomatis oleh builder. Setelah putri bebas, onExitReached dipanggil supaya StageFlow lanjut (main menu / ending).")]
        public StageController stage;
        public bool finishStageAfterFreed = true;
        public float finishDelay = 4.5f;

        [Header("Pesan")]
        public string freedMessage = "Tuan Putri berhasil dibebaskan!";
        public float messageDuration = 3.5f;

        [Header("Debug")]
        public bool showDebugButtons = true;

        [Header("Event")]
        public UnityEvent OnPrincessFreed;

        public bool IsOpen { get; private set; }
        public bool BossDefeated { get; private set; }
        public bool HasKey { get; private set; }

        class Sparkle
        {
            public Transform t;
            public SpriteRenderer sr;
            public Vector3 vel;
            public float life, maxLife;
        }

        readonly List<Sparkle> sparkles = new List<Sparkle>();
        Transform player;
        int defeatedFrame = -1;
        bool walking;
        float walkTimer;
        Vector3 walkFrom;
        float messageTimer;
        float finishTimer = -1f;
        float sparkleAccumulator;
        GUIStyle messageStyle;

        void Awake()
        {
            if (cageRenderer != null && closedSprite != null) cageRenderer.sprite = closedSprite;
            if (princessVisual != null) princessVisual.SetActive(false);
        }

        // ---------- Dipanggil dari StageController / skrip lain ----------

        public void NotifyBossDefeated()
        {
            BossDefeated = true;
            defeatedFrame = Time.frameCount;
        }

        public void GiveKey()
        {
            HasKey = true;
        }

        public void ResetProgress()
        {
            if (IsOpen) return;
            BossDefeated = false;
            HasKey = false;
            defeatedFrame = -1;
        }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            if (cageRenderer != null && openSprite != null) cageRenderer.sprite = openSprite;

            if (princessVisual != null)
            {
                // Dilepas dari sangkar supaya urutan gambarnya dihitung sendiri saat berjalan turun.
                princessVisual.transform.SetParent(transform.parent, true);
                princessVisual.SetActive(true);
                walkFrom = princessVisual.transform.position;
                walking = walkTarget != null;
                walkTimer = 0f;
            }
            for (int i = 0; i < 24; i++) SpawnSparkle(transform.position + Vector3.up * 0.7f, true);
            messageTimer = messageDuration;
            if (finishStageAfterFreed && stage != null) finishTimer = finishDelay;
            OnPrincessFreed.Invoke();
        }

        // ---------- Loop ----------

        void Update()
        {
            if (player == null)
            {
                var go = GameObject.FindGameObjectWithTag(playerTag);
                if (go != null) player = go.transform;
            }

            if (!IsOpen)
            {
                // Kunci dianggap sudah diambil kalau boss sudah kalah dan tidak ada lagi objek KeyPickup di scene.
                // Ditunggu 2 frame karena StageController baru membuat kunci setelah event onStageCleared.
                if (BossDefeated && !HasKey && Time.frameCount > defeatedFrame + 1 && FindAnyObjectByType<KeyPickup>() == null)
                    HasKey = true;

                bool unlocked = HasKey || (!requireKey && BossDefeated);
                if (unlocked && player != null && Vector2.Distance(player.position, transform.position) <= openRadius)
                    Open();
            }

            if (walking && princessVisual != null)
            {
                walkTimer += Time.deltaTime;
                float t = Mathf.Clamp01(walkTimer / Mathf.Max(0.01f, walkDuration));
                float e = t * t * (3f - 2f * t);   // smoothstep
                var p = Vector3.Lerp(walkFrom, walkTarget.position, e);
                p.y += Mathf.Abs(Mathf.Sin(walkTimer * 9f)) * 0.03f * (1f - t);   // langkah kecil
                princessVisual.transform.position = p;

                sparkleAccumulator += Time.deltaTime * 10f;
                while (sparkleAccumulator >= 1f) { sparkleAccumulator -= 1f; SpawnSparkle(p + Vector3.up * 0.4f, false); }
                if (t >= 1f) walking = false;
            }

            if (messageTimer > 0f) messageTimer -= Time.deltaTime;
            if (finishTimer > 0f)
            {
                finishTimer -= Time.deltaTime;
                if (finishTimer <= 0f && stage != null) stage.onExitReached.Invoke();
            }
            UpdateSparkles();
        }

        // ---------- Percikan cahaya ----------

        void SpawnSparkle(Vector3 pos, bool burst)
        {
            if (sparkleSprite == null || sparkles.Count > 60) return;
            var go = new GameObject("Sparkle");
            go.transform.SetParent(transform.parent, false);
            go.transform.position = pos + new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(-0.2f, 0.2f), 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sparkleSprite;
            sr.sortingOrder = 4;
            if (glowMaterial != null) sr.sharedMaterial = glowMaterial;
            else if (cageRenderer != null) sr.sharedMaterial = cageRenderer.sharedMaterial;

            float ang = Random.Range(0f, Mathf.PI * 2f);
            var s = new Sparkle { t = go.transform, sr = sr };
            s.vel = burst ? new Vector3(Mathf.Cos(ang), Mathf.Sin(ang) * 0.7f + 0.6f, 0f) * Random.Range(0.6f, 1.4f)
                          : new Vector3(Random.Range(-0.1f, 0.1f), Random.Range(0.3f, 0.7f), 0f);
            s.maxLife = s.life = Random.Range(0.5f, 1.1f);
            sparkles.Add(s);
        }

        void UpdateSparkles()
        {
            for (int i = sparkles.Count - 1; i >= 0; i--)
            {
                var s = sparkles[i];
                if (s.t == null) { sparkles.RemoveAt(i); continue; }
                s.life -= Time.deltaTime;
                if (s.life <= 0f) { Destroy(s.t.gameObject); sparkles.RemoveAt(i); continue; }
                s.t.position += s.vel * Time.deltaTime;
                float k = s.life / s.maxLife;
                s.sr.color = new Color(1f, 1f, 1f, k);
                s.t.localScale = Vector3.one * (0.6f + 0.4f * k);
            }
        }

        // ---------- UI ----------

        void OnGUI()
        {
            if (messageTimer > 0f)
            {
                if (messageStyle == null)
                {
                    messageStyle = new GUIStyle(GUI.skin.box);
                    messageStyle.fontSize = 26;
                    messageStyle.alignment = TextAnchor.MiddleCenter;
                    messageStyle.normal.textColor = new Color(1f, 0.92f, 0.65f);
                }
                float a = Mathf.Clamp01(messageTimer / 0.5f);
                var old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, a);
                float w = 520f, h = 64f;
                GUI.Box(new Rect((Screen.width - w) * 0.5f, Screen.height * 0.18f, w, h), freedMessage, messageStyle);
                GUI.color = old;
            }

#if UNITY_EDITOR || DEBUG
            if (showDebugButtons && !IsOpen)
            {
                // Di bawah tombol debug StageController dan boss.
                if (GUI.Button(new Rect(10, 124, 190, 32), "Debug: buka sangkar putri")) Open();
            }
#endif
        }
    }
}
