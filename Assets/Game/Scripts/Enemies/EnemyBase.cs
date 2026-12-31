using CrownCatacombs.Combat;
using UnityEngine;
using CrownCatacombs.Audio;

namespace CrownCatacombs.Enemies
{
    // Dasar semua musuh biasa: cari pemain, bergerak, animasi, pingsan (dari Parry), terdorong, dan mati.
    // Turunannya (SkeletonAI, CultistAI, GhoulAI) hanya mengisi Think() dengan pola serangannya.
    // Setiap serangan punya fase Windup (sprite berkedip merah) = waktu yang pas untuk Parry atau Dodge.
    [RequireComponent(typeof(Damageable))]
    [RequireComponent(typeof(Rigidbody2D))]
    public abstract class EnemyBase : MonoBehaviour
    {
        [Header("Tampilan (diisi builder)")]
        public EnemySpriteSet sprites;
        public SpriteRenderer body;

        [Header("Gerak")]
        public float moveSpeed = 1.6f;
        [Tooltip("Pemain terdeteksi dalam jarak ini (dalam petak).")]
        public float aggroRange = 6f;
        public float acceleration = 14f;
        [System.NonSerialized] public float speedMultiplier = 1f;   // diatur StatusEffects (Curse of Azathoth)
        [System.NonSerialized] public Color statusTint = Color.white; // diatur StatusEffects (terbakar / terkutuk)

        [Header("Serangan")]
        public int damage = 10;

        protected enum State { Idle, Chase, Windup, Attack, Recover, Stunned, Dead }

        protected State state = State.Idle;
        protected float stateTime;           // detik sejak masuk state sekarang
        protected Transform player;          // yang sedang dikejar: pemain, umpan, atau null saat pemain tak terlihat
        Transform realPlayer;
        protected Damageable hp;
        protected Rigidbody2D rb;
        protected Vector2 desiredVelocity;

        string anim; int frame; float frameTimer; bool frameLocked;

        // Musuh dengan gambar 8 arah (Raja Iblis): nama animasi diberi akhiran arah, misalnya "walk" -> "walk_down_left".
        // Kosong = gambar satu arah (menghadap kanan) yang dibalik untuk kiri.
        protected string directionSuffix;
        protected bool useFlipX = true;
        float hitFlashUntil;
        static readonly Color WarnColor = new Color(1f, 0.45f, 0.45f);

        protected virtual void Awake()
        {
            hp = GetComponent<Damageable>();
            rb = GetComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.bodyType = RigidbodyType2D.Dynamic;
            if (body == null) body = GetComponentInChildren<SpriteRenderer>();
            hp.destroyDelay = 1.4f;
            hp.OnDied += OnDeath;
            hp.OnDamaged += _ =>
            {
                hitFlashUntil = Time.time + 0.1f;
                if (state == State.Idle) Enter(State.Chase);
            };
            PlayAnim("idle");
        }

        protected virtual void Update()
        {
            if (realPlayer == null)
            {
                var p = GameObject.FindWithTag("Player");
                if (p != null) realPlayer = p.transform;
            }
            player = PlayerPresence.Target(realPlayer);
            stateTime += Time.deltaTime;

            if (state != State.Dead)
            {
                if (hp.IsStunned) { if (state != State.Stunned) Enter(State.Stunned); }
                else if (state == State.Stunned) Enter(State.Chase);

                desiredVelocity = Vector2.zero;
                if (state == State.Stunned) PlayAnim("hurt");
                else if (player != null) Think();
                else { if (state != State.Idle) Enter(State.Idle); PlayAnim("idle"); }   // pemain menghilang (Veil of Dusk)

                // kedip merah selama ancang-ancang
                if (body != null && state != State.Dead)
                {
                    if (Time.time < hitFlashUntil) body.color = new Color(1f, 0.55f, 0.55f);
                    else body.color = state == State.Windup && Mathf.Repeat(stateTime * 12f, 1f) < 0.6f ? WarnColor : statusTint;
                }
                if (useFlipX && body != null && player != null && state != State.Attack && state != State.Dead)
                {
                    float dx = player.position.x - transform.position.x;
                    if (Mathf.Abs(dx) > 0.05f) body.flipX = dx < 0f;
                }
            }
            Animate();
        }

        protected virtual void FixedUpdate()
        {
            if (state == State.Dead || !rb.simulated) return;
            // knockback memudar sendiri karena kecepatan selalu ditarik ke arah desiredVelocity
            rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, desiredVelocity, acceleration * Time.fixedDeltaTime);
        }

        // Pola tiap musuh.
        protected abstract void Think();

        protected void Enter(State s)
        {
            if (s == State.Chase && state == State.Idle) AudioManager.Play(Sfx.EnemyAlert, transform.position, 0.7f);
            else if (s == State.Windup) AudioManager.Play(Sfx.EnemyWindup, transform.position);
            else if (s == State.Attack) AudioManager.Play(AttackSound, transform.position);
            state = s;
            stateTime = 0f;
        }

        // Suara saat serangan dilepas (turunan boleh mengganti).
        protected virtual Sfx AttackSound => Sfx.SkeletonSlash;

        // ---------- Bantuan untuk turunan ----------

        // Jarak "datar" (petak) supaya jangkauan sama ke semua arah di grid isometric.
        protected float FlatDistance()
        {
            Vector2 d = player.position - transform.position;
            return GameInput.ScreenToFlat(d).magnitude;
        }

        protected Vector2 DirToPlayer()
        {
            Vector2 d = player.position - transform.position;
            return d.sqrMagnitude > 0.0001f ? d.normalized : Vector2.zero;
        }

        protected void MoveToward(Vector2 dir, float speed)
        {
            // gerak di layar isometric: komponen vertikal setengah, seperti pemain
            Vector2 flat = GameInput.ScreenToFlat(dir).normalized;
            desiredVelocity = GameInput.FlatToScreen(flat) * speed * speedMultiplier;
        }

        protected void HitPlayer(int amount)
        {
            if (player != null && player == realPlayer) player.SendMessage("TakeDamage", amount, SendMessageOptions.DontRequireReceiver);
        }

        protected bool CanSeePlayer()
        {
            return player != null && FlatDistance() <= aggroRange;
        }

        // ---------- Animasi ----------

        protected void PlayAnim(string name)
        {
            if (anim == name && !frameLocked) return;
            anim = name; frame = 0; frameTimer = 0f; frameLocked = false;
            ApplyFrame();
        }

        // Tahan satu frame tertentu (dipakai fase serangan: 0 = ancang-ancang, 1 = pukul, 2 = pulih).
        // Kalau EnemySpriteSet punya animasi fase (attack_windup / attack_strike / attack_recover),
        // fase itu diputar penuh sekali lalu berhenti di frame terakhir. Kalau tidak ada, pakai satu frame diam.
        static readonly string[] AttackPhases = { "attack_windup", "attack_strike", "attack_recover" };
        protected void ShowFrame(string name, int index)
        {
            if (name == "attack" && sprites != null && index >= 0 && index < AttackPhases.Length)
            {
                var phase = GetAnim(AttackPhases[index]);
                if (phase != null && phase.frames != null && phase.frames.Length > 0) { PlayAnim(AttackPhases[index]); return; }
            }
            anim = name; frame = index; frameLocked = true;
            ApplyFrame();
        }

        void Animate()
        {
            if (frameLocked || sprites == null) return;
            var a = GetAnim(anim);
            if (a == null || a.frames == null || a.frames.Length == 0) return;
            frameTimer += Time.deltaTime;
            float step = 1f / Mathf.Max(1f, a.fps);
            while (frameTimer >= step)
            {
                frameTimer -= step;
                if (frame < a.frames.Length - 1) frame++;
                else if (a.loop) frame = 0;
            }
            ApplyFrame();
        }

        void ApplyFrame()
        {
            if (sprites == null || body == null) return;
            var a = GetAnim(anim);
            if (a == null || a.frames == null || a.frames.Length == 0) return;
            body.sprite = a.frames[Mathf.Clamp(frame, 0, a.frames.Length - 1)];
        }

        protected EnemySpriteSet.Anim GetAnim(string name)
        {
            if (sprites == null || name == null) return null;
            if (!string.IsNullOrEmpty(directionSuffix))
            {
                var d = sprites.Get(name + directionSuffix);
                if (d != null) return d;
            }
            return sprites.Get(name);
        }

        // Ganti arah tanpa mengulang animasi dari awal.
        protected void SetDirection(string suffix)
        {
            if (directionSuffix == suffix) return;
            directionSuffix = suffix;
            ApplyFrame();
        }

        // ---------- Mati ----------

        protected virtual void OnDeath()
        {
            Enter(State.Dead);
            desiredVelocity = Vector2.zero;
            rb.linearVelocity = Vector2.zero;
            rb.simulated = false;
            foreach (var c in GetComponentsInChildren<Collider2D>()) c.enabled = false;
            if (body != null) body.color = Color.white;
            PlayAnim("death");
        }
    }
}
