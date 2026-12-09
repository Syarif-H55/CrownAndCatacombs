using UnityEngine;
using UnityEngine.Rendering;

namespace CrownCatacombs.Stage
{
    // Membuat objek terlihat "naik" ke panggung.
    // Objek induk (yang memegang Rigidbody2D dan collider) tetap di bidang lantai; yang diangkat hanya
    // anak-anaknya (sprite, lampu). Karena itu sprite pemain/musuh harus berada di objek ANAK, bukan di induk.
    // Komponen ini juga memasang Sorting Group supaya urutan gambar dihitung dari posisi kaki.
    // StageController menambahkan komponen ini ke Player secara otomatis.
    public class ElevationFollower : MonoBehaviour
    {
        public ElevationMap map;                 // kosong = dicari otomatis
        [Tooltip("Kecepatan naik/turun tangga (unit per detik).")]
        public float climbSpeed = 2.5f;
        [Tooltip("Order in Layer saat di lantai (sama seperti dinding dan pilar).")]
        public int groundOrder = 1;
        [Tooltip("Order in Layer saat di atas panggung (di atas lantai panggung, setara patung dan altar).")]
        public int elevatedOrder = 2;
        public bool snapOnStart = true;

        SortingGroup group;
        float current;

        public float CurrentHeight => current;

        void Start()
        {
            if (map == null) map = FindFirstObjectByType<ElevationMap>();
            group = GetComponent<SortingGroup>();
            if (group == null) group = gameObject.AddComponent<SortingGroup>();
            group.sortingOrder = groundOrder;
            if (snapOnStart) Snap();
        }

        float Target()
        {
            return map != null ? map.HeightAt(transform.position) : 0f;
        }

        // Langsung pindah ke ketinggian yang benar (dipakai saat teleport / respawn).
        public void Snap()
        {
            Apply(Target());
        }

        void LateUpdate()
        {
            float t = Target();
            Apply(Mathf.MoveTowards(current, t, climbSpeed * Time.deltaTime));
            if (group != null) group.sortingOrder = (t > 0f || current > 0.001f) ? elevatedOrder : groundOrder;
        }

        void Apply(float h)
        {
            float d = h - current;
            if (d == 0f) return;
            foreach (Transform child in transform) child.position += new Vector3(0f, d, 0f);
            current = h;
        }
    }
}
