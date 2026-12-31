using CrownCatacombs.Cards;
using CrownCatacombs.Combat;
using UnityEngine;
using CrownCatacombs.Audio;

namespace CrownCatacombs.Enemies
{
    // Raja Iblis, boss Stage 3. Gambar 8 arah dari tim art (Art/Characters/DemonKing).
    // Memakai sistem musuh yang sama dengan musuh biasa, jadi Parry, Dodge, dan semua efek kartu tetap berlaku.
    //
    // Alur:
    //  Tidur    : tidak terlihat dan tidak bisa diserang, hanya lingkaran ungu berdenyut di lantai.
    //  Bangkit  : pemain mendekat -> Raja Iblis muncul dari kabut ungu, bar HP dan dialog muncul.
    //  Bertarung:
    //    - Tebasan   : dekat, ancang-ancang (kedip merah, bisa di-Parry) lalu tebasan lebar.
    //    - Terjangan : jauh, ancang-ancang lalu menerjang cepat ke arah pemain (pakai animasi dodge).
    //    - Nova      : fase 2 (HP <= 50%), lingkaran merah di lantai lalu ledakan kegelapan. Hindari dengan Dodge.
    //  Mati     : animasi mati, lalu objek dihapus -> StageController menjatuhkan kunci -> putri bisa dibebaskan.
    public class DemonKingAI : EnemyBase
    {
        [Header("Bangkit")]
        public float awakenRadius = 3f;          // petak
        public float emergeTime = 1.8f;

        [Header("Tebasan")]
        public float slashRange = 1.1f;
        public float slashHitRange = 1.6f;
        public float slashWindup = 0.6f;
        public float slashStrike = 0.2f;
        public float slashRecover = 0.6f;

        [Header("Terjangan")]
        public float dashMinDistance = 2.2f;
        public float dashWindup = 0.5f;
        public float dashSpeed = 7f;
        public float dashTime = 0.35f;
        public float dashHitRange = 0.75f;
        public int dashDamage = 15;
        public float dashCooldown = 4.5f;

        [Header("Nova (fase 2)")]
        public float novaRadius = 1.8f;
        public float novaWindup = 0.95f;
        public int novaDamage = 20;
        public float novaCooldown = 7f;

        [Header("Dialog (diisi builder)")]
        public Sprite portraitLaugh, portraitAngry, portraitHurt, portraitSmirk;

        static readonly string[] DirNames = { "right", "up_right", "up", "up_left", "left", "down_left", "down", "down_right" };

        enum Move { Slash, Dash, Nova }
        Move move;
        bool awake, emerged, phase2, struck;
        float emergeTimer, nextDash, nextNova, pulseTimer, auraTimer;
        Vector2 dashDir;
        float baseSpeed, baseAccel;
        Collider2D[] colliders;
        BossBar bar;

        protected override void Awake()
        {
            base.Awake();
            useFlipX = false;
            hp.deathSound = Sfx.BossDeath;
            directionSuffix = "_down";
            hp.destroyDelay = 3f;
            hp.knockbackResist = 0.9f;
            hp.stunMultiplier = 0.6f;
            baseSpeed = moveSpeed; baseAccel = acceleration;
            colliders = GetComponentsInChildren<Collider2D>();
            SetDormant(true);
        }

        void SetDormant(bool dormant)
        {
            hp.invulnerable = dormant;
            rb.simulated = !dormant;
            foreach (var c in colliders) if (c != null) c.enabled = !dormant;
            if (body != null) { var col = body.color; col.a = dormant ? 0f : 1f; body.color = col; }
        }

        protected override void Update()
        {
            if (!emerged) { UpdateDormant(); return; }
            base.Update();
            if (state == State.Dead) return;
            if (bar != null) bar.Set(hp.CurrentHp, hp.maxHp);

            if (!phase2 && hp.CurrentHp <= hp.maxHp / 2) EnterPhase2();
            if (phase2)
            {
                auraTimer -= Time.deltaTime;
                if (auraTimer <= 0f && CardVfx.DB != null)
                {
                    auraTimer = 0.1f;
                    var r = Random.insideUnitCircle * 0.4f;
                    CardVfx.Spawn(CardVfx.DB.wisp, transform.position + new Vector3(r.x, r.y * 0.5f + 0.05f, 0f), new Vector2(0f, 0.6f),
                                  0.6f, 1.6f, 0.4f, Color.white, new Color(1, 1, 1, 0), 12f, 0f, 0f, transform);
                }
            }
        }

        void UpdateDormant()
        {
            var p = GameObject.FindWithTag("Player");
            pulseTimer -= Time.deltaTime;
            if (!awake)
            {
                if (pulseTimer <= 0f)
                {
                    pulseTimer = 1.1f;
                    CombatFx.Ring(transform.position, new Color(0.55f, 0.25f, 0.9f, 0.7f), 0.6f, 2.2f, 1f);
                }
                if (p != null && GameInput.ScreenToFlat(p.transform.position - transform.position).magnitude <= awakenRadius) StartEmerge();
                return;
            }

            // muncul dari kabut ungu
            emergeTimer += Time.deltaTime;
            float t = Mathf.Clamp01(emergeTimer / emergeTime);
            if (body != null) { var c = body.color; c.a = t; body.color = c; }
            if (pulseTimer <= 0f)
            {
                pulseTimer = 0.12f;
                CardVfx.Wisps(transform.position + new Vector3(0f, 0.3f, 0f), 2, 0.45f);
                CardVfx.Smoke(transform.position + new Vector3(0f, 0.15f, 0f), 1, new Color(0.2f, 0.1f, 0.3f, 0.8f), 2.2f);
            }
            if (p != null) FacePoint(p.transform.position);
            PlayAnim("idle");
            if (t >= 1f)
            {
                emerged = true;
                SetDormant(false);
                Enter(State.Chase);
                nextDash = Time.time + 2.5f;
                CombatFx.Ring(transform.position, new Color(0.7f, 0.3f, 1f, 0.9f), 0.5f, 4f, 0.6f);
                CardVfx.LightFlash(transform.position, new Color(0.6f, 0.25f, 1f), 3.5f, 2f, 0.8f);
            }
        }

        void StartEmerge()
        {
            awake = true;
            emergeTimer = 0f;
            bar = BossBar.Show("RAJA IBLIS");
            AudioManager.Play(Sfx.BossAwaken, transform.position);
            AudioManager.PlayMusic(Music.Boss, 2f);
            BossBar.Say(portraitLaugh, "Raja Iblis", "Pangeran kecil... kau datang untuk mati di depan putrimu?");
        }

        void EnterPhase2()
        {
            phase2 = true;
            AudioManager.Play(Sfx.BossPhase2, transform.position);
            AudioManager.PlayMusic(Music.BossPhase2, 1.5f);
            moveSpeed = baseSpeed * 1.25f;
            slashWindup *= 0.8f; dashWindup *= 0.8f; dashCooldown *= 0.75f;
            nextNova = Time.time + 1.5f;
            CombatFx.Popup(transform.position + Vector3.up * 1.2f, "MURKA!", new Color(0.85f, 0.3f, 1f), 1.4f);
            CombatFx.Ring(transform.position, new Color(0.7f, 0.2f, 1f, 0.9f), 0.5f, 3.5f, 0.6f);
            CardVfx.Wisps(transform.position + new Vector3(0f, 0.4f, 0f), 14, 0.6f);
            BossBar.Say(portraitAngry, "Raja Iblis", "Cukup bermainnya! Rasakan kegelapan sejati!");
        }

        protected override void Think()
        {
            switch (state)
            {
                case State.Idle:
                case State.Chase:
                {
                    acceleration = baseAccel;
                    FacePoint(player.position);
                    float d = FlatDistance();
                    if (phase2 && Time.time >= nextNova && d <= novaRadius + 1.2f) { Begin(Move.Nova); break; }
                    if (d <= slashRange) { Begin(Move.Slash); break; }
                    if (d >= dashMinDistance && Time.time >= nextDash) { Begin(Move.Dash); break; }
                    MoveToward(DirToPlayer(), moveSpeed);
                    PlayAnim("walk");
                    break;
                }

                case State.Windup:
                    if (move != Move.Dash) FacePoint(player.position);
                    if (move == Move.Dash) PlayAnim("idle");
                    else ShowFrame("attack", 0);
                    if (move == Move.Nova && Mathf.Repeat(stateTime, 0.3f) < Time.deltaTime)
                        CombatFx.Ring(transform.position, new Color(1f, 0.2f, 0.25f, 0.85f), novaRadius * 2f, novaRadius * 2f + 0.1f, 0.3f);
                    if (stateTime >= (move == Move.Slash ? slashWindup : move == Move.Dash ? dashWindup : novaWindup))
                    {
                        Enter(State.Attack);
                        struck = false;
                        if (move == Move.Dash)
                        {
                            Vector2 flat = GameInput.ScreenToFlat(player.position - transform.position).normalized;
                            dashDir = GameInput.FlatToScreen(flat);
                            CardVfx.Smoke(transform.position + new Vector3(0f, 0.2f, 0f), 4, new Color(0.25f, 0.12f, 0.35f, 0.8f), 1.8f);
                        }
                    }
                    break;

                case State.Attack:
                    if (move == Move.Slash) DoSlash();
                    else if (move == Move.Dash) DoDash();
                    else DoNova();
                    break;

                case State.Recover:
                    acceleration = baseAccel;
                    if (move == Move.Dash) PlayAnim("idle"); else ShowFrame("attack", 2);
                    if (stateTime >= (move == Move.Slash ? slashRecover : 0.55f)) Enter(State.Chase);
                    break;
            }
        }

        // tebasan / terjangan / nova punya suara sendiri
        protected override Sfx AttackSound => move == Move.Slash ? Sfx.BossSlash : move == Move.Dash ? Sfx.BossDash : Sfx.BossNova;

        void Begin(Move m)
        {
            move = m;
            Enter(State.Windup);
            if (m == Move.Dash) { nextDash = Time.time + dashCooldown; FacePoint(player.position); }
            if (m == Move.Nova)
            {
                nextNova = Time.time + novaCooldown;
                CombatFx.Popup(transform.position + Vector3.up * 1.1f, "!", new Color(1f, 0.3f, 0.3f), 1.6f);
            }
        }

        void DoSlash()
        {
            ShowFrame("attack", 1);
            if (!struck)
            {
                struck = true;
                Vector3 front = transform.position + (Vector3)(DirToPlayer() * 0.4f) + new Vector3(0f, 0.3f, 0f);
                CombatFx.Ring(front, new Color(1f, 0.35f, 0.3f, 0.9f), 0.4f, 1.8f, 0.25f);
                if (FlatDistance() <= slashHitRange) HitPlayer(damage);
            }
            if (stateTime >= slashStrike) Enter(State.Recover);
        }

        void DoDash()
        {
            PlayAnim("dodge");
            acceleration = 80f;
            MoveToward(dashDir, dashSpeed);
            if (Mathf.Repeat(stateTime, 0.05f) < Time.deltaTime && body != null)
                CardVfx.Afterimage(body, body.transform.position, new Color(0.6f, 0.25f, 0.9f, 0.5f), 0.3f);
            if (!struck && player != null && FlatDistance() <= dashHitRange) { struck = true; HitPlayer(dashDamage); }
            if (stateTime >= dashTime) { desiredVelocity = Vector2.zero; Enter(State.Recover); }
        }

        void DoNova()
        {
            ShowFrame("attack", 1);
            if (!struck)
            {
                struck = true;
                Vector3 c = transform.position + new Vector3(0f, 0.1f, 0f);
                CombatFx.Ring(c, new Color(0.75f, 0.25f, 1f, 0.95f), 0.4f, novaRadius * 2.2f, 0.45f);
                CombatFx.Ring(c, new Color(1f, 0.3f, 0.35f, 0.8f), 0.2f, novaRadius * 1.6f, 0.35f);
                for (int i = 0; i < 18; i++)
                {
                    float a = i * Mathf.PI * 2f / 18f;
                    CardVfx.Wisps(c + new Vector3(Mathf.Cos(a) * novaRadius * 0.8f, Mathf.Sin(a) * novaRadius * 0.4f, 0f), 1, 0.05f);
                }
                CardVfx.LightFlash(c, new Color(0.65f, 0.2f, 1f), novaRadius * 2f, 2f, 0.5f);
                if (FlatDistance() <= novaRadius) HitPlayer(novaDamage);
            }
            if (stateTime >= 0.25f) Enter(State.Recover);
        }

        // Pilih gambar dari 8 arah berdasarkan arah ke titik (dihitung di ruang datar isometric).
        void FacePoint(Vector3 target)
        {
            Vector2 flat = GameInput.ScreenToFlat(target - transform.position);
            if (flat.sqrMagnitude < 0.0004f) return;
            float ang = Mathf.Atan2(flat.y, flat.x) * Mathf.Rad2Deg;
            int i = Mathf.RoundToInt(ang / 45f);
            i = ((i % 8) + 8) % 8;
            SetDirection("_" + DirNames[i]);
        }

        protected override void OnDeath()
        {
            base.OnDeath();
            AudioManager.StopMusic(2.5f);
            if (bar != null) bar.Hide(2.5f);
            BossBar.Say(portraitHurt, "Raja Iblis", "Tidak... mungkin... mahkota ini... milikku...");
            CombatFx.Ring(transform.position, new Color(0.75f, 0.3f, 1f, 0.95f), 0.5f, 5f, 1f);
            CardVfx.Explosion(transform.position + new Vector3(0f, 0.5f, 0f), 3f);
            CardVfx.Wisps(transform.position + new Vector3(0f, 0.4f, 0f), 20, 0.7f);
            CardVfx.LightFlash(transform.position, new Color(0.7f, 0.3f, 1f), 4f, 2.5f, 1.2f);
        }

        void OnDestroy()
        {
            if (bar != null) bar.Hide(0f);
        }
    }
}
