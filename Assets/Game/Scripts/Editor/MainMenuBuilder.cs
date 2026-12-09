using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CrownCatacombs.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrownCatacombs.EditorTools
{
    // Membangun scene MainMenu dari aset di Assets/_Game/Art/UI/MainMenu.
    // Tata letak mengikuti sketsa kelompok; ukuran desain 1920x1080, semua pixel art ditampilkan 4x.
    public static class MainMenuBuilder
    {
        // Lokasi dicari otomatis dari posisi title_frame.png, jadi folder boleh bernama _Game, Game, atau lainnya.
        static string ArtDir = "Assets/_Game/Art/UI/MainMenu";
        static string FontDir = "Assets/_Game/Fonts";
        static string ScenePath = "Assets/_Game/Scenes/MainMenu.unity";
        const float S = 4f;                                   // skala pixel art

        static readonly Color Bone = new Color32(230, 220, 192, 255);
        static readonly Color Ink = new Color32(13, 11, 16, 255);
        static readonly Color InkSoft = new Color32(13, 11, 16, 200);

        static readonly string[] TitleFontHints = { "title", "pirata", "unifraktur", "grenze", "gotisch", "fraktur", "blackletter", "germania", "metamorphous", "medieval" };

        [MenuItem("Tools/Main Menu/Build Main Menu Scene")]
        public static void Build()
        {
            if (!ResolvePaths()) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("Main Menu", "Scene MainMenu sudah ada dan akan dibuat ulang. Lanjutkan?", "Buat ulang", "Batal"))
                return;

            ImportArt();
            var sp = LoadSprites();
            if (sp == null) return;
            Font titleFont = FindTitleFont();
            Font bodyFont = LoadFont("CrimsonText-SemiBold") ?? DefaultFont();
            Font bodyFontRegular = LoadFont("CrimsonText-Regular") ?? bodyFont;

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Kamera (latar hitam di belakang UI)
            var camGO = new GameObject("Main Camera");
            camGO.tag = "MainCamera";
            var cam = camGO.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            camGO.transform.position = new Vector3(0f, 0f, -10f);

            // Canvas
            var canvasGO = new GameObject("Canvas", typeof(RectTransform));
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            canvasGO.AddComponent<GraphicRaycaster>();
            var canvasRT = (RectTransform)canvasGO.transform;

            // ---------- Latar + obor ----------
            var bgRoot = Node("Background", canvasRT, Vector2.zero, new Vector2(1920f, 1080f));
            bgRoot.gameObject.AddComponent<CoverScaler>();
            var bg = Img("BackgroundImage", bgRoot, sp["bg"], Vector2.zero, new Vector2(1920f, 1080f));
            bg.raycastTarget = false;
            foreach (var side in new[] { -1f, 1f })
                BuildTorch(bgRoot, side < 0 ? "Torch_Left" : "Torch_Right", side * 752f, sp);

            // ---------- Judul ----------
            var title = Node("Title", canvasRT, new Vector2(0f, 316f), new Vector2(1280f, 400f));
            var frame = Img("TitleFrame", title, sp["title_frame"], Vector2.zero, new Vector2(1280f, 400f));
            frame.raycastTarget = false;
            var main = Label("TitleText", title, "Crown & Catacombs", titleFont, 150, Bone, new Vector2(0f, -32f), new Vector2(1240f, 210f), TextAnchor.MiddleCenter);
            main.resizeTextForBestFit = true; main.resizeTextMinSize = 60; main.resizeTextMaxSize = 150;
            main.horizontalOverflow = HorizontalWrapMode.Wrap; main.verticalOverflow = VerticalWrapMode.Truncate;
            Ink3(main.gameObject, 6f, 8f);
            var the = Label("TitleThe", title, "The", titleFont, 64, Bone, new Vector2(-564f + 150f, 200f - 28f - 45f), new Vector2(300f, 90f), TextAnchor.MiddleLeft);
            Ink3(the.gameObject, 4f, 5f);

            // ---------- Tombol ----------
            var buttonsRoot = Node("Buttons", canvasRT, Vector2.zero, new Vector2(1920f, 1080f));
            string[] labels = { "New Game", "Load Game", "Options", "Credits", "Quit" };
            var buttons = new Button[labels.Length];
            for (int i = 0; i < labels.Length; i++)
                buttons[i] = MenuButton(buttonsRoot, labels[i], new Vector2(0f, 46f - 128f * i), bodyFont, sp);

            // ---------- Panel options ----------
            RectTransform optBox;
            var options = BuildPanel(canvasRT, "OptionsPanel", "Options", titleFont, sp, out optBox);
            var om = options.gameObject.AddComponent<OptionsMenu>();
            Text mv, muv, sv;
            om.masterSlider = SliderRow(optBox, "Master Volume", 130f, bodyFont, sp, out mv);
            om.musicSlider = SliderRow(optBox, "Music", 40f, bodyFont, sp, out muv);
            om.sfxSlider = SliderRow(optBox, "Sound Effects", -50f, bodyFont, sp, out sv);
            om.masterValue = mv; om.musicValue = muv; om.sfxValue = sv;
            om.fullscreenToggle = ToggleRow(optBox, "Fullscreen", -140f, bodyFont, sp);
            var optBack = MenuButton(optBox, "Back", new Vector2(0f, -250f), bodyFont, sp);

            // ---------- Panel credits ----------
            RectTransform box;
            var credits = BuildPanel(canvasRT, "CreditsPanel", "Credits", titleFont, sp, out box);
            Label("Body", box,
                "The Crown & Catacombs\nGroup 5\n\nGame Design  -  (nama)\nProgramming  -  (nama)\nArt  -  (nama)\nAudio  -  (nama)\n\nDibuat dengan Unity 6",
                bodyFontRegular, 38, Bone, new Vector2(0f, 10f), new Vector2(820f, 380f), TextAnchor.MiddleCenter);
            var back = MenuButton(box, "Back", new Vector2(0f, -250f), bodyFont, sp);

            // ---------- Fade ----------
            var fadeRT = Node("Fader", canvasRT, Vector2.zero, Vector2.zero);
            Stretch(fadeRT);
            var fadeImg = fadeRT.gameObject.AddComponent<Image>();
            fadeImg.color = Color.black;
            var fader = fadeRT.gameObject.AddComponent<CanvasGroup>();
            fader.alpha = 1f;
            fadeRT.gameObject.SetActive(false);   // diaktifkan oleh MainMenuController saat Play, supaya Scene view tidak tertutup hitam

            // ---------- EventSystem ----------
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            var inputModule = FindType("UnityEngine.InputSystem.UI.InputSystemUIInputModule");
            if (inputModule != null) es.AddComponent(inputModule);
            else es.AddComponent<StandaloneInputModule>();

            // ---------- Controller ----------
            var ctrlGO = new GameObject("MainMenu");
            var ctrl = ctrlGO.AddComponent<MainMenuController>();
            ctrl.newGameButton = buttons[0];
            ctrl.loadGameButton = buttons[1];
            ctrl.optionsButton = buttons[2];
            ctrl.creditsButton = buttons[3];
            ctrl.quitButton = buttons[4];
            ctrl.optionsPanel = options.gameObject;
            ctrl.optionsBackButton = optBack;
            ctrl.creditsPanel = credits.gameObject;
            ctrl.creditsBackButton = back;
            ctrl.fader = fader;

            string stagePath = FindStage1Scene();
            if (stagePath != null) ctrl.newGameScene = Path.GetFileNameWithoutExtension(stagePath);
            else Debug.LogWarning("Scene Stage1 tidak ditemukan. Isi 'New Game Scene' di komponen MainMenuController secara manual.");

            credits.gameObject.SetActive(false);
            options.gameObject.SetActive(false);
            EditorSceneManager.SaveScene(scene, ScenePath);
            UpdateBuildScenes(stagePath);
            Selection.activeGameObject = ctrlGO;
            Debug.Log("Main menu selesai dibangun: " + ScenePath + (titleFont != null ? " (font judul: " + titleFont.name + ")" : ""));
        }

        // ---------- Elemen ----------

        static void BuildTorch(RectTransform parent, string name, float x, Dictionary<string, Sprite> sp)
        {
            var root = Node(name, parent, new Vector2(x, 0f), new Vector2(64f, 64f));
            var glow = Img("Glow", root, sp["torch_glow"], new Vector2(0f, 140f), new Vector2(384f, 384f));
            glow.raycastTarget = false;
            var flame = Img("Flame", root, sp["flame_0"], new Vector2(0f, 86f), new Vector2(64f, 96f));
            flame.rectTransform.pivot = new Vector2(0.5f, 0f);
            flame.rectTransform.anchoredPosition = new Vector2(0f, 86f);
            flame.raycastTarget = false;
            var f = root.gameObject.AddComponent<TorchFlicker>();
            f.flame = flame;
            f.glow = glow;
            f.frames = new[] { sp["flame_0"], sp["flame_1"], sp["flame_2"] };
        }

        // Layar gelap + kotak batu berbingkai (9-slice) dengan judul di atas.
        static RectTransform BuildPanel(RectTransform parent, string name, string heading, Font titleFont, Dictionary<string, Sprite> sp, out RectTransform box)
        {
            var panel = Node(name, parent, Vector2.zero, Vector2.zero);
            Stretch(panel);
            var dim = panel.gameObject.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.65f);
            var img = Img("Box", panel, sp["panel"], Vector2.zero, new Vector2(960f, 680f));
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1f / S;        // border 12 px -> 48 unit, sama dengan skala pixel art
            box = (RectTransform)img.transform;
            var head = Label("Heading", box, heading, titleFont, 84, Bone, new Vector2(0f, 250f), new Vector2(800f, 110f), TextAnchor.MiddleCenter);
            Ink3(head.gameObject, 4f, 5f);
            return panel;
        }

        static Slider SliderRow(RectTransform parent, string text, float y, Font font, Dictionary<string, Sprite> sp, out Text value)
        {
            Label(text + "_Label", parent, text, font, 40, Bone, new Vector2(-280f, y), new Vector2(300f, 60f), TextAnchor.MiddleLeft);
            var root = Node(text.Replace(" ", "") + "Slider", parent, new Vector2(110f, y), new Vector2(400f, 40f));
            var track = root.gameObject.AddComponent<Image>();
            track.sprite = sp["slider_track"]; track.type = Image.Type.Sliced; track.pixelsPerUnitMultiplier = 1f / S;

            var fillArea = Node("Fill Area", root, Vector2.zero, Vector2.zero);
            Stretch(fillArea);
            var fill = Img("Fill", fillArea, sp["slider_fill"], Vector2.zero, Vector2.zero);
            fill.type = Image.Type.Sliced; fill.pixelsPerUnitMultiplier = 1f / S;
            fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = new Vector2(0f, 1f);
            fill.rectTransform.sizeDelta = Vector2.zero;

            var handleArea = Node("Handle Slide Area", root, Vector2.zero, Vector2.zero);
            Stretch(handleArea);
            handleArea.offsetMin = new Vector2(24f, 0f); handleArea.offsetMax = new Vector2(-24f, 0f);
            var handle = Img("Handle", handleArea, sp["slider_handle"], Vector2.zero, Vector2.zero);
            handle.rectTransform.anchorMin = Vector2.zero; handle.rectTransform.anchorMax = new Vector2(0f, 1f);
            handle.rectTransform.sizeDelta = new Vector2(48f, 32f);    // 48 x (40 + 32) = 12 x 18 px dikali 4

            var sl = root.gameObject.AddComponent<Slider>();
            sl.fillRect = fill.rectTransform;
            sl.handleRect = handle.rectTransform;
            sl.targetGraphic = handle;
            sl.direction = Slider.Direction.LeftToRight;
            sl.minValue = 0f; sl.maxValue = 1f; sl.value = 0.8f;

            value = Label(text + "_Value", parent, "80%", font, 40, Bone, new Vector2(360f, y), new Vector2(120f, 60f), TextAnchor.MiddleRight);
            return sl;
        }

        static Toggle ToggleRow(RectTransform parent, string text, float y, Font font, Dictionary<string, Sprite> sp)
        {
            Label(text + "_Label", parent, text, font, 40, Bone, new Vector2(-280f, y), new Vector2(300f, 60f), TextAnchor.MiddleLeft);
            var bg = Img(text + "Toggle", parent, sp["toggle_box"], new Vector2(-58f, y), new Vector2(64f, 64f));
            var check = Img("Checkmark", (RectTransform)bg.transform, sp["toggle_check"], Vector2.zero, new Vector2(64f, 64f));
            check.raycastTarget = false;
            var t = bg.gameObject.AddComponent<Toggle>();
            t.targetGraphic = bg;
            t.graphic = check;
            t.isOn = true;
            return t;
        }

        static Button MenuButton(RectTransform parent, string text, Vector2 pos, Font font, Dictionary<string, Sprite> sp)
        {
            var img = Img("Button_" + text.Replace(" ", ""), parent, sp["button_normal"], pos, new Vector2(148f * S, 28f * S));
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.SpriteSwap;
            b.spriteState = new SpriteState
            {
                highlightedSprite = sp["button_hover"],
                selectedSprite = sp["button_hover"],
                pressedSprite = sp["button_pressed"],
                disabledSprite = sp["button_disabled"],
            };
            var label = Label("Label", (RectTransform)img.transform, text, font, 52, new Color32(23, 21, 27, 255),
                new Vector2(0f, 4f), new Vector2(148f * S - 120f, 28f * S), TextAnchor.MiddleCenter);
            var fx = img.gameObject.AddComponent<MenuButtonLabel>();
            fx.label = label;
            return b;
        }

        static RectTransform Node(string name, RectTransform parent, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        static Image Img(string name, RectTransform parent, Sprite sprite, Vector2 pos, Vector2 size)
        {
            var rt = Node(name, parent, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            return img;
        }

        static Text Label(string name, RectTransform parent, string text, Font font, int size, Color color, Vector2 pos, Vector2 rect, TextAnchor align)
        {
            var rt = Node(name, parent, pos, rect);
            var t = rt.gameObject.AddComponent<Text>();
            t.text = text;
            t.font = font != null ? font : DefaultFont();
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        // Garis tepi gelap + bayangan, mirip tinta tebal di sketsa.
        static void Ink3(GameObject go, float outline, float shadow)
        {
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = InkSoft;
            sh.effectDistance = new Vector2(shadow * 0.5f, -shadow);
            var o = go.AddComponent<Outline>();
            o.effectColor = Ink;
            o.effectDistance = new Vector2(outline, -outline);
        }

        // ---------- Aset ----------

        static void ImportArt()
        {
            if (!Directory.Exists(ArtDir)) return;
            foreach (var path in Directory.GetFiles(ArtDir, "*.png"))
            {
                var p = path.Replace('\\', '/');
                AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
                var imp = AssetImporter.GetAtPath(p) as TextureImporter;
                if (imp == null) continue;
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spritePixelsPerUnit = 100f;
                imp.filterMode = FilterMode.Point;
                imp.mipmapEnabled = false;
                imp.alphaIsTransparency = true;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.npotScale = TextureImporterNPOTScale.None;
                var n = Path.GetFileNameWithoutExtension(p);
                imp.spriteBorder = n == "panel" ? new Vector4(12, 12, 12, 12)
                                 : (n == "slider_track" || n == "slider_fill") ? new Vector4(4, 4, 4, 4)
                                 : Vector4.zero;
                imp.SaveAndReimport();
            }
        }

        static Dictionary<string, Sprite> LoadSprites()
        {
            string[] names = { "bg", "title_frame", "button_normal", "button_hover", "button_pressed", "button_disabled",
                               "panel", "flame_0", "flame_1", "flame_2", "torch_glow",
                               "slider_track", "slider_fill", "slider_handle", "toggle_box", "toggle_check" };
            var d = new Dictionary<string, Sprite>();
            var missing = new List<string>();
            foreach (var n in names)
            {
                var s = AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/" + n + ".png");
                if (s == null) missing.Add(n + ".png");
                d[n] = s;
            }
            if (missing.Count > 0)
            {
                Debug.LogError("Aset main menu tidak lengkap di " + ArtDir + ": " + string.Join(", ", missing));
                return null;
            }
            return d;
        }

        // ArtDir = folder berisi title_frame.png. Folder induk dari "Art" dianggap folder game,
        // jadi scene disimpan di <game>/Scenes. Font dicari dari lokasi CrimsonText-SemiBold.
        static bool ResolvePaths()
        {
            string art = null;
            foreach (var g in AssetDatabase.FindAssets("title_frame t:Texture2D"))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (p.EndsWith("/title_frame.png")) { art = p.Substring(0, p.LastIndexOf('/')); break; }
            }
            if (art == null)
            {
                Debug.LogError("title_frame.png tidak ditemukan di project. Pastikan folder Art/UI/MainMenu dari zip sudah disalin ke Assets.");
                return false;
            }
            ArtDir = art;

            string root = art;
            while (root.Contains("/") && root.Substring(root.LastIndexOf('/') + 1) != "Art")
                root = root.Substring(0, root.LastIndexOf('/'));
            root = root.EndsWith("/Art") ? root.Substring(0, root.LastIndexOf('/')) : "Assets";

            FontDir = root + "/Fonts";
            foreach (var g in AssetDatabase.FindAssets("CrimsonText-SemiBold"))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (p.EndsWith(".ttf") || p.EndsWith(".otf")) { FontDir = p.Substring(0, p.LastIndexOf('/')); break; }
            }
            ScenePath = root + "/Scenes/MainMenu.unity";
            return true;
        }

        static Font LoadFont(string fileNoExt)
        {
            foreach (var ext in new[] { ".ttf", ".otf" })
            {
                var f = AssetDatabase.LoadAssetAtPath<Font>(FontDir + "/" + fileNoExt + ext);
                if (f != null) return f;
            }
            return null;
        }

        // Font judul: file di Assets/_Game/Fonts yang namanya mengandung "Title" atau nama font blackletter umum.
        // Kalau tidak ada, dipakai Crimson Text Bold.
        static Font FindTitleFont()
        {
            if (Directory.Exists(FontDir))
            {
                var files = Directory.GetFiles(FontDir).Where(f => f.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".otf", StringComparison.OrdinalIgnoreCase));
                foreach (var hint in TitleFontHints)
                    foreach (var f in files)
                        if (Path.GetFileNameWithoutExtension(f).ToLowerInvariant().Contains(hint))
                        {
                            var font = AssetDatabase.LoadAssetAtPath<Font>(f.Replace('\\', '/'));
                            if (font != null) return font;
                        }
            }
            Debug.LogWarning("Font judul (blackletter) belum ada di " + FontDir + ". Sementara dipakai Crimson Text Bold.");
            return LoadFont("CrimsonText-Bold") ?? DefaultFont();
        }

        static Font DefaultFont()
        {
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        static Type FindType(string fullName)
        {
            return TypeCache.GetTypesDerivedFrom<MonoBehaviour>().FirstOrDefault(t => t.FullName == fullName)
                ?? Type.GetType(fullName + ", Unity.InputSystem");
        }

        // ---------- Build Settings ----------

        static string FindStage1Scene()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Scene"))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                var n = Path.GetFileNameWithoutExtension(p);
                if (n == "Stage1" || n == "Stage1_AncientTemple") return p;
            }
            return null;
        }

        // MainMenu di indeks 0, scene lain yang sudah terdaftar tetap ada, Stage1 ditambahkan kalau belum.
        static void UpdateBuildScenes(string stagePath)
        {
            var list = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
            foreach (var s in EditorBuildSettings.scenes)
                if (s.path != ScenePath) list.Add(s);
            if (stagePath != null && !list.Any(s => s.path == stagePath))
                list.Add(new EditorBuildSettingsScene(stagePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
