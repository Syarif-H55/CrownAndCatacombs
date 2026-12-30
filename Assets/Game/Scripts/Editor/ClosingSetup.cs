using System.Collections.Generic;
using System.IO;
using System.Linq;
using CrownCatacombs.Core;
using CrownCatacombs.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Video;

namespace CrownCatacombs.EditorTools
{
    // Tools > Story > Pasang Closing : membuat scene Closing, memasukkannya ke Scene List setelah Stage3,
    //                                  lalu mengarahkan pintu keluar Stage 3 ke scene itu. Aman dijalankan berulang kali.
    // Tools > Story > Lepas Closing  : Stage 3 kembali langsung ke Main Menu. File closing tidak dihapus.
    // Pemutar videonya memakai OpeningCutscene, jadi paket opening harus sudah terpasang.
    // Kalau Tools > Stage > Setup Stage Flow dijalankan lagi, Stage 3 kembali ke Main Menu;
    // jalankan Pasang Closing sekali lagi.
    public static class ClosingSetup
    {
        const string VideoPath = "Assets/Game/Video/Closing.mp4";
        const string SceneName = "Closing";
        const string StageName = "Stage3";
        const string MenuName = "MainMenu";

        [MenuItem("Tools/Story/Pasang Closing (Stage 3 > Closing > Main Menu)")]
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
            string stagePath = FindScene(StageName);
            if (stagePath == null) { Debug.LogError("Scene Stage3 tidak ditemukan."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            string returnTo = EditorSceneManager.GetActiveScene().path;
            string closingPath = FindScene(SceneName) ?? Path.GetDirectoryName(stagePath).Replace('\\', '/') + "/" + SceneName + ".unity";

            Font font;
            if (!PointStage(stagePath, SceneName, out font)) { Return(returnTo); return; }
            BuildScene(closingPath, clip, font);
            AddToSceneList(closingPath, stagePath);

            Return(returnTo);
            Debug.Log("Closing terpasang: Stage 3 > Closing > Main Menu. Tes cepat: buka scene Stage3, tekan Play, lalu F9.");
        }

        [MenuItem("Tools/Story/Lepas Closing (Stage 3 > Main Menu)")]
        public static void Uninstall()
        {
            if (Application.isPlaying) { Debug.LogError("Hentikan Play dulu."); return; }
            string stagePath = FindScene(StageName);
            if (stagePath == null) { Debug.LogError("Scene Stage3 tidak ditemukan."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string returnTo = EditorSceneManager.GetActiveScene().path;
            Font font;
            bool ok = PointStage(stagePath, "", out font);
            Return(returnTo);
            if (ok) Debug.Log("Closing dilepas: Stage 3 langsung ke Main Menu.");
        }

        // nextScene kosong berarti StageFlow kembali ke main menu.
        static bool PointStage(string stagePath, string target, out Font font)
        {
            font = null;
            var scene = EditorSceneManager.OpenScene(stagePath, OpenSceneMode.Single);
            var flow = Object.FindAnyObjectByType<StageFlow>();
            if (flow == null) { Debug.LogError("StageFlow tidak ditemukan di Stage3. Jalankan Tools > Stage > Setup Stage Flow dulu."); return false; }
            font = flow.titleFont;
            if (flow.nextScene == target) return true;
            flow.nextScene = target;
            flow.nextLabel = "";
            flow.nextName = "";
            EditorUtility.SetDirty(flow);
            EditorSceneManager.MarkSceneDirty(scene);
            return EditorSceneManager.SaveScene(scene);
        }

        static void BuildScene(string path, VideoClip clip, Font font)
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

            var cutscene = Object.FindAnyObjectByType<OpeningCutscene>();
            if (cutscene == null) cutscene = new GameObject("Closing").AddComponent<OpeningCutscene>();
            cutscene.clip = clip;
            cutscene.nextScene = MenuName;
            cutscene.nextLabel = "";                 // tanpa layar judul saat kembali ke menu
            cutscene.nextName = "";
            cutscene.menuScene = MenuName;
            cutscene.titleFont = font;
            cutscene.skipHint = "Hold Space to skip";
            EditorUtility.SetDirty(cutscene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, path);
        }

        static void AddToSceneList(string closingPath, string stagePath)
        {
            List<EditorBuildSettingsScene> list = EditorBuildSettings.scenes.Where(s => s.path != closingPath).ToList();
            int stage = list.FindIndex(s => s.path == stagePath);
            list.Insert(stage >= 0 ? stage + 1 : list.Count, new EditorBuildSettingsScene(closingPath, true));
            EditorBuildSettings.scenes = list.ToArray();
            if (stage < 0) Debug.LogWarning("Stage3 belum ada di Scene List. Tambahkan lewat File > Build Profiles.");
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
