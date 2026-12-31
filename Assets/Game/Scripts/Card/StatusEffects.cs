using System;
using CrownCatacombs.Combat;
using CrownCatacombs.Enemies;
using UnityEngine;

namespace CrownCatacombs.Cards
{
    // Status pada musuh dari kartu:
    //  - Terbakar : damage per detik, lidah api naik dari badan, bara, cahaya oranye, warna badan berkedip oranye
    //  - Terkutuk : menerima damage lebih besar (dan bisa bergerak lebih cepat), asap ungu, badan keunguan
    //  - Tanda    : (Leech Mark) rune merah berputar di atas kepala; pemain pulih saat musuh ini mati
    // Dipasang otomatis lewat StatusEffects.On(target).
    [DisallowMultipleComponent]
    public class StatusEffects : MonoBehaviour
    {
        static readonly Color BurnText = new Color(1f, 0.6f, 0.2f);

        Damageable dmg;
        EnemyBase enemy;
        SpriteRenderer body;
        float burnUntil, burnDps, burnTick;
        float curseUntil, curseMult = 1f, hasteMult = 1f;
        float markUntil;
        Action<StatusEffects> onMarkedDeath;
        float flameTimer, emberTimer, wispTimer;
        GameObject burnLight, runeObj;
        SpriteRenderer runeSr;

        public bool IsBurning => Time.time < burnUntil;
        public bool IsCursed => Time.time < curseUntil;
        public bool IsMarked => Time.time < markUntil;

        // Ambil (atau pasang) StatusEffects di target. Null kalau target tidak punya Damageable (misalnya boss).
        public static StatusEffects On(GameObject target)
        {
            if (target == null) return null;
            var d = target.GetComponent<Damageable>();
            if (d == null || d.IsDead || d.invulnerable) return null;
            var s = target.GetComponent<StatusEffects>();
            if (s == null) s = target.AddComponent<StatusEffects>();
            return s;
        }

        void Awake()
        {
            dmg = GetComponent<Damageable>();
            enemy = GetComponent<EnemyBase>();
            var v = transform.Find("Visual");
            body = v != null ? v.GetComponent<SpriteRenderer>() : GetComponentInChildren<SpriteRenderer>();
            dmg.OnDied += HandleDied;
        }

        public void Burn(float seconds, float dps)
        {
            bool fresh = !IsBurning;
            if (fresh) { burnTick = 0f; burnDps = 0f; }
            burnUntil = Mathf.Max(burnUntil, Time.time + seconds);
            burnDps = Mathf.Max(burnDps, dps);
            if (fresh)
            {
                CombatFx.Popup(transform.position + Vector3.up * 0.35f, "BURN", BurnText, 0.75f);
                CrownCatacombs.Audio.AudioManager.Play(CrownCatacombs.Audio.Sfx.BurnStart, transform.position, 0.7f);
                for (int i = 0; i < 4; i++) CardVfx.Flame(RandomOnBody(), 1.6f, transform);
            }
        }

        public void Curse(float seconds, float damageMult, float haste = 1f)
        {
            if (!IsCursed)
            {
                CombatFx.Popup(transform.position + Vector3.up * 0.35f, "CURSED", new Color(0.75f, 0.55f, 1f), 0.75f);
                CrownCatacombs.Audio.AudioManager.Play(CrownCatacombs.Audio.Sfx.Curse, transform.position, 0.6f);
                CardVfx.Wisps(Center(), 5, 0.25f, transform);
            }
            curseUntil = Mathf.Max(curseUntil, Time.time + seconds);
            curseMult = Mathf.Max(curseMult, damageMult);
            hasteMult = Mathf.Max(hasteMult, haste);
        }

        public void Mark(float seconds, Action<StatusEffects> onDeath)
        {
            markUntil = Time.time + seconds;
            onMarkedDeath = onDeath;
            CombatFx.Popup(transform.position + Vector3.up * 0.3f, "MARK", new Color(0.95f, 0.3f, 0.35f), 0.8f);
            CardVfx.BloodBurst(Center(), 8);
        }

        void Update()
        {
            if (dmg == null || dmg.IsDead) { Cleanup(); return; }
            float dt = Time.deltaTime;
            bool burning = IsBurning, cursed = IsCursed, marked = IsMarked;

            // ---- Terbakar ----
            if (burning)
            {
                burnTick += dt;
                if (burnTick >= 0.5f)
                {
                    burnTick -= 0.5f;
                    dmg.TakeDamageStyled(Mathf.Max(1, Mathf.RoundToInt(burnDps * 0.5f)), BurnText, 0.75f, false);
                }
                flameTimer -= dt;
                if (flameTimer <= 0f) { flameTimer = 0.06f; CardVfx.Flame(RandomOnBody(), UnityEngine.Random.Range(1.1f, 1.7f), transform); }
                emberTimer -= dt;
                if (emberTimer <= 0f) { emberTimer = 0.18f; CardVfx.Embers(RandomOnBody(), 1, 0.5f); }
                if (burnLight == null) burnLight = CardVfx.AddLight(gameObject, new Color(1f, 0.5f, 0.15f), 0.9f, 0.9f).gameObject;
                if (burnLight != null) burnLight.transform.localPosition = new Vector3(0f, 0.2f, 0f);
            }
            else
            {
                if (burnDps > 0f) CardVfx.Smoke(Center(), 2, new Color(0.35f, 0.32f, 0.34f, 0.7f), 1.3f);   // api padam
                burnDps = 0f;
                if (burnLight != null) { Destroy(burnLight); burnLight = null; }
            }

            // ---- Terkutuk ----
            dmg.damageTakenMultiplier = cursed ? curseMult : 1f;
            if (enemy != null) enemy.speedMultiplier = cursed ? hasteMult : 1f;
            if (cursed)
            {
                wispTimer -= dt;
                if (wispTimer <= 0f) { wispTimer = 0.14f; CardVfx.Wisps(RandomOnBody(), 1, 0.05f, transform); }
            }
            else { curseMult = 1f; hasteMult = 1f; }

            // ---- warna badan ----
            if (enemy != null)
            {
                Color tint = Color.white;
                if (burning) tint = Color.Lerp(Color.white, new Color(1f, 0.62f, 0.35f), 0.55f + 0.35f * Mathf.Sin(Time.time * 18f));
                if (cursed) tint *= new Color(0.82f, 0.68f, 1f);
                enemy.statusTint = tint;
            }

            // ---- Tanda ----
            if (marked)
            {
                if (runeObj == null) MakeRune();
                var db = CardVfx.DB;
                if (runeSr != null && db != null && db.rune != null && db.rune.Length > 0)
                    runeSr.sprite = db.rune[(int)(Time.time * 8f) % db.rune.Length];
                runeObj.transform.position = TopOfHead() + new Vector3(0f, 0.12f + 0.04f * Mathf.Sin(Time.time * 5f), 0f);
            }
            else if (runeObj != null) { Destroy(runeObj); runeObj = null; }
        }

        void MakeRune()
        {
            runeObj = new GameObject("MarkRune");
            runeObj.transform.localScale = Vector3.one * 1.8f;
            runeSr = runeObj.AddComponent<SpriteRenderer>();
            if (CardVfx.Mat != null) runeSr.sharedMaterial = CardVfx.Mat;
            runeSr.sortingOrder = CardVfx.FrontOrder + 2;
        }

        void Cleanup()
        {
            if (burnLight != null) { Destroy(burnLight); burnLight = null; }
            if (runeObj != null) { Destroy(runeObj); runeObj = null; }
            if (enemy != null) enemy.statusTint = Color.white;
        }

        void OnDestroy() { Cleanup(); }

        void HandleDied()
        {
            if (IsMarked && onMarkedDeath != null) onMarkedDeath(this);
            onMarkedDeath = null;
            if (IsBurning) CardVfx.Smoke(Center(), 3, new Color(0.3f, 0.28f, 0.3f, 0.8f), 1.6f);
            Cleanup();
        }

        // ---------- posisi di badan musuh ----------

        Bounds BodyBounds()
        {
            if (body != null && body.sprite != null) return body.bounds;
            return new Bounds(transform.position + new Vector3(0f, 0.35f, 0f), new Vector3(0.4f, 0.7f, 0f));
        }

        Vector3 Center() { return BodyBounds().center; }

        Vector3 TopOfHead()
        {
            var b = BodyBounds();
            return new Vector3(b.center.x, b.min.y + b.size.y * 0.8f, 0f);
        }

        Vector3 RandomOnBody()
        {
            var b = BodyBounds();
            // sprite musuh punya ruang kosong di sekelilingnya: pakai bagian tengahnya saja
            float x = b.center.x + UnityEngine.Random.Range(-0.22f, 0.22f) * b.size.x;
            float y = b.min.y + UnityEngine.Random.Range(0.08f, 0.55f) * b.size.y;
            return new Vector3(x, y, 0f);
        }
    }
}
