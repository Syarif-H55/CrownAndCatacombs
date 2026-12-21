using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace CrownCatacombs.Stage
{
    // Boss Raksasa stage 3 (Crystal Golem). Prefab-nya dibuat oleh DungeonStage3Builder dan di-spawn oleh
    // StageController sebagai satu-satunya musuh, di tengah lingkaran ritual.
    //
    // Alur:
    //   Dormant  -> boss belum terlihat, hanya portal ungu berdenyut. Tidak bisa diserang.
    //   Emerging -> pemain mendekat (atau awakenOnStart / tombol debug): boss naik dari portal sambil membesar.
    //   Active   -> boss mengejar pemain pelan-pelan dan memberi damage sentuh.
    //   Dying    -> HP habis: boss pecah jadi serpihan kristal lalu objeknya dihapus.
    // Karena objeknya dihapus, StageController menganggap semua musuh kalah dan menjatuhkan kunci
    // di posisi terakhir boss (tengah lingkaran ritual).
    //
    // Menerima damage lewat TakeDamage(int) atau TakeDamageFloat(float), jadi skrip serangan pemain cukup memanggil
    // SendMessage("TakeDamage", jumlah) atau GetComponent<Stage3Boss>().TakeDamage(jumlah).
    public class Stage3Boss : MonoBehaviour
    {
        public enum BossState { Dormant, Emerging, Active, Dying }

        [Header("Stat")]
        public int maxHp = 300;
        public float moveSpeed = 0.9f;
        [Tooltip("Jarak berhenti mengejar (boss tidak menempel ke pemain).")]
        public float stopDistance = 0.55f;
        public float contactRange = 0.75f;
        public int contactDamage = 15;
        public float contactCooldown = 1.2f;
        [Tooltip("Centang kalau TakeDamage di skrip Player menerima float, bukan int.")]
        public bool sendDamageAsFloat = false;
        public string playerTag = "Player";

        [Header("Kemunculan")]
        public bool awakenOnStart = false;
        [Tooltip("Boss bangkit saat pemain masuk radius ini (unit dunia) dari tengah lingkaran ritual.")]
        public float awakenRadius = 2.6f;
        public float emergeDuration = 2.2f;
        [Tooltip("Seberapa dalam boss 'tenggelam' di portal sebelum naik (unit dunia).")]
        public float emergeDepth = 0.9f;
        public float deathDuration = 1.2f;

        [Header("Visual (diisi otomatis oleh builder)")]
        public Transform visual;                 // objek anak berisi sprite boss
        public SpriteRenderer bodyRenderer;
        public SpriteRenderer portalRenderer;
        public Sprite shardSprite;
        public Material glowMaterial;            // material unlit untuk serpihan (kosong = ikut material tubuh)
        public Behaviour glowLight;              // Light2D (URP) di dalam prefab; dinyalakan saat boss bangkit

        [Header("Debug")]
        public bool showDebugButtons = true;

        [Header("Event")]
        public UnityEvent onEmerged;
        public UnityEvent onDefeated;

        public BossState State { get; private set; } = BossState.Dormant;
        public int CurrentHp { get; private set; }

        class Shard
        {
            public Transform t;
            public SpriteRenderer sr;
            public Vector3 vel;
            public float life, maxLife;
        }

        readonly List<Shard> shards = new List<Shard>();
        Rigidbody2D rb;
        Collider2D bodyCollider;
        Transform player;
        Vector3 visualBase;
        float timer;
        float nextContact;
        float flashTimer;
        float shardAccumulator;

        void Awake()
        {
            CurrentHp = maxHp;
            rb = GetComponent<Rigidbody2D>();
            bodyCollider = GetComponent<Collider2D>();
            if (visual == null && bodyRenderer != null) visual = bodyRenderer.transform;
            if (visual != null) visualBase = visual.localPosition;
        }

        void Start()
        {
            EnterDormant();
            if (awakenOnStart) Emerge();
        }

        // ---------- Status ----------

        void EnterDormant()
        {
            State = BossState.Dormant;
            SetPhysicsActive(false);
            if (visual != null)
            {
                visual.localScale = new Vector3(0.25f, 0.25f, 1f);
                visual.localPosition = visualBase + new Vector3(0f, -emergeDepth, 0f);
            }
            SetBodyAlpha(0f);
            if (glowLight != null) glowLight.enabled = false;
            if (portalRenderer != null) portalRenderer.enabled = true;
        }

        // Boss bangkit dari portal. Aman dipanggil berkali-kali.
        public void Emerge()
        {
            if (State != BossState.Dormant) return;
            State = BossState.Emerging;
            timer = 0f;
            if (glowLight != null) glowLight.enabled = true;
        }

        public void Die()
        {
            if (State == BossState.Dying) return;
            State = BossState.Dying;
            timer = 0f;
            SetPhysicsActive(false);
            for (int i = 0; i < 36; i++) SpawnShard(true);
            onDefeated.Invoke();
        }

        public void TakeDamage(int amount)
        {
            if (State != BossState.Active || amount <= 0) return;
            CurrentHp -= amount;
            flashTimer = 0.12f;
            SpawnShard(false);
            SpawnShard(false);
            if (CurrentHp <= 0) Die();
        }

        public void TakeDamageFloat(float amount)
        {
            TakeDamage(Mathf.CeilToInt(amount));
        }

        void SetPhysicsActive(bool active)
        {
            if (bodyCollider != null) bodyCollider.enabled = active;
            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                rb.bodyType = active ? RigidbodyType2D.Dynamic : RigidbodyType2D.Kinematic;
            }
        }

        void SetBodyAlpha(float a)
        {
            if (bodyRenderer == null) return;
            var c = bodyRenderer.color;
            c.a = a;
            bodyRenderer.color = c;
        }

        // ---------- Loop ----------

        void Update()
        {
            if (player == null)
            {
                var go = GameObject.FindGameObjectWithTag(playerTag);
                if (go != null) player = go.transform;
            }

            switch (State)
            {
                case BossState.Dormant: UpdateDormant(); break;
                case BossState.Emerging: UpdateEmerging(); break;
                case BossState.Active: UpdateActive(); break;
                case BossState.Dying: UpdateDying(); break;
            }
            UpdateShards();
        }

        void UpdateDormant()
        {
            // Portal berdenyut pelan sebagai tanda bahaya.
            if (portalRenderer != null)
            {
                float p = 0.35f + 0.15f * Mathf.Sin(Time.time * 2.5f);
                portalRenderer.color = new Color(1f, 1f, 1f, p);
            }
            if (player != null && Vector2.Distance(player.position, transform.position) <= awakenRadius) Emerge();
        }

        void UpdateEmerging()
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / Mathf.Max(0.01f, emergeDuration));
            float e = 1f - Mathf.Pow(1f - t, 3f);   // ease-out

            if (visual != null)
            {
                float s = Mathf.Lerp(0.25f, 1f, e);
                visual.localScale = new Vector3(s, s, 1f);
                visual.localPosition = visualBase + new Vector3(0f, Mathf.Lerp(-emergeDepth, 0f, e), 0f);
            }
            SetBodyAlpha(Mathf.Clamp01(t * 1.6f));

            if (portalRenderer != null)
            {
                float ps = 1f + 0.35f * Mathf.Sin(t * Mathf.PI);
                portalRenderer.transform.localScale = new Vector3(ps, ps, 1f);
                portalRenderer.color = new Color(1f, 1f, 1f, 1f);
            }

            shardAccumulator += Time.deltaTime * 22f;
            while (shardAccumulator >= 1f) { shardAccumulator -= 1f; SpawnShard(false); }

            if (t >= 1f)
            {
                State = BossState.Active;
                timer = 0f;
                if (visual != null) { visual.localScale = Vector3.one; visual.localPosition = visualBase; }
                SetBodyAlpha(1f);
                SetPhysicsActive(true);
                onEmerged.Invoke();
            }
        }

        void UpdateActive()
        {
            // Portal memudar setelah boss keluar.
            timer += Time.deltaTime;
            if (portalRenderer != null)
            {
                float a = Mathf.Clamp01(1f - timer / 1.2f);
                portalRenderer.color = new Color(1f, 1f, 1f, a);
                if (a <= 0f) portalRenderer.enabled = false;
            }

            if (bodyRenderer != null)
            {
                if (flashTimer > 0f) { flashTimer -= Time.deltaTime; bodyRenderer.color = new Color(1f, 0.55f, 0.65f, 1f); }
                else bodyRenderer.color = Color.white;
            }

            if (player == null) return;
            Vector2 toPlayer = player.position - transform.position;
            if (bodyRenderer != null && Mathf.Abs(toPlayer.x) > 0.05f) bodyRenderer.flipX = toPlayer.x < 0f;

            if (toPlayer.magnitude <= contactRange && Time.time >= nextContact)
            {
                nextContact = Time.time + contactCooldown;
                if (sendDamageAsFloat) player.SendMessage("TakeDamage", (float)contactDamage, SendMessageOptions.DontRequireReceiver);
                else player.SendMessage("TakeDamage", contactDamage, SendMessageOptions.DontRequireReceiver);
            }
        }

        void FixedUpdate()
        {
            if (State != BossState.Active || player == null || rb == null) return;
            Vector2 toPlayer = player.position - transform.position;
            if (toPlayer.magnitude <= stopDistance) { rb.linearVelocity = Vector2.zero; return; }
            rb.MovePosition(rb.position + toPlayer.normalized * moveSpeed * Time.fixedDeltaTime);
        }

        void UpdateDying()
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / Mathf.Max(0.01f, deathDuration));
            if (visual != null)
            {
                float s = Mathf.Lerp(1f, 0.6f, t);
                visual.localScale = new Vector3(s, s, 1f);
                visual.localPosition = visualBase + new Vector3(Mathf.Sin(timer * 60f) * 0.04f * (1f - t), 0f, 0f);
            }
            if (bodyRenderer != null)
            {
                bool flash = Mathf.Repeat(timer * 10f, 1f) < 0.5f;
                bodyRenderer.color = flash ? new Color(0.8f, 0.7f, 1f, 1f - t) : new Color(1f, 1f, 1f, 1f - t);
            }
            if (glowLight != null && t > 0.6f) glowLight.enabled = false;
            if (t >= 1f) Destroy(gameObject);
        }

        // ---------- Serpihan kristal (efek partikel sederhana tanpa ParticleSystem) ----------

        void SpawnShard(bool burst)
        {
            if (shardSprite == null || shards.Count > 80) return;
            var go = new GameObject("Shard");
            go.transform.SetParent(transform, false);
            float ang = Random.Range(0f, Mathf.PI * 2f);
            float rad = burst ? 0.1f : Random.Range(0.2f, 0.7f);
            go.transform.localPosition = new Vector3(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad * 0.5f + (burst ? 0.7f : 0f), 0f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = shardSprite;
            sr.sortingOrder = 3;
            if (glowMaterial != null) sr.sharedMaterial = glowMaterial;
            else if (bodyRenderer != null) sr.sharedMaterial = bodyRenderer.sharedMaterial;

            var s = new Shard { t = go.transform, sr = sr };
            s.vel = burst
                ? new Vector3(Mathf.Cos(ang), Mathf.Sin(ang) * 0.6f + 0.8f, 0f) * Random.Range(1.2f, 2.6f)
                : new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(0.8f, 1.6f), 0f);
            s.maxLife = s.life = burst ? Random.Range(0.6f, 1.1f) : Random.Range(0.6f, 1.0f);
            shards.Add(s);
        }

        void UpdateShards()
        {
            for (int i = shards.Count - 1; i >= 0; i--)
            {
                var s = shards[i];
                if (s.t == null) { shards.RemoveAt(i); continue; }
                s.life -= Time.deltaTime;
                if (s.life <= 0f) { Destroy(s.t.gameObject); shards.RemoveAt(i); continue; }
                s.vel += new Vector3(0f, -1.5f, 0f) * Time.deltaTime;
                s.t.localPosition += s.vel * Time.deltaTime;
                s.sr.color = new Color(1f, 1f, 1f, s.life / s.maxLife);
            }
        }

#if UNITY_EDITOR || DEBUG
        void OnGUI()
        {
            if (!showDebugButtons) return;
            // Di bawah tombol debug StageController (y 10 dan 48).
            if (GUI.Button(new Rect(10, 86, 190, 32), "Debug: munculkan / kalahkan boss"))
            {
                if (State == BossState.Dormant) Emerge();
                else if (State == BossState.Active || State == BossState.Emerging) Die();
            }
        }
#endif
    }
}
