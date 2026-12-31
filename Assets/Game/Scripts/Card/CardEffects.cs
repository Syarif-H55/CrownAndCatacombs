using System.Collections.Generic;
using CrownCatacombs.Combat;
using CrownCatacombs.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using CrownCatacombs.Audio;

namespace CrownCatacombs.Cards
{
    // Menjalankan efek semua kartu. Dipasang otomatis di Player oleh CardRunDirector.
    // Kartu aktif: dipicu SkillBook.OnCardUsed (tombol 1/2/3 di hotbar).
    // Kartu pasif: dibaca dari SkillBook setiap kali isinya berubah.
    [DisallowMultipleComponent]
    public class CardEffects : MonoBehaviour
    {
        // StageFlow memakai ini supaya HP yang dibayar kartu (Blood Tithe, Inferno Pact) tidak memutar animasi "hurt".
        public static bool SilentHpChange;

        SkillBook book;
        CharacterStats stats;
        PlayerCombat combat;
        PlayerController controller;
        Rigidbody2D body;
        SpriteRenderer visual;

        // ----- buff sementara -----
        float infernoUntil, surgeUntil, surgeMult = 1f, bannerUntil, veilUntil, oathUntil;
        int titheHits;
        float shieldHp, shieldUntil;      // Royal Aegis
        float wardHp;                     // Kingsguard (sampai pecah)
        bool oathUsedThisStage, phoenixUsedThisStage, veilCurseNext, umbralCurseNext;
        int oathPenalty;
        float ringUntil, ringTick;
        readonly HashSet<GameObject> ringTouched = new HashSet<GameObject>();
        float drainTick, shieldFxTimer;
        float healCarry;

        // ----- tampilan -----
        GameObject ringObj; SpriteRenderer[] ringFlames;
        GameObject shieldObj; SpriteRenderer shieldSr;
        float auraTimer; bool tinted;
        SortingGroup playerGroup;
        static readonly Color Gold = new Color(1f, 0.85f, 0.4f);
        static readonly Color ShadowPurple = new Color(0.35f, 0.22f, 0.5f, 0.85f);

        // ----- pasif -----
        int tEmberHeart, tKindled, tPhoenix, tVampiric, tBloodlust, tIronVeins, tFleet, tUmbral, tPhantom, tWard, tKingsguard, tGrace;
        SkillData pEmberHeart, pKindled, pPhoenix, pVampiric, pBloodlust, pIronVeins, pFleet, pUmbral, pPhantom, pWard, pKingsguard, pGrace;

        void Awake()
        {
            book = GetComponent<SkillBook>();
            stats = GetComponent<CharacterStats>();
            combat = GetComponent<PlayerCombat>();
            controller = GetComponent<PlayerController>();
            body = GetComponent<Rigidbody2D>();
            var v = transform.Find("Visual");
            visual = v != null ? v.GetComponent<SpriteRenderer>() : GetComponentInChildren<SpriteRenderer>();
        }

        void OnEnable()
        {
            if (book != null) { book.OnCardUsed += UseCard; book.OnChanged += RefreshPassives; }
            if (combat != null)
            {
                combat.modifyOutgoing = ModifyOutgoing;
                combat.modifyIncoming = ModifyIncoming;
                combat.OnHitTarget += HandleHit;
                combat.OnSlashHit += HandleSlash;
                combat.OnDodge += HandleDodge;
                combat.OnDamageTaken += HandleDamageTaken;
            }
            Damageable.OnAnyDied += HandleKill;
            RefreshPassives();
        }

        void OnDisable()
        {
            if (book != null) { book.OnCardUsed -= UseCard; book.OnChanged -= RefreshPassives; }
            if (combat != null)
            {
                if (combat.modifyOutgoing == (System.Func<GameObject, int, int>)ModifyOutgoing) combat.modifyOutgoing = null;
                if (combat.modifyIncoming == (System.Func<int, int>)ModifyIncoming) combat.modifyIncoming = null;
                combat.OnHitTarget -= HandleHit;
                combat.OnSlashHit -= HandleSlash;
                combat.OnDodge -= HandleDodge;
                combat.OnDamageTaken -= HandleDamageTaken;
            }
            Damageable.OnAnyDied -= HandleKill;
        }

        // Dipanggil saat stage dimulai atau diulang setelah mati.
        public void OnStageStart()
        {
            infernoUntil = surgeUntil = bannerUntil = veilUntil = oathUntil = ringUntil = shieldUntil = 0f;
            shieldHp = 0f; titheHits = 0; surgeMult = 1f;
            veilCurseNext = umbralCurseNext = false;
            oathUsedThisStage = phoenixUsedThisStage = false;
            oathPenalty = 0;
            PlayerPresence.Clear();
            if (book != null) book.ResetCooldowns();
            RefreshPassives();
            wardHp = tKingsguard > 0 ? pKingsguard.Value(tKingsguard) : 0f;
            if (combat != null) combat.nextHitMultiplier = 1f;
        }

        // ---------- Pasif ----------

        void RefreshPassives()
        {
            if (book == null) return;
            Get("ember_heart", out pEmberHeart, out tEmberHeart);
            Get("kindled_blade", out pKindled, out tKindled);
            Get("phoenix_ash", out pPhoenix, out tPhoenix);
            Get("vampiric_edge", out pVampiric, out tVampiric);
            Get("bloodlust", out pBloodlust, out tBloodlust);
            Get("iron_veins", out pIronVeins, out tIronVeins);
            Get("fleet_step", out pFleet, out tFleet);
            Get("umbral_echo", out pUmbral, out tUmbral);
            Get("phantom_guard", out pPhantom, out tPhantom);
            Get("royal_ward", out pWard, out tWard);
            Get("kingsguard", out pKingsguard, out tKingsguard);
            Get("crowns_grace", out pGrace, out tGrace);

            if (combat != null)
            {
                combat.dodgeRechargeMultiplier = tFleet > 0 ? 1f - pFleet.Value(tFleet) / 100f : 1f;
                combat.parryWindowBonus = tPhantom > 0 ? pPhantom.Value(tPhantom) : 0f;
                combat.parryStunBonus = tPhantom > 0 ? 0.25f + 0.25f * tPhantom : 0f;
                combat.damageTakenMultiplier = tWard > 0 ? 1f - pWard.Value(tWard) / 100f : 1f;
            }
            ApplyMaxHp();
        }

        void Get(string id, out SkillData card, out int tier)
        {
            card = null; tier = 0;
            for (int i = 0; i < SkillBook.PassiveSlotCount; i++)
            {
                var p = book.GetPassive(i);
                if (p != null && !p.IsEmpty && p.card.effectId == id) { card = p.card; tier = p.tier; return; }
            }
        }

        void ApplyMaxHp()
        {
            if (stats == null) return;
            int bonus = (tIronVeins > 0 ? Mathf.RoundToInt(pIronVeins.Value(tIronVeins)) : 0) - oathPenalty;
            if (bonus != stats.bonusMaxHP) stats.SetBonusMaxHP(bonus);
        }

        // ---------- Kartu aktif ----------

        void UseCard(int slot, SkillData card)
        {
            if (card == null || stats == null || stats.IsDead) return;
            Vector3 pos = transform.position;
            Color col = CardDatabase.Load() != null ? CardDatabase.Load().ElementColor(card.element) : Color.white;
            CombatFx.Popup(pos + Vector3.up * 0.75f, card.displayName, col, 0.9f);
            AudioManager.Play(CardSound(card.effectId), pos);

            switch (card.effectId)
            {
                case "ember_shot":
                {
                    Vector2 dir = ((Vector2)(GameInput.MouseWorld() - pos)).normalized;
                    if (dir.sqrMagnitude < 0.01f) dir = Vector2.right;
                    PlayerProjectile.Fire(pos + new Vector3(0f, 0.3f, 0f) + (Vector3)(dir * 0.25f), dir * 5f, Mathf.RoundToInt(30 * combat.damageMultiplier * combat.bonusDamageMultiplier), 3f, 5f);
                    break;
                }
                case "ring_of_flame":
                    ringUntil = Time.time + 4f; ringTick = 0f; ringTouched.Clear();
                    StartRing();
                    break;
                case "inferno_pact":
                    infernoUntil = Time.time + 8f; drainTick = 0f;
                    CombatFx.Ring(pos, new Color(1f, 0.45f, 0.1f, 0.9f), 0.3f, 1.6f, 0.4f);
                    for (int i = 0; i < 10; i++) CardVfx.Flame(Feet(0.35f), 1.8f, transform);
                    CardVfx.Embers(pos + Vector3.up * 0.4f, 14, 1.2f);
                    CardVfx.LightFlash(pos, new Color(1f, 0.5f, 0.15f), 2.2f, 1.6f, 0.5f);
                    break;
                case "blood_tithe":
                    PayHp(10);
                    titheHits = 5;
                    CardVfx.BloodBurst(pos + Vector3.up * 0.45f, 16);
                    break;
                case "leech_mark":
                {
                    var target = Nearest(pos, 4f);
                    if (target == null) { CombatFx.Popup(pos + Vector3.up * 0.5f, "Tidak ada target", Color.gray, 0.7f); book.ResetCooldown(slot); break; }
                    var st = StatusEffects.On(target);
                    if (st == null) break;
                    st.Mark(15f, s => Heal(s.IsBurning ? 30 : 15));
                    break;
                }
                case "crimson_surge":
                    PayHp(Mathf.RoundToInt(stats.CurrentHP * 0.15f));
                    surgeMult = stats.CurrentHP < stats.MaxHP * 0.5f ? 2f : 1.6f;
                    surgeUntil = Time.time + 6f;
                    CombatFx.Ring(pos, new Color(0.9f, 0.1f, 0.2f, 0.9f), 0.3f, 1.4f, 0.35f);
                    CardVfx.BloodBurst(pos + Vector3.up * 0.45f, 20);
                    CardVfx.LightFlash(pos, new Color(1f, 0.2f, 0.25f), 2f, 1.4f, 0.45f);
                    break;
                case "shadow_step":
                    ShadowStep();
                    break;
                case "veil_of_dusk":
                    veilUntil = Time.time + 3f;
                    PlayerPresence.HiddenUntil = veilUntil;
                    veilCurseNext = true;
                    combat.nextHitMultiplier = 2f;
                    CardVfx.Smoke(pos + Vector3.up * 0.3f, 7, ShadowPurple, 2f);
                    CardVfx.Wisps(pos + Vector3.up * 0.3f, 6, 0.3f);
                    break;
                case "curse_of_azathoth":
                    foreach (var d in FindObjectsByType<Damageable>(FindObjectsSortMode.None))
                    {
                        if (d.IsDead || d.gameObject == gameObject) continue;
                        var st = StatusEffects.On(d.gameObject);
                        if (st != null) st.Curse(8f, 1.3f, 1.3f);
                    }
                    CombatFx.Ring(pos, new Color(0.6f, 0.35f, 1f, 0.9f), 0.5f, 3f, 0.5f);
                    CombatFx.Ring(pos, new Color(0.4f, 0.2f, 0.7f, 0.7f), 0.3f, 4.5f, 0.8f);
                    CardVfx.Wisps(pos + Vector3.up * 0.3f, 12, 0.5f);
                    CardVfx.LightFlash(pos, new Color(0.55f, 0.3f, 1f), 3f, 1.5f, 0.6f);
                    break;
                case "royal_aegis":
                    shieldHp = 40f; shieldUntil = Time.time + 6f;
                    CombatFx.Ring(pos, new Color(1f, 0.85f, 0.4f, 0.9f), 0.3f, 1.1f, 0.3f);
                    CardVfx.Stars(pos + Vector3.up * 0.4f, 10, 0.4f, Gold);
                    break;
                case "valerian_banner":
                    bannerUntil = Time.time + 8f;
                    CombatFx.Ring(pos, new Color(1f, 0.85f, 0.4f, 0.9f), 0.4f, 1.8f, 0.45f);
                    CardVfx.Stars(pos + Vector3.up * 0.4f, 14, 0.5f, Gold, 1f);
                    CardVfx.LightFlash(pos, Gold, 2.2f, 1.2f, 0.5f);
                    break;
                case "oath_of_the_crown":
                    oathUntil = Time.time + 60f;
                    oathPenalty = 15;
                    ApplyMaxHp();
                    CardVfx.Stars(pos + Vector3.up * 0.5f, 12, 0.35f, Gold, 1f);
                    if (CardVfx.DB != null)
                        for (int i = 0; i < 8; i++)
                            CardVfx.Spawn(CardVfx.DB.goldFlame, Feet(0.3f), new Vector2(0f, 0.8f), 0.5f, 1.6f, 0.4f, Color.white, new Color(1, 1, 1, 0), 14f);
                    break;
            }
        }

        static Sfx CardSound(string id)
        {
            switch (id)
            {
                case "ember_shot": case "ring_of_flame": case "inferno_pact": return Sfx.FireCast;
                case "blood_tithe": case "crimson_surge": case "leech_mark": return Sfx.BloodCast;
                case "shadow_step": return Sfx.ShadowStep;
                case "veil_of_dusk": return Sfx.Stealth;
                case "curse_of_azathoth": return Sfx.Curse;
                case "royal_aegis": return Sfx.BuffDefense;
                case "valerian_banner": case "oath_of_the_crown": return Sfx.BuffAttack;
                default: return Sfx.UiClick;
            }
        }

        void ShadowStep()
        {
            Vector3 from = transform.position;
            Vector2 aim = (Vector2)(GameInput.MouseWorld() - from);
            if (aim.sqrMagnitude < 0.0001f) aim = Vector2.right;
            Vector2 flat = GameInput.ScreenToFlat(aim).normalized * 2f;     // 2 petak di ruang datar
            Vector2 move = GameInput.FlatToScreen(flat);
            float dist = move.magnitude;
            Vector2 dir = move / Mathf.Max(0.0001f, dist);

            // berhenti sebelum dinding; musuh dilewati
            foreach (var h in Physics2D.CircleCastAll(from, 0.1f, dir, dist))
            {
                if (h.collider.isTrigger) continue;
                var go = h.collider.attachedRigidbody != null ? h.collider.attachedRigidbody.gameObject : h.collider.gameObject;
                if (go == gameObject || go.GetComponent<Damageable>() != null || go.GetComponent("Stage3Boss") != null) continue;
                dist = Mathf.Min(dist, Mathf.Max(0f, h.distance - 0.05f));
                break;
            }

            SpawnDecoy(from, 2f);
            Vector2 to = (Vector2)from + dir * dist;
            for (int i = 1; i <= 4; i++)
                CardVfx.Afterimage(visual, Vector3.Lerp(from, to, i / 5f) + (visual != null ? visual.transform.position - from : Vector3.zero),
                                   new Color(0.5f, 0.35f, 0.85f, 0.55f - i * 0.08f), 0.25f + i * 0.04f);
            CardVfx.Smoke(from + Vector3.up * 0.3f, 5, ShadowPurple, 1.8f);
            CardVfx.Smoke((Vector3)to + Vector3.up * 0.3f, 4, ShadowPurple, 1.6f);
            CardVfx.Wisps((Vector3)to + Vector3.up * 0.3f, 4, 0.25f);
            if (body != null) { body.position = to; body.linearVelocity = Vector2.zero; }
            transform.position = to;
            CombatFx.Ring(from, new Color(0.55f, 0.35f, 0.85f, 0.9f), 0.3f, 0.9f, 0.3f);
            CombatFx.Ring(to, new Color(0.55f, 0.35f, 0.85f, 0.9f), 0.9f, 0.3f, 0.25f);
        }

        void SpawnDecoy(Vector3 at, float seconds)
        {
            var go = new GameObject("ShadowDecoy");
            go.transform.position = at;
            if (visual != null)
            {
                var child = new GameObject("Visual");
                child.transform.SetParent(go.transform, false);
                child.transform.localPosition = visual.transform.localPosition;
                child.transform.localScale = visual.transform.lossyScale;
                var sr = child.AddComponent<SpriteRenderer>();
                sr.sprite = visual.sprite; sr.flipX = visual.flipX;
                sr.sortingLayerID = visual.sortingLayerID; sr.sortingOrder = visual.sortingOrder;
                sr.color = new Color(0.55f, 0.4f, 0.9f, 0.6f);
            }
            PlayerPresence.Decoy = go.transform;
            PlayerPresence.DecoyUntil = Time.time + seconds;
            Destroy(go, seconds);
        }

        // ---------- Setiap frame ----------

        void Update()
        {
            if (stats == null || stats.IsDead) return;
            float now = Time.time;

            // Inferno Pact: membakar diri 2 HP/detik
            if (now < infernoUntil)
            {
                drainTick += Time.deltaTime;
                if (drainTick >= 0.5f) { drainTick -= 0.5f; PayHp(1, false); }
            }

            CheckPhoenix();
            UpdateAuras();
            UpdateRing();
            UpdateShieldVisual();

            // Ring of Flame
            if (now < ringUntil)
            {
                ringTick -= Time.deltaTime;
                if (ringTick <= 0f)
                {
                    ringTick = 0.5f;
                    CombatFx.Ring(transform.position, new Color(1f, 0.5f, 0.12f, 0.85f), 1.2f, 1.35f, 0.45f);
                    ForEachEnemy(transform.position, 1.25f, go =>
                    {
                        var st = StatusEffects.On(go);
                        if (!ringTouched.Contains(go))
                        {
                            ringTouched.Add(go);
                            if (st != null && st.IsBurning) go.SendMessage("TakeDamage", 20, SendMessageOptions.DontRequireReceiver);
                        }
                        if (st != null) st.Burn(2f, 5f);
                    });
                }
            }

            // buff serangan sementara
            float m = 1f;
            if (now < infernoUntil) m *= 1.4f;
            if (now < surgeUntil) m *= surgeMult;
            if (now < bannerUntil && stats.CurrentHP > stats.MaxHP * 0.7f) m *= 1.3f;
            if (combat != null) combat.bonusDamageMultiplier = m;

            if (shieldHp > 0f && now >= shieldUntil) shieldHp = 0f;

            // tanda visual perisai
            shieldFxTimer -= Time.deltaTime;
            if (shieldFxTimer <= 0f && (shieldHp > 0f || wardHp > 0f))
            {
                shieldFxTimer = 0.6f;
                CombatFx.Ring(transform.position + new Vector3(0f, 0.05f, 0f), new Color(1f, 0.85f, 0.45f, 0.55f), 0.55f, 0.6f, 0.5f);
            }
        }

        // Warna badan pemain selama efek aktif: transparan saat Veil of Dusk, oranye saat Inferno Pact, merah saat Crimson Surge.
        void LateUpdate()
        {
            if (visual == null) return;
            float now = Time.time;
            bool hidden = PlayerPresence.IsHidden, inferno = now < infernoUntil, surge = now < surgeUntil;
            bool any = hidden || inferno || surge;
            if (!any && !tinted) return;
            Color c = Color.white;
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * 14f);
            if (inferno) c *= Color.Lerp(new Color(1f, 0.85f, 0.7f), new Color(1f, 0.7f, 0.5f), pulse);
            if (surge) c *= Color.Lerp(new Color(1f, 0.8f, 0.8f), new Color(1f, 0.6f, 0.6f), pulse);
            c.a = hidden ? 0.35f : 1f;
            visual.color = c;
            tinted = any;
        }

        Vector3 Feet(float spread)
        {
            var r = Random.insideUnitCircle * spread;
            return transform.position + new Vector3(r.x, r.y * 0.5f + 0.05f, 0f);
        }

        void UpdateAuras()
        {
            auraTimer -= Time.deltaTime;
            if (auraTimer > 0f) return;
            auraTimer = 0.07f;
            float now = Time.time;
            var db = CardVfx.DB;
            if (db == null) return;
            if (now < infernoUntil)
            {
                CardVfx.Flame(Feet(0.28f), Random.Range(1.1f, 1.6f), transform);
                if (Random.value < 0.4f) CardVfx.Embers(Feet(0.2f) + Vector3.up * 0.3f, 1, 0.6f);
            }
            if (now < surgeUntil)
                CardVfx.Spawn(db.bloodFlame, Feet(0.3f), new Vector2(0f, Random.Range(0.5f, 0.9f)), 0.45f, 1.4f, 0.3f,
                              Color.white, new Color(1, 1, 1, 0), 14f, 0f, 0f, transform);
            if (now < bannerUntil && Random.value < 0.6f)
                CardVfx.Stars(Feet(0.45f) + Vector3.up * 0.2f, 1, 0.05f, Gold, 0.9f);
            if (titheHits > 0 && Random.value < 0.35f)
                CardVfx.Spawn(db.blood, Feet(0.25f) + Vector3.up * 0.5f, new Vector2(0f, -0.2f), 0.5f, 1.4f, 1.2f,
                              Color.white, new Color(1, 1, 1, 0), 1f, 1f);
            if (PlayerPresence.IsHidden && Random.value < 0.3f)
                CardVfx.Spawn(db.wisp, Feet(0.25f) + Vector3.up * 0.2f, new Vector2(0f, 0.5f), 0.5f, 1f, 0.3f,
                              new Color(1, 1, 1, 0.5f), new Color(1, 1, 1, 0), 12f, 0f, 0f, transform);
        }

        // ---------- Ring of Flame: 12 lidah api berputar di lantai sekeliling pemain ----------

        void StartRing()
        {
            var db = CardVfx.DB;
            if (db == null || db.flame == null || db.flame.Length == 0) return;
            if (ringObj != null) Destroy(ringObj);
            ringObj = new GameObject("RingOfFlame");
            ringFlames = new SpriteRenderer[12];
            for (int i = 0; i < ringFlames.Length; i++)
            {
                var f = new GameObject("Flame" + i);
                f.transform.SetParent(ringObj.transform, false);
                f.transform.localScale = Vector3.one * 1.9f;
                ringFlames[i] = f.AddComponent<SpriteRenderer>();
                if (CardVfx.Mat != null) ringFlames[i].sharedMaterial = CardVfx.Mat;
            }
            CardVfx.AddLight(ringObj, new Color(1f, 0.5f, 0.15f), 2.2f, 1.2f);
            CardVfx.LightFlash(transform.position, new Color(1f, 0.6f, 0.2f), 2.5f, 1.5f, 0.4f);
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI * 2f / 16f;
                CardVfx.Embers(transform.position + new Vector3(Mathf.Cos(a) * 1.25f, Mathf.Sin(a) * 0.62f, 0f), 1, 0.6f);
            }
        }

        void UpdateRing()
        {
            if (ringObj == null) return;
            float now = Time.time, left = ringUntil - now;
            if (left <= 0f)
            {
                foreach (var f in ringFlames) if (f != null) CardVfx.Smoke(f.transform.position, 1, new Color(0.35f, 0.3f, 0.32f, 0.7f), 1.2f);
                Destroy(ringObj); ringObj = null;
                return;
            }
            var db = CardVfx.DB;
            if (playerGroup == null) playerGroup = GetComponent<SortingGroup>();
            ringObj.transform.position = transform.position;
            float grow = Mathf.Clamp01((4f - left) / 0.25f) * Mathf.Clamp01(left / 0.3f);   // muncul & padam
            for (int i = 0; i < ringFlames.Length; i++)
            {
                var sr = ringFlames[i];
                float a = i * Mathf.PI * 2f / ringFlames.Length + now * 1.6f;
                Vector3 off = new Vector3(Mathf.Cos(a) * 1.25f, Mathf.Sin(a) * 0.62f, 0f) * grow;
                sr.transform.localPosition = off + new Vector3(0f, 0.12f, 0f);
                sr.transform.localScale = Vector3.one * 1.9f * (0.4f + 0.6f * grow) * (0.9f + 0.15f * Mathf.Sin(now * 9f + i));
                sr.sprite = db.flame[(int)(now * 14f + i) % db.flame.Length];
                // api di belakang pemain digambar di belakang, di depan digambar di depan (ikut sorting Y)
                if (playerGroup != null) { sr.sortingLayerID = playerGroup.sortingLayerID; sr.sortingOrder = playerGroup.sortingOrder; }
                else sr.sortingOrder = off.y > 0f ? 0 : CardVfx.FrontOrder;
            }
        }

        // ---------- perisai Royal Aegis / Kingsguard ----------

        void UpdateShieldVisual()
        {
            bool on = shieldHp > 0f || wardHp > 0f;
            var db = CardVfx.DB;
            if (!on || db == null || db.shield == null || db.shield.Length == 0)
            {
                if (shieldObj != null) { CardVfx.Stars(shieldObj.transform.position, 10, 0.35f, Gold); Destroy(shieldObj); shieldObj = null; }
                return;
            }
            if (shieldObj == null)
            {
                shieldObj = new GameObject("ShieldBubble");
                shieldObj.transform.localScale = Vector3.one * 1.7f;
                shieldSr = shieldObj.AddComponent<SpriteRenderer>();
                if (CardVfx.Mat != null) shieldSr.sharedMaterial = CardVfx.Mat;
                shieldSr.sortingOrder = CardVfx.FrontOrder - 3;
            }
            float t = Time.time;
            shieldObj.transform.position = transform.position + new Vector3(0f, 0.38f, 0f);
            shieldSr.sprite = db.shield[(int)(t * 10f) % db.shield.Length];
            float baseA = shieldHp > 0f ? 0.85f : 0.55f;
            if (shieldHp > 0f && shieldUntil - t < 1.5f) baseA *= 0.5f + 0.5f * Mathf.Abs(Mathf.Sin(t * 10f));   // hampir habis: berkedip
            shieldSr.color = new Color(1f, 1f, 1f, baseA * (0.85f + 0.15f * Mathf.Sin(t * 6f)));
        }

        void OnDestroy()
        {
            if (ringObj != null) Destroy(ringObj);
            if (shieldObj != null) Destroy(shieldObj);
        }

        // ---------- Damage keluar ----------

        int ModifyOutgoing(GameObject target, int dmg)
        {
            float m = 1f;
            var st = target != null ? target.GetComponent<StatusEffects>() : null;
            if (tKindled > 0 && st != null && st.IsBurning) m *= 1f + pKindled.Value(tKindled) / 100f;
            if (tBloodlust > 0 && stats.CurrentHP < stats.MaxHP * 0.5f) m *= 1f + pBloodlust.Value(tBloodlust) / 100f;
            return Mathf.RoundToInt(dmg * m);
        }

        void HandleHit(GameObject target, int dmg)
        {
            var st = StatusEffects.On(target);

            if (Time.time < infernoUntil && st != null) st.Burn(3f, 5f);
            if (tEmberHeart > 0 && st != null && Random.value * 100f < pEmberHeart.Value(tEmberHeart)) st.Burn(3f, 5f);
            if ((veilCurseNext || umbralCurseNext) && st != null) st.Curse(5f, 1.3f);

            if (tVampiric > 0) Heal(Mathf.RoundToInt(pVampiric.Value(tVampiric)), false);
            if (titheHits > 0)
            {
                healCarry += dmg * 0.5f;
                int h = Mathf.FloorToInt(healCarry);
                healCarry -= h;
                if (h > 0) Heal(h);
            }
        }

        // Satu tebasan selesai (bisa mengenai beberapa musuh).
        void HandleSlash(List<GameObject> hits, int dmg)
        {
            if (titheHits > 0) titheHits--;
            if (veilCurseNext) { veilCurseNext = false; veilUntil = 0f; PlayerPresence.HiddenUntil = 0f; }
            umbralCurseNext = false;
        }

        void HandleDodge()
        {
            if (tUmbral > 0)
            {
                combat.nextHitMultiplier = Mathf.Max(combat.nextHitMultiplier, 1f + pUmbral.Value(tUmbral) / 100f);
                umbralCurseNext = true;
            }
        }

        void HandleKill(Damageable d)
        {
            if (d == null || stats == null || stats.IsDead) return;
            int heal = 0;
            if (tGrace > 0) heal += Mathf.RoundToInt(pGrace.Value(tGrace));
            if (Time.time < bannerUntil) heal += 8;
            if (heal > 0) Heal(heal);
        }

        // ---------- Damage masuk ----------

        int ModifyIncoming(int amount)
        {
            if (amount <= 0) return amount;
            // perisai Royal Aegis dulu, lalu Kingsguard
            if (shieldHp > 0f)
            {
                float used = Mathf.Min(shieldHp, amount); shieldHp -= used; amount -= Mathf.RoundToInt(used);
                CardVfx.Stars(transform.position + Vector3.up * 0.4f, 5, 0.35f, Gold);
                CombatFx.Popup(transform.position + Vector3.up * 0.6f, "BLOCK", new Color(1f, 0.85f, 0.45f), 0.8f);
                if (amount <= 0) return 0;
            }
            if (wardHp > 0f)
            {
                float used = Mathf.Min(wardHp, amount); wardHp -= used; amount -= Mathf.RoundToInt(used);
                CardVfx.Stars(transform.position + Vector3.up * 0.4f, 5, 0.35f, Gold);
                CombatFx.Popup(transform.position + Vector3.up * 0.6f, "BLOCK", new Color(1f, 0.85f, 0.45f), 0.8f);
                if (amount <= 0) return 0;
            }

            // Oath of the Crown: serangan yang mematikan ditahan, bangkit dengan 30% HP
            float estimated = amount * (combat != null ? combat.damageTakenMultiplier : 1f);
            if (Time.time < oathUntil && !oathUsedThisStage && estimated >= stats.CurrentHP)
            {
                oathUsedThisStage = true; oathUntil = 0f;
                SilentHpChange = true;
                stats.SetHealth(Mathf.Max(1, Mathf.RoundToInt(stats.MaxHP * 0.3f)));
                SilentHpChange = false;
                CombatFx.Popup(transform.position + Vector3.up * 0.8f, "OATH!", new Color(1f, 0.85f, 0.4f), 1.3f);
                AudioManager.Play(Sfx.Revive, transform.position);
                CombatFx.Ring(transform.position, new Color(1f, 0.85f, 0.4f, 0.95f), 0.3f, 2f, 0.5f);
                CardVfx.Stars(transform.position + Vector3.up * 0.4f, 20, 0.5f, Gold, 1.2f);
                CardVfx.LightFlash(transform.position, Gold, 3f, 2f, 0.7f);
                combat.GrantInvulnerability(1f);
                return 0;
            }
            return amount;
        }

        void HandleDamageTaken(int dmg) { }

        void CheckPhoenix()
        {
            // Phoenix Ash: sekali per stage saat HP di bawah 30%
            if (tPhoenix > 0 && !phoenixUsedThisStage && stats.CurrentHP > 0 && stats.CurrentHP < stats.MaxHP * 0.3f)
            {
                phoenixUsedThisStage = true;
                Heal(Mathf.RoundToInt(pPhoenix.Value(tPhoenix)));
                CombatFx.Ring(transform.position, new Color(1f, 0.55f, 0.15f, 0.95f), 0.3f, 2.4f, 0.45f);
                CardVfx.Explosion(transform.position + Vector3.up * 0.3f, 3.2f);
                AudioManager.Play(Sfx.Revive, transform.position);
                for (int i = 0; i < 14; i++) CardVfx.Flame(Feet(0.6f), 2f);
                ForEachEnemy(transform.position, 1.5f, go =>
                {
                    go.SendMessage("TakeDamage", 25, SendMessageOptions.DontRequireReceiver);
                    var st = StatusEffects.On(go);
                    if (st != null) st.Burn(3f, 5f);
                });
            }
        }

        // ---------- Bantuan ----------

        void Heal(int amount, bool popup = true)
        {
            if (amount <= 0 || stats == null || stats.IsDead || stats.CurrentHP >= stats.MaxHP) return;
            stats.Heal(amount);
            if (popup) { CardVfx.Heal(transform.position, amount); AudioManager.Play(Sfx.Heal, transform.position); }
            else if (CardVfx.DB != null) CardVfx.Spawn(CardVfx.DB.heal, transform.position + new Vector3(Random.Range(-0.2f, 0.2f), 0.5f, 0f), new Vector2(0f, 0.6f), 0.5f, 1.6f, 1f, Color.white, new Color(1, 1, 1, 0));
            if (popup) CombatFx.Popup(transform.position + Vector3.up * 0.55f, "+" + amount, new Color(0.45f, 1f, 0.5f), 0.9f);
        }

        // Bayar HP untuk kartu: tidak pernah membuat pemain mati.
        void PayHp(int amount, bool popup = true)
        {
            if (amount <= 0 || stats == null) return;
            SilentHpChange = true;
            stats.SetHealth(Mathf.Max(1, stats.CurrentHP - amount));
            SilentHpChange = false;
            if (popup) CombatFx.Popup(transform.position + Vector3.up * 0.55f, "-" + amount, new Color(0.9f, 0.2f, 0.3f), 0.9f);
            if (popup) CardVfx.BloodBurst(transform.position + Vector3.up * 0.45f, 6);
        }

        GameObject Nearest(Vector3 from, float maxDist)
        {
            GameObject best = null; float bestD = maxDist;
            foreach (var d in FindObjectsByType<Damageable>(FindObjectsSortMode.None))
            {
                if (d.IsDead || d.gameObject == gameObject) continue;
                float dist = Vector2.Distance(GameInput.ScreenToFlat(d.transform.position - from), Vector2.zero);
                if (dist < bestD) { bestD = dist; best = d.gameObject; }
            }
            return best;
        }

        // Semua musuh (Damageable atau boss) di dalam lingkaran datar di sekitar titik.
        void ForEachEnemy(Vector3 center, float radius, System.Action<GameObject> action)
        {
            var seen = new HashSet<GameObject>();
            foreach (var c in Physics2D.OverlapCircleAll(center, radius))
            {
                var go = c.attachedRigidbody != null ? c.attachedRigidbody.gameObject : c.gameObject;
                if (go == gameObject || seen.Contains(go)) continue;
                var d = go.GetComponent<Damageable>();
                bool boss = go.GetComponent("Stage3Boss") != null;
                if ((d == null || d.IsDead) && !boss) continue;
                if (GameInput.ScreenToFlat(go.transform.position - center).magnitude > radius * 1.2f) continue;
                seen.Add(go);
                action(go);
            }
        }

        // ---------- Untuk panel Character Stats ----------

        public void DescribeActive(List<string> lines)
        {
            float now = Time.time;
            if (now < infernoUntil) lines.Add($"Inferno Pact  +40% serangan, -2 HP/dtk  ({infernoUntil - now:0}s)");
            if (now < surgeUntil) lines.Add($"Crimson Surge  +{Mathf.RoundToInt((surgeMult - 1f) * 100)}% serangan  ({surgeUntil - now:0}s)");
            if (now < bannerUntil) lines.Add($"Valerian Banner  kill +8 HP  ({bannerUntil - now:0}s)");
            if (titheHits > 0) lines.Add($"Blood Tithe  {titheHits} serangan lagi memulihkan HP");
            if (shieldHp > 0f) lines.Add($"Royal Aegis  perisai {shieldHp:0}  ({shieldUntil - now:0}s)");
            if (wardHp > 0f) lines.Add($"Kingsguard  perisai {wardHp:0}");
            if (now < oathUntil) lines.Add($"Oath of the Crown  siap bangkit  ({oathUntil - now:0}s)");
            if (oathPenalty > 0) lines.Add("Oath of the Crown  HP maks -15 stage ini");
            if (PlayerPresence.IsHidden) lines.Add("Veil of Dusk  tak terlihat");
            if (tPhoenix > 0) lines.Add(phoenixUsedThisStage ? "Phoenix Ash  sudah terpakai stage ini" : "Phoenix Ash  siap");
        }
    }
}
