using UnityEngine;

namespace CrownCatacombs.Enemies
{
    // Bola sihir Cultist. Bergerak lurus, mengenai pemain (bisa di-Parry atau dihindari dengan Dodge),
    // hilang saat menabrak dinding atau setelah 'lifetime' detik.
    [RequireComponent(typeof(Rigidbody2D))]
    public class EnemyProjectile : MonoBehaviour
    {
        public Sprite[] frames;
        public float fps = 10f;
        [Tooltip("Animasi pecah saat mengenai sesuatu (boleh kosong).")]
        public Sprite[] burstFrames;
        public float burstFps = 16f;
        public float lifetime = 3f;

        Rigidbody2D rb;
        SpriteRenderer sr;
        int damage;
        GameObject owner;
        float t;

        void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            // Dynamic (bukan Kinematic) supaya trigger-nya juga terdeteksi saat menabrak dinding Tilemap yang statis.
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            sr = GetComponentInChildren<SpriteRenderer>();
        }

        public void Launch(Vector2 velocity, int dmg, GameObject from)
        {
            rb.linearVelocity = velocity;
            damage = dmg;
            owner = from;
        }

        void Update()
        {
            t += Time.deltaTime;
            if (frames != null && frames.Length > 0 && sr != null) sr.sprite = frames[(int)(t * fps) % frames.Length];
            if (t >= lifetime) Destroy(gameObject);
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            var root = other.attachedRigidbody != null ? other.attachedRigidbody.gameObject : other.gameObject;
            if (root == owner || root.GetComponentInParent<EnemyBase>() != null) return;   // tembus sesama musuh
            if (root.CompareTag("Player"))
            {
                root.SendMessage("TakeDamage", damage, SendMessageOptions.DontRequireReceiver);
                Burst();
                return;
            }
            if (!other.isTrigger) Burst();                                                    // dinding, pilar, chest
        }

        void Burst()
        {
            CrownCatacombs.Audio.AudioManager.Play(CrownCatacombs.Audio.Sfx.OrbBurst, transform.position);
            if (burstFrames != null && burstFrames.Length > 0 && sr != null)
            {
                var go = new GameObject("OrbBurst");
                go.transform.position = sr.transform.position;
                go.transform.localScale = sr.transform.lossyScale;
                var b = go.AddComponent<SpriteRenderer>();
                b.sharedMaterial = sr.sharedMaterial;
                b.sortingLayerID = sr.sortingLayerID; b.sortingOrder = sr.sortingOrder;
                go.AddComponent<SpriteFlipbook>().Play(burstFrames, burstFps);
            }
            Destroy(gameObject);
        }
    }
}
