using UnityEngine;

namespace CrownCatacombs.Stage
{
    // Jebakan duri di lantai (dibuat otomatis oleh DungeonStage2Builder).
    // Saat Player menginjaknya, jebakan mengirim pesan "TakeDamage" ke objek Player lewat SendMessage,
    // jadi skrip ini tidak bergantung pada skrip HP milik anggota tim lain.
    // Selama Player tetap berdiri di atasnya, damage diberikan ulang setiap 'tickInterval' detik.
    // Butuh Collider2D (isTrigger) di GameObject yang sama; builder memasang PolygonCollider2D.
    public class SpikeTrap : MonoBehaviour
    {
        [Header("Damage")]
        public int damage = 10;
        [Tooltip("Jeda (detik) antar-damage selama Player tetap berdiri di atas duri.")]
        public float tickInterval = 1f;
        [Tooltip("Centang kalau TakeDamage di skrip Player menerima float, bukan int.")]
        public bool sendAsFloat = false;
        public string playerTag = "Player";

        [Header("Siklus duri (opsional)")]
        [Tooltip("Kalau aktif, duri naik-turun bergantian. Kalau mati, duri selalu berbahaya.")]
        public bool cycleEnabled = false;
        public float activeDuration = 1.2f;
        public float inactiveDuration = 1.8f;
        [Tooltip("Sprite saat duri naik/turun (opsional). Kosong = sprite tidak diganti, hanya diredupkan.")]
        public Sprite activeSprite;
        public Sprite inactiveSprite;
        public SpriteRenderer visual;           // diisi builder (sprite ada di objek anak)

        public bool IsArmed { get; private set; } = true;

        float nextHitTime;
        float cycleTimer;

        void Reset()
        {
            var col = GetComponent<Collider2D>();
            if (col != null) col.isTrigger = true;
        }

        void Awake()
        {
            var col = GetComponent<Collider2D>();
            if (col != null) col.isTrigger = true;
            if (visual == null) visual = GetComponentInChildren<SpriteRenderer>();
            SetArmed(true);
        }

        void Update()
        {
            if (!cycleEnabled) return;
            cycleTimer += Time.deltaTime;
            float limit = IsArmed ? activeDuration : inactiveDuration;
            if (cycleTimer >= limit)
            {
                cycleTimer = 0f;
                SetArmed(!IsArmed);
            }
        }

        void SetArmed(bool armed)
        {
            IsArmed = armed;
            if (visual == null) return;
            Sprite s = armed ? activeSprite : inactiveSprite;
            if (s != null) visual.sprite = s;
            visual.color = armed ? Color.white : new Color(0.55f, 0.55f, 0.6f, 1f);
        }

        // Tag boleh ada di objek yang memegang collider atau di objek induk yang memegang Rigidbody2D.
        GameObject FindPlayer(Collider2D other)
        {
            if (other.CompareTag(playerTag)) return other.gameObject;
            var rb = other.attachedRigidbody;
            if (rb != null && rb.CompareTag(playerTag)) return rb.gameObject;
            return null;
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            TryHit(other);
        }

        void OnTriggerStay2D(Collider2D other)
        {
            TryHit(other);
        }

        void TryHit(Collider2D other)
        {
            if (!IsArmed || Time.time < nextHitTime) return;
            var target = FindPlayer(other);
            if (target == null) return;

            nextHitTime = Time.time + Mathf.Max(0.05f, tickInterval);
            if (sendAsFloat) target.SendMessage("TakeDamage", (float)damage, SendMessageOptions.DontRequireReceiver);
            else target.SendMessage("TakeDamage", damage, SendMessageOptions.DontRequireReceiver);
        }
    }
}
