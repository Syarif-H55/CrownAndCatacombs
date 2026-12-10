using CrownCatacombs.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace CrownCatacombs.UI
{
    // HUD kiri atas (potret, nama, HP) dan tombol bulat di kanan (Stats, Inventory, Skills).
    public class HUDController : MonoBehaviour
    {
        public UIPanelManager manager;

        [Header("Info pemain")]
        public Text portraitLetter;
        public Text nameHpText;
        public UIBar hpBar;

        [Header("Tombol samping")]
        public Button statsButton;
        public Button inventoryButton;
        public Button skillsButton;

        CharacterStats bound;

        void Start()
        {
            if (manager == null) manager = GetComponentInParent<UIPanelManager>();
            if (statsButton != null) statsButton.onClick.AddListener(() => manager.ToggleStats());
            if (inventoryButton != null) inventoryButton.onClick.AddListener(() => manager.ToggleInventory());
            if (skillsButton != null) skillsButton.onClick.AddListener(() => manager.ToggleSkills());
            Refresh();
        }

        void Update()
        {
            var s = manager != null ? manager.Stats : null;
            if (s == bound) return;
            if (bound != null) bound.OnChanged -= Refresh;
            bound = s;
            if (bound != null) bound.OnChanged += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (bound != null) bound.OnChanged -= Refresh;
        }

        void Refresh()
        {
            if (bound == null)
            {
                if (nameHpText != null) nameHpText.text = "";
                if (hpBar != null) hpBar.SetValue(0f);
                return;
            }
            if (portraitLetter != null) portraitLetter.text = Initial(bound.characterName);
            if (nameHpText != null) nameHpText.text = bound.characterName + "  |  HP " + bound.CurrentHP + "/" + bound.MaxHP;
            if (hpBar != null) hpBar.SetValue((float)bound.CurrentHP / bound.MaxHP);
        }

        // "Prince Alaric" -> "A" (huruf pertama dari kata terakhir)
        static string Initial(string name)
        {
            if (string.IsNullOrEmpty(name)) return "?";
            var parts = name.Trim().Split(' ');
            var last = parts[parts.Length - 1];
            return last.Length > 0 ? last.Substring(0, 1).ToUpperInvariant() : "?";
        }
    }
}
