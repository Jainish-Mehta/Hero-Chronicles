using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class StatsGreenOutlineTool
{
    private const string MaterialName = "StatsBlackOutline";

    [MenuItem("Dungeon/Audit/Create Black-Outline Material for Green Stat Text", false, 34)]
    public static void CreateOrUpdateBlackOutlineMaterial()
    {
        StatsUI statsUI = Object.FindAnyObjectByType<StatsUI>(FindObjectsInactive.Include);
        TMP_Text templateTmp = null;

        if (statsUI != null && statsUI.statsSlots != null)
        {
            foreach (GameObject slot in statsUI.statsSlots)
            {
                if (slot != null)
                {
                    templateTmp = slot.GetComponentInChildren<TMP_Text>(true);
                    if (templateTmp != null && templateTmp.fontSharedMaterial != null)
                        break;
                }
            }
        }

        if (templateTmp == null || templateTmp.fontSharedMaterial == null)
        {
            Debug.LogError("[StatsOutline] Could not find a StatsSlot TMP_Text with a font material in the active scene.");
            return;
        }

        ShaderUtilities.GetShaderPropertyIDs();

        string subPath = (TMP_Settings.defaultFontAssetPath ?? string.Empty).Replace('\\', '/').Trim('/');
        string targetFolder = string.IsNullOrEmpty(subPath)
            ? "Assets/Resources/Fonts & Materials"
            : $"Assets/Resources/{subPath}";

        EnsureFolderExists(targetFolder);
        string assetPath = $"{targetFolder}/{MaterialName}.mat";

        Material sourceMat = templateTmp.fontSharedMaterial;
        Material targetMat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);

        if (targetMat == null)
        {
            targetMat = new Material(sourceMat) { name = MaterialName };
            AssetDatabase.CreateAsset(targetMat, assetPath);
        }
        else
        {
            targetMat.shader = sourceMat.shader;
            targetMat.CopyPropertiesFromMaterial(sourceMat);
        }

        // Force black outline and black underlay so no white border or glow leaks through
        targetMat.EnableKeyword("OUTLINE_ON");
        if (targetMat.HasProperty(ShaderUtilities.ID_OutlineColor))
            targetMat.SetColor(ShaderUtilities.ID_OutlineColor, Color.black);

        float currentWidth = targetMat.HasProperty(ShaderUtilities.ID_OutlineWidth)
            ? targetMat.GetFloat(ShaderUtilities.ID_OutlineWidth)
            : 0.25f;
        if (targetMat.HasProperty(ShaderUtilities.ID_OutlineWidth))
            targetMat.SetFloat(ShaderUtilities.ID_OutlineWidth, Mathf.Max(0.28f, currentWidth));

        if (targetMat.HasProperty(ShaderUtilities.ID_UnderlayColor))
            targetMat.SetColor(ShaderUtilities.ID_UnderlayColor, Color.black);

        EditorUtility.SetDirty(targetMat);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // Wire direct reference onto StatsUI so runtime registration never fails
        if (statsUI != null)
        {
            Undo.RecordObject(statsUI, "Wire StatsBlackOutline Material");
            statsUI.blackOutlineMaterial = targetMat;
            EditorUtility.SetDirty(statsUI);

            Scene scene = SceneManager.GetActiveScene();
            if (scene.IsValid()) EditorSceneManager.MarkSceneDirty(scene);
        }

        Debug.Log(
            $"[StatsOutline] Saved & wired '{assetPath}' onto StatsUI " +
            $"(Shader='{targetMat.shader.name}', OutlineWidth={targetMat.GetFloat(ShaderUtilities.ID_OutlineWidth):0.##}). Press Ctrl+S."
        );
    }

    private static void EnsureFolderExists(string folderPath)
    {
        string[] parts = folderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = $"{current}/{parts[i]}";
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }
}