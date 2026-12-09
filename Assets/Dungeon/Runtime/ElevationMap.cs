using UnityEngine;

namespace CrownCatacombs.Stage
{
    // Peta ketinggian panggung (dibuat otomatis oleh builder).
    // Memberi tahu seberapa tinggi lantai di suatu posisi dunia, supaya objek yang berdiri di panggung
    // bisa diangkat tampilannya (lihat ElevationFollower). Collider dan gerak tetap di bidang lantai.
    public class ElevationMap : MonoBehaviour
    {
        [Header("Diisi otomatis oleh builder")]
        public Transform origin;        // root stage (posisi petak 0,0 dihitung dari sini)
        public int gridSize = 28;
        public int c0, c1, r0, r1;      // batas panggung dalam koordinat denah
        public int hiC1 = -1;           // c <= hiC1: tingkat atas
        public int midC1 = -1;          // c <= midC1: tingkat tengah, sisanya tingkat bawah
        public float hiHeight = 0.375f;
        public float midHeight = 0.25f;
        public float lowHeight = 0.125f;

        // Konversi posisi dunia ke koordinat denah (kebalikan dari FloorToWorld di builder).
        public Vector2 WorldToPlan(Vector3 world)
        {
            Vector3 p = origin != null ? world - origin.position : world;
            float c = p.x + gridSize - 2f * p.y;
            float r = gridSize - 2f * p.y - p.x;
            return new Vector2(c, r);
        }

        public float HeightAt(Vector3 world)
        {
            var pr = WorldToPlan(world);
            int c = Mathf.FloorToInt(pr.x), r = Mathf.FloorToInt(pr.y);
            if (c < c0 || c > c1 || r < r0 || r > r1) return 0f;
            if (hiC1 < 0) return hiHeight;                       // panggung rata
            if (c <= hiC1) return hiHeight;
            if (c <= midC1) return midHeight;
            return lowHeight;
        }

        Vector3 PlanToWorld(float c, float r)
        {
            float xf = gridSize - r, yf = gridSize - c;
            var v = new Vector3((xf - yf) * 0.5f, (xf + yf) * 0.25f, 0f);
            return origin != null ? origin.position + v : v;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 0.9f, 1f);
            Vector3 a = PlanToWorld(c0, r0), b = PlanToWorld(c1 + 1, r0);
            Vector3 c = PlanToWorld(c1 + 1, r1 + 1), d = PlanToWorld(c0, r1 + 1);
            Gizmos.DrawLine(a, b); Gizmos.DrawLine(b, c); Gizmos.DrawLine(c, d); Gizmos.DrawLine(d, a);
        }
    }
}
