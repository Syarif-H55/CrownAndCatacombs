using CrownCatacombs.Combat;
using UnityEngine;

namespace CrownCatacombs.Cards
{
    // Bola api Ember Shot: berputar menghadap arah terbang, meninggalkan jejak bara dan asap, dan bercahaya.
    // Mengenai musuh pertama (atau boss): ledakan + Terbakar. Menabrak dinding: meledak kecil.
    public class PlayerProjectile : MonoBehaviour
    {
        const float Scale = 1.6f;
        int damage; float burnSeconds, burnDps;
        Rigidbody2D rb;
        SpriteRenderer sr;
        Sprite[] frames;
        float life = 2.2f, age, trailTimer;
        bool done;

        public static void Fire(Vector3 from, Vector2 velocity, int damage, float burnSeconds, float burnDps)
        {
            var db = CardVfx.DB;
            var go = new GameObject("EmberShot");
            go.transform.position = from;
            go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg);
            go.transform.localScale = Vector3.one * Scale;
            var p = go.AddComponent<PlayerProjectile>();
            p.sr = go.AddComponent<SpriteRenderer>();
            p.frames = db != null ? db.fireball : null;
            if (p.frames == null || p.frames.Length == 0 || p.frames[0] == null) p.frames = new[] { MakeFallback() };
            p.sr.sprite = p.frames[0];
            if (CardVfx.Mat != null) p.sr.sharedMaterial = CardVfx.Mat;
            p.sr.sortingOrder = CardVfx.FrontOrder;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f; rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.linearVelocity = velocity;
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true; col.radius = 0.06f; col.offset = new Vector2(0.09f, 0f);   // kepala bola api
            p.damage = damage; p.burnSeconds = burnSeconds; p.burnDps = burnDps; p.rb = rb;

            CardVfx.AddLight(go, new Color(1f, 0.55f, 0.2f), 1.3f, 1.3f);

            // kilatan saat dilepas
            CardVfx.Embers(from, 6, 0.8f);
            CardVfx.Smoke(from, 2, new Color(0.45f, 0.38f, 0.38f, 0.7f), 1.2f);
            CardVfx.LightFlash(from, new Color(1f, 0.6f, 0.25f), 1.4f, 1.2f, 0.2f);
        }

        void Update()
        {
            if (done) return;
            age += Time.deltaTime;
            sr.sprite = frames[(int)(age * 16f) % frames.Length];
            if (age >= life) { Burst(false); return; }

            trailTimer -= Time.deltaTime;
            if (trailTimer <= 0f)
            {
                trailTimer = 0.025f;
                Vector2 back = -rb.linearVelocity.normalized;
                Vector3 tail = transform.position + (Vector3)(back * 0.1f);
                var db = CardVfx.DB;
                if (db != null)
                {
                    CardVfx.Spawn(db.flame, tail + (Vector3)(Random.insideUnitCircle * 0.04f), back * 0.4f + new Vector2(0f, 0.3f),
                                  0.22f, 1.3f, 0.3f, Color.white, new Color(1f, 1f, 1f, 0f), 16f, 0f, 0f, null, CardVfx.FrontOrder - 1);
                    CardVfx.Spawn(db.ember, tail, back * 0.6f + Random.insideUnitCircle * 0.5f + new Vector2(0f, 0.3f),
                                  Random.Range(0.25f, 0.5f), 1.5f, 0.5f, new Color(1f, 0.75f, 0.3f), new Color(1f, 0.4f, 0.1f, 0f), 0.5f, 1f);
                    if (Random.value < 0.25f)
                        CardVfx.Spawn(db.smoke, tail, new Vector2(0f, 0.25f), 0.5f, 0.9f, 1.6f,
                                      new Color(0.4f, 0.35f, 0.36f, 0.55f), new Color(0.4f, 0.35f, 0.36f, 0f), 7f, 0f, 1f, null, CardVfx.FrontOrder - 2, false);
                }
            }
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (done) return;
            var target = other.attachedRigidbody != null ? other.attachedRigidbody.gameObject : other.gameObject;
            if (target.CompareTag("Player") || target.GetComponent<PlayerProjectile>() != null) return;
            bool hittable = target.GetComponent<Damageable>() != null || target.GetComponent("Stage3Boss") != null;
            if (hittable)
            {
                target.SendMessage("TakeDamage", damage, SendMessageOptions.DontRequireReceiver);
                target.SendMessage("ApplyKnockback", rb.linearVelocity.normalized * 2f, SendMessageOptions.DontRequireReceiver);
                var st = StatusEffects.On(target);
                if (st != null) st.Burn(burnSeconds, burnDps);
                Burst(true);
                return;
            }
            if (!other.isTrigger) Burst(false);   // dinding
        }

        void Burst(bool big)
        {
            done = true;
            CardVfx.Explosion(transform.position, big ? 2.2f : 1.4f);
            Destroy(gameObject);
        }

        static Sprite MakeFallback()
        {
            const int S = 12;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(S / 2f, S / 2f));
                    Color c = d < 2f ? new Color(1f, 0.96f, 0.75f) : d < 3.5f ? new Color(1f, 0.78f, 0.25f) : d < 5f ? new Color(0.95f, 0.4f, 0.1f) : new Color(0, 0, 0, 0);
                    tex.SetPixel(x, y, c);
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 64f);
        }
    }
}
