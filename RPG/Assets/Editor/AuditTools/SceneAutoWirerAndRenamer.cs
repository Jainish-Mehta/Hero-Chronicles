using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SceneAutoWirerAndRenamer
{
    public static void AutoAssignInspectorFields()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid())
        {
            Debug.LogWarning("[SceneAutoWirer] No active scene loaded.");
            return;
        }

        Undo.SetCurrentGroupName("Auto-Assign Safe Inspector Fields");
        int undoGroup = Undo.GetCurrentGroup();
        int fixes = 0;

        // 1. Wire UIManager HUD auto-hide references
        Transform uiManagerTr = FindByPath(scene, "===Camera===/MANAGER FOLDER/UIManager");
        if (uiManagerTr != null)
        {
            Component uiManager = uiManagerTr.GetComponent("UIManager");
            if (uiManager != null)
            {
                using (SerializedObject so = new SerializedObject(uiManager))
                {
                    fixes += AssignObjectIfNull(so, "mobileControls", FindByPath(scene, "===Camera===/Player/MobileControls")?.gameObject);
                    fixes += AssignObjectIfNull(so, "characterSwitchHud", FindByPath(scene, "===Camera===/Player/Character Switch")?.gameObject);
                    fixes += AssignObjectIfNull(so, "inventoryHud", FindByPath(scene, "===Camera===/MANAGER FOLDER/UIManager/Inventory Canvas")?.gameObject);
                    so.ApplyModifiedProperties();
                }
            }
        }

        // 2. Copy ShopSlots (0) InfoButton wiring into ShopSlots (4..7)
        Transform itemPanel = FindByPath(scene, "SCENE FOLDER/Shop Canvas/ShopPanel/ItemPanel");
        if (itemPanel != null && itemPanel.childCount > 1)
        {
            Component templateInfo = itemPanel.GetChild(0).Find("InfoButton")?.GetComponent("InfoButton");
            if (templateInfo != null)
            {
                using (SerializedObject srcSo = new SerializedObject(templateInfo))
                {
                    for (int i = 1; i < itemPanel.childCount; i++)
                    {
                        Component targetInfo = itemPanel.GetChild(i).Find("InfoButton")?.GetComponent("InfoButton");
                        if (targetInfo == null) continue;

                        using (SerializedObject dstSo = new SerializedObject(targetInfo))
                        {
                            fixes += CopyObjPropIfNull(srcSo, dstSo, "infoCanvas");
                            fixes += CopyObjPropIfNull(srcSo, dstSo, "itemName");
                            fixes += CopyObjPropIfNull(srcSo, dstSo, "itemDescription");
                            fixes += CopyObjArrayIfEmpty(srcSo, dstSo, "itemBuffs");
                            dstSo.ApplyModifiedProperties();
                        }
                    }
                }
            }
        }

        // 3. Reconcile StatsCanvas -> StatsManager defaults (maxHealth 20, damageLimit 999)
        Transform statsCanvasTr = FindByPath(scene, "===Camera===/MANAGER FOLDER/UIManager/StatsCanvas");
        if (statsCanvasTr != null)
        {
            Component statsMgr = statsCanvasTr.GetComponent("StatsManager");
            if (statsMgr != null)
            {
                using (SerializedObject so = new SerializedObject(statsMgr))
                {
                    fixes += SetIntIfDifferent(so, "maxHealth", 20);
                    fixes += SetIntIfDifferent(so, "currentHealth", 20);
                    fixes += SetIntIfDifferent(so, "damageLimit", 999);
                    so.ApplyModifiedProperties();
                }
            }
        }

        // 4. Enable disabled AudioListener on Main Camera
        Transform mainCamTr = FindByPath(scene, "===Camera===/Main Camera");
        if (mainCamTr != null)
        {
            AudioListener listener = mainCamTr.GetComponent<AudioListener>();
            if (listener != null && !listener.enabled)
            {
                Undo.RecordObject(listener, "Enable Main Camera AudioListener");
                listener.enabled = true;
                fixes++;
            }
        }

        // 5. Remove deprecated NewQuestManager from QuestCanvas
        Transform questCanvasTr = FindByPath(scene, "===Camera===/MANAGER FOLDER/UIManager/QuestCanvas");
        if (questCanvasTr != null)
        {
            Component oldNewQm = questCanvasTr.GetComponent("NewQuestManager");
            if (oldNewQm != null)
            {
                Undo.DestroyObjectImmediate(oldNewQm);
                fixes++;
            }
        }

        // 6. Remove disabled duplicate ShopInteraction components on House1 1_0
        string[] housePaths =
        {
            "SCENE FOLDER/Terrain/SHOPs/Shop/House1 1_0",
            "SCENE FOLDER/Terrain/SHOPs/Shop (1)/House1 1_0"
        };
        foreach (string path in housePaths)
        {
            Transform houseTr = FindByPath(scene, path);
            if (houseTr == null) continue;

            Component dupShop = houseTr.GetComponent("ShopInteraction");
            if (dupShop is Behaviour b && !b.enabled)
            {
                Undo.DestroyObjectImmediate(dupShop);
                fixes++;
            }
        }

        Undo.CollapseUndoOperations(undoGroup);
        if (fixes > 0) EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[SceneAutoWirer] Applied {fixes} Inspector assignment/cleanup fixes. Press Ctrl+S to save (Ctrl+Z to undo).");
    }

    public static void AutoRenameSafeDuplicates()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid())
        {
            Debug.LogWarning("[SceneAutoWirer] No active scene loaded.");
            return;
        }

        Undo.SetCurrentGroupName("Auto-Rename Safe Hierarchy Duplicates");
        int undoGroup = Undo.GetCurrentGroup();
        int renamed = 0;

        // Specific descriptive NPC renames (safe: no GameObject.Find uses these names)
        renamed += RenameExact(scene, "ALL NPCs/Wanderer NPCs /NPC (1)", "NPC_Wanderer_Bob");
        renamed += RenameExact(scene, "ALL NPCs/Colored NPCs/Fetch Item/YellowNPC", "Solomon_FetchItem");
        renamed += RenameExact(scene, "ALL NPCs/Colored NPCs/Collect Some Materials/YellowNPC (1)", "Solomon_GatherMaterials");

        // Ordered numbered renames for repeated siblings
        renamed += RenameChildrenSequentially(scene, "ENEMY FOLDER/Enemies", "RedGoblin");
        renamed += RenameChildrenSequentially(scene, "ENEMY FOLDER/Enemy Respawn Points", "EnemyRespawn");
        renamed += RenameChildrenSequentially(scene, "===Camera===/MANAGER FOLDER/UIManager/QuestCanvas/QuestLog/QuestSlots", "QuestSlot");
        renamed += RenameChildrenSequentially(scene, "===Camera===/MANAGER FOLDER/UIManager/StatsCanvas/StatsPanel/TitleBanner/TextPanel", "StatsSlot");
        renamed += RenameChildrenSequentially(scene, "===Camera===/MANAGER FOLDER/UIManager/Inventory Canvas/ItemSlots", "InventorySlot");
        renamed += RenameChildrenSequentially(scene, "SCENE FOLDER/Shop Canvas/ShopPanel/ItemPanel", "ShopSlot");
        renamed += RenameChildrenSequentially(scene, "SCENE FOLDER/Terrain/SHOPs", "Shop");

        // Teleport points only (skip Black fade canvas inside Teleport)
        renamed += RenameMatchingChildren(scene, "SCENE FOLDER/Terrain/Teleport", "TeleportPoint", "TeleportPoint");

        // Consumable world pickups
        renamed += RenameChildrenSequentially(scene, "SCENE FOLDER/Consumable Items/Wood", "Wood");
        renamed += RenameChildrenSequentially(scene, "SCENE FOLDER/Consumable Items/Bones", "Bone");
        renamed += RenameChildrenSequentially(scene, "SCENE FOLDER/Consumable Items/Steak", "Steak");
        renamed += RenameChildrenSequentially(scene, "SCENE FOLDER/Consumable Items/Mushroom", "Mushroom");
        renamed += RenameChildrenSequentially(scene, "SCENE FOLDER/Consumable Items/Pumpkin", "Pumpkin");

        Undo.CollapseUndoOperations(undoGroup);
        if (renamed > 0) EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[SceneAutoWirer] Safely renamed {renamed} objects. Press Ctrl+S to save (Ctrl+Z to undo).");
    }

    private static int RenameExact(Scene scene, string path, string newName)
    {
        Transform tr = FindByPath(scene, path);
        if (tr == null || tr.gameObject.name == newName) return 0;

        Undo.RecordObject(tr.gameObject, "Auto Rename Object");
        tr.gameObject.name = newName;
        return 1;
    }

    private static int RenameChildrenSequentially(Scene scene, string parentPath, string prefix)
    {
        Transform parent = FindByPath(scene, parentPath);
        if (parent == null) return 0;

        int count = 0;
        for (int i = 0; i < parent.childCount; i++)
        {
            GameObject child = parent.GetChild(i).gameObject;
            string targetName = $"{prefix}_{i + 1:D2}";
            if (child.name == targetName) continue;

            Undo.RecordObject(child, "Auto Rename Child");
            child.name = targetName;
            count++;
        }
        return count;
    }

    private static int RenameMatchingChildren(Scene scene, string parentPath, string requiredComponentName, string prefix)
    {
        Transform parent = FindByPath(scene, parentPath);
        if (parent == null) return 0;

        int index = 1;
        int count = 0;
        for (int i = 0; i < parent.childCount; i++)
        {
            GameObject child = parent.GetChild(i).gameObject;
            if (child.GetComponent(requiredComponentName) == null) continue;

            string targetName = $"{prefix}_{index:D2}";
            index++;
            if (child.name == targetName) continue;

            Undo.RecordObject(child, "Auto Rename Matching Child");
            child.name = targetName;
            count++;
        }
        return count;
    }

    private static int AssignObjectIfNull(SerializedObject so, string propName, Object value)
    {
        SerializedProperty prop = so.FindProperty(propName);
        if (prop == null || prop.objectReferenceValue != null || value == null) return 0;
        prop.objectReferenceValue = value;
        return 1;
    }

    private static int CopyObjPropIfNull(SerializedObject src, SerializedObject dst, string propName)
    {
        SerializedProperty s = src.FindProperty(propName);
        SerializedProperty d = dst.FindProperty(propName);
        if (s == null || d == null || d.objectReferenceValue != null || s.objectReferenceValue == null) return 0;
        d.objectReferenceValue = s.objectReferenceValue;
        return 1;
    }

    private static int CopyObjArrayIfEmpty(SerializedObject src, SerializedObject dst, string propName)
    {
        SerializedProperty s = src.FindProperty(propName);
        SerializedProperty d = dst.FindProperty(propName);
        if (s == null || d == null || !s.isArray || !d.isArray || d.arraySize > 0 || s.arraySize == 0) return 0;

        d.arraySize = s.arraySize;
        for (int i = 0; i < s.arraySize; i++)
        {
            d.GetArrayElementAtIndex(i).objectReferenceValue = s.GetArrayElementAtIndex(i).objectReferenceValue;
        }
        return 1;
    }

    private static int SetIntIfDifferent(SerializedObject so, string propName, int targetValue)
    {
        SerializedProperty prop = so.FindProperty(propName);
        if (prop == null || prop.intValue == targetValue) return 0;
        prop.intValue = targetValue;
        return 1;
    }

    private static Transform FindByPath(Scene scene, string fullPath)
    {
        string[] parts = fullPath.Split('/');
        if (parts.Length == 0) return null;

        Transform current = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == parts[0])
            {
                current = root.transform;
                break;
            }
        }

        for (int i = 1; i < parts.Length && current != null; i++)
        {
            current = current.Find(parts[i]);
        }

        return current;
    }
}
