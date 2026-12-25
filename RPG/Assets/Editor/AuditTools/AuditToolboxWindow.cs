using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public class AuditToolboxWindow : EditorWindow
{
    private int selectedTab = 0;
    private readonly string[] tabs = { "Exporters", "Scene & SO Fixes", "Combat Balance" };

    private int playerBaseDamage = 4;
    private int goblinMaxHp = 20;
    private int goblinDamage = 3;

    [MenuItem("Dungeon/Control Hub", priority = 0)]
    public static void OpenHub()
    {
        var window = GetWindow<AuditToolboxWindow>("Dungeon Control Hub");
        window.minSize = new Vector2(400, 340);
        window.Show();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Dungeon — Control Hub", EditorStyles.boldLabel);
        selectedTab = GUILayout.Toolbar(selectedTab, tabs, GUILayout.Height(24));
        EditorGUILayout.Space(8);

        switch (selectedTab)
        {
            case 0:
                DrawExportersTab();
                break;
            case 1:
                DrawFixesTab();
                break;
            case 2:
                DrawBalanceTab();
                break;
        }
    }

    private void DrawExportersTab()
    {
        EditorGUILayout.HelpBox("Read-only diagnostic dumps saved to AuditBundles/.", MessageType.Info);
        EditorGUILayout.Space(4);

        if (GUILayout.Button("1. ScriptableObject Exporter (Quests, Dialogues, Items...)", GUILayout.Height(28)))
            SOAuditExporterWindow.ShowWindow();

        if (GUILayout.Button("2. Export Full Scene (Hierarchy + Inspector)", GUILayout.Height(28)))
            RunMenu("Dungeon/Audit/Export Full Scene (Hierarchy + Inspector)");

        if (GUILayout.Button("3. Scan Empty Fields In Open Scene", GUILayout.Height(28)))
            RunMenu("Dungeon/Audit/Find All Empty Fields In Open Scene");

        EditorGUILayout.Space(10);
        if (GUILayout.Button("Open AuditBundles Folder", GUILayout.Height(26)))
        {
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "AuditBundles");
            Directory.CreateDirectory(dir);
            EditorUtility.RevealInFinder(dir);
        }
    }

    private void DrawFixesTab()
    {
        EditorGUILayout.HelpBox("Undo-safe (Ctrl+Z) scene and asset repair utilities. Save scene (Ctrl+S) after running.", MessageType.None);
        EditorGUILayout.Space(4);

        EditorGUILayout.LabelField("Quests & NPCs", EditorStyles.miniBoldLabel);
        if (GUILayout.Button("Repair Quest & Dialogue SOs + Fix YellowNPC State", GUILayout.Height(28)))
        {
            QuestSORepairAndBalanceTool.RepairAllQuestAndDialogueSOs();
            FixYellowNpcDefaultState();
        }

        if (GUILayout.Button("Add / Refresh Overhead Name Tags on All NPCs", GUILayout.Height(26)))
            NPCNameTagAutoSetup.AddOrRefreshAllNpcNameTags();


        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Scene Wiring & Cleanup", EditorStyles.miniBoldLabel);
        if (GUILayout.Button("Auto-Wire Safe Inspector Fields (UIManager, Shop, Audio)", GUILayout.Height(26)))
            SceneAutoWirerAndRenamer.AutoAssignInspectorFields();

        if (GUILayout.Button("Fix NPC Rotation Lock & Attach Player_SortingSync", GUILayout.Height(26)))
            FixNpcRotationsAndPlayerSortingSync();


        if (GUILayout.Button("Auto-Wire Player Equipment & Weapon Switch Buttons", GUILayout.Height(26)))
            PlayerEquipmentAutoWirer.AutoWireEquipment();

        if (GUILayout.Button("Remove Disabled Duplicate 'StatsManager [OFF]'", GUILayout.Height(26)))
            RemoveDisabledStatsManagerDuplicate();

        if (GUILayout.Button("Fix Screen-Space Canvases (16:9 Landscape)", GUILayout.Height(26)))
            RunMenu("Dungeon/Audit/Fix Screen-Space Canvases (16:9 Landscape)");

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Optional Tidying", EditorStyles.miniBoldLabel);
        if (GUILayout.Button("Auto-Rename Scene Duplicates (Safe Only)", GUILayout.Height(24)))
            SceneAutoWirerAndRenamer.AutoRenameSafeDuplicates();

        GUILayout.Space(8);
        EditorGUILayout.LabelField("AI Content Generation (Iteration C)", EditorStyles.boldLabel);
        if (GUILayout.Button("Open AI Quest & Auto-NPC Generator", GUILayout.Height(28)))
            AIQuestGeneratorWindow.OpenWindow();

        if (GUILayout.Button("Open Quest Cascade Delete & Logger", GUILayout.Height(26)))
            QuestCascadeDeleteWindow.OpenWindow();


    }

    private void DrawBalanceTab()
    {
        EditorGUILayout.HelpBox("Applies to active StatsCanvas -> StatsManager, all scene RedGoblins, and RedGoblin.prefab.", MessageType.Info);
        EditorGUILayout.Space(4);

        playerBaseDamage = EditorGUILayout.IntField("Player Base Damage (Lv.1)", playerBaseDamage);
        goblinMaxHp = EditorGUILayout.IntField("RedGoblin Max HP", goblinMaxHp);
        goblinDamage = EditorGUILayout.IntField("RedGoblin Attack Damage", goblinDamage);

        EditorGUILayout.Space(8);
        if (GUILayout.Button("Apply Combat Balance Now", GUILayout.Height(30)))
        {
            QuestSORepairAndBalanceTool.RebalanceCombatDifficulty(playerBaseDamage, goblinMaxHp, goblinDamage);
        }
    }

    private static void FixYellowNpcDefaultState()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) return;

        int fixedCount = 0;
        foreach (NPC npc in Object.FindObjectsByType<NPC>(FindObjectsInactive.Include))
        {
            if (npc.currentState == NPC.NPCState.Talker)
            {
                Undo.RecordObject(npc, "Fix NPC Default State to Idle");
                npc.currentState = NPC.NPCState.Idle;
                fixedCount++;
            }

            if (npc.npcTalk != null && npc.npcTalk.enabled)
            {
                Undo.RecordObject(npc.npcTalk, "Disable NPC_Talk in Edit Mode");
                npc.npcTalk.enabled = false;
                fixedCount++;
            }
        }

        if (fixedCount > 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[ControlHub] Fixed {fixedCount} stuck Talker NPC state(s) to Idle. Press Ctrl+S to save.");
        }
    }

    private static void RemoveDisabledStatsManagerDuplicate()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) return;

        GameObject disabledObj = null;
        foreach (StatsManager sm in Object.FindObjectsByType<StatsManager>(FindObjectsInactive.Include))
        {
            if (!sm.gameObject.activeSelf && sm.gameObject.name == "StatsManager")
            {
                disabledObj = sm.gameObject;
                break;
            }
        }

        if (disabledObj == null)
        {
            Debug.Log("[ControlHub] Disabled duplicate StatsManager not found (already cleaned up).");
            return;
        }

        // Remove reference from GameManager.persistentObjects first
        GameManager gm = Object.FindAnyObjectByType<GameManager>();
        if (gm != null)
        {
            using (SerializedObject so = new SerializedObject(gm))
            {
                SerializedProperty list = so.FindProperty("persistentObjects");
                if (list != null && list.isArray)
                {
                    for (int i = list.arraySize - 1; i >= 0; i--)
                    {
                        if (list.GetArrayElementAtIndex(i).objectReferenceValue == disabledObj)
                            list.DeleteArrayElementAtIndex(i);
                    }
                    so.ApplyModifiedProperties();
                }
            }
        }

        Undo.DestroyObjectImmediate(disabledObj);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[ControlHub] Deleted disabled duplicate MANAGER FOLDER/StatsManager [OFF]. Press Ctrl+S to save.");
    }

    private static void RunMenu(string menuPath)
    {
        if (!EditorApplication.ExecuteMenuItem(menuPath))
            Debug.LogWarning($"[ControlHub] Menu item not found: '{menuPath}'.");
    }

    private static void FixNpcRotationsAndPlayerSortingSync()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) return;

        Undo.SetCurrentGroupName("Fix NPC Rotations & Attach Player_SortingSync");
        int undoGroup = Undo.GetCurrentGroup();
        int updates = 0;

        // 1. Attach Player_SortingSync to player if missing
        Player_Movement player = Object.FindAnyObjectByType<Player_Movement>();
        if (player != null && player.GetComponent<Player_SortingSync>() == null)
        {
            Undo.AddComponent<Player_SortingSync>(player.gameObject);
            updates++;
        }

        // 2. Freeze Z rotation and reset any tilted NPC transforms in the scene
        foreach (NPC npc in Object.FindObjectsByType<NPC>(FindObjectsInactive.Include))
        {
            if (npc == null) continue;

            Rigidbody2D rb = npc.GetComponent<Rigidbody2D>();
            if (rb != null && (rb.constraints & RigidbodyConstraints2D.FreezeRotation) == 0)
            {
                Undo.RecordObject(rb, "Freeze NPC Rotation");
                rb.constraints |= RigidbodyConstraints2D.FreezeRotation;
                updates++;
            }

            if (npc.transform.localRotation != Quaternion.identity)
            {
                Undo.RecordObject(npc.transform, "Reset NPC Rotation");
                npc.transform.localRotation = Quaternion.identity;
                updates++;
            }
        }

        Undo.CollapseUndoOperations(undoGroup);
        if (updates > 0) EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[ControlHub] Applied {updates} NPC rotation / Player_SortingSync fix(es). Press Ctrl+S to save.");
    }

}
