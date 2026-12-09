using UnityEngine;

namespace CrownCatacombs.UI
{
    // Membesarkan latar (ukuran desain 1920x1080) supaya selalu menutupi layar di rasio apa pun.
    [ExecuteAlways]
    [RequireComponent(typeof(RectTransform))]
    public class CoverScaler : MonoBehaviour
    {
        public Vector2 designSize = new Vector2(1920f, 1080f);

        void LateUpdate()
        {
            var parent = transform.parent as RectTransform;
            if (parent == null) return;
            var size = parent.rect.size;
            if (size.x <= 0f || size.y <= 0f) return;
            float s = Mathf.Max(size.x / designSize.x, size.y / designSize.y);
            transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
