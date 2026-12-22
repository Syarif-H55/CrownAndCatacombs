using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Tools > Character > Build Demon King Sprite Set
/// 1. Applies pixel-art import settings to every frame and portrait.
/// 2. Builds one AnimationClip per section and direction (Animations folder).
/// 3. Builds an AnimatorController with an 8-direction blend tree per section.
/// Safe to run again: existing clips and the controller are kept and updated in place.
/// </summary>
public static class DemonKingSpriteSetBuilder
{
    const string Root = "Assets/Game/Art/Characters/DemonKing";
    const string FramesDir = Root + "/Frames";
    const string PortraitsDir = Root + "/Portraits";
    const string ClipsDir = Root + "/Animations";
    const string ControllerPath = ClipsDir + "/DemonKing.controller";

    // Pixels Per Unit is copied from the Prince so both share one scale.
    const string PrinceFramesDir = "Assets/Game/Art/Characters/Prince/Frames";
    const float FallbackPixelsPerUnit = 32f;

    sealed class Section
    {
        public string Name;
        public bool Loop;
        public int[] DurationsMs;
    }

    static readonly Section[] Sections =
    {
        new Section { Name = "idle",   Loop = true,  DurationsMs = new[] { 250, 250, 250, 250 } },
        new Section { Name = "walk",   Loop = true,  DurationsMs = new[] { 125, 125, 125, 125, 125, 125 } },
        new Section { Name = "attack", Loop = false, DurationsMs = new[] { 90, 110, 220, 50, 70, 160, 120 } },
        new Section { Name = "hurt",   Loop = false, DurationsMs = new[] { 60, 90, 110, 90 } },
        new Section { Name = "dodge",  Loop = false, DurationsMs = new[] { 70, 60, 80, 80, 70 } },
        new Section { Name = "death",  Loop = false, DurationsMs = new[] { 70, 130, 130, 160, 420, 130, 130, 130, 130, 600 } },
    };

    static readonly string[] Directions =
        { "down", "down_left", "left", "up_left", "up", "up_right", "right", "down_right" };

    static readonly Vector2[] DirectionVectors =
    {
        new Vector2(0f, -1f), new Vector2(-0.7071f, -0.7071f), new Vector2(-1f, 0f), new Vector2(-0.7071f, 0.7071f),
        new Vector2(0f, 1f),  new Vector2(0.7071f, 0.7071f),   new Vector2(1f, 0f),  new Vector2(0.7071f, -0.7071f),
    };

    [MenuItem("Tools/Character/Build Demon King Sprite Set")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder(FramesDir))
        {
            EditorUtility.DisplayDialog("Demon King", "Folder not found:\n" + FramesDir, "OK");
            return;
        }

        float ppu = FindPixelsPerUnit();
        ApplyImportSettings(FramesDir, ppu, true);
        if (AssetDatabase.IsValidFolder(PortraitsDir)) ApplyImportSettings(PortraitsDir, ppu, false);

        if (!AssetDatabase.IsValidFolder(ClipsDir)) AssetDatabase.CreateFolder(Root, "Animations");

        var clips = new Dictionary<string, AnimationClip[]>();
        var problems = new List<string>();
        foreach (Section section in Sections)
        {
            var set = new AnimationClip[Directions.Length];
            for (int i = 0; i < Directions.Length; i++) set[i] = BuildClip(section, Directions[i], problems);
            clips[section.Name] = set;
        }

        if (problems.Count > 0)
        {
            Debug.LogError("Demon King build stopped, missing frames:\n" + string.Join("\n", problems));
            return;
        }

        bool created = false;
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) == null)
        {
            BuildController(clips);
            created = true;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Demon King sprite set built: " + Sections.Length * Directions.Length + " clips, PPU " + ppu +
                  (created ? ", controller created." : ", existing controller kept."));
    }

    static float FindPixelsPerUnit()
    {
        if (AssetDatabase.IsValidFolder(PrinceFramesDir))
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { PrinceFramesDir }))
            {
                var importer = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as TextureImporter;
                if (importer != null && importer.textureType == TextureImporterType.Sprite)
                    return importer.spritePixelsPerUnit;
            }
        }
        Debug.LogWarning("Prince frames not found, using PPU " + FallbackPixelsPerUnit + " for the Demon King.");
        return FallbackPixelsPerUnit;
    }

    static void ApplyImportSettings(string folder, float ppu, bool feetPivot)
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string guid in guids)
            {
                var importer = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as TextureImporter;
                if (importer == null) continue;

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = ppu;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;

                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)(feetPivot ? SpriteAlignment.BottomCenter : SpriteAlignment.Center);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
    }

    static AnimationClip BuildClip(Section section, string direction, List<string> problems)
    {
        int count = section.DurationsMs.Length;
        var keys = new ObjectReferenceKeyframe[count + 1];
        float time = 0f;
        for (int i = 0; i < count; i++)
        {
            string path = FramesDir + "/" + section.Name + "/" + section.Name + "_" + direction + "_" + i.ToString("00") + ".png";
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) problems.Add(path);
            keys[i] = new ObjectReferenceKeyframe { time = time, value = sprite };
            time += section.DurationsMs[i] / 1000f;
        }
        // Closing key, so the last frame stays on screen for its full duration.
        keys[count] = new ObjectReferenceKeyframe { time = time, value = keys[count - 1].value };

        string clipPath = ClipsDir + "/DemonKing_" + section.Name + "_" + direction + ".anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
        bool isNew = clip == null;
        if (isNew) clip = new AnimationClip();

        clip.frameRate = 100f;
        EditorCurveBinding binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

        AnimationClipSettings clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
        clipSettings.loopTime = section.Loop;
        AnimationUtility.SetAnimationClipSettings(clip, clipSettings);

        if (isNew) AssetDatabase.CreateAsset(clip, clipPath);
        else EditorUtility.SetDirty(clip);
        return clip;
    }

    static void BuildController(Dictionary<string, AnimationClip[]> clips)
    {
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter("MoveX", AnimatorControllerParameterType.Float);
        controller.AddParameter(new AnimatorControllerParameter
        {
            name = "MoveY", type = AnimatorControllerParameterType.Float, defaultFloat = -1f
        });
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Hurt", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Dodge", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Death", AnimatorControllerParameterType.Trigger);

        var states = Sections.ToDictionary(s => s.Name, s => AddBlendState(controller, s.Name, clips[s.Name]));
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        machine.defaultState = states["idle"];

        Configure(states["idle"].AddTransition(states["walk"])).AddCondition(AnimatorConditionMode.Greater, 0.01f, "Speed");
        Configure(states["walk"].AddTransition(states["idle"])).AddCondition(AnimatorConditionMode.Less, 0.01f, "Speed");

        AddAction(states, "attack", "Attack", "idle", "walk");
        AddAction(states, "dodge", "Dodge", "idle", "walk");
        AddAction(states, "hurt", "Hurt", "idle", "walk", "attack", "dodge");
        foreach (string name in new[] { "attack", "dodge", "hurt" })
        {
            AnimatorStateTransition back = Configure(states[name].AddTransition(states["idle"]));
            back.hasExitTime = true;
            back.exitTime = 1f;
        }

        // Death can interrupt anything and has no way out: the last frame stays.
        AddAction(states, "death", "Death", "idle", "walk", "attack", "dodge", "hurt");
        EditorUtility.SetDirty(controller);
    }

    static AnimatorState AddBlendState(AnimatorController controller, string name, AnimationClip[] clips)
    {
        BlendTree tree;
        AnimatorState state = controller.CreateBlendTreeInController(name, out tree);
        tree.blendType = BlendTreeType.SimpleDirectional2D;
        tree.blendParameter = "MoveX";
        tree.blendParameterY = "MoveY";
        for (int i = 0; i < clips.Length; i++) tree.AddChild(clips[i], DirectionVectors[i]);
        return state;
    }

    static void AddAction(Dictionary<string, AnimatorState> states, string target, string trigger, params string[] from)
    {
        foreach (string source in from)
            Configure(states[source].AddTransition(states[target])).AddCondition(AnimatorConditionMode.If, 0f, trigger);
    }

    static AnimatorStateTransition Configure(AnimatorStateTransition transition)
    {
        transition.hasExitTime = false;
        transition.hasFixedDuration = true;
        transition.duration = 0f;
        return transition;
    }
}
