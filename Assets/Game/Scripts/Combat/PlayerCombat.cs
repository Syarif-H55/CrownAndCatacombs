using System;
using System.Collections;
using System.Collections.Generic;
using CrownCatacombs.Gameplay;
using CrownCatacombs.Player;
using CrownCatacombs.UI;
using UnityEngine;
using CrownCatacombs.Audio;

namespace CrownCatacombs.Combat
{
    // Serangan dasar pemain:
    //   Klik kiri        = Combo : 4 tebasan beruntun ke arah mouse (klik lagi dalam 0.6 detik untuk lanjut).
    //   Tahan klik kiri  = Heavy : setelah 0.3 detik mulai mengisi tenaga; lepas saat pedang bersinar penuh.
    //   Spasi      = Dodge : dash ke arah gerak (atau arah hadap), kebal sesaat.
    //   Klik kanan = Parry : jendela tangkis singkat. Kalau ada serangan masuk di jendela itu,
    //                        damage dibatalkan dan musuh di sekitar terpental + pingsan.
    // Damage yang masuk ke pemain disaring lewat CharacterStats.incomingDamageFilter.
    // Angka-angka di sini adalah nilai dasar; sistem kartu nanti cukup mengubah pengali (multiplier) di bawah.
    [RequireComponent(typeof(PlayerController))]
    public class PlayerCombat : MonoBehaviour
    {
        [Header("Combo (klik kiri)")]
        public int[] comboDamage = { 20, 20, 24, 34 };
        public float[] comboKnockback = { 2f, 2f, 2.5f, 4.5f };
        public float[] comboRecovery = { 0.26f, 0.26f, 0.3f, 0.5f };   // jeda sebelum tebasan berikutnya
        [Tooltip("Batas waktu klik berikutnya supaya combo berlanjut.")]
        public float comboWindow = 0.6f;

        [Header("Heavy (tahan klik kiri)")]
        public float holdThreshold = 0.3f;     // lama menahan sebelum mulai mengisi tenaga
        public float chargeTime = 0.55f;       // lama mengisi sampai penuh
        public int heavyDamage = 55;
        public float heavyRadius = 0.85f;
        public float heavyRange = 0.55f;
        public float heavyKnockback = 6f;
        public float heavyCooldown = 0.9f;
        [Range(0f, 1f)] public float chargeMoveSlow = 0.35f;

        [Header("Hitbox tebasan")]
        public float slashCooldown = 0.26f;    // dipakai bila comboRecovery kosong
        [Tooltip("Jeda dari klik sampai tebasan mengenai (detik), mengikuti frame ayunan animasi.")]
        public float slashHitDelay = 0.07f;
        public float slashRange = 0.5f;       // jarak titik tengah hitbox dari kaki pemain
        public float slashRadius = 0.55f;
        public float slashKnockback = 2.2f;
        [Range(0f, 1f)] public float slashMoveSlow = 0.4f;

        [Header("Dodge")]
        [Tooltip("Jarak dash dalam petak lantai (sama ke semua arah di grid isometric).")]
        public float dodgeTiles = 1f;
        public float dodgeDuration = 0.15f;
        public float dodgeInvulnerable = 0.28f;
        [Tooltip("Jumlah muatan dodge. Satu muatan terisi kembali setiap 'dodgeRecharge' detik.")]
        public int dodgeCharges = 3;
        public float dodgeRecharge = 5f;
        [Tooltip("Jeda minimal antar-dodge supaya muatan tidak habis dalam sekejap.")]
        public float dodgeMinInterval = 0.25f;

        [Header("Parry")]
        public float parryWindow = 0.22f;
        public float parryCooldown = 0.9f;
        public float parryStunRadius = 1.4f;
        public float parryStun = 1.5f;
        public float parryKnockback = 4f;

        [Header("Pengali dari kartu (diubah oleh sistem kartu)")]
        public float damageMultiplier = 1f;
        public float damageTakenMultiplier = 1f;
        public float cooldownMultiplier = 1f;

        // Diatur CardEffects saat game berjalan (tidak tampil di Inspector).
        [NonSerialized] public float bonusDamageMultiplier = 1f;      // buff sementara (Inferno Pact, Crimson Surge, ...)
        [NonSerialized] public float nextHitMultiplier = 1f;          // tebasan berikutnya saja (Umbral Echo, Veil of Dusk)
        [NonSerialized] public float dodgeRechargeMultiplier = 1f;    // Fleet Step
        [NonSerialized] public float parryWindowBonus;                // Phantom Guard
        [NonSerialized] public float parryStunBonus;
        [NonSerialized] public Func<GameObject, int, int> modifyOutgoing;   // damage ke satu target (Kindled Blade, Bloodlust)
        [NonSerialized] public Func<int, int> modifyIncoming;               // damage yang masuk setelah dodge/parry (perisai, Oath)

        [Header("Debug")]
        public bool drawHitbox = true;

        // Event untuk sistem kartu / efek pasif nanti
        public event Action<List<GameObject>, int> OnSlashHit;   // target yang terkena, damage
        public event Action OnDodge;
        public event Action OnParrySuccess;
        public event Action<int> OnDamageTaken;
        public event Action<GameObject, int> OnHitTarget;        // satu target terkena tebasan, damage akhir

        public bool IsInvulnerable => Time.time < invulnerableUntil;
        public bool IsParrying => Time.time < parryUntil;
        public float SlashCooldown01 => Cooldown01(nextSlash, slashCooldown);
        public int ComboStep => comboIndex;
        public bool IsCharging => charging;
        public float Charge01 => charging ? Mathf.Clamp01((Time.time - chargeStart) / chargeTime) : 0f;
        public int DodgeChargesLeft => chargesLeft;
        public float DodgeRecharge01 => chargesLeft >= dodgeCharges ? 0f : Mathf.Clamp01(rechargeTimer / Mathf.Max(0.01f, dodgeRecharge * dodgeRechargeMultiplier));
        public float ParryCooldown01 => Cooldown01(nextParry, parryCooldown);

        PlayerController controller;
        CharacterSpriteAnimator anim;
        CharacterStats stats;
        Rigidbody2D rb;
        float nextSlash, nextDodge, nextParry;
        int chargesLeft = 3; float rechargeTimer;
        int comboIndex = -1; float comboExpire;
        bool buffered; float bufferExpire;
        float pressTime; bool pressing, charging, chargeReady; float chargeStart;
        float invulnerableUntil, parryUntil;
        Vector2 lastAimFlat = Vector2.down;
        Vector3 lastHitCenter;
        float lastHitRadius;
        float lastHitTime = -1f;

        void Awake()
        {
            chargesLeft = dodgeCharges;
            controller = GetComponent<PlayerController>();
            rb = GetComponent<Rigidbody2D>();
            anim = GetComponentInChildren<CharacterSpriteAnimator>();
        }

        void Update()
        {
            BindStats();
            if (chargesLeft < dodgeCharges)
            {
                rechargeTimer += Time.deltaTime;
                if (rechargeTimer >= dodgeRecharge * dodgeRechargeMultiplier) { chargesLeft++; rechargeTimer = 0f; }
            }
            if (UIPanelManager.IsAnyPanelOpen || Time.timeScale == 0f) return;
            if (anim != null && anim.IsDead) return;
            if (rb != null && !rb.simulated) return;

            if (GameInput.DodgePressed()) { CancelCharge(); TryDodge(); return; }
            if (GameInput.ParryPressed()) { CancelCharge(); TryParry(); return; }

            // klik kiri: tekan = tebasan combo, tahan = isi tenaga, lepas = heavy
            if (GameInput.AttackPressed()) { pressing = true; pressTime = Time.time; TrySlash(); }
            if (pressing && GameInput.AttackHeld())
            {
                if (!charging && Time.time - pressTime >= holdThreshold && !controller.IsDashing) StartCharge();
                if (charging) UpdateCharge();
            }
            if (pressing && (GameInput.AttackReleased() || !GameInput.AttackHeld()))
            {
                pressing = false;
                if (charging) ReleaseCharge();
            }
            if (buffered && Time.time >= nextSlash) { buffered = false; if (Time.time <= bufferExpire) TrySlash(); }
        }

        void BindStats()
        {
            if (stats != null) return;
            stats = GetComponent<CharacterStats>();
            if (stats != null) stats.incomingDamageFilter = FilterIncomingDamage;
        }

        void OnDestroy()
        {
            if (stats != null && stats.incomingDamageFilter == FilterIncomingDamage) stats.incomingDamageFilter = null;
        }

        static float Cooldown01(float next, float total)
        {
            if (total <= 0f) return 0f;
            return Mathf.Clamp01((next - Time.time) / total);
        }

        // ---------- Slash ----------

        public void TrySlash()
        {
            if (charging || controller.IsDashing) return;
            if (Time.time < nextSlash)
            {
                buffered = true; bufferExpire = Time.time + 0.25f;    // klik sedikit terlalu cepat tetap dihitung
                return;
            }
            comboIndex = Time.time <= comboExpire ? (comboIndex + 1) % 4 : 0;
            int i = comboIndex;
            float rec = (comboRecovery != null && i < comboRecovery.Length) ? comboRecovery[i] : slashCooldown;
            nextSlash = Time.time + rec * cooldownMultiplier;
            comboExpire = nextSlash + comboWindow;
            if (i == 3) comboExpire = 0f;                               // setelah tebasan ke-4 combo mulai dari awal

            Vector2 aim = AimFlat();
            if (anim != null) { anim.FaceTowards(GameInput.MouseWorld()); anim.PlaySegment("combo", i * 2, 2); }
            AudioManager.Play(i == 3 ? Sfx.SwingFinisher : Sfx.Swing, transform.position);
            controller.Slow(slashMoveSlow, 0.22f);
            int dmg = (comboDamage != null && i < comboDamage.Length) ? comboDamage[i] : 20;
            float kb = (comboKnockback != null && i < comboKnockback.Length) ? comboKnockback[i] : slashKnockback;
            float radius = i == 3 ? slashRadius * 1.25f : slashRadius;
            StartCoroutine(SlashHit(aim, dmg, radius, slashRange, kb, slashHitDelay));
        }

        Vector2 AimFlat()
        {
            Vector2 toMouse = GameInput.MouseWorld() - transform.position;
            if (toMouse.sqrMagnitude > 0.0001f) lastAimFlat = GameInput.ScreenToFlat(toMouse).normalized;
            return lastAimFlat;
        }

        // ---------- Heavy ----------

        void StartCharge()
        {
            charging = true; chargeReady = false; chargeStart = Time.time;
            buffered = false; comboExpire = 0f;
            if (anim != null) { anim.FaceTowards(GameInput.MouseWorld()); anim.PlaySegment("heavy", 0, 2, true); }
        }

        void UpdateCharge()
        {
            controller.Slow(chargeMoveSlow, 0.1f);
            if (anim != null) anim.FaceTowards(GameInput.MouseWorld());
            if (!chargeReady && Time.time - chargeStart >= chargeTime)
            {
                chargeReady = true;
                AudioManager.Play(Sfx.HeavyCharged, transform.position);
                CombatFx.Ring(transform.position + new Vector3(0f, 0.35f, 0f), new Color(1f, 0.9f, 0.5f, 0.9f), 0.4f, 1.1f, 0.3f);
            }
        }

        void ReleaseCharge()
        {
            charging = false;
            if (!chargeReady) { if (anim != null) anim.StopOneShot(); return; }   // dilepas terlalu cepat: batal
            chargeReady = false;
            nextSlash = Time.time + heavyCooldown * cooldownMultiplier;
            Vector2 aim = AimFlat();
            if (anim != null) { anim.FaceTowards(GameInput.MouseWorld()); anim.PlaySegment("heavy", 2, 2); }
            AudioManager.Play(Sfx.HeavyRelease, transform.position);
            controller.Slow(0.2f, 0.3f);
            StartCoroutine(SlashHit(aim, heavyDamage, heavyRadius, heavyRange, heavyKnockback, 0.05f));
        }

        void CancelCharge()
        {
            if (!charging) return;
            charging = false; chargeReady = false; pressing = false;
            if (anim != null) anim.StopOneShot();
        }

        IEnumerator SlashHit(Vector2 aimFlat, int baseDamage, float radius, float range, float knockback, float delay)
        {
            yield return new WaitForSeconds(delay);
            Vector2 dir = GameInput.FlatToScreen(aimFlat).normalized;
            Vector3 center = transform.position + (Vector3)(dir * range) + new Vector3(0f, 0.12f, 0f);
            lastHitCenter = center; lastHitTime = Time.time; lastHitRadius = radius;

            int dmg = Mathf.Max(1, Mathf.RoundToInt(baseDamage * damageMultiplier * bonusDamageMultiplier * nextHitMultiplier));
            nextHitMultiplier = 1f;                                     // bonus "tebasan berikutnya" terpakai
            var hit = new List<GameObject>();
            foreach (var col in Physics2D.OverlapCircleAll(center, radius))
            {
                var target = col.attachedRigidbody != null ? col.attachedRigidbody.gameObject : col.gameObject;
                if (target == gameObject || target.transform.IsChildOf(transform) || hit.Contains(target)) continue;
                if (target.CompareTag("Player")) continue;
                if (!CanBeHit(target)) continue;
                hit.Add(target);
                int d = modifyOutgoing != null ? Mathf.Max(1, modifyOutgoing(target, dmg)) : dmg;
                target.SendMessage("TakeDamage", d, SendMessageOptions.DontRequireReceiver);
                target.SendMessage("ApplyKnockback", dir * knockback, SendMessageOptions.DontRequireReceiver);
                OnHitTarget?.Invoke(target, d);
            }
            if (hit.Count > 0) OnSlashHit?.Invoke(hit, dmg);
        }

        // Hanya objek yang memang bisa menerima damage (Damageable, boss, atau script musuh tim yang punya TakeDamage).
        static bool CanBeHit(GameObject target)
        {
            foreach (var mb in target.GetComponents<MonoBehaviour>())
            {
                if (mb == null) continue;
                if (mb is Damageable) return true;
                if (mb.GetType().GetMethod("TakeDamage", new[] { typeof(int) }) != null && !(mb is CharacterStats)) return true;
            }
            return false;
        }

        // ---------- Dodge ----------

        public void GrantInvulnerability(float seconds)
        {
            invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + seconds);
        }

        public void TryDodge()
        {
            if (chargesLeft <= 0 || Time.time < nextDodge) return;
            if (chargesLeft == dodgeCharges) rechargeTimer = 0f;          // mulai mengisi dari nol
            chargesLeft--;
            nextDodge = Time.time + dodgeMinInterval;
            Vector2 dir = controller.MoveInput;
            if (dir.sqrMagnitude < 0.01f)
                dir = anim != null ? GameInput.FlatToScreen(anim.Facing).normalized : Vector2.down;
            // Jarak dihitung di ruang "datar" (petak = 1x1) lalu dikembalikan ke layar,
            // supaya dash ke atas/bawah tidak melewati lebih banyak petak daripada ke samping.
            Vector2 flat = GameInput.ScreenToFlat(dir).normalized * dodgeTiles;
            Vector2 move = GameInput.FlatToScreen(flat);
            controller.Dash(move, move.magnitude / Mathf.Max(0.01f, dodgeDuration), dodgeDuration);
            invulnerableUntil = Time.time + dodgeInvulnerable;
            if (anim != null) { anim.Face(GameInput.ScreenToFlat(dir)); anim.PlayOnce("dodge"); }
            OnDodge?.Invoke();
        }

        // ---------- Parry ----------

        public void TryParry()
        {
            if (Time.time < nextParry) return;
            nextParry = Time.time + parryCooldown * cooldownMultiplier;
            parryUntil = Time.time + parryWindow + parryWindowBonus;
            AudioManager.Play(Sfx.ParryTry, transform.position);
            if (anim != null) anim.FaceTowards(GameInput.MouseWorld());
            CombatFx.Ring(transform.position + new Vector3(0f, 0.3f, 0f), new Color(0.55f, 0.8f, 1f, 0.7f), 0.6f, 0.9f, parryWindow);
            CombatFx.Flash(gameObject, new Color(0.7f, 0.85f, 1f), parryWindow);
        }

        void ParrySuccess()
        {
            parryUntil = 0f;
            invulnerableUntil = Time.time + 0.3f;
            nextParry = Time.time + 0.2f;                         // tangkisan sukses: bisa parry lagi lebih cepat
            CombatFx.Ring(transform.position + new Vector3(0f, 0.3f, 0f), CombatFx.ParryColor, 0.5f, parryStunRadius * 2.2f, 0.35f);
            CombatFx.Popup(transform.position + Vector3.up * 0.4f, "PARRY!", CombatFx.ParryColor, 1.1f);
            foreach (var col in Physics2D.OverlapCircleAll(transform.position, parryStunRadius))
            {
                var target = col.attachedRigidbody != null ? col.attachedRigidbody.gameObject : col.gameObject;
                if (target == gameObject || target.CompareTag("Player") || !CanBeHit(target)) continue;
                Vector2 away = (target.transform.position - transform.position);
                target.SendMessage("Stun", parryStun + parryStunBonus, SendMessageOptions.DontRequireReceiver);
                target.SendMessage("ApplyKnockback", away.normalized * parryKnockback, SendMessageOptions.DontRequireReceiver);
            }
            OnParrySuccess?.Invoke();
        }

        // ---------- Damage yang masuk ----------

        // Dipanggil CharacterStats.TakeDamage sebelum HP dikurangi. Kembalikan 0 untuk membatalkan damage.
        int FilterIncomingDamage(int amount)
        {
            if (IsParrying) { ParrySuccess(); return 0; }
            if (IsInvulnerable) return 0;
            if (modifyIncoming != null) amount = modifyIncoming(amount);
            if (amount <= 0) return 0;
            int final = Mathf.Max(1, Mathf.RoundToInt(amount * damageTakenMultiplier));
            CombatFx.Popup(transform.position, "-" + final, CombatFx.PlayerHurtColor);
            OnDamageTaken?.Invoke(final);
            return final;
        }

        void OnDrawGizmos()
        {
            if (!drawHitbox || !Application.isPlaying || Time.time - lastHitTime > 0.25f) return;
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.8f);
            Gizmos.DrawWireSphere(lastHitCenter, lastHitRadius);
        }
    }
}
