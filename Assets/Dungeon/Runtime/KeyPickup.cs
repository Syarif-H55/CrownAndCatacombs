using UnityEngine;

namespace CrownCatacombs.Stage
{
    // Kunci yang muncul setelah semua musuh kalah. Diambil dengan menyentuhnya.
    // Jika tim punya sistem interaksi sendiri (tombol E), panggil stage.CollectKey() dari sana.
    public class KeyPickup : MonoBehaviour
    {
        public StageController stage;
        public string playerTag = "Player";

        // Tag boleh ada di objek yang memegang collider atau di objek induk yang memegang Rigidbody2D.
        bool IsPlayer(Collider2D other)
        {
            if (other.CompareTag(playerTag)) return true;
            var rb = other.attachedRigidbody;
            return rb != null && rb.CompareTag(playerTag);
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (!IsPlayer(other)) return;
            if (stage != null) stage.CollectKey();
            Destroy(gameObject);
        }
    }
}
