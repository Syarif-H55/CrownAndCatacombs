using CrownCatacombs.Player;
using CrownCatacombs.Stage;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrownCatacombs.Story
{
    // Tuan Putri yang terlihat DI DALAM sangkar sebelum dibebaskan (Stage 3).
    // Dibuat otomatis oleh CageDecor. Diam bernapas (idle), lalu melompat senang saat boss sudah kalah.
    // Saat sangkar dibuka, objek ini disembunyikan dan PrincessVisual asli (PrincessReunion) yang berjalan keluar.
    [RequireComponent(typeof(SpriteRenderer))]
    public class CagedPrincess : MonoBehaviour
    {
        public PrincessCage cage;
        public CharacterSpriteSet spriteSet;

        SpriteRenderer sr;
        float timer;

        void Start()
        {
            sr = GetComponent<SpriteRenderer>();
            if (spriteSet == null) spriteSet = Resources.Load<CharacterSpriteSet>(PrincessReunion.SpriteSetResource);
            ApplyScale();
        }

        void ApplyScale()
        {
            float target = 1.5f;
            GameObject p = null;
            try { p = GameObject.FindGameObjectWithTag("Player"); } catch (UnityException) { }
            if (p != null) target = Mathf.Abs(p.transform.lossyScale.x);
            float parent = transform.parent != null ? Mathf.Abs(transform.parent.lossyScale.x) : 1f;
            if (parent <= 0f) parent = 1f;
            transform.localScale = Vector3.one * (target / parent);
        }

        void Update()
        {
            if (cage != null && cage.IsOpen) { gameObject.SetActive(false); return; }
            if (spriteSet == null || sr == null) return;

            var a = spriteSet.Get(cage != null && cage.BossDefeated ? "happy" : "idle");
            if (a == null || a.dirs == null || a.dirs.Length == 0 || a.dirs[0] == null) return;
            var frames = a.dirs[0].frames;                 // arah S: menghadap ke depan
            if (frames == null || frames.Length == 0) return;

            timer += Time.deltaTime;
            sr.sprite = frames[(int)(timer * a.fps) % frames.Length];
        }
    }

    // Membesarkan sangkar dan membaginya jadi 2 lapis (belakang + depan) supaya putri terlihat di dalamnya.
    // Gambar diambil dari Resources: cage_closed_back/front, cage_open_back/front.
    public static class CageDecor
    {
        public const float CageScale = 2.2f;

        public static void Setup(PrincessCage cage)
        {
            if (cage == null || cage.cageRenderer == null) return;
            var sr = cage.cageRenderer;
            if (sr.GetComponent<SortingGroup>() != null) return;          // sudah dipasang

            var backClosed = Resources.Load<Sprite>("cage_closed_back");
            var frontClosed = Resources.Load<Sprite>("cage_closed_front");
            var backOpen = Resources.Load<Sprite>("cage_open_back");
            var frontOpen = Resources.Load<Sprite>("cage_open_front");
            if (backClosed == null || frontClosed == null || backOpen == null || frontOpen == null)
            {
                Debug.LogWarning("CageDecor: gambar cage_*_back/front tidak ditemukan di folder Resources.");
                return;
            }

            // Satu SortingGroup: belakang (0) -> putri (1) -> jeruji depan (2).
            var group = sr.gameObject.AddComponent<SortingGroup>();
            group.sortingLayerID = sr.sortingLayerID;
            group.sortingOrder = sr.sortingOrder;
            sr.sortingOrder = 0;

            sr.transform.localScale = Vector3.one * CageScale;
            cage.closedSprite = backClosed;
            cage.openSprite = backOpen;
            sr.sprite = cage.IsOpen ? backOpen : backClosed;

            var front = new GameObject("CageFront");
            front.transform.SetParent(sr.transform, false);
            var fsr = front.AddComponent<SpriteRenderer>();
            fsr.sprite = cage.IsOpen ? frontOpen : frontClosed;
            fsr.sharedMaterial = sr.sharedMaterial;
            fsr.sortingLayerID = sr.sortingLayerID;
            fsr.sortingOrder = 2;
            cage.OnPrincessFreed.AddListener(() => { if (fsr != null) fsr.sprite = frontOpen; });

            if (cage.princessVisual != null && !cage.IsOpen)
            {
                var go = new GameObject("PrincessInCage");
                go.transform.SetParent(sr.transform, false);
                go.transform.position = sr.transform.position + new Vector3(0f, -0.06f, 0f);
                var psr = go.AddComponent<SpriteRenderer>();
                psr.sharedMaterial = sr.sharedMaterial;
                psr.sortingLayerID = sr.sortingLayerID;
                psr.sortingOrder = 1;
                var cp = go.AddComponent<CagedPrincess>();
                cp.cage = cage;
            }
        }
    }
}
