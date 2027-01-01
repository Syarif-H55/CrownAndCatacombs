using System;
using System.Collections.Generic;
using CrownCatacombs.Player;
using CrownCatacombs.Stage;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrownCatacombs.Story
{
    // Adegan happy ending Stage 3: Tuan Putri setelah keluar dari sangkar.
    // Pasang di objek PrincessVisual (yang punya SpriteRenderer, anak dari PrincessCage).
    //
    // Urutan:
    //   1. Putri berjalan turun dari sangkar (digerakkan PrincessCage) dengan animasi jalan.
    //   2. Melompat kegirangan (animasi "happy") dengan hati bermunculan.
    //   3. Berlari ke samping pangeran, lalu melompat-lompat kegirangan menghadap pangeran (animasi "hug")
    //      beberapa detik. Selama itu gerak pangeran dikunci dan pangeran menghadap putri.
    //   4. Tulisan "Happy Ending", lalu putri mengikuti pangeran ke mana pun.
    //
    // Sprite diambil dari CharacterSpriteSet (PrincessSpriteSet): idle, walk, happy, hug.
    // Komponen ini dipasang OTOMATIS ke PrincessVisual milik setiap PrincessCage saat scene dimuat,
    // jadi tetap jalan walaupun Stage 3 di-build ulang (Tools > Dungeon > Build Stage 3).
    // Sprite set dan gambar hati diambil dari folder Resources kalau kolomnya kosong.
    [RequireComponent(typeof(SpriteRenderer))]
    public class PrincessReunion : MonoBehaviour
    {
        public CharacterSpriteSet spriteSet;
        public Sprite heartSprite;

        [Header("Ukuran")]
        [Tooltip("Samakan ukuran putri dengan pangeran (Player di stage diperbesar 1.5x).")]
        public bool matchPlayerScale = true;
        [Tooltip("Skala dipakai kalau pangeran tidak ditemukan atau matchPlayerScale mati.")]
        public float scale = 1.5f;

        [Header("Gerak")]
        public float runSpeed = 1.6f;
        [Tooltip("Jarak samping putri dari pangeran saat merayakan (unit).")]
        public float hugDistance = 0.8f;
        public bool followAfterHug = true;
        public float followDistance = 1.0f;
        public float followSpeed = 1.3f;

        [Header("Waktu (detik)")]
        public float celebrateTime = 1.4f;
        public float hugTime = 3.5f;
        [Tooltip("Batas waktu berlari ke pangeran. Lewat dari ini, putri langsung muncul di sampingnya.")]
        public float maxApproachTime = 6f;

        [Header("Tulisan akhir")]
        public string endingMessage = "~ Happy Ending ~";
        public float endingMessageTime = 4f;

        public string playerTag = "Player";

        enum Phase { CageWalk, Celebrate, Approach, Hug, Follow }

        class Heart
        {
            public Transform t;
            public SpriteRenderer sr;
            public Vector3 vel;
            public float life, maxLife;
        }

        Phase phase;
        float phaseTime;
        SpriteRenderer sr;
        PrincessCage cage;
        Transform player;
        SpriteRenderer playerRenderer;
        CharacterSpriteAnimator playerAnim;
        Rigidbody2D playerBody;
        readonly List<Behaviour> frozen = new List<Behaviour>();
        readonly List<Heart> hearts = new List<Heart>();

        Vector3 lastPos;
        Vector2 facing = Vector2.down;
        string anim = "idle";
        int frame;
        float frameTimer;
        float heartTimer;
        float messageTimer;
        int baseOrder;
        GUIStyle style;

        public const string SpriteSetResource = "PrincessSpriteSet";
        public const string HeartResource = "princess_heart";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoInstall()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            AttachToCages();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { AttachToCages(); }

        static void AttachToCages()
        {
            foreach (var cage in FindObjectsByType<PrincessCage>(FindObjectsSortMode.None))
            {
                if (cage == null) continue;
                CageDecor.Setup(cage);
                if (cage.princessVisual == null) continue;
                if (cage.princessVisual.GetComponent<SpriteRenderer>() == null) continue;
                if (cage.princessVisual.GetComponent<PrincessReunion>() == null)
                    cage.princessVisual.AddComponent<PrincessReunion>();
            }
        }

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            baseOrder = sr.sortingOrder;
            if (spriteSet == null) spriteSet = Resources.Load<CharacterSpriteSet>(SpriteSetResource);
            if (heartSprite == null) heartSprite = Resources.Load<Sprite>(HeartResource);
            if (spriteSet == null) Debug.LogWarning("PrincessReunion: PrincessSpriteSet tidak ditemukan di folder Resources.");
        }

        // PrincessVisual baru aktif saat sangkar dibuka, jadi adegan dimulai di sini.
        void OnEnable()
        {
            cage = FindAnyObjectByType<PrincessCage>();
            FindPlayer();
            ApplyScale();
            lastPos = transform.position;
            Go(Phase.CageWalk);
            SetAnim("idle");

            // Beri waktu adegan selesai sebelum PrincessCage menutup stage (kalau tim memakai fitur itu).
            if (cage != null && cage.finishStageAfterFreed)
                cage.finishDelay = Mathf.Max(cage.finishDelay, cage.walkDuration + celebrateTime + hugTime + 5f);
        }

        void OnDisable()
        {
            Unfreeze();
        }

        void Go(Phase p)
        {
            phase = p;
            phaseTime = 0f;
        }

        void FindPlayer()
        {
            if (player != null) return;
            GameObject go = null;
            try { go = GameObject.FindGameObjectWithTag(playerTag); } catch (UnityException) { }
            if (go == null) return;
            player = go.transform;
            playerAnim = go.GetComponentInChildren<CharacterSpriteAnimator>();
            playerRenderer = playerAnim != null ? playerAnim.GetComponent<SpriteRenderer>() : go.GetComponentInChildren<SpriteRenderer>();
            playerBody = go.GetComponent<Rigidbody2D>();
            ApplyScale();
        }

        void ApplyScale()
        {
            float target = scale;
            if (matchPlayerScale && player != null) target = Mathf.Abs(player.lossyScale.x);
            if (target <= 0f) target = 1f;
            float parent = transform.parent != null ? Mathf.Abs(transform.parent.lossyScale.x) : 1f;
            if (parent <= 0f) parent = 1f;
            transform.localScale = Vector3.one * (target / parent);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            phaseTime += dt;
            FindPlayer();
            Vector3 pos = transform.position;

            switch (phase)
            {
                case Phase.CageWalk:
                {
                    Vector2 v = (pos - lastPos) / Mathf.Max(dt, 0.0001f);
                    if (v.sqrMagnitude > 0.01f) { Face(v); SetAnim("walk"); }
                    else SetAnim("idle");
                    float walkTime = cage != null ? cage.walkDuration : 2.5f;
                    if (phaseTime >= walkTime + 0.15f) Go(Phase.Celebrate);
                    break;
                }

                case Phase.Celebrate:
                    facing = Vector2.down;
                    SetAnim("happy");
                    SpawnHearts(dt, 0.3f, transform.position + Vector3.up * 0.75f * Mathf.Abs(transform.lossyScale.x));
                    if (phaseTime >= celebrateTime) Go(Phase.Approach);
                    break;

                case Phase.Approach:
                {
                    if (player == null) { SetAnim("idle"); break; }
                    Vector3 target = HugSpot();
                    Vector3 to = target - pos; to.z = 0f;
                    if (to.magnitude <= 0.04f || phaseTime > maxApproachTime)
                    {
                        transform.position = new Vector3(target.x, target.y, pos.z);
                        StartHug();
                        Go(Phase.Hug);
                        StoryDirector.PrincessReunited();
                        break;
                    }
                    transform.position = Vector3.MoveTowards(pos, new Vector3(target.x, target.y, pos.z), runSpeed * dt);
                    Face(to);
                    SetAnim("walk");
                    break;
                }

                case Phase.Hug:
                {
                    if (playerBody != null) playerBody.linearVelocity = Vector2.zero;
                    float side = player != null && player.position.x < transform.position.x ? -1f : 1f;
                    facing = new Vector2(side, 0f);
                    SetAnim("hug");
                    if (playerAnim != null) playerAnim.FaceTowards(transform.position);
                    Vector3 mid = player != null ? (transform.position + player.position) * 0.5f : transform.position;
                    SpawnHearts(dt, 0.22f, mid + Vector3.up * 0.8f * Mathf.Abs(transform.lossyScale.x));
                    if (phaseTime >= hugTime)
                    {
                        Unfreeze();
                        sr.sortingOrder = baseOrder;
                        messageTimer = endingMessageTime;
                        Go(Phase.Follow);
                    }
                    break;
                }

                case Phase.Follow:
                {
                    if (player == null) { SetAnim("idle"); break; }
                    Vector3 d = player.position - pos; d.z = 0f;
                    float dist = d.magnitude;
                    if (followAfterHug && dist > followDistance)
                    {
                        float speed = followSpeed * (1f + Mathf.Max(0f, dist - 1.5f));
                        Vector3 goal = player.position - d.normalized * followDistance * 0.9f;
                        transform.position = Vector3.MoveTowards(pos, new Vector3(goal.x, goal.y, pos.z), speed * dt);
                        Face(d);
                        SetAnim("walk");
                    }
                    else
                    {
                        Face(d);
                        SetAnim("idle");
                    }
                    break;
                }
            }

            lastPos = transform.position;
            Animate(dt);
            UpdateHearts(dt);
            if (messageTimer > 0f) messageTimer -= dt;
        }

        // Titik di samping pangeran (kiri atau kanan, tergantung dari arah datangnya putri).
        Vector3 HugSpot()
        {
            float side = transform.position.x <= player.position.x ? -1f : 1f;
            return player.position + new Vector3(side * hugDistance, 0f, 0f);
        }

        void StartHug()
        {
            frozen.Clear();
            if (player != null)
            {
                foreach (var b in player.GetComponents<Behaviour>())
                {
                    if (b == null || !b.enabled) continue;
                    if (b.GetType().Name.IndexOf("Move", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        b.enabled = false;
                        frozen.Add(b);
                    }
                }
                if (playerBody != null) playerBody.linearVelocity = Vector2.zero;
            }
        }

        void Unfreeze()
        {
            foreach (var b in frozen) if (b != null) b.enabled = true;
            frozen.Clear();
        }

        // ---------- Animasi ----------

        void Face(Vector2 v)
        {
            v.y *= 2f;                                   // koreksi arah di grid isometric, sama seperti pangeran
            if (v.sqrMagnitude > 0.0001f) facing = v.normalized;
        }

        void SetAnim(string name)
        {
            if (anim == name) return;
            anim = name;
            frame = 0;
            frameTimer = 0f;
        }

        void Animate(float dt)
        {
            if (spriteSet == null) return;
            var a = spriteSet.Get(anim) ?? spriteSet.Get("idle");
            if (a == null) return;

            frameTimer += dt;
            float step = 1f / Mathf.Max(1f, a.fps);
            while (frameTimer >= step) { frameTimer -= step; frame++; }

            bool flip;
            int d = CharacterSpriteAnimator.DirIndex(facing, out flip);
            Sprite[] frames = null;
            if (a.dirs != null && d < a.dirs.Length && a.dirs[d] != null) frames = a.dirs[d].frames;
            if ((frames == null || frames.Length == 0) && a.dirs != null)
                foreach (var df in a.dirs) if (df != null && df.frames != null && df.frames.Length > 0) { frames = df.frames; break; }
            if (frames == null || frames.Length == 0) return;

            int i = a.loop ? frame % frames.Length : Mathf.Min(frame, frames.Length - 1);
            sr.sprite = frames[i];
            sr.flipX = flip;
        }

        // ---------- Hati ----------

        void SpawnHearts(float dt, float interval, Vector3 at)
        {
            if (heartSprite == null) return;
            heartTimer -= dt;
            if (heartTimer > 0f) return;
            heartTimer = interval;
            if (hearts.Count > 30) return;

            var go = new GameObject("Heart");
            go.transform.position = at + new Vector3(UnityEngine.Random.Range(-0.22f, 0.22f), UnityEngine.Random.Range(-0.05f, 0.1f), 0f);
            var hsr = go.AddComponent<SpriteRenderer>();
            hsr.sprite = heartSprite;
            hsr.sortingOrder = sr.sortingOrder + 10;
            if (cage != null && cage.glowMaterial != null) hsr.sharedMaterial = cage.glowMaterial;
            else hsr.sharedMaterial = sr.sharedMaterial;

            var h = new Heart { t = go.transform, sr = hsr };
            h.vel = new Vector3(UnityEngine.Random.Range(-0.12f, 0.12f), UnityEngine.Random.Range(0.35f, 0.6f), 0f);
            h.maxLife = h.life = UnityEngine.Random.Range(0.9f, 1.4f);
            hearts.Add(h);
        }

        void UpdateHearts(float dt)
        {
            for (int i = hearts.Count - 1; i >= 0; i--)
            {
                var h = hearts[i];
                if (h.t == null) { hearts.RemoveAt(i); continue; }
                h.life -= dt;
                if (h.life <= 0f) { Destroy(h.t.gameObject); hearts.RemoveAt(i); continue; }
                h.t.position += h.vel * dt + new Vector3(Mathf.Sin(h.life * 8f) * 0.15f * dt, 0f, 0f);
                float k = h.life / h.maxLife;
                h.sr.color = new Color(1f, 1f, 1f, Mathf.Clamp01(k * 1.5f));
                h.t.localScale = Vector3.one * (0.8f + 0.4f * (1f - k)) * Mathf.Abs(transform.lossyScale.x);
            }
        }

        // ---------- Tulisan akhir ----------

        void OnGUI()
        {
            if (messageTimer <= 0f || string.IsNullOrEmpty(endingMessage)) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.box);
                style.fontSize = 34;
                style.fontStyle = FontStyle.Bold;
                style.alignment = TextAnchor.MiddleCenter;
                style.normal.textColor = new Color(1f, 0.86f, 0.9f);
            }
            float a = Mathf.Clamp01(messageTimer / 0.6f);
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, a);
            float w = 460f, h = 70f;
            GUI.Box(new Rect((Screen.width - w) * 0.5f, Screen.height * 0.3f, w, h), endingMessage, style);
            GUI.color = old;
        }
    }
}
