using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CrownCatacombs.UI
{
    // Teks tombol ikut turun saat ditekan dan meredup saat tombol nonaktif,
    // supaya cocok dengan sprite tombol (button_pressed / button_disabled).
    [RequireComponent(typeof(Button))]
    public class MenuButtonLabel : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public Text label;
        public Color normalColor = new Color32(23, 21, 27, 255);
        public Color disabledColor = new Color32(60, 55, 62, 255);
        public float pressedOffset = 4f;

        Button button;
        Vector2 basePos;
        bool pressed;

        void Awake()
        {
            button = GetComponent<Button>();
            if (label != null) basePos = label.rectTransform.anchoredPosition;
        }

        void Update()
        {
            if (label == null) return;
            label.color = button.interactable ? normalColor : disabledColor;
            label.rectTransform.anchoredPosition = basePos + (pressed && button.interactable ? new Vector2(0f, -pressedOffset) : Vector2.zero);
        }

        public void OnPointerDown(PointerEventData e) { pressed = true; }
        public void OnPointerUp(PointerEventData e) { pressed = false; }
        public void OnPointerExit(PointerEventData e) { pressed = false; }
    }
}
