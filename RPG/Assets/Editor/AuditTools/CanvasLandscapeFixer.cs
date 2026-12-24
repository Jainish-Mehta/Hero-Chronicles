using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class CanvasLandscapeFixer
{
    private static readonly Dictionary<string, int> SortOrderByName = new Dictionary<string, int>
    {
        // Tier 1: HUD & Controls
        { "Game UI", 5 },
        { "ExpCanvas", 5 },
        { "Character Switch", 5 },
        { "MobileControls", 10 },
        { "MenuToggle", 10 },

        // Tier 2: Bars
        { "Inventory Canvas", 15 },
        { "MenuBar", 20 },

        // Tier 3: Modal Panels
        { "StatsCanvas", 30 },
        { "SkillCanvas", 30 },
        { "QuestCanvas", 35 },
        { "Shop Canvas", 40 },
        { "DialogueCanvas", 45 },

        // Tier 4: System Overlays
        { "PlayerRespanCanvas", 90 },
        { "Black (1)", 100 },
        { "Black", 100 }
    };

    [MenuItem("Dungeon/Audit/Fix Screen-Space Canvases (16:9 Landscape)")]
    public static void FixCanvasesInActiveScene()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        if (!activeScene.IsValid())
        {
            Debug.LogWarning("[CanvasLandscapeFixer] No valid active scene.");
            return;
        }

        int updatedCount = 0;
        int skippedWorldSpace = 0;

        foreach (GameObject root in activeScene.GetRootGameObjects())
        {
            Canvas[] canvases = root.GetComponentsInChildren<Canvas>(true);
            foreach (Canvas canvas in canvases)
            {
                if (canvas.renderMode == RenderMode.WorldSpace)
                {
                    skippedWorldSpace++;
                    continue;
                }

                // 1. Standardize CanvasScaler for 16:9 landscape adaptation
                CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
                if (scaler == null)
                {
                    scaler = Undo.AddComponent<CanvasScaler>(canvas.gameObject);
                }

                Undo.RecordObject(scaler, "Fix CanvasScaler 16:9 Landscape");
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
                EditorUtility.SetDirty(scaler);

                // 2. Apply Sort Order tier if matched
                if (SortOrderByName.TryGetValue(canvas.gameObject.name, out int targetOrder))
                {
                    Undo.RecordObject(canvas, "Fix Canvas Sort Order");
                    canvas.overrideSorting = true;
                    canvas.sortingOrder = targetOrder;
                    EditorUtility.SetDirty(canvas);
                }

                updatedCount++;
            }
        }

        EditorSceneManager.MarkSceneDirty(activeScene);
        Debug.Log($"[CanvasLandscapeFixer] Updated {updatedCount} Screen-Space canvases for 16:9 landscape (skipped {skippedWorldSpace} World-Space canvases). Save the scene (Ctrl+S) to keep changes.");
    }
}
