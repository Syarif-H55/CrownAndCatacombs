using System;
using UnityEngine;
using CrownCatacombs.Audio;

namespace CrownCatacombs.Combat
{
    // HP untuk apa pun yang bisa diserang pemain (musuh, boneka latihan, benda yang bisa dihancurkan).
    // Menerima pesan yang sama dengan boss stage 3: TakeDamage(int), plus Stun(float) dan ApplyKnockback(Vector2).
    // Butuh Collider2D (di objek ini atau anaknya) supaya bisa terkena hitbox Slash.
    public class Damageable : MonoBehaviour
    {
        public int maxHp = 60;
        [Tooltip("Hancurkan objek saat HP habis. Matikan untuk boneka latihan.")]
        public bool destroyOnDeath = true;
        public float destroyDelay = 0.25f;
        [Tooltip("Ketahanan terhadap dorongan (0 = terdorong penuh, 1 = tidak bergeser).")]
        [Range(0f, 1f)] public float knockbackResist = 0f;
        [Tooltip("Pengali lama pingsan dari Parry (boss: kurang dari 1).")]
        [Min(0f)] public float stunMultiplier = 1f;
        public bool showDamageNumbers = true;

        public int CurrentHp { get; private set; }
        public bool IsDead { get; private set; }
        public float StunnedUntil { get; private set; }
        public bool IsStunned => Time.time < StunnedUntil;

        public event Action<int> OnDamaged;     // jumlah damage
        public event Action OnDied;
        public static event Action<Damageable> OnAnyDied;   // dipakai kartu (Crown's Grace, Valerian Banner, Leech Mark)

        // Diatur oleh StatusEffects (misalnya Terkutuk = 1.3).
        [NonSerialized] public float damageTakenMultiplier = 1f;
        // Tidak bisa dilukai (misalnya boss yang belum bangkit).
        [NonSerialized] public bool invulnerable;
        [NonSerialized] public Sfx deathSound = Sfx.EnemyDeath;

        Rigidbody2D rb;

        void Awake()
        {
            CurrentHp = maxHp;
            rb = GetComponent<Rigidbody2D>();
        }

        public void TakeDamage(int amount)
        {
            TakeDamageStyled(amount, CombatFx.DamageColor, 1f, true);
        }

        // Damage dengan warna angka sendiri, misalnya damage Terbakar (oranye, lebih kecil, tanpa kilat merah).
        public void TakeDamageStyled(int amount, Color popupColor, float popupSize, bool flash)
        {
            if (IsDead || amount <= 0 || invulnerable) return;
            amount = Mathf.Max(1, Mathf.RoundToInt(amount * damageTakenMultiplier));
            CurrentHp = Mathf.Max(0, CurrentHp - amount);
            if (showDamageNumbers) CombatFx.Popup(transform.position, amount.ToString(), popupColor, popupSize);
            if (flash) { CombatFx.Flash(gameObject, new Color(1f, 0.55f, 0.55f), 0.1f); AudioManager.Play(Sfx.HitEnemy, transform.position); }
            OnDamaged?.Invoke(amount);
            if (CurrentHp == 0) Die();
        }

        public void Stun(float seconds)
        {
            if (IsDead || invulnerable || stunMultiplier <= 0f) return;
            StunnedUntil = Mathf.Max(StunnedUntil, Time.time + seconds * stunMultiplier);
            CombatFx.Popup(transform.position + Vector3.up * 0.25f, "STUN", CombatFx.ParryColor, 0.8f);
        }

        public void ApplyKnockback(Vector2 impulse)
        {
            if (IsDead || rb == null || rb.bodyType != RigidbodyType2D.Dynamic) return;
            rb.AddForce(impulse * (1f - knockbackResist), ForceMode2D.Impulse);
        }

        public void Heal(int amount)
        {
            if (IsDead) return;
            CurrentHp = Mathf.Min(maxHp, CurrentHp + amount);
        }

        public void ResetHp()
        {
            IsDead = false;
            CurrentHp = maxHp;
        }

        void Die()
        {
            IsDead = true;
            AudioManager.Play(deathSound, transform.position);
            OnDied?.Invoke();
            OnAnyDied?.Invoke(this);
            if (destroyOnDeath) Destroy(gameObject, destroyDelay);
        }
    }
}
