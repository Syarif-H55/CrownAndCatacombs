using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace CrownCatacombs.UI
{
    // Satu kotak berisi ikon: dipakai di inventory, panel skill, dan hotbar.
    public class UISlot : MonoBehaviour
    {
        public Image background;
        public Image icon;
        public Text nameText;
        public Text countText;
        public GameObject keyBadge;
        public Text keyText;
        public UIBar cooldown;
        public Button button;

        [Header("Sprite kotak")]
        public Sprite normalSprite;
        public Sprite selectedSprite;
        public Sprite lockedSprite;

        // Diisi oleh panel yang memakai slot ini.
        [System.NonSerialized] public int index;
        [System.NonSerialized] public object data;

        Vector3 baseScale = Vector3.one;
        Coroutine flash;

        void Awake() { baseScale = transform.localScale; }

        public void Set(Sprite iconSprite, string label = null, string count = null, string key = null)
        {
            if (icon != null)
            {
                icon.sprite = iconSprite;
                icon.enabled = iconSprite != null;
                icon.color = Color.white;
            }
            SetText(nameText, label);
            SetText(countText, count);
            SetKey(key);
            SetState(false, false);
            SetCooldown(0f);
        }

        public void SetEmpty(string key = null)
        {
            if (icon != null) { icon.sprite = null; icon.enabled = false; }
            SetText(nameText, null);
            SetText(countText, null);
            SetKey(key);
            SetState(false, false);
            SetCooldown(0f);
        }

        public void SetLocked(Sprite lockIcon, string label = "Locked")
        {
            Set(lockIcon, label);
            if (icon != null) icon.color = new Color(1f, 1f, 1f, 0.55f);
            if (nameText != null) nameText.color = new Color(0.62f, 0.58f, 0.52f);
            SetState(false, true);
        }

        public void SetSelected(bool on) { SetState(on, false); }

        void SetState(bool selected, bool locked)
        {
            if (background != null)
            {
                var s = locked ? lockedSprite : selected ? selectedSprite : normalSprite;
                if (s != null) background.sprite = s;
            }
            if (!locked && nameText != null) nameText.color = new Color32(230, 220, 192, 255);
        }

        public void SetCooldown(float amount01)
        {
            if (cooldown == null) return;
            bool show = amount01 > 0.001f;
            if (cooldown.gameObject.activeSelf != show) cooldown.gameObject.SetActive(show);
            if (show) cooldown.SetValue(amount01);
        }

        void SetKey(string key)
        {
            bool show = !string.IsNullOrEmpty(key);
            if (keyBadge != null) keyBadge.SetActive(show);
            if (keyText != null) keyText.text = key ?? "";
        }

        static void SetText(Text t, string s)
        {
            if (t == null) return;
            t.text = s ?? "";
            t.enabled = !string.IsNullOrEmpty(s);
        }

        // Efek "membal" kecil saat kartu dipakai.
        public void Flash()
        {
            if (!isActiveAndEnabled) return;
            if (flash != null) StopCoroutine(flash);
            flash = StartCoroutine(FlashRoutine());
        }

        IEnumerator FlashRoutine()
        {
            const float time = 0.18f;
            for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
            {
                float k = 1f + 0.12f * Mathf.Sin(t / time * Mathf.PI);
                transform.localScale = baseScale * k;
                yield return null;
            }
            transform.localScale = baseScale;
            flash = null;
        }
    }
}
