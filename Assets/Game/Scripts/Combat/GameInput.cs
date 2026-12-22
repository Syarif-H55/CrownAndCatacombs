using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CrownCatacombs.Combat
{
    // Input pemain di satu tempat, jalan di Input System baru maupun Input Manager lama.
    public static class GameInput
    {
        // Arah gerak WASD / panah, sudah dalam ruang isometric (Y dikali 0.5) dan ternormalisasi.
        public static Vector2 Move()
        {
            float x = 0f, y = 0f;
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) x -= 1f;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) x += 1f;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) y -= 1f;
                if (k.wKey.isPressed || k.upArrowKey.isPressed) y += 1f;
            }
#else
            x = Input.GetAxisRaw("Horizontal");
            y = Input.GetAxisRaw("Vertical");
#endif
            var v = new Vector2(x, y);
            if (v.sqrMagnitude < 0.01f) return Vector2.zero;
            v.Normalize();
            return new Vector2(v.x, v.y * 0.5f).normalized;
        }

        public static bool AttackPressed()
        {
            if (PointerOverUI()) return false;
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
            return Input.GetMouseButtonDown(0);
#endif
        }

        public static bool AttackHeld()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.leftButton.isPressed;
#else
            return Input.GetMouseButton(0);
#endif
        }

        public static bool AttackReleased()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.leftButton.wasReleasedThisFrame;
#else
            return Input.GetMouseButtonUp(0);
#endif
        }

        public static bool ParryPressed()
        {
            if (PointerOverUI()) return false;
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
#else
            return Input.GetMouseButtonDown(1);
#endif
        }

        public static bool DodgePressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Space);
#endif
        }

        public static Vector3 MouseWorld()
        {
            var cam = Camera.main;
            if (cam == null) return Vector3.zero;
#if ENABLE_INPUT_SYSTEM
            Vector3 sp = Mouse.current != null ? (Vector3)Mouse.current.position.ReadValue() : Vector3.zero;
#else
            Vector3 sp = Input.mousePosition;
#endif
            var w = cam.ScreenToWorldPoint(sp);
            w.z = 0f;
            return w;
        }

        static bool PointerOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        // Arah layar <-> arah "datar" isometric. Arah serang dari mouse dibuat datar dulu (Y x2) supaya
        // diagonal tepat mengikuti grid, lalu dikembalikan ke ruang layar (Y x0.5) untuk posisi hitbox.
        public static Vector2 ScreenToFlat(Vector2 v) { return new Vector2(v.x, v.y * 2f); }
        public static Vector2 FlatToScreen(Vector2 v) { return new Vector2(v.x, v.y * 0.5f); }
    }
}
