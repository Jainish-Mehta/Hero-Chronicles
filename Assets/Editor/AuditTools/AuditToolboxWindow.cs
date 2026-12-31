using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public class AuditToolboxWindow : EditorWindow
{
    private int selectedTab = 0;
    private Vector2 scrollPos;

    private readonly string[] tabs = { "Audits & Exports", "Quests & NPCs", "Scene & UI", "Balance" };

    private int playerBaseDamage = 4;
    private int goblinMaxHp = 20;
    private int goblinDamage = 3;

    [MenuItem("Hero Chronicles/Control Hub", priority = 0)]
    public static void OpenHub()
    {
        var window = GetWindow<AuditToolboxWindow>("Hero Chronicles Control Hub");
        window.minSize = new Vector2(560, 460);
        window.Show();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("Hero Chronicles Control Hub", EditorStyles.boldLabel);
        selectedTab = GUILayout.Toolbar(selectedTab, tabs, GUILayout.Height(26));
        EditorGUILayout.Space(8);

        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);
        switch (selectedTab)
        {
            case 0: DrawAuditsTab(); break;
            case 1: DrawQuestsTab(); break;
            case 2: DrawSceneAndUiTab(); break;
            case 3: DrawBalanceTab(); break;
        }
        EditorGUILayout.EndScrollView();
    }

    private void DrawAuditsTab()
    {
        EditorGUILayout.HelpBox("Read-only diagnostic reports saved into AuditBundles/. Safe to run anytime.", MessageType.Info);
        EditorGUILayout.Space(6);

        DrawSectionHeader("Project & Scene Audits");
        DrawToolRow("Export Full Scene Report", "Saves full Hierarchy & Inspector dump for active scenes.", SceneAuditExporter.ExportFullScene);
        DrawToolRow("Find Missing References", "Lists every null Inspector field or missing script in the scene.", EmptyFieldScanner.ScanOpenScenes);
        DrawToolRow("Export Game Data (SOs)", "Opens window to export Quests, Dialogues, Items & Actors.", SOAuditExporterWindow.ShowWindow);
        DrawToolRow("Export Full Marked World Map", "Renders 01_FullMap_Clean, 02_FullMap_Marked & 03_WorldObjects_Audit.", WorldMapSnapshotTool.ExportFullWorldMapAndTable);
        DrawToolRow("Export Colliders-Only Map", "Renders 04_CollidersOnly_Map, 05_CollidersOverlay_Map & 06_Colliders_Audit.", WorldMapSnapshotTool.ExportCollidersOnlyMap);
        DrawToolRow("Capture ALL UI Screens (Gallery)", "Play-Mode bot: screenshots every menu, tab, shop, dialogue & modal + HTML viewer.", UIScreenGalleryLauncher.LaunchUIScreenGallery);
        DrawToolRow("Export All Used Game Images", "Generates categorized 1920px PNG contact sheets + HTML index of every image used in the game.", UsedGameImagesSheetExporter.ExportAllUsedGameImages);
        DrawToolRow("Repair Bangers SDF Missing Glyphs", "Populates full ASCII + lowercase aliases in Bangers SDF (fixes qUEST glyph fallback).", FixBangersFontAndEncoding.FixBangersSdfInteractive);
        DrawToolRow("Export Editable Files Tree", "Exports full Assets/ editable files directory tree into AuditBundles/ProjectTree/.", ProjectEditableFilesTreeExporter.ExportEditableFilesTree);

        EditorGUILayout.Space(8);
        DrawSectionHeader("UI Audits");
        DrawToolRow("Export UI Layout Snapshot", "Dumps UI panels, rects, sprites & text for quick bug fixing.", DumpUiBugTargetsTool.DumpTargets);
        DrawToolRow("Export UI Sprite Contact Sheet", "Generates numbered PNG contact sheets + sprite usage report.", UISpriteAuditExporter.ExportUIAudit);

        EditorGUILayout.Space(10);
        if (GUILayout.Button("Open AuditBundles Folder", GUILayout.Height(28)))
        {
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "AuditBundles");
            Directory.CreateDirectory(dir);
            EditorUtility.RevealInFinder(dir);
        }
    }

    private void DrawQuestsTab()
    {
        EditorGUILayout.HelpBox("Quest creation, validation, NPC syncing, and cleanup tools.", MessageType.None);
        EditorGUILayout.Space(6);

        DrawSectionHeader("Create & Validate");
        DrawToolRow("AI Quest & NPC Generator", "Generate new Quests, Dialogues, and NPCs from JSON.", AIQuestGeneratorWindow.OpenWindow);
        DrawToolRow("Audit All Quests (Read-Only)", "Checks all quests and dialogues for broken links or missing data.", QuestExistingAuditTool.RunReadOnlyQuestAudit);
        DrawToolRow("Auto-Fix Broken Quests", "Opens fixer window to repair quest priorities and wiring.", QuestAutoFixWindow.OpenWindow);

        EditorGUILayout.Space(8);
        DrawSectionHeader("NPCs & Cleanup");
        DrawToolRow("Sync NPC Names & Dialogue", "Aligns NPC display names across dialogue lines and assets.", NpcDialogueNameSyncWindow.OpenWindow);
        DrawToolRow("Refresh NPC Overhead Tags", "Updates floating name tags and checks for duplicate NPC names.", NPCNameTagAutoSetup.AddOrRefreshAllNpcNameTags);
        DrawToolRow("Repair Quest Assets & Stuck NPCs", "Fixes legacy quest/dialogue SOs and resets stuck Talker NPCs.", () =>
        {
            QuestSORepairAndBalanceTool.RepairAllQuestAndDialogueSOs();
            FixYellowNpcDefaultState();
        });
        DrawToolRow("Delete Quest & Linked Assets", "Safely removes a quest along with its linked dialogues/NPCs.", QuestCascadeDeleteWindow.OpenWindow);
    }

    private void DrawSceneAndUiTab()
    {
        EditorGUILayout.HelpBox("Undo-safe (Ctrl+Z) scene, UI, and prefab maintenance. Save scene (Ctrl+S) after running.", MessageType.None);
        EditorGUILayout.Space(6);

        DrawSectionHeader("UI & Canvas Maintenance");
        DrawToolRow("Auto-Slice UI Frame Borders", "Applies 9-slice borders to BackingUI & MedievalUI sprite sheets.", NineSliceBorderAutoTool.AutoApplyAllNineSliceBorders);
        DrawToolRow("Standardize 16:9 Canvases", "Sets 1920x1080 CanvasScalers and clean sorting order tiers.", CanvasLandscapeFixer.FixCanvasesInActiveScene);

        EditorGUILayout.Space(8);
        DrawSectionHeader("Scene & Prefab Wiring");
        DrawToolRow("Auto-Wire Scene References", "Assigns UIManager, Shop InfoButton, Stats, and AudioListener.", SceneAutoWirerAndRenamer.AutoAssignInspectorFields);
        DrawToolRow("Wire Player Weapons & Switch UI", "Connects Sword/Bow/Spear scripts and weapon switch buttons.", PlayerEquipmentAutoWirer.AutoWireEquipment);
        DrawToolRow("Wire Magic VFX & Enemy Status", "Assigns all 9 magic VFX prefabs and EnemyStatusController.", StatusVfxWiringTool.WireAll);
        DrawToolRow("Wire All 33 SFX Clips & Sync", "Wires all 33 SFX clips (26 WAV + 7 Combat/Magic) & syncs tuned volumes to both scenes.", SFXSceneAutoWirer.WireAllSfxIntoScenes);
        DrawToolRow("SFX Soundboard & Bug Scanner", "Tests all 33 clips, scans for silent UI/scripts & monitors Play-Mode SFX live.", SFXAuditTesterWindow.OpenWindow);
        DrawToolRow("Run Audio Test Bot (Play Mode)", "Autonomously plays through UI, Shop, Footsteps, Weapons, Magic & Waypoints to verify all 33 SFX.", LaunchAudioBotSafe);

        DrawSectionHeader("Build Profiles & Pre-Build Hygiene");
        DrawToolRow("Build Profiles & Active Platform Sync", "Fetches active-platform Build Profiles, clears stale RPG/Dungeon overrides & syncs scenes + icons.", BuildProfileSyncTool.OpenWindow);
        DrawToolRow("Quick Fix Active Platform Profiles", "1-click sync of active platform Build Profiles, Global Scene List, Hero Chronicles naming & Blue Warrior icons.", BuildProfileSyncTool.SyncActivePlatformInteractive);
        DrawToolRow("Fix NPC Rotations & Player Sort", "Freezes NPC Z-rotation and ensures Player_SortingSync exists.", FixNpcRotationsAndPlayerSortingSync);
        DrawToolRow("Sync Prefab Overrides", "Reviews and applies scene overrides back to prefabs.", PrefabOverrideSyncWindow.OpenWindow);
        DrawToolRow("Clean Duplicate Scene Names", "Safely numbers duplicate enemies, slots, shops & pickups.", SceneAutoWirerAndRenamer.AutoRenameSafeDuplicates);
    }

    private void DrawBalanceTab()
    {
        EditorGUILayout.HelpBox("Updates active StatsManager, all scene RedGoblins, and RedGoblin.prefab.", MessageType.Info);
        EditorGUILayout.Space(6);

        playerBaseDamage = EditorGUILayout.IntField("Player Base Damage (Lv.1)", playerBaseDamage);
        goblinMaxHp = EditorGUILayout.IntField("RedGoblin Max HP", goblinMaxHp);
        goblinDamage = EditorGUILayout.IntField("RedGoblin Attack Damage", goblinDamage);

        EditorGUILayout.Space(10);
        if (GUILayout.Button("Apply Combat Balance", GUILayout.Height(30)))
            QuestSORepairAndBalanceTool.RebalanceCombatDifficulty(playerBaseDamage, goblinMaxHp, goblinDamage);
    }

    private static void DrawSectionHeader(string title)
    {
        EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
    }

    private static void DrawToolRow(string buttonLabel, string description, Action onClick)
    {
        using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
        {
            if (GUILayout.Button(buttonLabel, GUILayout.Width(220), GUILayout.Height(26)))
                onClick?.Invoke();

            EditorGUILayout.LabelField(description, EditorStyles.wordWrappedMiniLabel);
        }
    }

    private static void FixYellowNpcDefaultState()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) return;

        int fixedCount = 0;
        foreach (NPC npc in UnityEngine.Object.FindObjectsByType<NPC>(FindObjectsInactive.Include))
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
            Debug.Log($"[ControlHub] Fixed {fixedCount} stuck Talker NPC state(s) to Idle.");
        }
    }

    private static void FixNpcRotationsAndPlayerSortingSync()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) return;

        Undo.SetCurrentGroupName("Fix NPC Rotations & Attach Player_SortingSync");
        int undoGroup = Undo.GetCurrentGroup();
        int updates = 0;

        Player_Movement player = UnityEngine.Object.FindAnyObjectByType<Player_Movement>();
        if (player != null && player.GetComponent<Player_SortingSync>() == null)
        {
            Undo.AddComponent<Player_SortingSync>(player.gameObject);
            updates++;
        }

        foreach (NPC npc in UnityEngine.Object.FindObjectsByType<NPC>(FindObjectsInactive.Include))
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
        Debug.Log($"[ControlHub] Applied {updates} NPC rotation / Player_SortingSync fix(es).");
    }

    private static void LaunchAudioBotSafe()
    {
        var t = Type.GetType("AudioAutoTestLauncher, Assembly-CSharp-Editor");
        var m = t != null ? t.GetMethod("LaunchAudioAutoTest", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static) : null;
        if (m != null) m.Invoke(null, null);
        else EditorUtility.DisplayDialog("Audio Test Bot Not Installed", "AudioAutoTestLauncher was not found (Auto-Test Suite may have been removed).", "OK");
    }
}