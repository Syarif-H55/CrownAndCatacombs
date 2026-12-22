using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Tools > Character > Build Cultist Prefab
/// 1. Applies pixel-art import settings to every frame and the shadow.
/// 2. Builds one AnimationClip per section and an AnimatorController.
/// 3. Builds CultistOrb.prefab (the glowing orb) and Cultist.prefab.
/// Safe to run again: clips are updated in place, the controller and prefab are kept
/// (delete a prefab first if you want a fresh one with default values).
/// </summary>
public static class CultistPrefabBuilder
{
    const string Root = "Assets/Game/Art/Characters/Cultist";
    const string FramesDir = Root + "/Frames";
    const string ShadowPath = Root + "/Shadow/cultist_shadow.png";
    const string ClipsDir = Root + "/Animations";
    const string ControllerPath = ClipsDir + "/Cultist.controller";
    const string PrefabPath = Root + "/Cultist.prefab";
    const string OrbDir = Root + "/Orb";
    const string OrbPrefabPath = Root + "/CultistOrb.prefab";
    const string OrbMaterialPath = OrbDir + "/CultistOrbUnlit.mat";

    // Pixels Per Unit is copied from the Prince so both share one scale.
    const string PrinceFramesDir = "Assets/Game/Art/Characters/Prince/Frames";
    const float FallbackPixelsPerUnit = 32f;

    sealed class Section
    {
        public string Name;
        public bool Loop;
        public int[] Frames;      // frame numbers in play order, a frame may repeat
        public int[] DurationsMs;
    }

    static readonly Section[] Sections =
    {
        new Section { Name = "idle", Loop = true, Frames = new[] { 0, 1, 2, 3 }, DurationsMs = new[] { 220, 220, 220, 220 } },
        new Section { Name = "walk", Loop = true, Frames = new[] { 0, 1, 2, 3, 4, 5 }, DurationsMs = new[] { 110, 110, 110, 110, 110, 110 } },
        // Raise 0.12 s, blink red 0.5 s (frames 2 and 1 alternate), cast, hold, recover.
        new Section
        {
            Name = "attack", Loop = false,
            Frames =      new[] {   0,  2,  1,  2,  1,  2,  1,  3,  4,   5 },
            DurationsMs = new[] { 120, 90, 80, 90, 80, 90, 70, 60, 170, 200 }
        },
        new Section { Name = "hurt", Loop = false, Frames = new[] { 0, 1, 2 }, DurationsMs = new[] { 60, 90, 70 } },
        new Section { Name = "death", Loop = false, Frames = new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 }, DurationsMs = new[] { 60, 90, 90, 80, 70, 80, 80, 90, 400 } },
    };

    [MenuItem("Tools/Character/Build Cultist Prefab")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder(FramesDir))
        {
            EditorUtility.DisplayDialog("Cultist", "Folder not found:\n" + FramesDir, "OK");
            return;
        }

        float ppu = FindPixelsPerUnit();
        ApplyImportSettings(FramesDir, ppu, true);
        ApplyImportSettings(Root + "/Shadow", ppu, false);
        ApplyImportSettings(OrbDir, ppu, false);

        if (!AssetDatabase.IsValidFolder(ClipsDir)) AssetDatabase.CreateFolder(Root, "Animations");

        var problems = new List<string>();
        var clips = Sections.ToDictionary(s => s.Name, s => BuildClip(s, problems));
        if (problems.Count > 0)
        {
            Debug.LogError("Cultist build stopped, missing frames:\n" + string.Join("\n", problems));
            return;
        }

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null) controller = BuildController(clips);

        bool created = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null;
        var orbObject = AssetDatabase.LoadAssetAtPath<GameObject>(OrbPrefabPath);
        if (orbObject == null) orbObject = BuildOrbPrefab(ppu);
        if (created) BuildPrefab(controller, orbObject.GetComponent<CultistOrb>(), ppu);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Cultist built, PPU " + ppu + (created ? ". Prefab: " + PrefabPath : ". Existing prefab kept."));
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
        Debug.LogWarning("Prince frames not found, using PPU " + FallbackPixelsPerUnit + " for the Cultist.");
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

    static AnimationClip BuildClip(Section section, List<string> problems)
    {
        int count = section.DurationsMs.Length;
        var keys = new ObjectReferenceKeyframe[count + 1];
        float time = 0f;
        for (int i = 0; i < count; i++)
        {
            string path = FramesDir + "/" + section.Name + "/" + section.Name + "_" + section.Frames[i].ToString("00") + ".png";
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) problems.Add(path);
            keys[i] = new ObjectReferenceKeyframe { time = time, value = sprite };
            time += section.DurationsMs[i] / 1000f;
        }
        // Closing key, so the last frame stays on screen for its full duration.
        keys[count] = new ObjectReferenceKeyframe { time = time, value = keys[count - 1].value };

        string clipPath = ClipsDir + "/Cultist_" + section.Name + ".anim";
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

    static AnimatorController BuildController(Dictionary<string, AnimationClip> clips)
    {
        // No transitions on purpose: CultistEnemy picks the state with Animator.Play.
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        foreach (Section section in Sections)
        {
            AnimatorState state = machine.AddState(section.Name);
            state.motion = clips[section.Name];
            if (section.Name == "idle") machine.defaultState = state;
        }
        EditorUtility.SetDirty(controller);
        return controller;
    }

    static void BuildPrefab(AnimatorController controller, CultistOrb orb, float ppu)
    {
        var root = new GameObject("Cultist");
        try
        {
            var sprite = root.AddComponent<SpriteRenderer>();
            sprite.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(FramesDir + "/idle/idle_00.png");
            sprite.spriteSortPoint = SpriteSortPoint.Pivot;
            UseSceneLighting(sprite);
            root.AddComponent<Animator>().runtimeAnimatorController = controller;

            var body = root.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            // Only the feet are solid, as usual in top-down games.
            var feet = root.AddComponent<CapsuleCollider2D>();
            feet.direction = CapsuleDirection2D.Horizontal;
            feet.size = new Vector2(20f, 10f) / ppu;
            feet.offset = new Vector2(0f, 5f) / ppu;

            // Body trigger for the player's sword.
            var hurtbox = root.AddComponent<BoxCollider2D>();
            hurtbox.isTrigger = true;
            hurtbox.size = new Vector2(22f, 44f) / ppu;
            hurtbox.offset = new Vector2(0f, 24f) / ppu;

            var shadow = new GameObject("Shadow");
            shadow.transform.SetParent(root.transform, false);
            shadow.transform.localPosition = new Vector3(0f, 2f / ppu, 0f);
            var shadowSprite = shadow.AddComponent<SpriteRenderer>();
            shadowSprite.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ShadowPath);
            shadowSprite.sortingOrder = -1;
            UseSceneLighting(shadowSprite);

            // Distances are set from pixels, so they fit whatever scale the Prince uses.
            // One tile is taken as 32 pixels: change TilePixels if your tiles differ.
            const float TilePixels = 32f;
            var enemy = root.AddComponent<CultistEnemy>();
            enemy.orbPrefab = orb;
            enemy.moveSpeed = 40f / ppu;
            enemy.minDistance = 2f * TilePixels / ppu;
            enemy.maxDistance = 4f * TilePixels / ppu;
            enemy.detectRange = 8f * TilePixels / ppu;
            enemy.loseRange = 11f * TilePixels / ppu;
            enemy.castOffset = new Vector2(35f, 39f) / ppu;
            enemy.hitKnockback = 8f / ppu;
            enemy.parryKnockback = 32f / ppu;

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static GameObject BuildOrbPrefab(float ppu)
    {
        var root = new GameObject("CultistOrb");
        try
        {
            Sprite[] fly = LoadSprites("fly", 4);
            var sprite = root.AddComponent<SpriteRenderer>();
            sprite.sprite = fly[0];
            sprite.sortingOrder = 2;
            sprite.sharedMaterial = UnlitMaterial();

            var body = root.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var hitbox = root.AddComponent<CircleCollider2D>();
            hitbox.isTrigger = true;
            hitbox.radius = 5f / ppu;

            var glow = new GameObject("Glow");
            glow.transform.SetParent(root.transform, false);
            var halo = glow.AddComponent<SpriteRenderer>();
            halo.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(OrbDir + "/orb_glow.png");
            halo.sortingOrder = 1;
            halo.sharedMaterial = UnlitMaterial();
            AddLight2D(glow, 80f / ppu);

            var orb = root.AddComponent<CultistOrb>();
            orb.speed = 128f / ppu;
            orb.flyFrames = fly;
            orb.burstFrames = LoadSprites("burst", 4);
            orb.glow = glow;

            return PrefabUtility.SaveAsPrefabAsset(root, OrbPrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static Sprite[] LoadSprites(string name, int count)
    {
        var sprites = new Sprite[count];
        for (int i = 0; i < count; i++)
            sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(OrbDir + "/orb_" + name + "_" + i.ToString("00") + ".png");
        return sprites;
    }

    // Characters use the project's own 2D material, so they darken like everything else in the dungeon.
    static void UseSceneLighting(SpriteRenderer renderer)
    {
        RenderPipelineAsset pipeline = GraphicsSettings.defaultRenderPipeline;
        if (pipeline != null && pipeline.default2DMaterial != null) renderer.sharedMaterial = pipeline.default2DMaterial;
    }

    // The orb ignores scene light, so it stays bright in the dark.
    static Material UnlitMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(OrbMaterialPath);
        if (material != null) return material;
        Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        material = new Material(shader);
        AssetDatabase.CreateAsset(material, OrbMaterialPath);
        return material;
    }

    // Light2D exists only in projects with URP, so it is looked up by name instead of referenced.
    static void AddLight2D(GameObject target, float radius)
    {
        System.Type type = TypeCache.GetTypesDerivedFrom<Behaviour>()
            .FirstOrDefault(t => t.FullName == "UnityEngine.Rendering.Universal.Light2D");
        if (type == null) return;
        Component light = target.AddComponent(type);
        System.Reflection.PropertyInfo kind = type.GetProperty("lightType");
        if (kind != null && kind.CanWrite) kind.SetValue(light, System.Enum.Parse(kind.PropertyType, "Point"), null);
        SetProperty(light, "color", new Color(0.66f, 0.33f, 0.97f));
        SetProperty(light, "intensity", 1.2f);
        SetProperty(light, "pointLightInnerRadius", 0f);
        SetProperty(light, "pointLightOuterRadius", radius);
    }

    static void SetProperty(Component target, string name, object value)
    {
        System.Reflection.PropertyInfo property = target.GetType().GetProperty(name);
        if (property != null && property.CanWrite) property.SetValue(target, value, null);
    }
}
