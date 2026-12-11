using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CrownCatacombs.Player
{
    // Hanya untuk mencoba animasi sebelum sistem combat tim selesai. Pasang di objek Player.
    // Klik kiri = attack (menghadap mouse), Spasi = dodge, H = hurt, X = death (animasi saja), R = bangkit lagi.
    // K tidak dipakai karena K membuka panel Skills milik tim.
    public class PrinceAnimTester : MonoBehaviour
    {
        public CharacterSpriteAnimator anim;

        void Awake()
        {
            if (anim == null) anim = GetComponentInChildren<CharacterSpriteAnimator>();
        }

        void Update()
        {
            if (anim == null) return;
            if (Pressed(0))
            {
                var cam = Camera.main;
                if (cam != null) anim.FaceTowards(cam.ScreenToWorldPoint(MousePos()));
                if (!anim.IsBusy) anim.PlayOnce("attack");
            }
            if (Key(1) && !anim.IsBusy) anim.PlayOnce("dodge");
            if (Key(2)) anim.PlayOnce("hurt");
            if (Key(3)) anim.Die();
            if (Key(4)) anim.Revive();
        }

        static Vector3 MousePos()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null ? (Vector3)Mouse.current.position.ReadValue() : Vector3.zero;
#else
            return Input.mousePosition;
#endif
        }

        static bool Pressed(int button)
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
            return Input.GetMouseButtonDown(button);
#endif
        }

        // 1 = Space, 2 = H, 3 = X, 4 = R
        static bool Key(int k)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current; if (kb == null) return false;
            switch (k) { case 1: return kb.spaceKey.wasPressedThisFrame; case 2: return kb.hKey.wasPressedThisFrame; case 3: return kb.xKey.wasPressedThisFrame; default: return kb.rKey.wasPressedThisFrame; }
#else
            switch (k) { case 1: return Input.GetKeyDown(KeyCode.Space); case 2: return Input.GetKeyDown(KeyCode.H); case 3: return Input.GetKeyDown(KeyCode.X); default: return Input.GetKeyDown(KeyCode.R); }
#endif
        }
    }
}
