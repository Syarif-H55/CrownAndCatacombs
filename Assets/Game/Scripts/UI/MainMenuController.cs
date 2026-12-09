using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CrownCatacombs.UI
{
    // Alur main menu: New Game, Load Game, Credits, Quit.
    // Semua referensi diisi otomatis oleh Tools > Main Menu > Build Main Menu Scene.
    public class MainMenuController : MonoBehaviour
    {
        // Kunci PlayerPrefs untuk menyimpan stage terakhir. Panggil SaveProgress() dari kode stage
        // (misalnya saat stage dimulai) supaya tombol Load Game aktif.
        public const string SaveKey = "CC_SavedScene";

        [Header("Scene")]
        [Tooltip("Nama scene yang dimuat saat New Game (harus ada di Build Profiles / Build Settings).")]
        public string newGameScene = "Stage1";

        [Header("Tombol")]
        public Button newGameButton;
        public Button loadGameButton;
        public Button optionsButton;
        public Button creditsButton;
        public Button quitButton;

        [Header("Options")]
        public GameObject optionsPanel;
        public Button optionsBackButton;

        [Header("Credits")]
        public GameObject creditsPanel;
        public Button creditsBackButton;

        [Header("Transisi")]
        public CanvasGroup fader;            // layar hitam untuk fade in/out
        public float fadeTime = 0.45f;

        bool busy;

        void Start()
        {
            if (newGameButton != null) newGameButton.onClick.AddListener(NewGame);
            if (loadGameButton != null) loadGameButton.onClick.AddListener(LoadGame);
            if (optionsButton != null) optionsButton.onClick.AddListener(OpenOptions);
            if (optionsBackButton != null) optionsBackButton.onClick.AddListener(CloseOptions);
            if (creditsButton != null) creditsButton.onClick.AddListener(OpenCredits);
            if (quitButton != null) quitButton.onClick.AddListener(Quit);
            if (creditsBackButton != null) creditsBackButton.onClick.AddListener(CloseCredits);

            if (loadGameButton != null) loadGameButton.interactable = HasSave();
            if (creditsPanel != null) creditsPanel.SetActive(false);
            if (optionsPanel != null) optionsPanel.SetActive(false);
            Select(newGameButton);

            if (fader != null) StartCoroutine(Fade(1f, 0f));
        }

        void Update()
        {
            if (!BackPressed()) return;
            if (creditsPanel != null && creditsPanel.activeSelf) CloseCredits();
            else if (optionsPanel != null && optionsPanel.activeSelf) CloseOptions();
        }

        static bool BackPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            return k != null && k.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        // ---------- Save sederhana ----------

        public static bool HasSave()
        {
            return !string.IsNullOrEmpty(PlayerPrefs.GetString(SaveKey, ""));
        }

        public static void SaveProgress(string sceneName)
        {
            PlayerPrefs.SetString(SaveKey, sceneName);
            PlayerPrefs.Save();
        }

        public static void ClearSave()
        {
            PlayerPrefs.DeleteKey(SaveKey);
        }

        // ---------- Aksi tombol ----------

        public void NewGame()
        {
            if (busy) return;
            StartCoroutine(LoadScene(newGameScene));
        }

        public void LoadGame()
        {
            if (busy || !HasSave()) return;
            StartCoroutine(LoadScene(PlayerPrefs.GetString(SaveKey)));
        }

        public void OpenOptions()
        {
            if (optionsPanel == null) return;
            optionsPanel.SetActive(true);
            Select(optionsBackButton);
        }

        public void CloseOptions()
        {
            if (optionsPanel == null) return;
            optionsPanel.SetActive(false);
            Select(optionsButton);
        }

        public void OpenCredits()
        {
            if (creditsPanel == null) return;
            creditsPanel.SetActive(true);
            Select(creditsBackButton);
        }

        public void CloseCredits()
        {
            if (creditsPanel == null) return;
            creditsPanel.SetActive(false);
            Select(creditsButton);
        }

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---------- Bantuan ----------

        static void Select(Button b)
        {
            if (b != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(b.gameObject);
        }

        IEnumerator LoadScene(string sceneName)
        {
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError("Scene '" + sceneName + "' tidak ada di Build Profiles. Tambahkan lewat File > Build Profiles > Scene List.");
                yield break;
            }
            busy = true;
            if (fader != null) yield return Fade(0f, 1f);
            SceneManager.LoadScene(sceneName);
        }

        IEnumerator Fade(float from, float to)
        {
            fader.gameObject.SetActive(true);
            fader.blocksRaycasts = true;
            for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
            {
                fader.alpha = Mathf.Lerp(from, to, t / fadeTime);
                yield return null;
            }
            fader.alpha = to;
            fader.blocksRaycasts = to > 0.5f;
            if (to <= 0f) fader.gameObject.SetActive(false);
        }
    }
}
