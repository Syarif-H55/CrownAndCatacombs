using CrownCatacombs.UI;
using UnityEngine;

namespace CrownCatacombs.Combat
{
    // Gerak pemain (WASD isometric) + dash untuk dodge. Pengganti TestPlayerMove.
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerController : MonoBehaviour
    {
        public float moveSpeed = 3f;

        public Vector2 MoveInput { get; private set; }
        public bool IsDashing => Time.time < dashEnd;

        Rigidbody2D rb;
        float dashEnd;
        Vector2 dashVelocity;
        float slowUntil;
        float slowFactor = 1f;

        void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        }

        void Update()
        {
            MoveInput = UIPanelManager.IsAnyPanelOpen ? Vector2.zero : GameInput.Move();
        }

        void FixedUpdate()
        {
            if (!rb.simulated) return;
            Vector2 v;
            if (IsDashing) v = dashVelocity;
            else
            {
                float speed = moveSpeed * (Time.time < slowUntil ? slowFactor : 1f);
                v = MoveInput * speed;
            }
            rb.linearVelocity = Vector2.zero;   // tidak ada sisa dorongan dari tabrakan
            rb.MovePosition(rb.position + v * Time.fixedDeltaTime);
        }

        // Dash ke arah 'dir' (ruang layar isometric) dengan kecepatan dan durasi tertentu.
        public void Dash(Vector2 dir, float speed, float duration)
        {
            if (dir.sqrMagnitude < 0.0001f) return;
            dashVelocity = dir.normalized * speed;
            dashEnd = Time.time + duration;
        }

        // Pelan sementara (misalnya saat menebas).
        public void Slow(float factor, float duration)
        {
            slowFactor = factor;
            slowUntil = Time.time + duration;
        }
    }
}
