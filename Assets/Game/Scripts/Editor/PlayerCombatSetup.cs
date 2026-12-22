using System.IO;
using CrownCatacombs.Combat;
using CrownCatacombs.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CrownCatacombs.EditorTools
{
    // Tools > Combat > Setup Player Combat (Stage 1-3)
    //   Di setiap stage: matikan TestPlayerMove dan PrinceAnimTester, lalu pasang PlayerController + PlayerCombat di Player.
    // Tools > Combat > Spawn Training Dummy
    //   Menaruh boneka latihan di dekat Player pada scene yang sedang dibuka.
    public static class PlayerCombatSetup
    {
        static readonly string[] StageScenes = { "Stage1", "Stage2", "Stage3" };

        [MenuItem("Tools/Combat/Setup Player Combat (Stage 1-3)")]
        public static void Setup()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string returnTo = EditorSceneManager.GetActiveScene().path;
            foreach (var name in StageScenes)
            {
                string path = FindScene(name);
                if (path == null) { Debug.LogWarning("Scene " + name + " tidak ditemukan."); continue; }
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var player = GameObject.FindWithTag("Player");
                if (player == null) { Debug.LogWarning(name + ": objek bertag Player tidak ditemukan."); continue; }
                SetupPlayer(player);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log(name + ": combat terpasang di " + player.name + ".");
            }
            if (!string.IsNullOrEmpty(returnTo) && File.Exists(returnTo)) EditorSceneManager.OpenScene(returnTo, OpenSceneMode.Single);
        }

        static void SetupPlayer(GameObject player)
        {
            var old = player.GetComponent<TestPlayerMove>();
            if (old != null) old.enabled = false;                    // dimatikan, tidak dihapus, supaya bisa dikembalikan
            var tester = player.GetComponent<PrinceAnimTester>();
            if (tester != null) tester.enabled = false;
            if (player.GetComponent<PlayerController>() == null) player.AddComponent<PlayerController>();
            if (player.GetComponent<PlayerCombat>() == null) player.AddComponent<PlayerCombat>();
            var rb = player.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.gravityScale = 0f;
                rb.freezeRotation = true;
                rb.bodyType = RigidbodyType2D.Dynamic;
                rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            }
            EditorUtility.SetDirty(player);
        }

        [MenuItem("Tools/Combat/Spawn Training Dummy")]
        public static void SpawnDummy()
        {
            var player = GameObject.FindWithTag("Player");
            Vector3 pos = player != null ? player.transform.position + new Vector3(1.2f, 0.3f, 0f) : Vector3.zero;
            var go = new GameObject("TrainingDummy");
            Undo.RegisterCreatedObjectUndo(go, "Spawn Training Dummy");
            go.transform.position = pos;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            var col = go.AddComponent<CircleCollider2D>();
            col.radius = 0.2f;
            col.offset = new Vector2(0f, 0.08f);
            var d = go.AddComponent<Damageable>();
            d.maxHp = 200;
            d.destroyOnDeath = false;
            go.AddComponent<TrainingDummy>();
            Selection.activeGameObject = go;
            EditorSceneManager.MarkSceneDirty(go.scene);
            Debug.Log("Boneka latihan ditaruh di dekat Player. Hapus objek TrainingDummy kalau sudah tidak dipakai.");
        }

        static string FindScene(string name)
        {
            foreach (var g in AssetDatabase.FindAssets("t:Scene " + name))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(p) == name && p.StartsWith("Assets/")) return p;
            }
            return null;
        }
    }
}
