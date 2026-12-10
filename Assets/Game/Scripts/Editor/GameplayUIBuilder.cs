using System.Collections.Generic;
using System.IO;
using CrownCatacombs.Gameplay;
using CrownCatacombs.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace CrownCatacombs.EditorTools
{
    // Membangun UI gameplay (HUD, hotbar, panel Character Stats / Skills / Inventory) di scene yang sedang terbuka,
    // lalu menyimpannya sebagai prefab Assets/Game/Prefabs/UI/GameplayUI.prefab.
    // Gaya mengikuti main menu: pixel art batu, digambar 4x, ukuran desain 1920x1080.
    public static class GameplayUIBuilder
    {
        const string GameRoot = "Assets/Game";
        const string ArtDir = GameRoot + "/Art/UI/Gameplay";
        const string DataDir = GameRoot + "/Data/UI_Demo";
        const string PrefabDir = GameRoot + "/Prefabs/UI/Resources";       // Resources: supaya bisa dimunculkan otomatis di Stage
        const string PrefabPath = PrefabDir + "/GameplayUI.prefab";
        const string OldPrefabPath = GameRoot + "/Prefabs/UI/GameplayUI.prefab";
        const float S = 4f;                         // skala pixel art
        const string DemoPlayerName = "PlayerData (UI Demo)";

        static readonly Color Bone = new Color32(230, 220, 192, 255);
        static readonly Color DimText = new Color32(168, 156, 134, 255);
        static readonly Color Gold = new Color32(236, 184, 66, 255);
        static readonly Color HpRed = new Color32(196, 48, 44, 255);
        static readonly Color XpGold = new Color32(226, 170, 60, 255);
        static readonly Color Ink = new Color32(13, 11, 16, 255);
        static readonly Color ButtonInk = new Color32(23, 21, 27, 255);
        static readonly Color Line = new Color32(92, 86, 84, 255);

        static Dictionary<string, Sprite> sp;
        static Font bodyFont, titleFont;

        // ===================== Menu =====================

        [MenuItem("Tools/Gameplay UI/Build Gameplay UI (HUD + Panels)")]
        public static void Build()
        {
            if (!Directory.Exists(ArtDir))
            {
                EditorUtility.DisplayDialog("Gameplay UI", "Folder " + ArtDir + " tidak ditemukan.\nSalin dulu isi zip ke folder Assets project.", "OK");
                return;
            }

            var existing = Object.FindAnyObjectByType<UIPanelManager>(FindObjectsInactive.Include);
            if (existing != null)
            {
                if (!EditorUtility.DisplayDialog("Gameplay UI", "Scene ini sudah punya Gameplay UI. Buat ulang?", "Buat ulang", "Batal")) return;
                Undo.DestroyObjectImmediate(existing.gameObject);
            }

            ImportArt();
            LoadAssets();
            var demo = CreateDemoData();
            var oldDemo = GameObject.Find(DemoPlayerName);
            if (oldDemo != null) Undo.DestroyObjectImmediate(oldDemo);   // dibuat ulang dengan data awal terbaru
            EnsurePlayerData(demo);

            var root = BuildCanvas();
            var mgr = root.GetComponent<UIPanelManager>();
            mgr.defaultStartingItems = StartingItems(demo);
            mgr.defaultBasicSkills = new List<SkillData> { demo.slash, demo.dodge, demo.parry };
            mgr.defaultCards = new List<SkillData> { demo.fire };
            mgr.keyItem = demo.key;
            Undo.RegisterCreatedObjectUndo(root, "Build Gameplay UI");

            EnsureFolder(PrefabDir);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(OldPrefabPath) != null) AssetDatabase.DeleteAsset(OldPrefabPath);
            PrefabUtility.SaveAsPrefabAssetAndConnect(root, PrefabPath, InteractionMode.AutomatedAction);
            EditorSceneManager.MarkSceneDirty(root.scene);
            Selection.activeGameObject = root;
            Debug.Log("Gameplay UI selesai dibangun dan disimpan ke " + PrefabPath +
                      ". UI ini juga otomatis muncul di setiap scene Stage. Tekan Play lalu coba tombol C, I, K, 1, 2, 3, Q, dan Esc.");
        }

        [MenuItem("Tools/Gameplay UI/Add Player Data to Selected Object")]
        public static void AddPlayerDataToSelected()
        {
            var go = Selection.activeGameObject;
            if (go == null)
            {
                EditorUtility.DisplayDialog("Gameplay UI", "Pilih dulu objek Player (di Hierarchy atau prefab-nya).", "OK");
                return;
            }
            ImportArt();
            LoadAssets();
            AddPlayerData(go, CreateDemoData());
            EditorUtility.SetDirty(go);
            Debug.Log("CharacterStats, Inventory, dan SkillBook dipasang di " + go.name + ".");
        }

        // ===================== Aset =====================

        static void ImportArt()
        {
            foreach (var path in Directory.GetFiles(ArtDir, "*.png"))
            {
                var p = path.Replace('\\', '/');
                var imp = AssetImporter.GetAtPath(p) as TextureImporter;
                if (imp == null) { AssetDatabase.ImportAsset(p); imp = AssetImporter.GetAtPath(p) as TextureImporter; }
                if (imp == null) continue;
                var n = Path.GetFileNameWithoutExtension(p);
                var border = n == "gp_panel" ? 12f
                           : n.StartsWith("gp_slot") || n.StartsWith("gp_button") ? 4f
                           : n == "gp_bar_bg" || n == "gp_badge" ? 3f : 0f;
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spritePixelsPerUnit = 100f;
                imp.filterMode = FilterMode.Point;
                imp.mipmapEnabled = false;
                imp.alphaIsTransparency = true;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.spriteBorder = new Vector4(border, border, border, border);
                imp.SaveAndReimport();
            }
        }

        static void LoadAssets()
        {
            sp = new Dictionary<string, Sprite>();
            foreach (var path in Directory.GetFiles(ArtDir, "*.png"))
            {
                var p = path.Replace('\\', '/');
                sp[Path.GetFileNameWithoutExtension(p)] = AssetDatabase.LoadAssetAtPath<Sprite>(p);
            }
            bodyFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            titleFont = null;
            foreach (var hint in new[] { "UnifrakturCook", "Unifraktur", "title" })
            {
                foreach (var g in AssetDatabase.FindAssets(hint + " t:Font"))
                {
                    titleFont = AssetDatabase.LoadAssetAtPath<Font>(AssetDatabase.GUIDToAssetPath(g));
                    if (titleFont != null) break;
                }
                if (titleFont != null) break;
            }
            if (titleFont == null) titleFont = bodyFont;
        }

        static Sprite Sp(string n) { return sp != null && sp.TryGetValue(n, out var s) ? s : null; }

        class Demo
        {
            public ItemData sword, shield, fireCard, lightningCard, potion, key;
            public SkillData slash, dodge, parry, fire, lightning, heal;
        }

        static Demo CreateDemoData()
        {
            EnsureFolder(DataDir + "/Items");
            EnsureFolder(DataDir + "/Skills");
            var d = new Demo();
            d.sword = Item("Item_IronSword", "Iron Sword", "Starter weapon. Main attack with left mouse click.", "icon_sword", ItemCategory.Weapon, false, 0);
            d.shield = Item("Item_WoodenShield", "Wooden Shield", "Blocks part of the damage when you parry (RMB).", "icon_wood_shield", ItemCategory.Weapon, false, 0);
            d.fireCard = Item("Item_FireBurstCard", "Fire Burst Card", "A card that burns enemies around you.", "icon_fire", ItemCategory.Card, false, 0);
            d.lightningCard = Item("Item_LightningCard", "Lightning Strike Card", "A card that calls lightning on the nearest enemy.", "icon_lightning", ItemCategory.Card, false, 0);
            d.potion = Item("Item_HealthPotion", "Health Potion", "Restores 30 HP. Click Use to drink it.", "icon_potion", ItemCategory.Item, true, 30);
            d.key = Item("Item_DungeonKey", "Dungeon Key", "Opens the exit door of this stage.", "icon_key", ItemCategory.Item, false, 0);

            d.slash = Skill("Skill_Slash", "Slash", "Basic sword attack.", "icon_sword", SkillKind.Basic, "LMB", 0f);
            d.dodge = Skill("Skill_Dodge", "Dodge", "Quick dash that avoids damage.", "icon_dodge", SkillKind.Basic, "Space", 0f);
            d.parry = Skill("Skill_Parry", "Parry", "Block an attack at the right moment.", "icon_parry", SkillKind.Basic, "RMB", 0f);
            d.fire = Skill("Card_FireBurst", "Fire Burst", "Deals fire damage to enemies around you.", "icon_fire", SkillKind.Card, "", 4f);
            d.lightning = Skill("Card_LightningStrike", "Lightning Strike", "Strikes the nearest enemy with lightning.", "icon_lightning", SkillKind.Card, "", 6f);
            d.heal = Skill("Card_SelfHeal", "Self Heal", "Restores a little HP.", "icon_heal", SkillKind.Card, "", 10f);
            AssetDatabase.SaveAssets();
            return d;
        }

        static ItemData Item(string file, string name, string desc, string icon, ItemCategory cat, bool stack, int heal)
        {
            string path = DataDir + "/Items/" + file + ".asset";
            var a = AssetDatabase.LoadAssetAtPath<ItemData>(path);
            if (a != null) return a;                     // sudah ada: jangan timpa hasil edit tim
            a = ScriptableObject.CreateInstance<ItemData>();
            a.displayName = name; a.description = desc; a.icon = Sp(icon); a.category = cat;
            a.stackable = stack; a.maxStack = stack ? 10 : 1; a.healAmount = heal;
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        static SkillData Skill(string file, string name, string desc, string icon, SkillKind kind, string key, float cd)
        {
            string path = DataDir + "/Skills/" + file + ".asset";
            var a = AssetDatabase.LoadAssetAtPath<SkillData>(path);
            if (a != null) return a;
            a = ScriptableObject.CreateInstance<SkillData>();
            a.displayName = name; a.description = desc; a.icon = Sp(icon); a.kind = kind; a.keyLabel = key; a.cooldown = cd;
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        // Pemain di scene: pakai yang sudah punya CharacterStats, lalu objek bertag Player, terakhir buat objek demo.
        static void EnsurePlayerData(Demo d)
        {
            var stats = Object.FindAnyObjectByType<CharacterStats>();
            GameObject host = stats != null ? stats.gameObject : null;
            if (host == null)
            {
                try { host = GameObject.FindGameObjectWithTag("Player"); } catch { host = null; }
            }
            if (host == null)
            {
                host = new GameObject(DemoPlayerName);
                Undo.RegisterCreatedObjectUndo(host, "Player data");
            }
            AddPlayerData(host, d);
        }

        static void AddPlayerData(GameObject host, Demo d)
        {
            if (host.GetComponent<CharacterStats>() == null) Undo.AddComponent<CharacterStats>(host);

            if (host.GetComponent<Inventory>() == null)
            {
                var inv = Undo.AddComponent<Inventory>(host);
                inv.startingItems = StartingItems(d);
            }

            if (host.GetComponent<SkillBook>() == null)
            {
                var sb = Undo.AddComponent<SkillBook>(host);
                sb.basicSkills = new List<SkillData> { d.slash, d.dodge, d.parry };
                sb.ownedCards = new List<SkillData> { d.fire };          // kartu lain didapat dari musuh
                sb.equippedCards = new[] { d.fire, null, null, null };
            }
        }

        static List<InventorySlot> StartingItems(Demo d)
        {
            return new List<InventorySlot>
            {
                // Awal game: senjata awal, kartu awal (start card), dan potion yang langka.
                new InventorySlot(d.sword, 1),
                new InventorySlot(d.fireCard, 1),
                new InventorySlot(d.potion, 2),
            };
        }

        // ===================== Canvas =====================

        static GameObject BuildCanvas()
        {
            var root = new GameObject("GameplayUI", typeof(RectTransform));
            root.layer = LayerMask.NameToLayer("UI");
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            root.AddComponent<GraphicRaycaster>();
            var rootRT = (RectTransform)root.transform;
            var manager = root.AddComponent<UIPanelManager>();

            BuildHUD(rootRT, manager);

            var panels = Node("Panels", rootRT);
            Stretch(panels);
            var dim = Node("Dim", panels);
            Stretch(dim);
            dim.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);
            manager.dimBackground = dim.gameObject;

            manager.statsPanel = BuildStatsPanel(panels);
            manager.skillsPanel = BuildSkillsPanel(panels);
            manager.inventoryPanel = BuildInventoryPanel(panels);
            dim.gameObject.SetActive(false);

            // Sembunyikan panel di mode edit supaya tidak bertumpuk. Untuk mengedit tampilannya,
            // ubah Alpha di komponen CanvasGroup panel itu menjadi 1 (kembalikan ke 0 setelah selesai).
            foreach (var g in panels.GetComponentsInChildren<CanvasGroup>(true))
            {
                g.alpha = 0f; g.interactable = false; g.blocksRaycasts = false;
            }
            return root;
        }

        // ---------- HUD ----------

        static void BuildHUD(RectTransform root, UIPanelManager manager)
        {
            var hud = Node("HUD", root);
            Stretch(hud);
            var hc = hud.gameObject.AddComponent<HUDController>();
            hc.manager = manager;

            // Kiri atas: potret + nama + HP
            var info = Place(Node("PlayerInfo", hud), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -32f), new Vector2(640f, 100f));
            var portrait = Place(Node("Portrait", info), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(96f, 96f));
            Img(portrait, Sp("gp_portrait"), 0f);
            hc.portraitLetter = Txt(portrait, "Letter", "A", titleFont, 52, Gold, TextAnchor.MiddleCenter);
            Stretch(hc.portraitLetter.rectTransform);
            hc.portraitLetter.rectTransform.offsetMin = new Vector2(0f, 4f);

            hc.nameHpText = Txt(info, "NameHP", "Prince Alaric  |  HP 100/100", bodyFont, 30, Bone, TextAnchor.MiddleLeft);
            Place(hc.nameHpText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(114f, -6f), new Vector2(520f, 40f));
            Ink3(hc.nameHpText.gameObject);
            hc.hpBar = Bar(info, "HPBar", HpRed);
            Place((RectTransform)hc.hpBar.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(114f, -52f), new Vector2(440f, 32f));
            hc.hpBar.SetValue(1f);

            // Kanan: tombol bulat
            var side = Place(Node("SideButtons", hud), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-36f, -150f), new Vector2(140f, 420f));
            var vlg = side.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 18f; vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = false; vlg.childControlHeight = false;
            vlg.childForceExpandWidth = false; vlg.childForceExpandHeight = false;
            hc.statsButton = RoundButton(side, "StatsButton", "icon_person", "C");
            hc.inventoryButton = RoundButton(side, "InventoryButton", "icon_chest", "I");
            hc.skillsButton = RoundButton(side, "SkillsButton", "icon_lightning", "K");
            var esc = Node("EscHint", side);
            esc.sizeDelta = new Vector2(140f, 40f);
            Img(esc, Sp("gp_badge"), 1f / S);
            var escT = Txt(esc, "Text", "Esc : Menu", bodyFont, 20, Bone, TextAnchor.MiddleCenter);
            Stretch(escT.rectTransform);

            // Bawah tengah: hotbar kartu
            const float cell = 96f, gap = 14f, pad = 22f;
            var hotbar = Place(Node("Hotbar", hud), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f),
                               new Vector2(cell * 4 + gap * 3 + pad * 2, cell + pad * 2));
            Img(hotbar, Sp("gp_panel"), 1f / (S * 0.5f));
            var hlg = hotbar.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset((int)pad, (int)pad, (int)pad, (int)pad);
            hlg.spacing = gap; hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false; hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = false;
            var hb = hotbar.gameObject.AddComponent<HotbarUI>();
            hb.manager = manager;
            hb.slots = new UISlot[SkillBook.CardSlotCount];
            for (int i = 0; i < hb.slots.Length; i++)
            {
                hb.slots[i] = Slot(hotbar, "Card_" + SkillBook.CardSlotKeys[i], cell, false, 64f, 36f);
                hb.slots[i].SetEmpty(SkillBook.CardSlotKeys[i]);
            }
        }

        static Button RoundButton(RectTransform parent, string name, string icon, string key)
        {
            var rt = Node(name, parent);
            rt.sizeDelta = new Vector2(88f, 88f);
            var img = Img(rt, Sp("gp_round"), 0f);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.SpriteSwap;
            b.spriteState = new SpriteState { highlightedSprite = Sp("gp_round_hover"), pressedSprite = Sp("gp_round_pressed") };
            var ic = Place(Node("Icon", rt), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(48f, 48f));
            Img(ic, Sp(icon), 0f).raycastTarget = false;
            var badge = Place(Node("Key", rt), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(6f, -4f), new Vector2(34f, 30f));
            Img(badge, Sp("gp_badge"), 1f / S).raycastTarget = false;
            var t = Txt(badge, "Text", key, bodyFont, 18, Bone, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(t.rectTransform);
            return b;
        }

        // ---------- Panel Character Stats ----------

        static CharacterStatsPanel BuildStatsPanel(RectTransform parent)
        {
            Button close;
            var rt = PanelFrame(parent, "CharacterStatsPanel", "Character Stats", 760f, out close);
            var p = rt.gameObject.AddComponent<CharacterStatsPanel>();
            p.closeButton = close;

            BarRow(rt, "LevelRow", "Level 1", XpGold, "0/100", out p.levelLabel, out p.levelBar, out p.levelValue);
            Text unused;
            BarRow(rt, "HealthRow", "Health", HpRed, "100/100", out unused, out p.healthBar, out p.healthValue);
            Divider(rt);

            var defs = new[]
            {
                (StatType.Strength, "Strength", "Weapon attack power", "icon_sword", 5),
                (StatType.Agility, "Agility", "Move speed and dodge", "icon_dodge", 5),
                (StatType.Defense, "Defense", "Reduces enemy damage", "icon_parry", 5),
                (StatType.Vitality, "Vitality", "Maximum HP", "icon_heart", 5),
            };
            p.rows = new CharacterStatsPanel.StatRow[defs.Length];
            for (int i = 0; i < defs.Length; i++)
            {
                var d = defs[i];
                var row = Node(d.Item2 + "Row", rt);
                LE(row, -1f, 92f);
                Img(row, Sp("gp_slot"), 1f / S);
                var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                h.padding = new RectOffset(14, 14, 12, 12); h.spacing = 16f; h.childAlignment = TextAnchor.MiddleLeft;
                h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = false;

                var iconBox = Node("IconBox", row);
                LE(iconBox, 68f, 68f);
                Img(iconBox, Sp("gp_slot"), 1f / S);
                var ic = Place(Node("Icon", iconBox), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(48f, 48f));
                Img(ic, Sp(d.Item4), 0f).raycastTarget = false;

                var col = Node("Text", row);
                LE(col, -1f, 68f, 1f);
                var v = col.gameObject.AddComponent<VerticalLayoutGroup>();
                v.childAlignment = TextAnchor.MiddleLeft; v.spacing = 0f;
                v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
                var title = Txt(col, "Name", d.Item2.ToUpperInvariant(), bodyFont, 26, Bone, TextAnchor.MiddleLeft, FontStyle.Bold);
                LE(title, -1f, 34f);
                var desc = Txt(col, "Description", d.Item3, bodyFont, 20, DimText, TextAnchor.MiddleLeft);
                LE(desc, -1f, 26f);

                var valBox = Node("Value", row);
                LE(valBox, 76f, 52f);
                Img(valBox, Sp("gp_slot"), 1f / S);
                var val = Txt(valBox, "Text", d.Item5.ToString(), bodyFont, 26, Bone, TextAnchor.MiddleCenter, FontStyle.Bold);
                Stretch(val.rectTransform);

                var minus = StoneButton(row, "Minus", "-", new Vector2(52f, 52f), 30);
                LE(minus, 52f, 52f);
                var plus = StoneButton(row, "Plus", "+", new Vector2(52f, 52f), 30);
                LE(plus, 52f, 52f);

                p.rows[i] = new CharacterStatsPanel.StatRow { stat = d.Item1, valueText = val, minusButton = minus, plusButton = plus };
            }

            var footer = Node("Footer", rt);
            LE(footer, -1f, 56f);
            p.pointsText = Txt(footer, "PointsLeft", "Points Left: 0", bodyFont, 26, Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            Place(p.pointsText.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(360f, 44f));
            p.applyButton = StoneButton(footer, "ApplyButton", "Apply", new Vector2(180f, 56f), 26);
            Place((RectTransform)p.applyButton.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(180f, 56f));
            return p;
        }

        static void BarRow(RectTransform parent, string name, string label, Color color, string value, out Text labelText, out UIBar bar, out Text valueText)
        {
            var row = Node(name, parent);
            LE(row, -1f, 36f);
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 16f; h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            labelText = Txt(row, "Label", label, bodyFont, 26, Bone, TextAnchor.MiddleLeft, FontStyle.Bold);
            LE(labelText, 150f, 36f);
            bar = Bar(row, "Bar", color);
            LE(bar, -1f, 30f, 1f);
            valueText = Txt(row, "Value", value, bodyFont, 24, Bone, TextAnchor.MiddleRight);
            LE(valueText, 130f, 36f);
        }

        // ---------- Panel Skills ----------

        static SkillsPanel BuildSkillsPanel(RectTransform parent)
        {
            Button close;
            var rt = PanelFrame(parent, "SkillsPanel", "Skills", 760f, out close);
            var p = rt.gameObject.AddComponent<SkillsPanel>();
            p.closeButton = close;
            p.tabNormalSprite = Sp("gp_button");
            p.tabActiveSprite = Sp("gp_button_active");
            p.lockedIcon = Sp("icon_lock");
            p.tabs = TabsRow(rt, new[] { "Skills", "Active Cards" }, 210f);
            Divider(rt);

            var page1 = Node("SkillsPage", rt);
            MakeGrid(page1, 128f, 24f, 3);
            p.skillsPage = page1.gameObject;
            p.skillsGrid = page1;

            var page2 = Node("CardsPage", rt);
            var v = page2.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 12f; v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            LE(Txt(page2, "ActiveLabel", "Active cards  (keys 1, 2, 3, Q)", bodyFont, 22, DimText, TextAnchor.MiddleLeft), -1f, 30f);
            var eq = Node("EquippedGrid", page2);
            MakeGrid(eq, 128f, 20f, 4);
            p.equippedGrid = eq;
            LE(Txt(page2, "OwnedLabel", "Owned cards  (click to equip or remove)", bodyFont, 22, DimText, TextAnchor.MiddleLeft), -1f, 30f);
            var owned = Node("OwnedGrid", page2);
            MakeGrid(owned, 128f, 24f, 4);
            p.ownedGrid = owned;
            p.cardsPage = page2.gameObject;

            p.slotTemplate = Slot(page1, "SlotTemplate", 128f, true, 64f, 66f);
            p.slotTemplate.gameObject.SetActive(false);

            p.detailText = Txt(rt, "Detail", "Click a skill to see its details.", bodyFont, 21, Bone, TextAnchor.UpperLeft);
            p.detailText.horizontalOverflow = HorizontalWrapMode.Wrap;
            LE(p.detailText, -1f, 60f);
            Divider(rt);

            var footer = Node("Footer", rt);
            LE(footer, -1f, 34f);
            var left = Txt(footer, "Hint", "Unlock new skills in each stage", bodyFont, 20, DimText, TextAnchor.MiddleLeft);
            Stretch(left.rectTransform);
            p.slotsUsedText = Txt(footer, "SlotsUsed", "Card slots used: 1/4", bodyFont, 20, Gold, TextAnchor.MiddleRight, FontStyle.Bold);
            Stretch(p.slotsUsedText.rectTransform);

            page2.gameObject.SetActive(false);
            return p;
        }

        // ---------- Panel Inventory ----------

        static InventoryPanel BuildInventoryPanel(RectTransform parent)
        {
            Button close;
            var rt = PanelFrame(parent, "InventoryPanel", "Inventory", 760f, out close);
            var p = rt.gameObject.AddComponent<InventoryPanel>();
            p.closeButton = close;
            p.tabNormalSprite = Sp("gp_button");
            p.tabActiveSprite = Sp("gp_button_active");
            p.tabs = TabsRow(rt, new[] { "All", "Weapons", "Cards", "Items" }, 150f);
            Divider(rt);

            var grid = Node("Grid", rt);
            MakeGrid(grid, 72f, 8f, 8);
            p.grid = grid;
            p.slotTemplate = Slot(grid, "SlotTemplate", 72f, false, 48f, 36f);
            p.slotTemplate.gameObject.SetActive(false);

            var detail = Node("Detail", rt);
            LE(detail, -1f, 112f);
            Img(detail, Sp("gp_slot"), 1f / S);
            var iconBox = Place(Node("IconBox", detail), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(80f, 80f));
            Img(iconBox, Sp("gp_slot"), 1f / S);
            var ic = Place(Node("Icon", iconBox), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(48f, 48f));
            p.detailIcon = Img(ic, Sp("icon_sword"), 0f);
            p.detailIcon.raycastTarget = false;
            p.detailName = Txt(detail, "Name", "Iron Sword", bodyFont, 26, Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            Place(p.detailName.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(116f, -16f), new Vector2(360f, 34f));
            p.detailDescription = Txt(detail, "Description", "Starter weapon. Main attack with left mouse click.", bodyFont, 20, Bone, TextAnchor.UpperLeft);
            p.detailDescription.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(p.detailDescription.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(116f, -52f), new Vector2(360f, 50f));
            p.useButton = StoneButton(detail, "UseButton", "Use", new Vector2(130f, 52f), 24);
            Place((RectTransform)p.useButton.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(130f, 52f));

            var footer = Node("Footer", rt);
            LE(footer, -1f, 40f);
            var coin = Place(Node("Coin", footer), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(32f, 32f));
            Img(coin, Sp("icon_coin"), 0f).raycastTarget = false;
            p.goldText = Txt(footer, "Gold", "0 Gold", bodyFont, 24, Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            Place(p.goldText.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(44f, 0f), new Vector2(300f, 36f));
            p.slotsText = Txt(footer, "Slots", "3/40 Slots", bodyFont, 22, Bone, TextAnchor.MiddleRight);
            Place(p.slotsText.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(240f, 36f));
            return p;
        }

        // ===================== Bagian umum =====================

        static RectTransform PanelFrame(RectTransform parent, string name, string title, float width, out Button close)
        {
            var rt = Place(Node(name, parent), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(width, 600f));
            Img(rt, Sp("gp_panel"), 1f / S);
            rt.gameObject.AddComponent<CanvasGroup>();
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(56, 56, 40, 52);
            v.spacing = 14f; v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            var fit = rt.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var header = Node("Header", rt);
            LE(header, -1f, 64f);
            var t = Txt(header, "Title", title, titleFont, 56, Bone, TextAnchor.MiddleCenter);
            Stretch(t.rectTransform);
            Ink3(t.gameObject);
            close = StoneButton(header, "CloseButton", "X", new Vector2(52f, 52f), 26);
            Place((RectTransform)close.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(12f, 0f), new Vector2(52f, 52f));
            Divider(rt);
            return rt;
        }

        static Button[] TabsRow(RectTransform parent, string[] labels, float width)
        {
            var row = Node("Tabs", parent);
            LE(row, -1f, 50f);
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 10f; h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            var tabs = new Button[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                tabs[i] = StoneButton(row, "Tab_" + labels[i].Replace(" ", ""), labels[i], new Vector2(width, 50f), 22);
                LE(tabs[i], width, 50f);
                if (i == 0) tabs[i].image.sprite = Sp("gp_button_active");
            }
            return tabs;
        }

        static void MakeGrid(RectTransform rt, float cell, float gap, int columns)
        {
            var g = rt.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(cell, cell);
            g.spacing = new Vector2(gap, gap);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = columns;
            g.childAlignment = TextAnchor.UpperCenter;
        }

        static void Divider(RectTransform parent)
        {
            var d = Node("Divider", parent);
            LE(d, -1f, 4f);
            var img = d.gameObject.AddComponent<Image>();
            img.color = Line;
            img.raycastTarget = false;
        }

        static Button StoneButton(RectTransform parent, string name, string label, Vector2 size, int fontSize)
        {
            var rt = Node(name, parent);
            rt.sizeDelta = size;
            var img = Img(rt, Sp("gp_button"), 1f / S);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.SpriteSwap;
            b.spriteState = new SpriteState
            {
                highlightedSprite = Sp("gp_button_hover"),
                pressedSprite = Sp("gp_button_pressed"),
                disabledSprite = Sp("gp_button_disabled"),
            };
            var t = Txt(rt, "Label", label, bodyFont, fontSize, ButtonInk, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(t.rectTransform);
            t.rectTransform.offsetMin = new Vector2(6f, 2f);
            t.rectTransform.offsetMax = new Vector2(-6f, 0f);
            return b;
        }

        // Kotak ikon serbaguna. withName = ada nama di bawah ikon (dipakai panel Skills).
        static UISlot Slot(RectTransform parent, string name, float size, bool withName, float iconSize, float badgeWidth)
        {
            var rt = Node(name, parent);
            rt.sizeDelta = new Vector2(size, size);
            var bg = Img(rt, Sp("gp_slot"), 1f / S);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            var cb = b.colors;
            cb.normalColor = new Color(0.88f, 0.88f, 0.88f, 1f);
            cb.highlightedColor = Color.white;
            cb.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
            cb.selectedColor = cb.normalColor;
            cb.disabledColor = new Color(0.5f, 0.5f, 0.5f, 1f);
            b.colors = cb;

            var slot = rt.gameObject.AddComponent<UISlot>();
            slot.background = bg;
            slot.button = b;
            slot.normalSprite = Sp("gp_slot");
            slot.selectedSprite = Sp("gp_slot_selected");
            slot.lockedSprite = Sp("gp_slot_locked");

            var ic = Node("Icon", rt);
            if (withName) Place(ic, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -size * 0.16f), new Vector2(iconSize, iconSize));
            else Place(ic, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(iconSize, iconSize));
            slot.icon = Img(ic, null, 0f);
            slot.icon.preserveAspect = true;
            slot.icon.raycastTarget = false;
            slot.icon.enabled = false;

            if (withName)
            {
                slot.nameText = Txt(rt, "Name", "", bodyFont, 18, Bone, TextAnchor.MiddleCenter);
                slot.nameText.horizontalOverflow = HorizontalWrapMode.Wrap;
                slot.nameText.resizeTextForBestFit = true;
                slot.nameText.resizeTextMinSize = 12;
                slot.nameText.resizeTextMaxSize = 18;
                Place(slot.nameText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(size - 20f, 30f));
            }

            slot.countText = Txt(rt, "Count", "", bodyFont, Mathf.RoundToInt(size * 0.26f), Bone, TextAnchor.LowerRight, FontStyle.Bold);
            Place(slot.countText.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-8f, 6f), new Vector2(size, 30f));
            Ink3(slot.countText.gameObject);

            var cd = Node("Cooldown", rt);
            Stretch(cd);
            cd.offsetMin = new Vector2(12f, 12f); cd.offsetMax = new Vector2(-12f, -12f);
            var fill = Node("Fill", cd);
            var fi = fill.gameObject.AddComponent<Image>();
            fi.color = new Color(0f, 0f, 0f, 0.65f);
            fi.raycastTarget = false;
            slot.cooldown = cd.gameObject.AddComponent<UIBar>();
            slot.cooldown.fill = fill;
            slot.cooldown.vertical = true;
            cd.gameObject.SetActive(false);

            var badge = Place(Node("KeyBadge", rt), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(-8f, 8f), new Vector2(badgeWidth, 30f));
            Img(badge, Sp("gp_badge"), 1f / S).raycastTarget = false;
            slot.keyText = Txt(badge, "Text", "", bodyFont, 17, Bone, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(slot.keyText.rectTransform);
            slot.keyBadge = badge.gameObject;
            badge.gameObject.SetActive(false);
            return slot;
        }

        static UIBar Bar(RectTransform parent, string name, Color color)
        {
            var rt = Node(name, parent);
            Img(rt, Sp("gp_bar_bg"), 1f / (S * 0.5f)).raycastTarget = false;
            var area = Node("FillArea", rt);
            Stretch(area);
            area.offsetMin = new Vector2(6f, 6f); area.offsetMax = new Vector2(-6f, -6f);
            var fill = Node("Fill", area);
            var fi = Img(fill, Sp("gp_bar_fill"), 0f);
            fi.color = color;
            fi.raycastTarget = false;
            var bar = rt.gameObject.AddComponent<UIBar>();
            bar.fill = fill;
            bar.SetValue(0.7f);
            return bar;
        }

        // ---------- Helper kecil ----------

        static RectTransform Node(string name, RectTransform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        // slicedMultiplier > 0 = gambar 9-slice dengan skala pixel art; 0 = gambar biasa.
        static Image Img(RectTransform rt, Sprite s, float slicedMultiplier)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = s;
            if (slicedMultiplier > 0f && s != null)
            {
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = slicedMultiplier;
            }
            return img;
        }

        static Text Txt(RectTransform parent, string name, string text, Font font, int size, Color color, TextAnchor align, FontStyle style = FontStyle.Normal)
        {
            var rt = Node(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font != null ? font : bodyFont;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static LayoutElement LE(Component c, float w, float h, float flexW = -1f)
        {
            var le = c.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            if (w >= 0f) { le.preferredWidth = w; le.minWidth = w; }
            if (h >= 0f) { le.preferredHeight = h; le.minHeight = h; }
            if (flexW >= 0f) le.flexibleWidth = flexW;
            return le;
        }

        // Garis tepi gelap + bayangan, sama dengan judul main menu.
        static void Ink3(GameObject go)
        {
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(Ink.r, Ink.g, Ink.b, 0.8f);
            sh.effectDistance = new Vector2(2f, -3f);
            var o = go.AddComponent<Outline>();
            o.effectColor = Ink;
            o.effectDistance = new Vector2(2f, -2f);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = path.Substring(0, path.LastIndexOf('/'));
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(path.LastIndexOf('/') + 1));
        }
    }
}
