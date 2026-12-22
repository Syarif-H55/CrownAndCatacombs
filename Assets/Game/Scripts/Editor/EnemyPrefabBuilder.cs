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
    // 1. Mengatur import sprite di Art/Enemies (pixel tajam, 64 PPU, pivot di kaki).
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
