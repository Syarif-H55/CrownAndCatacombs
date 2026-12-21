using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CrownCatacombs.UI
{
    // Baca tombol keyboard, bisa untuk Input System baru maupun Input Manager lama.
    public static class UIInput
    {
        public static bool GetKeyDown(KeyCode key)
        {
            if (key == KeyCode.None) return false;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return false;
            var k = ToKey(key);
            return k != Key.None && kb[k].wasPressedThisFrame;
#else
            return Input.GetKeyDown(key);
#endif
        }

#if ENABLE_INPUT_SYSTEM
        static Key ToKey(KeyCode c)
        {
            if (c >= KeyCode.A && c <= KeyCode.Z) return Key.A + (c - KeyCode.A);
            if (c >= KeyCode.Alpha1 && c <= KeyCode.Alpha9) return Key.Digit1 + (c - KeyCode.Alpha1);
            if (c >= KeyCode.F1 && c <= KeyCode.F12) return Key.F1 + (c - KeyCode.F1);
            switch (c)
            {
                case KeyCode.Alpha0: return Key.Digit0;
                case KeyCode.Escape: return Key.Escape;
                case KeyCode.Tab: return Key.Tab;
                case KeyCode.Space: return Key.Space;
                case KeyCode.Return: return Key.Enter;
                case KeyCode.BackQuote: return Key.Backquote;
                case KeyCode.LeftShift: return Key.LeftShift;
                case KeyCode.LeftControl: return Key.LeftCtrl;
                default: return Key.None;
            }
        }
#endif
    }
}
