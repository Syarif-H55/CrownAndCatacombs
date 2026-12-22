using System.Collections;
using UnityEngine;

namespace CrownCatacombs.Combat
{
    // Efek kecil untuk combat tanpa aset tambahan: angka damage melayang, cincin cahaya, kilat warna.
    public class CombatFx : MonoBehaviour
    {
        static CombatFx runner;
        static Sprite ringSprite;
        static Font font;

        static CombatFx Runner
        {
            get
            {
                if (runner == null) runner = new GameObject("CombatFx").AddComponent<CombatFx>();
                return runner;
            }
        }

        public static readonly Color DamageColor = new Color(1f, 0.95f, 0.85f);
        public static readonly Color PlayerHurtColor = new Color(1f, 0.35f, 0.35f);
        public static readonly Color ParryColor = new Color(0.55f, 0.8f, 1f);

        // ---------- Angka melayang ----------

        public static void Popup(Vector3 worldPos, string text, Color color, float size = 1f)
        {
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("Popup");
            go.transform.position = worldPos + new Vector3(Random.Range(-0.1f, 0.1f), 0.75f, 0f);
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = font;
            tm.fontSize = 64;
            tm.characterSize = 0.04f * size;                 // tinggi huruf sekitar 0.3 unit, kira-kira setengah tinggi pemain
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = font.material;
            mr.sortingOrder = 50;
            // bayangan hitam di belakang supaya terbaca di lantai terang
            var sh = new GameObject("Shadow");
            sh.transform.SetParent(go.transform, false);
            sh.transform.localPosition = new Vector3(0.03f, -0.03f, 0f);
            var tms = sh.AddComponent<TextMesh>();
            tms.text = text; tms.font = font; tms.fontSize = 64; tms.characterSize = tm.characterSize;
            tms.anchor = TextAnchor.MiddleCenter; tms.alignment = TextAlignment.Center; tms.color = new Color(0f, 0f, 0f, 0.8f);
            var mrs = sh.GetComponent<MeshRenderer>(); mrs.sharedMaterial = font.material; mrs.sortingOrder = 49;
            Runner.StartCoroutine(FloatUp(go.transform, tm, tms));
        }

        static IEnumerator FloatUp(Transform t, TextMesh tm, TextMesh shadow)
        {
            Vector3 start = t.position;
            Color c0 = tm.color, s0 = shadow.color;
            for (float x = 0f; x < 0.75f; x += Time.deltaTime)
            {
                if (t == null) yield break;
                float k = x / 0.75f;
                t.position = start + new Vector3(0f, 0.5f * (1f - (1f - k) * (1f - k)), 0f);
                float pop = k < 0.12f ? Mathf.Lerp(1.4f, 1f, k / 0.12f) : 1f;      // sedikit "meletup" saat muncul
                t.localScale = new Vector3(pop, pop, 1f);
                float a = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;
                tm.color = new Color(c0.r, c0.g, c0.b, a);
                shadow.color = new Color(s0.r, s0.g, s0.b, s0.a * a);
                yield return null;
            }
            if (t != null) Destroy(t.gameObject);
        }

        // ---------- Cincin cahaya (parry, dodge) ----------

        public static void Ring(Vector3 worldPos, Color color, float fromScale, float toScale, float duration)
        {
            if (ringSprite == null) ringSprite = MakeRing();
            var go = new GameObject("Ring");
            go.transform.position = worldPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ringSprite;
            sr.color = color;
            sr.sortingOrder = 40;
            Runner.StartCoroutine(Expand(go.transform, sr, color, fromScale, toScale, duration));
        }

        static IEnumerator Expand(Transform t, SpriteRenderer sr, Color c, float a, float b, float dur)
        {
            for (float x = 0f; x < dur; x += Time.deltaTime)
            {
                if (t == null) yield break;
                float k = x / dur;
                float s = Mathf.Lerp(a, b, 1f - (1f - k) * (1f - k));
                t.localScale = new Vector3(s, s * 0.5f, 1f);          // pipih mengikuti lantai isometric
                sr.color = new Color(c.r, c.g, c.b, c.a * (1f - k));
                yield return null;
            }
            if (t != null) Destroy(t.gameObject);
        }

        static Sprite MakeRing()
        {
            const int S = 48;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(S / 2f, S / 2f));
                    float a = d > S / 2f - 4 && d < S / 2f - 1 ? 1f : (d > S / 2f - 6 && d <= S / 2f - 4 ? 0.4f : 0f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 48f);
        }

        // ---------- Kilat warna pada semua sprite sebuah objek ----------

        public static void Flash(GameObject target, Color color, float duration = 0.1f)
        {
            if (target == null) return;
            Runner.StartCoroutine(FlashRoutine(target.GetComponentsInChildren<SpriteRenderer>(), color, duration));
        }

        static IEnumerator FlashRoutine(SpriteRenderer[] srs, Color color, float duration)
        {
            var old = new Color[srs.Length];
            for (int i = 0; i < srs.Length; i++) if (srs[i] != null) { old[i] = srs[i].color; srs[i].color = color; }
            yield return new WaitForSeconds(duration);
            for (int i = 0; i < srs.Length; i++) if (srs[i] != null) srs[i].color = old[i];
        }
    }
}
