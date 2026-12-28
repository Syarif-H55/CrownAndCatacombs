using System.Collections.Generic;
using System.IO;
using System.Linq;
using CrownCatacombs.Core;
using CrownCatacombs.Story;
using CrownCatacombs.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Video;

namespace CrownCatacombs.EditorTools
{
    // Tools > Story > Pasang Opening : membuat scene Opening, memasukkannya ke Scene List setelah MainMenu,
    //                                  lalu mengarahkan tombol New Game ke scene itu. Aman dijalankan berulang kali.
    // Tools > Story > Lepas Opening  : New Game kembali langsung ke Stage 1. File opening tidak dihapus.
    // Kalau Tools > Main Menu > Build Main Menu Scene dijalankan lagi, New Game kembali ke Stage 1;
    // jalankan Pasang Opening sekali lagi.
    public static class OpeningSetup
    {
        const string VideoPath = "Assets/Game/Video/Opening.mp4";
        const string SceneName = "Opening";
        const string MenuName = "MainMenu";
        const string StageName = "Stage1";

        [MenuItem("Tools/Story/Pasang Opening (New Game > Opening > Stage 1)")]
        public static void Install()
        {
            if (Application.isPlaying) { Debug.LogError("Hentikan Play dulu."); return; }

            var clip = AssetDatabase.LoadAssetAtPath<VideoClip>(VideoPath);
            if (clip == null)
            {
                Debug.LogError(VideoPath + " tidak ditemukan atau belum terunduh. Kalau file-nya hanya beberapa ratus byte, " +
                               "jalankan 'git lfs install' lalu 'git lfs pull', kemudian coba lagi.");
                return;
            }
            string menuPath = FindScene(MenuName), stagePath = FindScene(StageName);
            if (menuPath == null || stagePath == null) { Debug.LogError("Scene MainMenu atau Stage1 tidak ditemukan."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            string returnTo = EditorSceneManager.GetActiveScene().path;

            // Judul dan font diambil dari StageFlow di Stage 1, jadi selalu sama dengan yang dipakai tim.
            string label = "Stage 1", title = "Ancient Temple";
            Font font = null;
            EditorSceneManager.OpenScene(stagePath, OpenSceneMode.Single);
            var stageFlow = Object.FindAnyObjectByType<StageFlow>();
            if (stageFlow != null) { label = stageFlow.stageLabel; title = stageFlow.stageName; font = stageFlow.titleFont; }

            string openingPath = FindScene(SceneName) ?? Path.GetDirectoryName(menuPath).Replace('\\', '/') + "/" + SceneName + ".unity";
            BuildScene(openingPath, clip, label, title, font);
            AddToSceneList(openingPath, menuPath);
            bool ok = SetNewGame(menuPath, SceneName);

            Return(returnTo);
            if (ok) Debug.Log("Opening terpasang: New Game > Opening > " + label + ". Buka scene MainMenu, tekan Play, lalu klik New Game.");
        }

        [MenuItem("Tools/Story/Lepas Opening (New Game > Stage 1)")]
        public static void Uninstall()
        {
            if (Application.isPlaying) { Debug.LogError("Hentikan Play dulu."); return; }
            string menuPath = FindScene(MenuName);
            if (menuPath == null) { Debug.LogError("Scene MainMenu tidak ditemukan."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string returnTo = EditorSceneManager.GetActiveScene().path;
            bool ok = SetNewGame(menuPath, StageName);
            Return(returnTo);
            if (ok) Debug.Log("Opening dilepas: New Game langsung ke Stage 1.");
        }

        static void BuildScene(string path, VideoClip clip, string label, string title, Font font)
        {
            var scene = File.Exists(path)
                ? EditorSceneManager.OpenScene(path, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            if (Object.FindAnyObjectByType<Camera>() == null)
            {
                var camGO = new GameObject("Main Camera");
                camGO.tag = "MainCamera";
                camGO.transform.position = new Vector3(0f, 0f, -10f);
                var cam = camGO.AddComponent<Camera>();
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                camGO.AddComponent<AudioListener>();
            }

            var opening = Object.FindAnyObjectByType<OpeningCutscene>();
            if (opening == null) opening = new GameObject("Opening").AddComponent<OpeningCutscene>();
            opening.clip = clip;
            opening.nextScene = StageName;
            opening.nextLabel = label;
            opening.nextName = title;
            opening.menuScene = MenuName;
            opening.titleFont = font;
            opening.skipHint = "Hold Space to skip";
            EditorUtility.SetDirty(opening);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, path);
        }

        static void AddToSceneList(string openingPath, string menuPath)
        {
            List<EditorBuildSettingsScene> list = EditorBuildSettings.scenes.Where(s => s.path != openingPath).ToList();
            int menu = list.FindIndex(s => s.path == menuPath);
            list.Insert(menu + 1, new EditorBuildSettingsScene(openingPath, true));   // MainMenu tetap scene pertama
            EditorBuildSettings.scenes = list.ToArray();
            if (menu < 0) Debug.LogWarning("MainMenu belum ada di Scene List. Tambahkan dan taruh di urutan pertama.");
        }

        static bool SetNewGame(string menuPath, string target)
        {
            var scene = EditorSceneManager.OpenScene(menuPath, OpenSceneMode.Single);
            var menu = Object.FindAnyObjectByType<MainMenuController>();
            if (menu == null) { Debug.LogError("MainMenuController tidak ditemukan di scene MainMenu."); return false; }
            if (menu.newGameScene == target) return true;
            menu.newGameScene = target;
            EditorUtility.SetDirty(menu);
            EditorSceneManager.MarkSceneDirty(scene);
            return EditorSceneManager.SaveScene(scene);
        }

        static void Return(string path)
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path)) EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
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
