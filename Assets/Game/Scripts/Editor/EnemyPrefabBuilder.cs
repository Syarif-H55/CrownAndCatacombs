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
    // Tools > Enemies > Build Enemy Prefabs (+ pasang ke Stage 1 & 2)
    // Memakai desain musuh baru di Art/Characters/{Skeleton,Ghoul,Cultist}/Frames (96x96, tim art) kalau ada,
    // kalau tidak ada memakai desain lama di Art/Enemies.
    // 1. Mengatur import sprite (pixel tajam, 64 PPU, pivot di kaki).
    // 2. Membuat EnemySpriteSet di Data/Enemies dan prefab Skeleton, Cultist, Ghoul, CultBolt di Prefabs/Enemies.
    // 3. Mengisi 'Enemy Prefabs' StageController: Stage1 = Skeleton + Cultist, Stage2 = ketiganya. Stage3 (boss) tidak diubah.
    public static class EnemyPrefabBuilder
    {
        const float PPU = 64f;
        static readonly Vector2 FeetPivot = new Vector2(0.5f, 2f / 44f);

        class Spec
        {
            public string name; public System.Type ai; public int hp; public int damage; public float speed;
            public float scale;   // skala objek induk; Player di stage memakai 1.5 dengan sprite 48 px
        }

        static readonly Spec[] Specs =
        {
            new Spec { name = "Skeleton", ai = typeof(SkeletonAI), hp = 60, damage = 10, speed = 1.5f, scale = 2f },
            new Spec { name = "Cultist",  ai = typeof(CultistAI),  hp = 40, damage = 12, speed = 1.2f, scale = 1.75f },
            new Spec { name = "Ghoul",    ai = typeof(GhoulAI),    hp = 45, damage = 14, speed = 2.3f, scale = 2f },
        };

        [MenuItem("Tools/Enemies/Build Enemy Prefabs (+ pasang ke Stage 1 & 2)")]
        public static void Build()
        {
            if (FindNewArtRoot() != null) { BuildFromNewArt(); return; }
            string artRoot = FindArtRoot();
            if (artRoot == null) { Debug.LogError("skeleton_idle_0.png tidak ditemukan. Salin folder Art/Enemies dari zip ke project."); return; }
            string gameRoot = artRoot.Substring(0, artRoot.IndexOf("/Art/"));
            string dataDir = gameRoot + "/Data/Enemies";
            string prefabDir = gameRoot + "/Prefabs/Enemies";
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(prefabDir);

            ImportSprites(artRoot);
            var lit = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Lit-Default.mat");

            // proyektil Cultist
            var bolt = BuildProjectile(artRoot, prefabDir);

            var prefabs = new Dictionary<string, GameObject>();
            foreach (var spec in Specs)
            {
                var set = BuildSpriteSet(artRoot, dataDir, spec.name);
                prefabs[spec.name] = BuildEnemy(spec, set, lit, bolt, prefabDir);
            }
            AssetDatabase.SaveAssets();

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string returnTo = EditorSceneManager.GetActiveScene().path;
            Assign("Stage1", new[] { prefabs["Skeleton"], prefabs["Cultist"] }, 6, 8);
            Assign("Stage2", new[] { prefabs["Skeleton"], prefabs["Cultist"], prefabs["Ghoul"] }, 8, 10);
            if (!string.IsNullOrEmpty(returnTo) && File.Exists(returnTo)) EditorSceneManager.OpenScene(returnTo, OpenSceneMode.Single);
            Debug.Log("Musuh selesai dibuat di " + prefabDir + " dan dipasang ke Stage 1 & 2.");
        }

        // ---------- aset ----------

        static string FindArtRoot()
        {
            foreach (var g in AssetDatabase.FindAssets("skeleton_idle_0"))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (p.EndsWith("/Skeleton/skeleton_idle_0.png")) return p.Substring(0, p.LastIndexOf("/Skeleton/"));
            }
            return null;
        }

        static void ImportSprites(string root)
        {
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { root }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                var imp = AssetImporter.GetAtPath(p) as TextureImporter;
                if (imp == null) continue;
                bool projectile = p.Contains("/Projectiles/");
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spritePixelsPerUnit = PPU;
                imp.filterMode = FilterMode.Point;
                imp.mipmapEnabled = false;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.alphaIsTransparency = true;
                var s = new TextureImporterSettings();
                imp.ReadTextureSettings(s);
                s.spriteAlignment = (int)SpriteAlignment.Custom;
                s.spritePivot = projectile ? new Vector2(0.5f, 0.5f) : FeetPivot;
                s.spriteMeshType = SpriteMeshType.FullRect;
                imp.SetTextureSettings(s);
                imp.SaveAndReimport();
            }
        }

        static Sprite[] Frames(string dir, string prefix)
        {
            var list = new List<Sprite>();
            for (int i = 0; i < 16; i++)
            {
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(dir + "/" + prefix + "_" + i + ".png");
                if (sp == null) break;
                list.Add(sp);
            }
            return list.ToArray();
        }

        static EnemySpriteSet BuildSpriteSet(string artRoot, string dataDir, string name)
        {
            string path = dataDir + "/" + name + "Sprites.asset";
            var set = AssetDatabase.LoadAssetAtPath<EnemySpriteSet>(path);
            bool isNew = set == null;
            if (isNew) set = ScriptableObject.CreateInstance<EnemySpriteSet>();
            string dir = artRoot + "/" + name; string low = name.ToLowerInvariant();
            set.anims = new[]
            {
                new EnemySpriteSet.Anim { name = "idle",   fps = 3f, loop = true,  frames = Frames(dir, low + "_idle") },
                new EnemySpriteSet.Anim { name = "walk",   fps = 8f, loop = true,  frames = Frames(dir, low + "_walk") },
                new EnemySpriteSet.Anim { name = "attack", fps = 1f, loop = false, frames = Frames(dir, low + "_attack") },
                new EnemySpriteSet.Anim { name = "hurt",   fps = 1f, loop = true,  frames = Frames(dir, low + "_hurt") },
                new EnemySpriteSet.Anim { name = "death",  fps = 6f, loop = false, frames = Frames(dir, low + "_death") },
            };
            if (isNew) AssetDatabase.CreateAsset(set, path);
            EditorUtility.SetDirty(set);
            return set;
        }

        static EnemyProjectile BuildProjectile(string artRoot, string prefabDir)
        {
            var go = new GameObject("CultBolt");
            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.08f;
            var vis = new GameObject("Visual");
            vis.transform.SetParent(go.transform, false);
            var sr = vis.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 3;                                   // material bawaan (unlit) supaya tetap menyala di gelap
            var p = go.AddComponent<EnemyProjectile>();
            p.frames = Frames(artRoot + "/Projectiles", "cult_bolt");
            if (p.frames.Length > 0) sr.sprite = p.frames[0];
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabDir + "/CultBolt.prefab");
            Object.DestroyImmediate(go);
            return prefab.GetComponent<EnemyProjectile>();
        }

        static GameObject BuildEnemy(Spec spec, EnemySpriteSet set, Material lit, EnemyProjectile bolt, string prefabDir)
        {
            var go = new GameObject(spec.name);
            go.transform.localScale = new Vector3(spec.scale, spec.scale, 1f);   // collider dan bayangan ikut membesar
            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            var col = go.AddComponent<CircleCollider2D>();
            col.radius = 0.12f;                    // x skala 2 = 0.24 unit, mirip collider Player
            col.offset = new Vector2(0f, 0.04f);
            var dmg = go.AddComponent<Damageable>();
            dmg.maxHp = spec.hp;

            var vis = new GameObject("Visual");
            vis.transform.SetParent(go.transform, false);
            var sr = vis.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 1;
            sr.spriteSortPoint = SpriteSortPoint.Pivot;
            if (lit != null) sr.sharedMaterial = lit;
            var idle = set.Get("idle");
            if (idle != null && idle.frames.Length > 0) sr.sprite = idle.frames[0];

            var ai = (EnemyBase)go.AddComponent(spec.ai);
            ai.sprites = set;
            ai.body = sr;
            ai.damage = spec.damage;
            ai.moveSpeed = spec.speed;
            var cultist = ai as CultistAI;
            if (cultist != null) cultist.projectilePrefab = bolt;

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabDir + "/" + spec.name + ".prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        // =====================================================================
        // Desain baru (Art/Characters/<Nama>/Frames/<anim>/<anim>_NN.png, 96x96, menghadap kanan)
        // =====================================================================

        const float NewScale = 1.5f;                              // sama dengan Player
        static readonly Vector2 NewFeetPivot = new Vector2(0.5f, 1f / 96f);

        // Frame yang dipakai per animasi. Frame berwarna merah / putih polos di gambar dilewati,
        // karena kedip merah (ancang-ancang) dan kilat kena pukul sudah dibuat lewat kode.
        class NewSpec
        {
            public string name; public System.Type ai; public int hp, damage; public float speed;
            public int[] windup, strike, recover, hurt, death;
        }

        static readonly NewSpec[] NewSpecs =
        {
            new NewSpec { name = "Skeleton", ai = typeof(SkeletonAI), hp = 60, damage = 10, speed = 1.5f,
                          windup = new[] { 0, 1 }, strike = new[] { 3, 4 }, recover = new[] { 5 },
                          hurt = new[] { 1, 2 }, death = new[] { 1, 2, 3, 4, 5, 6, 7, 8 } },
            new NewSpec { name = "Cultist", ai = typeof(CultistAI), hp = 40, damage = 12, speed = 1.2f,
                          windup = new[] { 0, 1 }, strike = new[] { 3, 4 }, recover = new[] { 5 },
                          hurt = new[] { 1, 2 }, death = new[] { 1, 2, 3, 4, 5, 6, 7, 8 } },
            new NewSpec { name = "Ghoul", ai = typeof(GhoulAI), hp = 45, damage = 14, speed = 2.3f,
                          windup = new[] { 0, 1 }, strike = new[] { 3, 4 }, recover = new[] { 5, 6 },
                          hurt = new[] { 1, 2 }, death = new[] { 1, 2, 3, 4, 5, 6 } },
        };

        static string FindNewArtRoot()
        {
            foreach (var g in AssetDatabase.FindAssets("idle_00 t:Texture2D"))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (p.EndsWith("/Skeleton/Frames/idle/idle_00.png")) return p.Substring(0, p.LastIndexOf("/Skeleton/"));
            }
            return null;
        }

        static void BuildFromNewArt()
        {
            string root = FindNewArtRoot();                       // .../Art/Characters
            string gameRoot = root.Substring(0, root.IndexOf("/Art/"));
            string dataDir = gameRoot + "/Data/Enemies";
            string prefabDir = gameRoot + "/Prefabs/Enemies";
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(prefabDir);
            AssetDatabase.Refresh();

            foreach (var spec in NewSpecs)
            {
                ImportFolder(root + "/" + spec.name + "/Frames", NewFeetPivot);
                ImportFolder(root + "/" + spec.name + "/Shadow", new Vector2(0.5f, 0.5f));
            }
            ImportFolder(root + "/Cultist/Orb", new Vector2(0.5f, 0.5f));
            var lit = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Lit-Default.mat");

            var orb = BuildOrb(root + "/Cultist/Orb", prefabDir);
            var prefabs = new Dictionary<string, GameObject>();
            foreach (var spec in NewSpecs)
            {
                var set = BuildNewSpriteSet(root + "/" + spec.name + "/Frames", dataDir, spec);
                var shadow = LoadFirst(root + "/" + spec.name + "/Shadow");
                prefabs[spec.name] = BuildNewEnemy(spec, set, shadow, lit, orb, prefabDir);
            }
            AssetDatabase.SaveAssets();

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string returnTo = EditorSceneManager.GetActiveScene().path;
            Assign("Stage1", new[] { prefabs["Skeleton"], prefabs["Cultist"] }, 6, 8);
            Assign("Stage2", new[] { prefabs["Skeleton"], prefabs["Cultist"], prefabs["Ghoul"] }, 8, 10);
            if (!string.IsNullOrEmpty(returnTo) && File.Exists(returnTo)) EditorSceneManager.OpenScene(returnTo, OpenSceneMode.Single);
            Debug.Log("Musuh desain baru selesai dibuat di " + prefabDir + " dan dipasang ke Stage 1 & 2.");
            EditorUtility.DisplayDialog("Build Enemy Prefabs",
                "Desain musuh baru dipakai.\n\nPrefab: " + prefabDir + "\nSprite set: " + dataDir + "\n\nStage 1: Skeleton + Cultist\nStage 2: Skeleton + Cultist + Ghoul", "OK");
        }

        static void ImportFolder(string folder, Vector2 pivot)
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

        // Semua frame <folder>/<prefix>_00.png, _01.png, ... berurutan.
        static Sprite[] NumberedFrames(string folder, string prefix)
        {
            var list = new List<Sprite>();
            for (int i = 0; i < 32; i++)
            {
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(folder + "/" + prefix + "_" + i.ToString("00") + ".png");
                if (sp == null) break;
                list.Add(sp);
            }
            return list.ToArray();
        }

        static Sprite[] Pick(Sprite[] all, int[] idx)
        {
            var list = new List<Sprite>();
            foreach (int i in idx) if (i >= 0 && i < all.Length) list.Add(all[i]);
            if (list.Count == 0 && all.Length > 0) list.Add(all[0]);
            return list.ToArray();
        }

        static Sprite LoadFirst(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return null;
            foreach (var g in AssetDatabase.FindAssets("t:Sprite", new[] { folder }))
                return AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath(g));
            return null;
        }

        static EnemySpriteSet BuildNewSpriteSet(string frames, string dataDir, NewSpec spec)
        {
            string path = dataDir + "/" + spec.name + "Sprites.asset";
            var set = AssetDatabase.LoadAssetAtPath<EnemySpriteSet>(path);
            bool isNew = set == null;
            if (isNew) set = ScriptableObject.CreateInstance<EnemySpriteSet>();
            var idle = NumberedFrames(frames + "/idle", "idle");
            var walk = NumberedFrames(frames + "/walk", "walk");
            var attack = NumberedFrames(frames + "/attack", "attack");
            var hurt = NumberedFrames(frames + "/hurt", "hurt");
            var death = NumberedFrames(frames + "/death", "death");
            var w = Pick(attack, spec.windup); var k = Pick(attack, spec.strike); var r = Pick(attack, spec.recover);
            set.anims = new[]
            {
                new EnemySpriteSet.Anim { name = "idle",   fps = 5f,  loop = true,  frames = idle },
                new EnemySpriteSet.Anim { name = "walk",   fps = 10f, loop = true,  frames = walk },
                // cadangan 3 frame (ancang-ancang, pukul, pulih) bila fase di bawah tidak ada
                new EnemySpriteSet.Anim { name = "attack", fps = 1f,  loop = false, frames = new[] { w[w.Length - 1], k[0], r[r.Length - 1] } },
                new EnemySpriteSet.Anim { name = "attack_windup",  fps = 8f,  loop = false, frames = w },
                new EnemySpriteSet.Anim { name = "attack_strike",  fps = 14f, loop = false, frames = k },
                new EnemySpriteSet.Anim { name = "attack_recover", fps = 8f,  loop = false, frames = r },
                new EnemySpriteSet.Anim { name = "hurt",   fps = 6f,  loop = true,  frames = Pick(hurt, spec.hurt) },
                new EnemySpriteSet.Anim { name = "death",  fps = 10f, loop = false, frames = Pick(death, spec.death) },
            };
            if (isNew) AssetDatabase.CreateAsset(set, path);
            EditorUtility.SetDirty(set);
            return set;
        }

        static EnemyProjectile BuildOrb(string orbDir, string prefabDir)
        {
            var go = new GameObject("CultBolt");
            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.1f;
            var p = go.AddComponent<EnemyProjectile>();

            var glowSprite = AssetDatabase.LoadAssetAtPath<Sprite>(orbDir + "/orb_glow.png");
            if (glowSprite != null)
            {
                var glow = new GameObject("Glow");
                glow.transform.SetParent(go.transform, false);
                var gs = glow.AddComponent<SpriteRenderer>();
                gs.sprite = glowSprite;
                gs.color = new Color(1f, 1f, 1f, 0.55f);
                gs.sortingOrder = 2;
            }
            var vis = new GameObject("Visual");
            vis.transform.SetParent(go.transform, false);
            var sr = vis.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 3;                                   // material bawaan (unlit) supaya tetap menyala di gelap
            var mat = AssetDatabase.LoadAssetAtPath<Material>(orbDir + "/CultistOrbUnlit.mat");
            if (mat != null) sr.sharedMaterial = mat;

            p.frames = NumberedFrames(orbDir, "orb_fly");
            p.burstFrames = NumberedFrames(orbDir, "orb_burst");
            if (p.frames.Length > 0) sr.sprite = p.frames[0];
            go.transform.localScale = new Vector3(NewScale, NewScale, 1f);
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabDir + "/CultBolt.prefab");
            Object.DestroyImmediate(go);
            return prefab.GetComponent<EnemyProjectile>();
        }

        static GameObject BuildNewEnemy(NewSpec spec, EnemySpriteSet set, Sprite shadow, Material lit, EnemyProjectile orb, string prefabDir)
        {
            var go = new GameObject(spec.name);
            go.transform.localScale = new Vector3(NewScale, NewScale, 1f);
            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            var col = go.AddComponent<CircleCollider2D>();
            col.radius = spec.name == "Ghoul" ? 0.2f : 0.16f;    // x 1.5 = kurang lebih selebar kaki di gambar
            col.offset = new Vector2(0f, 0.05f);
            var dmg = go.AddComponent<Damageable>();
            dmg.maxHp = spec.hp;

            if (shadow != null)
            {
                var sh = new GameObject("Shadow");
                sh.transform.SetParent(go.transform, false);
                sh.transform.localPosition = new Vector3(0f, 0.02f, 0f);
                var ss = sh.AddComponent<SpriteRenderer>();
                ss.sprite = shadow;
                ss.sortingOrder = 0;
                ss.color = new Color(1f, 1f, 1f, 0.8f);
            }

            var vis = new GameObject("Visual");
            vis.transform.SetParent(go.transform, false);
            var sr = vis.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 1;
            sr.spriteSortPoint = SpriteSortPoint.Pivot;
            if (lit != null) sr.sharedMaterial = lit;
            var idle = set.Get("idle");
            if (idle != null && idle.frames.Length > 0) sr.sprite = idle.frames[0];

            var ai = (EnemyBase)go.AddComponent(spec.ai);
            ai.sprites = set;
            ai.body = sr;
            ai.damage = spec.damage;
            ai.moveSpeed = spec.speed;
            var cultist = ai as CultistAI;
            if (cultist != null)
            {
                cultist.projectilePrefab = orb;
                cultist.staffTip = new Vector2(0.5f, 0.66f);      // kepala tongkat pada frame merapal (sebelum dikali skala)
            }

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabDir + "/" + spec.name + ".prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        // ---------- pasang ke stage ----------

        static void Assign(string sceneName, GameObject[] prefabs, int min, int max)
        {
            string path = null;
            foreach (var g in AssetDatabase.FindAssets("t:Scene " + sceneName))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(p) == sceneName && p.StartsWith("Assets/")) { path = p; break; }
            }
            if (path == null) { Debug.LogWarning("Scene " + sceneName + " tidak ditemukan."); return; }
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var sc = Object.FindAnyObjectByType<StageController>();
            if (sc == null) { Debug.LogWarning(sceneName + ": StageController tidak ditemukan."); return; }
            sc.enemyPrefabs = prefabs;
            sc.minEnemies = min;
            sc.maxEnemies = max;
            EditorUtility.SetDirty(sc);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log(sceneName + ": " + prefabs.Length + " jenis musuh, jumlah " + min + "-" + max + " per main.");
        }
    }
}
