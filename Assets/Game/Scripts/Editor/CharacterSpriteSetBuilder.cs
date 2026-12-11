using System;
using System.Collections.Generic;
using System.IO;
using CrownCatacombs.Player;
using UnityEditor;
using UnityEngine;

namespace CrownCatacombs.EditorTools
{
    // Tools > Character > Build Prince Sprite Set
    // 1. Mengatur import semua frame (Sprite, Point, 64 PPU, pivot di kaki) dan portrait.
    // 2. Membuat / memperbarui aset PrinceSpriteSet di <Game>/Data/Characters.
    // 3. Kalau ada objek terpilih di Hierarchy (misalnya Player), memasang CharacterSpriteAnimator ke anak "Visual"-nya.
    public static class CharacterSpriteSetBuilder
    {
        [Serializable] class AnimInfo { public string name; public int frames; public float fps; public bool loop; }
        [Serializable] class Meta { public float pivotY; public float pixelsPerUnit; public string[] dirs; public AnimInfo[] anims; }

        [MenuItem("Tools/Character/Build Prince Sprite Set")]
        public static void Build()
        {
            string metaPath = null;
            foreach (var g in AssetDatabase.FindAssets("prince_anims"))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (p.EndsWith("prince_anims.json")) { metaPath = p; break; }
            }
            if (metaPath == null) { Debug.LogError("prince_anims.json tidak ditemukan. Salin folder Art/Characters/Prince dari zip ke project."); return; }
            string root = metaPath.Substring(0, metaPath.LastIndexOf('/'));
            var meta = JsonUtility.FromJson<Meta>(File.ReadAllText(metaPath));

            // ---- import settings ----
            ImportFolder(root + "/Frames", meta.pixelsPerUnit, new Vector2(0.5f, meta.pivotY));
            ImportFolder(root + "/Portraits", 100f, new Vector2(0.5f, 0.5f));
            ImportFolder(root + "/Sheets", meta.pixelsPerUnit, new Vector2(0.5f, 0.5f));

            // ---- sprite set asset ----
            string gameRoot = root;
            while (gameRoot.Contains("/") && gameRoot.Substring(gameRoot.LastIndexOf('/') + 1) != "Art")
                gameRoot = gameRoot.Substring(0, gameRoot.LastIndexOf('/'));
            gameRoot = gameRoot.EndsWith("/Art") ? gameRoot.Substring(0, gameRoot.LastIndexOf('/')) : "Assets";
            string dataDir = gameRoot + "/Data/Characters";
            Directory.CreateDirectory(dataDir);
            string assetPath = dataDir + "/PrinceSpriteSet.asset";

            var set = AssetDatabase.LoadAssetAtPath<CharacterSpriteSet>(assetPath);
            bool isNew = set == null;
            if (isNew) set = ScriptableObject.CreateInstance<CharacterSpriteSet>();

            var list = new List<CharacterSpriteSet.SpriteAnim>();
            int missing = 0;
            foreach (var a in meta.anims)
            {
                var sa = new CharacterSpriteSet.SpriteAnim { name = a.name, fps = a.fps, loop = a.loop, dirs = new CharacterSpriteSet.DirFrames[CharacterSpriteSet.DirCount] };
                for (int d = 0; d < CharacterSpriteSet.DirCount; d++)
                {
                    var frames = new Sprite[a.frames];
                    for (int i = 0; i < a.frames; i++)
                    {
                        string p = root + "/Frames/" + a.name + "/" + a.name + "_" + meta.dirs[d] + "_" + i + ".png";
                        frames[i] = AssetDatabase.LoadAssetAtPath<Sprite>(p);
                        if (frames[i] == null) missing++;
                    }
                    sa.dirs[d] = new CharacterSpriteSet.DirFrames { frames = frames };
                }
                list.Add(sa);
            }
            set.anims = list.ToArray();
            if (isNew) AssetDatabase.CreateAsset(set, assetPath);
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            if (missing > 0) Debug.LogWarning(missing + " frame tidak ditemukan. Cek folder " + root + "/Frames.");

            // ---- hook up the selected player ----
            var sel = Selection.activeGameObject;
            if (sel != null) AttachTo(sel, set);
            else Debug.Log("PrinceSpriteSet dibuat di " + assetPath + ". Pilih objek Player lalu jalankan menu ini lagi untuk memasangnya.");
            EditorGUIUtility.PingObject(set);
        }

        static void AttachTo(GameObject player, CharacterSpriteSet set)
        {
            Transform visual = player.transform.Find("Visual");
            if (visual == null)
            {
                visual = new GameObject("Visual").transform;
                visual.SetParent(player.transform, false);
                Undo.RegisterCreatedObjectUndo(visual.gameObject, "Create Visual");
            }
            var sr = visual.GetComponent<SpriteRenderer>();
            if (sr == null) sr = Undo.AddComponent<SpriteRenderer>(visual.gameObject);
            Undo.RecordObject(visual, "Prince visual");
            visual.localPosition = Vector3.zero;          // pivot sprite sudah di kaki
            visual.localScale = Vector3.one;
            sr.spriteSortPoint = SpriteSortPoint.Pivot;
            sr.color = Color.white;                       // capsule lama mungkin berwarna hijau
            if (sr.sortingOrder == 0) sr.sortingOrder = 1;
            var lit = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Lit-Default.mat");
            if (lit != null) sr.sharedMaterial = lit;

            var anim = visual.GetComponent<CharacterSpriteAnimator>();
            if (anim == null) anim = Undo.AddComponent<CharacterSpriteAnimator>(visual.gameObject);
            anim.spriteSet = set;
            anim.body = player.GetComponent<Rigidbody2D>();
            sr.sprite = set.anims.Length > 0 && set.anims[0].dirs[0].frames.Length > 0 ? set.anims[0].dirs[0].frames[0] : null;

            if (player.GetComponent<PrinceAnimTester>() == null) Undo.AddComponent<PrinceAnimTester>(player);
            EditorUtility.SetDirty(visual.gameObject);
            Debug.Log("Sprite pangeran dipasang ke " + player.name + "/Visual. Klik kiri = attack, Spasi = dodge, H = hurt, K = death, R = bangkit.");
        }

        static void ImportFolder(string folder, float ppu, Vector2 pivot)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return;
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                var imp = AssetImporter.GetAtPath(p) as TextureImporter;
                if (imp == null) continue;
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spritePixelsPerUnit = ppu;
                imp.filterMode = FilterMode.Point;
                imp.mipmapEnabled = false;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.alphaIsTransparency = true;
                var s = new TextureImporterSettings();
                imp.ReadTextureSettings(s);
                s.spriteAlignment = (int)SpriteAlignment.Custom;
                s.spritePivot = pivot;
                s.spriteMeshType = SpriteMeshType.FullRect;
                imp.SetTextureSettings(s);
                imp.SaveAndReimport();
            }
        }
    }
}
