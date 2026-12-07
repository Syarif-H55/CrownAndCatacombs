using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Tilemaps;

namespace CrownCatacombs.Stage
{
    // Pintu ruangan. Terkunci = sprite tampil dan collider memblokir.
    // Terbuka = sprite hilang, collider pemblokir mati, dan (jika ada) trigger "lewat" menyala.
    public class RoomDoor : MonoBehaviour
    {
        public bool startLocked = true;
        public SpriteRenderer[] visuals;
        // Mode petak (dipakai builder): pintu digambar sebagai petak di Tilemap dinding.
        public Tilemap tilemap;
        public Vector3Int[] cells;
        public TileBase[] closedTiles;
        public TileBase[] openTiles;            // null = petak dihapus saat terbuka
        public Sprite[] closedSprites;          // opsional: sprite pintu tertutup per visual
        public Sprite[] openSprites;            // opsional: sprite pintu terbuka (kalau diisi, sprite diganti, bukan disembunyikan)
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
            if (tilemap != null && cells != null)
            {
                for (int i = 0; i < cells.Length; i++)
                {
                    TileBase t = locked ? closedTiles[i] : (openTiles != null && i < openTiles.Length ? openTiles[i] : null);
                    tilemap.SetTile(cells[i], t);
                }
            }
            if (visuals != null)
            {
                bool twoState = closedSprites != null && openSprites != null
                                && closedSprites.Length == visuals.Length && openSprites.Length == visuals.Length;
                for (int i = 0; i < visuals.Length; i++)
                {
                    var v = visuals[i];
                    if (v == null) continue;
                    if (twoState) { v.enabled = true; v.sprite = locked ? closedSprites[i] : openSprites[i]; }
                    else v.enabled = locked;
                }
            }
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
