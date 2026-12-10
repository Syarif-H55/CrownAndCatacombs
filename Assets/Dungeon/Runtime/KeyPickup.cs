using UnityEngine;

namespace CrownCatacombs.Stage
{
    // Kunci yang muncul setelah semua musuh kalah. Diambil dengan menyentuhnya.
    // Jika tim punya sistem interaksi sendiri (tombol E), panggil stage.CollectKey() dari sana.
    public class KeyPickup : MonoBehaviour
    {
        public StageController stage;
        public string playerTag = "Player";

        // Dipanggil saat kunci diambil. Dipakai Gameplay UI untuk memasukkan kunci ke Inventory.
        public static event System.Action<StageController> Collected;

        bool taken;

        // Tag boleh ada di objek yang memegang collider atau di objek induk yang memegang Rigidbody2D.
        bool IsPlayer(Collider2D other)
        {
            if (other.CompareTag(playerTag)) return true;
            var rb = other.attachedRigidbody;
            return rb != null && rb.CompareTag(playerTag);
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (taken || !IsPlayer(other)) return;
            taken = true;
            if (stage != null) stage.CollectKey();
            Collected?.Invoke(stage);
            Destroy(gameObject);
        }
    }
}
