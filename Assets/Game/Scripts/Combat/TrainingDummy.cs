using UnityEngine;

namespace CrownCatacombs.Combat
{
    // Boneka latihan untuk mencoba Slash dan Parry sebelum musuh sungguhan jadi.
    // HP-nya pulih sendiri dan tidak pernah hancur. Tekan T (lewat menu Tools) untuk menaruhnya di scene.
    // Kalau 'attackPlayer' dicentang, boneka memukul pemain tiap beberapa detik supaya Parry dan Dodge bisa dites.
    [RequireComponent(typeof(Damageable))]
    public class TrainingDummy : MonoBehaviour
    {
        public float regenDelay = 2f;
        public bool attackPlayer = true;
        public float attackInterval = 2.5f;
        public float attackRange = 1.1f;
        public int attackDamage = 8;

        Damageable dmg;
        float lastHit;
        float nextAttack;
        Transform player;
        SpriteRenderer body;
        bool warning;

        void Awake()
        {
            if (GetComponentInChildren<SpriteRenderer>() == null) MakeVisual();
            dmg = GetComponent<Damageable>();
            dmg.destroyOnDeath = false;
            dmg.OnDamaged += _ => lastHit = Time.time;
            dmg.OnDied += () => { CombatFx.Popup(transform.position + Vector3.up * 0.3f, "KO", Color.white); Invoke(nameof(Revive), 1f); };
            body = GetComponentInChildren<SpriteRenderer>();
            nextAttack = Time.time + attackInterval;
        }

        void Revive() { dmg.ResetHp(); }

        // Sprite boneka jerami 24x40 px dibuat lewat kode, jadi tidak butuh file gambar.
        void MakeVisual()
        {
            const int W = 24, H = 40;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var clear = new Color(0, 0, 0, 0);
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) tex.SetPixel(x, y, clear);
            Color wood = new Color32(110, 74, 44, 255), woodD = new Color32(70, 46, 28, 255);
            Color straw = new Color32(214, 178, 98, 255), strawD = new Color32(164, 128, 62, 255), rope = new Color32(120, 60, 40, 255);
            Color o = new Color32(20, 14, 18, 255);
            void R(int x0, int y0, int x1, int y1, Color c) { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) tex.SetPixel(x, y, c); }
            R(11, 0, 12, 22, wood); R(12, 0, 12, 22, woodD);                  // tiang
            R(3, 20, 20, 21, wood); R(3, 20, 20, 20, woodD);                  // palang lengan
            R(7, 8, 16, 24, straw); R(14, 8, 16, 24, strawD);                 // badan karung
            R(7, 15, 16, 16, rope);                                            // ikatan tali
            R(8, 26, 15, 35, straw); R(13, 26, 15, 35, strawD);               // kepala
            R(9, 30, 10, 31, o); R(13, 30, 14, 31, o);                         // mata silang
            R(10, 27, 13, 27, o);
            R(9, 0, 14, 1, woodD);                                             // alas
            // garis tepi
            var px = tex.GetPixels();
            var outl = (Color[])px.Clone();
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                if (px[y * W + x].a > 0) continue;
                bool edge = (x > 0 && px[y * W + x - 1].a > 0) || (x < W - 1 && px[y * W + x + 1].a > 0) || (y > 0 && px[(y - 1) * W + x].a > 0) || (y < H - 1 && px[(y + 1) * W + x].a > 0);
                if (edge) outl[y * W + x] = o;
            }
            tex.SetPixels(outl); tex.Apply();
            var vis = new GameObject("Visual");
            vis.transform.SetParent(transform, false);
            var sr = vis.AddComponent<SpriteRenderer>();
            sr.sprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.05f), 64f);
            sr.sortingOrder = 1;
            sr.spriteSortPoint = SpriteSortPoint.Pivot;
        }

        void Update()
        {
            if (!dmg.IsDead && Time.time - lastHit > regenDelay && dmg.CurrentHp < dmg.maxHp) dmg.ResetHp();

            if (!attackPlayer || dmg.IsDead) return;
            if (player == null) { var p = GameObject.FindWithTag("Player"); if (p != null) player = p.transform; }
            if (player == null) return;

            float d = Vector2.Distance(player.position, transform.position);
            // tanda bahaya: boneka berkedip merah 0.4 detik sebelum memukul, waktu yang pas untuk Parry
            bool warn = nextAttack - Time.time < 0.4f && d <= attackRange && !dmg.IsStunned;
            if (body != null && warn != warning) body.color = warn ? new Color(1f, 0.5f, 0.5f) : Color.white;
            warning = warn;
            if (Time.time >= nextAttack)
            {
                nextAttack = Time.time + attackInterval;
                if (d <= attackRange && !dmg.IsStunned)
                    player.SendMessage("TakeDamage", attackDamage, SendMessageOptions.DontRequireReceiver);
            }
        }
    }
}
