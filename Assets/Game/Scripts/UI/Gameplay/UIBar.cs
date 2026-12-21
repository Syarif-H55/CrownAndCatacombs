using UnityEngine;

namespace CrownCatacombs.UI
{
    // Bar sederhana (HP, XP, cooldown). Mengatur lebar/tinggi "fill" sesuai nilai 0..1.
    public class UIBar : MonoBehaviour
    {
        public RectTransform fill;
        public bool vertical = false;
        [Range(0f, 1f)] public float value = 1f;

        void Awake() { Apply(); }

        public void SetValue(float v)
        {
            value = Mathf.Clamp01(v);
            Apply();
        }

        void Apply()
        {
            if (fill == null) return;
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = vertical ? new Vector2(1f, value) : new Vector2(value, 1f);
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;
            fill.gameObject.SetActive(value > 0.0001f);
        }
    }
}
