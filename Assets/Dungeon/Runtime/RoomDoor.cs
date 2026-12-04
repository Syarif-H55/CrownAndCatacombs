using UnityEngine;
using UnityEngine.Events;

namespace CrownCatacombs.Stage
{
    // Pintu ruangan. Terkunci = sprite tampil dan collider memblokir.
    // Terbuka = sprite hilang, collider pemblokir mati, dan (jika ada) trigger "lewat" menyala.
    public class RoomDoor : MonoBehaviour
    {
        public bool startLocked = true;
        public SpriteRenderer[] visuals;
        public Collider2D[] blockers;
        public Collider2D passTrigger;          // opsional, harus di GameObject yang sama dengan skrip ini
        public string playerTag = "Player";
        public UnityEvent onPlayerPassed;

        public bool Locked { get; private set; }

        void Awake()
        {
            SetLocked(startLocked);
        }

        public void Lock()   { SetLocked(true); }
        public void Unlock() { SetLocked(false); }

        public void SetLocked(bool locked)
        {
            Locked = locked;
            if (visuals != null)
                foreach (var v in visuals) if (v != null) v.enabled = locked;
            if (blockers != null)
                foreach (var b in blockers) if (b != null) b.enabled = locked;
            if (passTrigger != null) passTrigger.enabled = !locked;
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (Locked) return;
            bool isPlayer = other.CompareTag(playerTag);
            if (!isPlayer && other.attachedRigidbody != null)
                isPlayer = other.attachedRigidbody.CompareTag(playerTag);
            if (isPlayer) onPlayerPassed.Invoke();
        }
    }
}