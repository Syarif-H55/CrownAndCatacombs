using UnityEngine;
using UnityEngine.UI;

namespace CrownCatacombs.UI
{
    // Dasar untuk panel yang bisa dibuka/ditutup (Character Stats, Skills, Inventory).
    // Panel disembunyikan memakai CanvasGroup supaya objeknya tetap aktif.
    [RequireComponent(typeof(CanvasGroup))]
    public abstract class UIPanel : MonoBehaviour
    {
        public Button closeButton;

        [Header("Sprite tab (diisi builder)")]
        public Sprite tabNormalSprite;
        public Sprite tabActiveSprite;

        [System.NonSerialized] public UIPanelManager manager;

        CanvasGroup group;
        public bool IsOpen { get; private set; }

        CanvasGroup Group
        {
            get { if (group == null) group = GetComponent<CanvasGroup>(); return group; }
        }

        protected virtual void Awake()
        {
            if (closeButton != null)
                closeButton.onClick.AddListener(() => { if (manager != null) manager.Close(this); else Hide(); });
            if (!IsOpen) SetVisible(false);
        }

        internal void Show()
        {
            IsOpen = true;
            SetVisible(true);
            transform.SetAsLastSibling();
            OnOpened();
            Refresh();
        }

        internal void Hide()
        {
            IsOpen = false;
            SetVisible(false);
            OnClosed();
        }

        void SetVisible(bool v)
        {
            Group.alpha = v ? 1f : 0f;
            Group.interactable = v;
            Group.blocksRaycasts = v;
        }

        public abstract void Refresh();
        protected virtual void OnOpened() { }
        protected virtual void OnClosed() { }

        protected void PaintTabs(Button[] tabs, int active)
        {
            if (tabs == null) return;
            for (int i = 0; i < tabs.Length; i++)
            {
                if (tabs[i] == null || tabs[i].image == null) continue;
                var s = i == active ? tabActiveSprite : tabNormalSprite;
                if (s != null) tabs[i].image.sprite = s;
            }
        }
    }
}
