using System.IO;
using System.Linq;
using CrownCatacombs.Core;
using CrownCatacombs.Stage;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CrownCatacombs.EditorTools
{
    // Tools > Stage > Setup Stage Flow (Stage 1 -> Stage 2 -> Stage 3 -> Main Menu)
    // Membuka scene Stage1, Stage2 dan Stage3 satu per satu, memasang StageFlow di objek StageController, lalu menyimpannya.
    // Stage 3 selesai saat Tuan Putri dibebaskan: PrincessCage memanggil onExitReached, lalu StageFlow kembali ke Main Menu.
    public static class StageFlowSetup
    {
        struct Cfg { public string scene, label, name, next, nextLabel, nextName; }

        static readonly Cfg[] Stages =
        {
            new Cfg { scene = "Stage1", label = "Stage 1", name = "Ancient Temple",  next = "Stage2", nextLabel = "Stage 2", nextName = "Shadow Fortress" },
            new Cfg { scene = "Stage2", label = "Stage 2", name = "Shadow Fortress", next = "Stage3", nextLabel = "Stage 3", nextName = "Crystal Sanctum" },
            new Cfg { scene = "Stage3", label = "Stage 3", name = "Crystal Sanctum", next = "",       nextLabel = "",        nextName = "" },
        };

        static readonly string[] TitleFontHints = { "title", "unifraktur", "pirata", "grenze", "gotisch", "fraktur", "blackletter" };

        [MenuItem("Tools/Stage/Setup Stage Flow (Stage 1 > 2 > 3 > Main Menu)")]
        public static void Setup()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string returnTo = EditorSceneManager.GetActiveScene().path;
            Font font = FindTitleFont();
            int done = 0;

            foreach (var c in Stages)
            {
                string path = FindScene(c.scene);
                if (path == null) { Debug.LogError("Scene '" + c.scene + "' tidak ditemukan di project."); continue; }
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var sc = Object.FindAnyObjectByType<StageController>();
                if (sc == null) { Debug.LogError("Scene " + c.scene + " tidak punya StageController."); continue; }

                var flow = sc.GetComponent<StageFlow>();
                if (flow == null) flow = sc.gameObject.AddComponent<StageFlow>();
                flow.stageLabel = c.label;
                flow.stageName = c.name;
                flow.nextScene = c.next;
                flow.nextLabel = c.nextLabel;
                flow.nextName = c.nextName;
                flow.menuScene = "MainMenu";
                flow.titleFont = font;
                if (sc.player == null)
                {
                    var p = GameObject.FindWithTag("Player");
                    if (p != null) sc.player = p;
                    else Debug.LogWarning(c.scene + ": objek dengan tag Player tidak ditemukan. Isi kolom Player di StageController.");
                }
                EditorUtility.SetDirty(sc);
                EditorUtility.SetDirty(flow);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                done++;
                Debug.Log(c.scene + ": StageFlow terpasang (" + c.label + " - " + c.name + " -> " + (string.IsNullOrEmpty(c.next) ? "Main Menu" : c.next) + ").");
            }

            CheckBuildList();
            if (!string.IsNullOrEmpty(returnTo) && File.Exists(returnTo)) EditorSceneManager.OpenScene(returnTo, OpenSceneMode.Single);
            if (done == Stages.Length) Debug.Log("Stage 1, 2 dan 3 sudah tersambung. Mainkan dari scene MainMenu untuk mencoba alur lengkap.");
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

        static Font FindTitleFont()
        {
            var fonts = AssetDatabase.FindAssets("t:Font").Select(AssetDatabase.GUIDToAssetPath).ToArray();
            foreach (var hint in TitleFontHints)
                foreach (var p in fonts)
                    if (Path.GetFileNameWithoutExtension(p).ToLowerInvariant().Contains(hint))
                        return AssetDatabase.LoadAssetAtPath<Font>(p);
            return null;
        }

        static void CheckBuildList()
        {
            foreach (var name in new[] { "MainMenu", "Stage1", "Stage2", "Stage3" })
            {
                bool listed = EditorBuildSettings.scenes.Any(s => s.enabled && Path.GetFileNameWithoutExtension(s.path) == name);
                if (!listed) Debug.LogWarning("Scene " + name + " belum ada (atau tidak dicentang) di File > Build Profiles > Scene List.");
            }
        }
    }
}
