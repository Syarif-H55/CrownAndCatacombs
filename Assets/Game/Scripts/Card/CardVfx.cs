using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CrownCatacombs.Cards
{
    // Partikel piksel ringan untuk efek kartu (api, asap, kutukan, darah, perisai, ...).
    // Setiap partikel = satu SpriteRenderer dari pool, digerakkan di sini (tanpa ParticleSystem).
    // Gambar diambil dari CardDatabase (Art/VFX). Materialnya unlit, jadi efek tetap menyala di dungeon gelap.
    public class CardVfx : MonoBehaviour
    {
        public const int FrontOrder = 45;

        public class Particle
        {
            public Transform t; public SpriteRenderer sr;
            public Sprite[] frames; public float fps; public bool loop;
            public float age, life;
            public Vector3 pos; public Vector2 vel; public float gravity, drag;
            public float size0, size1; public Color c0, c1;
            public Transform follow; public Vector3 followOffset;
            public float spin;
            public bool alive;
        }

        static CardVfx inst;
        readonly List<Particle> live = new List<Particle>();
        readonly Stack<Particle> pool = new Stack<Particle>();
        static CardDatabase db;
        static Material mat;

        public static CardDatabase DB { get { if (db == null) db = CardDatabase.Load(); return db; } }

        static CardVfx Inst
        {
            get
            {
                if (inst == null)
                {
                    var go = new GameObject("CardVfx");
                    inst = go.AddComponent<CardVfx>();
                }
                return inst;
            }
        }

        public static Material Mat
        {
            get
            {
                if (mat == null)
                {
                    if (DB != null && DB.vfxMaterial != null) mat = DB.vfxMaterial;
                    else
                    {
                        var sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                        if (sh != null) mat = new Material(sh);
                    }
                }
                return mat;
            }
        }

        // ---------- partikel dasar ----------

        public static Particle Spawn(Sprite[] frames, Vector3 pos, Vector2 vel, float life, float size0, float size1,
                                     Color c0, Color c1, float fps = 12f, float gravity = 0f, float drag = 0f,
                                     Transform follow = null, int order = FrontOrder, bool loop = true, float angle = 0f)
        {
            if (frames == null || frames.Length == 0 || frames[0] == null) return null;
            var p = Inst.Get();
            p.frames = frames; p.fps = fps; p.loop = loop;
            p.age = 0f; p.life = Mathf.Max(0.01f, life);
            p.pos = pos; p.vel = vel; p.gravity = gravity; p.drag = drag;
            p.size0 = size0; p.size1 = size1; p.c0 = c0; p.c1 = c1;
            p.follow = follow; p.followOffset = follow != null ? pos - follow.position : Vector3.zero;
            p.spin = 0f;
            p.sr.sprite = frames[0];
            p.sr.color = c0;
            p.sr.sortingLayerID = 0;
            p.sr.sortingOrder = order;
            p.sr.flipX = Random.value < 0.5f && angle == 0f;
            p.t.rotation = Quaternion.Euler(0f, 0f, angle);
            p.t.position = pos;
            p.t.localScale = Vector3.one * size0;
            p.alive = true;
            return p;
        }

        public static Particle Spawn(Sprite single, Vector3 pos, Vector2 vel, float life, float size0, float size1,
                                     Color c0, Color c1, float gravity = 0f, float drag = 0f, int order = FrontOrder)
        {
            if (single == null) return null;
            return Spawn(new[] { single }, pos, vel, life, size0, size1, c0, c1, 1f, gravity, drag, null, order);
        }

        Particle Get()
        {
            Particle p;
            if (pool.Count > 0) { p = pool.Pop(); p.t.gameObject.SetActive(true); }
            else
            {
                var go = new GameObject("fx");
                go.transform.SetParent(transform, false);
                p = new Particle { t = go.transform, sr = go.AddComponent<SpriteRenderer>() };
                if (Mat != null) p.sr.sharedMaterial = Mat;
            }
            live.Add(p);
            return p;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var p = live[i];
                p.age += dt;
                if (p.age >= p.life || (p.follow == null && p.followOffset != Vector3.zero))
                {
                    p.alive = false;
                    p.t.gameObject.SetActive(false);
                    live.RemoveAt(i);
                    pool.Push(p);
                    continue;
                }
                float k = p.age / p.life;
                p.vel.y -= p.gravity * dt;
                if (p.drag > 0f) p.vel *= Mathf.Max(0f, 1f - p.drag * dt);
                if (p.follow != null)
                {
                    p.followOffset += (Vector3)(p.vel * dt);
                    p.pos = p.follow.position + p.followOffset;
                }
                else p.pos += (Vector3)(p.vel * dt);
                p.t.position = p.pos;
                p.t.localScale = Vector3.one * Mathf.Lerp(p.size0, p.size1, k);
                if (p.spin != 0f) p.t.Rotate(0f, 0f, p.spin * dt);
                p.sr.color = Color.Lerp(p.c0, p.c1, k);
                int n = p.frames.Length;
                int f = p.loop ? (int)(p.age * p.fps) % n : Mathf.Min(n - 1, (int)(k * n));
                p.sr.sprite = p.frames[f];
            }
        }

        // ---------- warna ----------

        public static readonly Color Fire = new Color(1f, 1f, 1f, 1f);
        public static readonly Color Clear = new Color(1f, 1f, 1f, 0f);
        static Color A(Color c, float a) { c.a = a; return c; }

        static Vector2 Rand(float r) { return Random.insideUnitCircle * r; }

        // ---------- efek siap pakai ----------

        // Lidah api kecil yang naik dari titik (ikut objek kalau follow diisi).
        public static void Flame(Vector3 pos, float size = 1.4f, Transform follow = null, int order = FrontOrder)
        {
            if (DB == null) return;
            Spawn(DB.flame, pos, new Vector2(Random.Range(-0.08f, 0.08f), Random.Range(0.45f, 0.8f)), Random.Range(0.35f, 0.55f),
                  size, size * 0.35f, Color.white, A(Color.white, 0.2f), 14f, 0f, 0f, follow, order);
        }

        public static void Embers(Vector3 pos, int count, float speed = 1f, Color? tint = null)
        {
            if (DB == null) return;
            Color c = tint ?? new Color(1f, 0.7f, 0.25f);
            for (int i = 0; i < count; i++)
            {
                var v = Random.insideUnitCircle.normalized * Random.Range(0.4f, 1.4f) * speed + new Vector2(0f, 0.6f);
                Spawn(DB.ember, pos, v, Random.Range(0.3f, 0.7f), 1.5f, 0.6f, c, A(c, 0f), 0.8f, 1.5f);
            }
        }

        public static void Smoke(Vector3 pos, int count, Color tint, float size = 1.6f)
        {
            if (DB == null) return;
            for (int i = 0; i < count; i++)
                Spawn(DB.smoke, pos + (Vector3)Rand(0.12f), new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(0.2f, 0.5f)),
                      Random.Range(0.45f, 0.7f), size, size * 1.6f, tint, A(tint, 0f), 7f, 0f, 1.5f, null, FrontOrder - 1, false);
        }

        public static void Explosion(Vector3 pos, float size = 2f)
        {
            if (DB == null) return;
            CrownCatacombs.Audio.AudioManager.Play(CrownCatacombs.Audio.Sfx.Explosion, pos);
            Spawn(DB.explosion, pos, Vector2.zero, 0.42f, size, size * 1.1f, Color.white, A(Color.white, 0.6f), 14f, 0f, 0f, null, FrontOrder + 1, false);
            Embers(pos, 12, 1.4f);
            Smoke(pos + new Vector3(0f, 0.1f, 0f), 3, new Color(0.35f, 0.3f, 0.32f, 0.8f), size * 0.8f);
            LightFlash(pos, new Color(1f, 0.55f, 0.2f), 2.2f * size / 2f, 1.6f, 0.35f);
        }

        public static void Wisps(Vector3 pos, int count, float spread = 0.25f, Transform follow = null)
        {
            if (DB == null) return;
            for (int i = 0; i < count; i++)
                Spawn(DB.wisp, pos + (Vector3)Rand(spread), new Vector2(Random.Range(-0.15f, 0.15f), Random.Range(0.35f, 0.7f)),
                      Random.Range(0.45f, 0.7f), 1.2f, 0.4f, Color.white, A(Color.white, 0f), 12f, 0f, 0f, follow);
        }

        public static void BloodBurst(Vector3 pos, int count)
        {
            if (DB == null) return;
            for (int i = 0; i < count; i++)
            {
                var v = new Vector2(Random.Range(-1.1f, 1.1f), Random.Range(0.8f, 1.8f));
                Spawn(DB.blood, pos, v, Random.Range(0.45f, 0.7f), 1.6f, 1.2f, Color.white, A(Color.white, 0.3f), 5f, 0.5f);
            }
            for (int i = 0; i < count / 3; i++)
                Spawn(DB.bloodFlame, pos + (Vector3)Rand(0.15f), new Vector2(0f, 0.7f), 0.5f, 1.2f, 0.4f, Color.white, A(Color.white, 0f), 14f);
        }

        public static void Heal(Vector3 pos, int amount)
        {
            if (DB == null) return;
            int n = Mathf.Clamp(2 + amount / 4, 2, 9);
            for (int i = 0; i < n; i++)
                Spawn(DB.heal, pos + new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0.1f, 0.7f), 0f), new Vector2(0f, Random.Range(0.4f, 0.8f)),
                      Random.Range(0.5f, 0.8f), 2f, 1.2f, Color.white, A(Color.white, 0f), 0f, 0.5f);
        }

        public static void Stars(Vector3 pos, int count, float spread, Color tint, float rise = 0.6f)
        {
            if (DB == null) return;
            for (int i = 0; i < count; i++)
                Spawn(DB.star, pos + (Vector3)Rand(spread), new Vector2(Random.Range(-0.1f, 0.1f), Random.Range(rise * 0.5f, rise)),
                      Random.Range(0.4f, 0.75f), 1.8f, 0.8f, tint, A(tint, 0f), 8f);
        }

        // Bayangan pemain yang tertinggal (Shadow Step).
        public static void Afterimage(SpriteRenderer source, Vector3 pos, Color tint, float life)
        {
            if (source == null || source.sprite == null) return;
            var p = Spawn(new[] { source.sprite }, pos, Vector2.zero, life, 1f, 1f, tint, A(tint, 0f), 1f, 0f, 0f, null, FrontOrder - 2);
            if (p == null) return;
            p.size0 = p.size1 = source.transform.lossyScale.x;
            p.t.localScale = Vector3.one * p.size0;
            p.sr.flipX = source.flipX;
        }

        // ---------- cahaya ----------

        public static Light2D AddLight(GameObject host, Color color, float radius, float intensity)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(host.transform, false);
            var l = go.AddComponent<Light2D>();
            l.lightType = Light2D.LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.pointLightInnerRadius = radius * 0.15f;
            l.pointLightOuterRadius = radius;
            ApplyToAllLayers(l);
            return l;
        }

        // Light2D yang dibuat lewat kode belum tentu menyinari semua sorting layer: isi dengan semua layer.
        static System.Reflection.FieldInfo layersField;
        static void ApplyToAllLayers(Light2D l)
        {
            try
            {
                if (layersField == null)
                    layersField = typeof(Light2D).GetField("m_ApplyToSortingLayers", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (layersField == null) return;
                var layers = SortingLayer.layers;
                var ids = new int[layers.Length];
                for (int i = 0; i < layers.Length; i++) ids[i] = layers[i].id;
                layersField.SetValue(l, ids);
            }
            catch (System.Exception) { }
        }

        public static void LightFlash(Vector3 pos, Color color, float radius, float intensity, float duration)
        {
            var go = new GameObject("LightFlash");
            go.transform.position = pos;
            var l = AddLight(go, color, radius, intensity);
            go.AddComponent<LightFader>().Init(l, intensity, duration);
        }
    }

    // Meredupkan Light2D lalu menghapus objeknya.
    public class LightFader : MonoBehaviour
    {
        Light2D light2D; float start, dur, age;
        public void Init(Light2D l, float intensity, float duration) { light2D = l; start = intensity; dur = duration; }
        void Update()
        {
            age += Time.deltaTime;
            if (light2D != null) light2D.intensity = start * (1f - age / dur);
            if (age >= dur) Destroy(gameObject);
        }
    }
}
