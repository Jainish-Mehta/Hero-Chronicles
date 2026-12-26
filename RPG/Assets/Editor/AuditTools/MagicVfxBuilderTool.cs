using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class MagicVfxBuilderTool
{
    private const string AnimFolder = "Assets/Animations/VFX";
    private const string PrefabFolder = "Assets/Prefabs/VFX";

    [MenuItem("Dungeon/Build Magic & Poison VFX Prefabs")]
    public static void BuildAllVfx()
    {
        EnsureFolder(AnimFolder);
        EnsureFolder(PrefabFolder);

        Dictionary<string, Sprite> skillsSprites = LoadSpriteMap("Skills");
        Dictionary<string, Sprite> poisonSprites = LoadSpriteMap("Posion");
        string poisonPrefix = "Posion";

        if (poisonSprites.Count == 0)
        {
            poisonSprites = LoadSpriteMap("Poison");
            poisonPrefix = "Poison";
        }

        List<string> report = new List<string>();

        // Target world sizes tuned to ~1.0-unit RedGoblin & BlueWarrior
        BuildVfx("Fireball_Projectile", CollectFramesSortedX(skillsSprites, "Skills_fire_", 0, 3), 12f, true, false, 0.80f, report);
        BuildVfx("Fireball_Explosion", CollectFramesSortedX(skillsSprites, "Skills_fire_", 4, 8), 12f, false, true, 1.85f, report);

        BuildVfx("Ice_Projectile", CollectFramesSortedX(skillsSprites, "Skills_ice_", 0, 1), 10f, true, false, 0.80f, report);
        BuildVfx("Ice_RingBurst", CollectFramesSortedX(skillsSprites, "Skills_ice_", 2, 3), 6f, false, true, 2.25f, report);
        BuildVfx("Ice_CrystalFreeze", CollectFramesSortedX(skillsSprites, "Skills_ice_", 4, 7), 10f, false, false, 1.60f, report);
        BuildVfx("Ice_CrystalShatter", CollectFramesSortedX(skillsSprites, "Skills_ice_", 8, 8), 5f, false, true, 1.60f, report);

        BuildVfx("Thunder_Strike", CollectFramesSortedX(skillsSprites, "Skills_thunder_", 0, 4), 8f, false, true, 3.45f, report);
        BuildVfx("Poison_Splash", CollectFramesSortedX(poisonSprites, $"{poisonPrefix}_", 0, 4), 12f, false, true, 1.15f, report);
        BuildVfx("Poison_Loop", CollectFramesSortedX(poisonSprites, $"{poisonPrefix}_", 5, 8), 8f, true, false, 0.85f, report);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        string summary = string.Join("\n• ", report);
        Debug.Log("[MagicVfxBuilderTool] Rebuild complete:\n• " + summary);
        EditorUtility.DisplayDialog(
            "VFX Prefabs Rebuilt & Scaled",
            "Updated all 9 clips & prefabs with normalized goblin-matched scale:\n\n• " + summary,
            "OK"
        );
    }

    private static void BuildVfx(
        string vfxName,
        List<Sprite> frames,
        float fps,
        bool loop,
        bool autoDestroy,
        float targetWorldSize,
        List<string> report)
    {
        if (frames.Count == 0)
        {
            report.Add($"SKIPPED {vfxName} (sprites not found)");
            return;
        }

        // Compute normalized scale from the largest frame so VFX never spawn oversized
        float maxFrameDim = 0.01f;
        foreach (Sprite s in frames)
        {
            if (s == null) continue;
            float dim = Mathf.Max(s.bounds.size.x, s.bounds.size.y);
            if (dim > maxFrameDim) maxFrameDim = dim;
        }
        float normalizedScale = Mathf.Clamp(targetWorldSize / maxFrameDim, 0.05f, 3f);

        // 1. Create or overwrite AnimationClip
        string clipPath = $"{AnimFolder}/{vfxName}.anim";
        AnimationClip clip = new AnimationClip { frameRate = fps };

        EditorCurveBinding binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
        ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[frames.Count + 1];

        for (int i = 0; i < frames.Count; i++)
        {
            keys[i] = new ObjectReferenceKeyframe
            {
                time = i / fps,
                value = frames[i]
            };
        }

        keys[frames.Count] = new ObjectReferenceKeyframe
        {
            time = frames.Count / fps,
            value = loop ? frames[0] : frames[frames.Count - 1]
        };

        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

        AnimationClipSettings clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
        clipSettings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, clipSettings);

        if (AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath) != null)
            AssetDatabase.DeleteAsset(clipPath);
        AssetDatabase.CreateAsset(clip, clipPath);

        // 2. Create AnimatorController
        string controllerPath = $"{AnimFolder}/{vfxName}.controller";
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath) != null)
            AssetDatabase.DeleteAsset(controllerPath);

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        AnimatorState state = controller.layers[0].stateMachine.AddState(vfxName);
        state.motion = clip;
        controller.layers[0].stateMachine.defaultState = state;
        EditorUtility.SetDirty(controller);

        // 3. Build Prefab with normalized scale
        GameObject tempGo = new GameObject(vfxName);
        try
        {
            tempGo.transform.localScale = new Vector3(normalizedScale, normalizedScale, 1f);

            SpriteRenderer sr = tempGo.AddComponent<SpriteRenderer>();
            sr.sprite = frames[0];
            sr.sortingOrder = 10;

            Animator anim = tempGo.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;

            VfxAutoDestroy vfxHelper = tempGo.AddComponent<VfxAutoDestroy>();
            vfxHelper.autoDestroy = autoDestroy;
            vfxHelper.lifetime = (frames.Count / fps) + 0.05f;

            string prefabPath = $"{PrefabFolder}/{vfxName}.prefab";
            PrefabUtility.SaveAsPrefabAsset(tempGo, prefabPath);
        }
        finally
        {
            Object.DestroyImmediate(tempGo);
        }

        report.Add($"{vfxName}: {frames.Count} frames, scale {normalizedScale:0.00}x (~{targetWorldSize:0.0}u)");
    }

    private static List<Sprite> CollectFramesSortedX(Dictionary<string, Sprite> map, string prefix, int startIndex, int endIndex)
    {
        List<Sprite> result = new List<Sprite>();
        for (int i = startIndex; i <= endIndex; i++)
        {
            if (map.TryGetValue(prefix + i, out Sprite sprite) && sprite != null)
                result.Add(sprite);
        }

        // Always order left-to-right on the sheet so animations never play backwards
        return result.OrderBy(s => s.rect.x).ToList();
    }

    private static Dictionary<string, Sprite> LoadSpriteMap(string textureName)
    {
        Dictionary<string, Sprite> map = new Dictionary<string, Sprite>();
        string[] guids = AssetDatabase.FindAssets($"t:Texture2D {textureName}");

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!Path.GetFileNameWithoutExtension(path).Equals(textureName, System.StringComparison.OrdinalIgnoreCase))
                continue;

            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(path);
            foreach (Object asset in subAssets)
            {
                if (asset is Sprite s)
                    map[s.name] = s;
            }
            if (map.Count > 0) break;
        }

        return map;
    }

    private static void EnsureFolder(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath)) return;

        string parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
        string folderName = Path.GetFileName(folderPath);
        if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            EnsureFolder(parent);

        AssetDatabase.CreateFolder(parent, folderName);
    }
}