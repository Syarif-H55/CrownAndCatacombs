using System.Collections.Generic;
using System.IO;
using CrownCatacombs.Cards;
using CrownCatacombs.Gameplay;
using UnityEditor;
using UnityEngine;

namespace CrownCatacombs.EditorTools
{
    // Tools > Cards > Build Card Data
    // Membuat 12 kartu skill + 12 kartu pasif (SkillData) dan CardDatabase di folder Resources.
    // Aman dijalankan berulang: aset yang sudah ada diperbarui, bukan diduplikasi.
    public static class CardDataBuilder
    {
        static readonly string[] Families = { "bara", "darah", "bayangan", "mahkota" };

        struct Def
        {
            public string id, name, text; public CardElement el; public bool passive; public float cooldown; public float[] values;
            public Def(string id, string name, CardElement el, float cooldown, string text)
            { this.id = id; this.name = name; this.el = el; this.cooldown = cooldown; this.text = text; passive = false; values = new float[0]; }
            public Def(string id, string name, CardElement el, string text, float a, float b, float c)
            { this.id = id; this.name = name; this.el = el; this.text = text; passive = true; cooldown = 0f; values = new[] { a, b, c }; }
        }

        static readonly Def[] Actives =
        {
            new Def("ember_shot", "Ember Shot", CardElement.Bara, 4f, "Hurl a fireball at the cursor: 30 damage and Burn for 3s."),
            new Def("ring_of_flame", "Ring of Flame", CardElement.Bara, 10f, "Flames circle you for 4s and Burn nearby foes. Foes already Burning take +20."),
            new Def("inferno_pact", "Inferno Pact", CardElement.Bara, 20f, "8s: +40% attack and your hits Burn. You burn 2 HP/s."),
            new Def("blood_tithe", "Blood Tithe", CardElement.Darah, 12f, "Pay 10 HP. Your next 5 hits heal 50% of their damage."),
            new Def("leech_mark", "Leech Mark", CardElement.Darah, 8f, "Mark the nearest foe. When it dies, heal 15 HP (30 if Burning)."),
            new Def("crimson_surge", "Crimson Surge", CardElement.Darah, 20f, "Lose 15% HP. +60% attack for 6s (+100% below 50% HP)."),
            new Def("shadow_step", "Shadow Step", CardElement.Bayangan, 5f, "Blink 2 tiles toward the cursor, through foes. Leave a decoy for 2s."),
            new Def("veil_of_dusk", "Veil of Dusk", CardElement.Bayangan, 14f, "Invisible for 3s. Your next hit deals x2 and Curses."),
            new Def("curse_of_azathoth", "Curse of Azathoth", CardElement.Bayangan, 22f, "Curse all foes for 8s (+30% damage taken). Foes move 30% faster."),
            new Def("royal_aegis", "Royal Aegis", CardElement.Mahkota, 10f, "A shield blocks 40 damage for 6s."),
            new Def("valerian_banner", "Valerian Banner", CardElement.Mahkota, 18f, "8s: kills heal 8 HP. +30% attack while above 70% HP."),
            new Def("oath_of_the_crown", "Oath of the Crown", CardElement.Mahkota, 999f, "For 60s, a killing blow leaves you at 30% HP. Max HP -15 this stage."),
        };

        static readonly Def[] Passives =
        {
            new Def("ember_heart", "Ember Heart", CardElement.Bara, "Hits have a {0}% chance to Burn foes for 3s.", 15, 25, 35),
            new Def("kindled_blade", "Kindled Blade", CardElement.Bara, "+{0}% damage against Burning foes.", 15, 25, 40),
            new Def("phoenix_ash", "Phoenix Ash", CardElement.Bara, "Once per stage below 30% HP: heal {0} HP and burst into flame.", 20, 30, 45),
            new Def("vampiric_edge", "Vampiric Edge", CardElement.Darah, "Each hit heals {0} HP.", 1, 2, 3),
            new Def("bloodlust", "Bloodlust", CardElement.Darah, "+{0}% damage while below 50% HP.", 15, 25, 40),
            new Def("iron_veins", "Iron Veins", CardElement.Darah, "+{0} max HP.", 15, 25, 40),
            new Def("fleet_step", "Fleet Step", CardElement.Bayangan, "Dodge recharge time -{0}%.", 15, 25, 40),
            new Def("umbral_echo", "Umbral Echo", CardElement.Bayangan, "First slash after a dodge deals +{0}% and Curses.", 25, 45, 70),
            new Def("phantom_guard", "Phantom Guard", CardElement.Bayangan, "Parry window +{0}s. Parried foes stay stunned longer.", 0.05f, 0.08f, 0.12f),
            new Def("royal_ward", "Royal Ward", CardElement.Mahkota, "Take {0}% less damage.", 8, 14, 20),
            new Def("kingsguard", "Kingsguard", CardElement.Mahkota, "Start each stage with a {0} HP shield.", 20, 35, 50),
            new Def("crowns_grace", "Crown's Grace", CardElement.Mahkota, "Each kill heals {0} HP.", 2, 4, 6),
        };

        [MenuItem("Tools/Cards/Build Card Data")]
        public static void Build()
        {
            string gameRoot = AssetDatabase.IsValidFolder("Assets/Game") ? "Assets/Game" : "Assets/_Game";
            string dataDir = gameRoot + "/Data/Cards";
            EnsureFolder(dataDir + "/Active");
            EnsureFolder(dataDir + "/Passive");
            EnsureFolder(dataDir + "/Resources");

            int missingArt = 0;
            var db = LoadOrCreate<CardDatabase>(dataDir + "/Resources/CardDatabase.asset");
            db.actives.Clear();
            db.passives.Clear();

            foreach (var d in Actives)
            {
                var sd = MakeCard(dataDir + "/Active/" + d.name.Replace("'", "") + ".asset", d);
                // face_<id>.png = kartu lengkap dengan teks piksel (Art/Cards/Faces). card_<id>.png = tanpa teks (cadangan).
                var face = FindSprite("face_" + d.id);
                sd.faceHasText = face != null;
                sd.cardArt = face != null ? face : FindSprite("card_" + d.id);
                sd.icon = FindSprite("art_" + d.id);
                if (sd.cardArt == null || sd.icon == null) missingArt++;
                EditorUtility.SetDirty(sd);
                db.actives.Add(sd);
            }
            foreach (var d in Passives)
            {
                var sd = MakeCard(dataDir + "/Passive/" + d.name.Replace("'", "") + ".asset", d);
                // Kartu pasif: face_<id>_1/2/3.png untuk tingkat I, II, III. Ilustrasi (art_<id>.png) menyusul.
                sd.tierFaces = new Sprite[3];
                bool all = true;
                for (int t = 0; t < 3; t++) { sd.tierFaces[t] = FindSprite("face_" + d.id + "_" + (t + 1)); all &= sd.tierFaces[t] != null; }
                sd.faceHasText = all;
                sd.cardArt = sd.tierFaces[0];
                sd.icon = FindSprite("art_" + d.id);
                EditorUtility.SetDirty(sd);
                db.passives.Add(sd);
            }

            for (int i = 0; i < 4; i++)
            {
                db.cardBacks[i] = FindSprite("card_back_" + Families[i]);
                db.frames[i] = FindSprite("frame_" + Families[i]);
                db.windows[i] = FindSprite("window_" + Families[i]);
            }
            if (db.gems == null || db.gems.Length != 3) db.gems = new Sprite[3];
            db.gems[0] = FindSprite("gem_common");
            db.gems[1] = FindSprite("gem_uncommon");
            db.gems[2] = FindSprite("gem_rare");
            db.titleFont = FindFont("UnifrakturCook");
            db.uiFont = FindFont("Silkscreen");

            // efek visual (Art/VFX), 64 piksel = 1 unit seperti karakter
            db.fireball = Frames("vfx_fireball", 4);
            db.flame = Frames("vfx_flame", 4);
            db.wisp = Frames("vfx_wisp", 4);
            db.bloodFlame = Frames("vfx_bloodflame", 4);
            db.goldFlame = Frames("vfx_goldflame", 4);
            db.explosion = Frames("vfx_explosion", 6);
            db.smoke = Frames("vfx_smoke", 4);
            db.shield = Frames("vfx_shield", 4);
            db.rune = Frames("vfx_rune", 4);
            db.star = Frames("vfx_star", 3);
            db.spark = FindSprite("vfx_spark_0", ppu: 64f);
            db.ember = FindSprite("vfx_ember_0", ppu: 64f);
            db.heal = FindSprite("vfx_heal_0", ppu: 64f);
            db.blood = FindSprite("vfx_blood_0", ppu: 64f);
            db.vfxMaterial = FindMaterial("Sprite-Unlit-Default");
            int vfxMissing = db.flame[0] == null || db.fireball[0] == null || db.explosion[0] == null ? 1 : 0;
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string msg = $"Selesai: {db.actives.Count} kartu skill dan {db.passives.Count} kartu pasif di {dataDir}.\n" +
                         $"CardDatabase: {dataDir}/Resources/CardDatabase.asset";
            if (missingArt > 0) msg += $"\n\nPerhatian: {missingArt} kartu skill belum menemukan gambar (card_<id>.png / art_<id>.png).";
            if (db.cardBacks[0] == null || db.frames[0] == null) msg += "\n\nPerhatian: punggung / bingkai kartu tidak ditemukan di Art/Cards.";
            if (vfxMissing > 0) msg += "\n\nPerhatian: gambar efek (Art/VFX/vfx_*.png) tidak ditemukan.";
            if (db.vfxMaterial == null) msg += "\n\nCatatan: material Sprite-Unlit-Default tidak ditemukan, efek memakai shader bawaan saat game berjalan.";
            if (db.uiFont == null) msg += "\n\nPerhatian: font Silkscreen tidak ditemukan di folder Fonts.";
            Debug.Log("[CardDataBuilder] " + msg.Replace("\n", " "));
            EditorUtility.DisplayDialog("Build Card Data", msg, "OK");
            Selection.activeObject = db;
        }

        static SkillData MakeCard(string path, Def d)
        {
            var sd = LoadOrCreate<SkillData>(path);
            sd.displayName = d.name;
            sd.description = d.text;
            sd.kind = SkillKind.Card;
            sd.element = d.el;
            sd.passive = d.passive;
            sd.effectId = d.id;
            sd.values = d.values;
            sd.cooldown = d.cooldown;
            sd.keyLabel = "";
            return sd;
        }

        static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        static void EnsureFolder(string path)
        {
            var parts = path.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }

        // Cari PNG dengan nama persis di folder Art, pastikan diimpor sebagai sprite piksel.
        static Sprite[] Frames(string prefix, int count)
        {
            var arr = new Sprite[count];
            for (int i = 0; i < count; i++) arr[i] = FindSprite(prefix + "_" + i, ppu: 64f);
            return arr;
        }

        static Material FindMaterial(string name)
        {
            foreach (var g in AssetDatabase.FindAssets(name + " t:Material", new[] { "Assets", "Packages" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(p) != name) continue;
                var m = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (m != null) return m;
            }
            return null;
        }

        static Sprite FindSprite(string name, bool mip = false, float ppu = 0f)
        {
            foreach (var g in AssetDatabase.FindAssets(name + " t:Texture2D"))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(p) != name) continue;
                var imp = AssetImporter.GetAtPath(p) as TextureImporter;
                if (imp != null && (imp.textureType != TextureImporterType.Sprite || imp.filterMode != FilterMode.Point ||
                                    imp.textureCompression != TextureImporterCompression.Uncompressed || imp.spriteImportMode != SpriteImportMode.Single ||
                                    imp.mipmapEnabled != mip || (ppu > 0f && !Mathf.Approximately(imp.spritePixelsPerUnit, ppu))))
                {
                    if (ppu > 0f) imp.spritePixelsPerUnit = ppu;
                    imp.textureType = TextureImporterType.Sprite;
                    imp.spriteImportMode = SpriteImportMode.Single;
                    imp.filterMode = FilterMode.Point;
                    imp.textureCompression = TextureImporterCompression.Uncompressed;
                    imp.mipmapEnabled = mip;       // tanpa mipmap: setelan Texture Quality "Half Res" tidak ikut memburamkan kartu
                    imp.maxTextureSize = Mathf.Max(imp.maxTextureSize, 2048);
                    imp.npotScale = TextureImporterNPOTScale.None;
                    imp.alphaIsTransparency = true;
                    imp.SaveAndReimport();
                }
                var s = AssetDatabase.LoadAssetAtPath<Sprite>(p);
                if (s != null) return s;
            }
            return null;
        }

        static Font FindFont(string hint)
        {
            foreach (var g in AssetDatabase.FindAssets(hint + " t:Font"))
            {
                var f = AssetDatabase.LoadAssetAtPath<Font>(AssetDatabase.GUIDToAssetPath(g));
                if (f != null) return f;
            }
            return null;
        }
    }
}
