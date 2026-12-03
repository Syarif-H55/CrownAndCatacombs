using UnityEngine;

namespace CrownCatacombs.Stage
{
    // Kunci yang muncul setelah semua musuh kalah. Diambil dengan menyentuhnya.
    // Jika tim punya sistem interaksi sendiri (tombol E), panggil stage.CollectKey() dari sana.
    public class KeyPickup : MonoBehaviour
    {
        public StageController stage;
        public string playerTag = "Player";

        void OnTriggerEnter2D(Collider2D other)
        {
            if (!other.CompareTag(playerTag)) return;
            if (stage != null) stage.CollectKey();
            Destroy(gameObject);
        }
    }
}
