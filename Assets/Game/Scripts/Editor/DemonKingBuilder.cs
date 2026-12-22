using System.Collections.Generic;
using System.IO;
using CrownCatacombs.Combat;
using CrownCatacombs.Enemies;
using CrownCatacombs.Stage;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CrownCatacombs.EditorTools
{
    // Tools > Enemies > Build Demon King Boss (+ pasang ke Stage 3)
    // 1. Mengatur import gambar Art/Characters/DemonKing (128x128, 8 arah, pixel tajam, pivot di kaki).
    // 2. Membuat EnemySpriteSet "DemonKingSprites" (animasi per arah: idle_down, walk_left, ...).
    // 3. Membuat prefab Prefabs/Enemies/DemonKing.prefab (DemonKingAI + Damageable).
    // 4. Stage3: StageController memunculkan Raja Iblis sebagai satu-satunya musuh (menggantikan Crystal Golem).
    public static class DemonKingBuilder
    {
        const float PPU = 64f;
        const float Scale = 1.5f;                                       // sama dengan Player
        static readonly Vector2 FeetPivot = new Vector2(0.5f, 1f / 128f);
        static readonly string[] Dirs = { "down", "down_left", "left", "up_left", "up", "up_right", "right", "down_right" };

        [MenuItem("Tools/Enemies/Build Demon King Boss (+ pasang ke Stage 3)")]
        public static void Build()
        {
            string root = FindRoot();
            if (root == null)
            {
                EditorUtility.DisplayDialog("Demon King", "Gambar Demon King tidak ditemukan (Art/Characters/DemonKing/Frames). Lakukan git pull dulu.", "OK");
                return;
            }
            string gameRoot = root.Substring(0, root.IndexOf("/Art/"));
            string dataDir = gameRoot + "/Data/Enemies";
            string prefabDir = gameRoot + "/Prefabs/Enemies";
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(prefabDir);
            AssetDatabase.Refresh();

            Import(root + "/Frames", FeetPivot);
            Import(root + "/Portraits", new Vector2(0.5f, 0.5f));

            var set = BuildSet(root + "/Frames", dataDir + "/DemonKingSprites.asset", out var missing);
            if (missing.Count > 0)
            {
                Debug.LogError("Demon King: frame tidak lengkap:\n" + string.Join("\n", missing));
                EditorUtility.DisplayDialog("Demon King", "Ada frame yang hilang, lihat Console.", "OK");
                return;
            }
            var prefab = BuildPrefab(root, set, prefabDir);
            AssetDatabase.SaveAssets();

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string returnTo = EditorSceneManager.GetActiveScene().path;
            AssignStage3(prefab);
            if (!string.IsNullOrEmpty(returnTo) && File.Exists(returnTo)) EditorSceneManager.OpenScene(returnTo, OpenSceneMode.Single);
            EditorUtility.DisplayDialog("Demon King",
                "Raja Iblis siap.\n\nPrefab: " + prefabDir + "/DemonKing.prefab\nStage 3 sekarang memunculkan Raja Iblis sebagai boss.", "OK");
        }

        static string FindRoot()
        {
            foreach (var g in AssetDatabase.FindAssets("idle_down_00 t:Texture2D"))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (p.EndsWith("/DemonKing/Frames/idle/idle_down_00.png")) return p.Substring(0, p.LastIndexOf("/Frames/"));
            }
            return null;
        }

        static void Import(string folder, Vector2 pivot)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return;
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                var imp = AssetImporter.GetAtPath(p) as TextureImporter;
                if (imp == null) continue;
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spritePixelsPerUnit = PPU;
                imp.filterMode = FilterMode.Point;
                imp.mipmapEnabled = false;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.alphaIsTransparency = true;
                var st = new TextureImporterSettings();
                imp.ReadTextureSettings(st);
                st.spriteAlignment = (int)SpriteAlignment.Custom;
                st.spritePivot = pivot;
                st.spriteMeshType = SpriteMeshType.FullRect;
                imp.SetTextureSettings(st);
                imp.SaveAndReimport();
            }
        }

        static Sprite[] Load(string frames, string anim, string dir)
        {
            var list = new List<Sprite>();
            for (int i = 0; i < 32; i++)
            {
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(frames + "/" + anim + "/" + anim + "_" + dir + "_" + i.ToString("00") + ".png");
                if (sp == null) break;
                list.Add(sp);
            }
            return list.ToArray();
        }

        static Sprite[] Pick(Sprite[] all, params int[] idx)
        {
            var list = new List<Sprite>();
            foreach (int i in idx) if (i >= 0 && i < all.Length) list.Add(all[i]);
            if (list.Count == 0 && all.Length > 0) list.Add(all[0]);
            return list.ToArray();
        }

        static int[] Range(int from, int to)
        {
            if (to < from) return new int[0];
            var r = new int[to - from + 1];
            for (int i = 0; i < r.Length; i++) r[i] = from + i;
            return r;
        }

        static EnemySpriteSet BuildSet(string frames, string path, out List<string> missing)
        {
            missing = new List<string>();
            var set = AssetDatabase.LoadAssetAtPath<EnemySpriteSet>(path);
            bool isNew = set == null;
            if (isNew) set = ScriptableObject.CreateInstance<EnemySpriteSet>();
            var anims = new List<EnemySpriteSet.Anim>();
            foreach (var d in Dirs)
            {
                var idle = Load(frames, "idle", d);
                var walk = Load(frames, "walk", d);
                var attack = Load(frames, "attack", d);
                var hurt = Load(frames, "hurt", d);
                var dodge = Load(frames, "dodge", d);
                var death = Load(frames, "death", d);
                if (idle.Length == 0) missing.Add("idle_" + d);
                if (walk.Length == 0) missing.Add("walk_" + d);
                if (attack.Length < 7) missing.Add("attack_" + d + " (" + attack.Length + "/7)");
                if (death.Length == 0) missing.Add("death_" + d);
                string s = "_" + d;
                anims.Add(new EnemySpriteSet.Anim { name = "idle" + s, fps = 4f, loop = true, frames = idle });
                anims.Add(new EnemySpriteSet.Anim { name = "walk" + s, fps = 8f, loop = true, frames = walk });
                anims.Add(new EnemySpriteSet.Anim { name = "attack" + s, fps = 1f, loop = false, frames = Pick(attack, 2, 3, 6) });
                anims.Add(new EnemySpriteSet.Anim { name = "attack_windup" + s, fps = 5f, loop = false, frames = Pick(attack, 0, 1, 2) });
                anims.Add(new EnemySpriteSet.Anim { name = "attack_strike" + s, fps = 12f, loop = false, frames = Pick(attack, 3, 4) });
                anims.Add(new EnemySpriteSet.Anim { name = "attack_recover" + s, fps = 6f, loop = false, frames = Pick(attack, 5, 6) });
                // frame pertama hurt / death adalah kilat putih: dilewati (kilat dibuat lewat kode)
                anims.Add(new EnemySpriteSet.Anim { name = "hurt" + s, fps = 8f, loop = true, frames = Pick(hurt, 1, 2, 3) });
                anims.Add(new EnemySpriteSet.Anim { name = "dodge" + s, fps = 14f, loop = true, frames = dodge.Length > 0 ? dodge : walk });
                anims.Add(new EnemySpriteSet.Anim { name = "death" + s, fps = 8f, loop = false, frames = Pick(death, Range(1, death.Length - 1)) });
            }
            // cadangan tanpa arah
            foreach (var a in anims.ToArray())
                if (a.name.EndsWith("_down") && !a.name.StartsWith("attack_"))
                    anims.Add(new EnemySpriteSet.Anim { name = a.name.Substring(0, a.name.Length - 5), fps = a.fps, loop = a.loop, frames = a.frames });
            set.anims = anims.ToArray();
            if (isNew) AssetDatabase.CreateAsset(set, path);
            EditorUtility.SetDirty(set);
            return set;
        }

        static GameObject BuildPrefab(string root, EnemySpriteSet set, string prefabDir)
        {
            var lit = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Lit-Default.mat");
            var go = new GameObject("DemonKing");
            go.transform.localScale = new Vector3(Scale, Scale, 1f);
            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f; rb.freezeRotation = true;
            rb.mass = 6f;
            var col = go.AddComponent<CircleCollider2D>();
            col.radius = 0.2f;
            col.offset = new Vector2(0f, 0.06f);
            var dmg = go.AddComponent<Damageable>();
            dmg.maxHp = 600;

            // bayangan: pakai bayangan Ghoul (paling lebar) kalau ada
            Sprite shadow = null;
            foreach (var g in AssetDatabase.FindAssets("ghoul_shadow t:Sprite")) { shadow = AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath(g)); break; }
            if (shadow != null)
            {
                var sh = new GameObject("Shadow");
                sh.transform.SetParent(go.transform, false);
                sh.transform.localPosition = new Vector3(0f, 0.02f, 0f);
                sh.transform.localScale = new Vector3(1.2f, 1.2f, 1f);
                var ss = sh.AddComponent<SpriteRenderer>();
                ss.sprite = shadow; ss.sortingOrder = 0; ss.color = new Color(1f, 1f, 1f, 0.85f);
            }

            var vis = new GameObject("Visual");
            vis.transform.SetParent(go.transform, false);
            var sr = vis.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 1;
            sr.spriteSortPoint = SpriteSortPoint.Pivot;
            if (lit != null) sr.sharedMaterial = lit;
            var idle = set.Get("idle_down");
            if (idle != null && idle.frames.Length > 0) sr.sprite = idle.frames[0];

            var ai = go.AddComponent<DemonKingAI>();
            ai.sprites = set;
            ai.body = sr;
            ai.damage = 18;
            ai.moveSpeed = 1.3f;
            ai.aggroRange = 14f;
            string pdir = root + "/Portraits/";
            ai.portraitLaugh = AssetDatabase.LoadAssetAtPath<Sprite>(pdir + "portrait_laugh_evil.png");
            ai.portraitAngry = AssetDatabase.LoadAssetAtPath<Sprite>(pdir + "portrait_angry.png");
            ai.portraitHurt = AssetDatabase.LoadAssetAtPath<Sprite>(pdir + "portrait_hurt.png");
            ai.portraitSmirk = AssetDatabase.LoadAssetAtPath<Sprite>(pdir + "portrait_smirk.png");

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabDir + "/DemonKing.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        static void AssignStage3(GameObject prefab)
        {
            string path = null;
            foreach (var g in AssetDatabase.FindAssets("t:Scene Stage3"))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(p) == "Stage3" && p.StartsWith("Assets/")) { path = p; break; }
            }
            if (path == null) { Debug.LogWarning("Scene Stage3 tidak ditemukan."); return; }
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var sc = Object.FindAnyObjectByType<StageController>();
            if (sc == null) { Debug.LogWarning("Stage3: StageController tidak ditemukan."); return; }
            sc.enemyPrefabs = new[] { prefab };
            sc.minEnemies = 1;
            sc.maxEnemies = 1;
            sc.chestsActive = 0;
            EditorUtility.SetDirty(sc);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Stage3: boss diganti menjadi Raja Iblis.");
        }
    }
}
