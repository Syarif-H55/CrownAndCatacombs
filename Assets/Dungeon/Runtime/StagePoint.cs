using UnityEngine;

namespace CrownCatacombs.Stage
{
    public enum StagePointKind { EnemySpawn, ChestSpot, PlayerSpawn }

    // Penanda titik di scene (spawn musuh, kandidat chest, spawn pemain).
    // Hanya menggambar gizmo supaya titiknya kelihatan di Scene view.
    public class StagePoint : MonoBehaviour
    {
        public StagePointKind kind;
        public string label;
        public bool fromSketch = true;

        void OnDrawGizmos()
        {
            if (kind == StagePointKind.EnemySpawn) Gizmos.color = new Color(0.75f, 0.22f, 0.17f);
            else if (kind == StagePointKind.ChestSpot) Gizmos.color = new Color(0.88f, 0.66f, 0.18f);
            else Gizmos.color = new Color(0.18f, 0.55f, 0.34f);

            Gizmos.DrawWireSphere(transform.position, 0.22f);
#if UNITY_EDITOR
            UnityEditor.Handles.Label(transform.position + new Vector3(0f, 0.35f, 0f), label);
#endif
        }
    }
}
