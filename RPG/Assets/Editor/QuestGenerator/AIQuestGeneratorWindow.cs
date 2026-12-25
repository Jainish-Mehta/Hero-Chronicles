using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

public class AIQuestGeneratorWindow : EditorWindow
{
    private enum SpawnPlacementMode
    {
        NearPlayer,
        ZoneOrLandmark,
        AnchorTransform,
        SceneViewCenter,
        JsonCoordinates
    }

    private const string GeneratedQuestsRoot = "Assets/GameQuests/Generated";
    private const string GeneratedDialoguesRoot = "Assets/Scripts/NPC/DialogueSO/Generated";
    private const string GeneratedActorsRoot = "Assets/Scripts/NPC/ActorSO/Generated";

    private string jsonInput = string.Empty;
    private string promptThemeHint = "A short Lv.1 side quest set near the starting islands";
    private string npcNameOverride = string.Empty;
    private string lastSuccessMessage = string.Empty;

    private SpawnPlacementMode placementMode = SpawnPlacementMode.NearPlayer;
    private Transform customAnchor;
    private NPC existingNpcOverride;
    private float collisionCheckRadius = 0.65f;
    private float minNpcSpacing = 2.5f;

    private AIQuestPackage parsedPackage;
    private readonly List<string> validationErrors = new List<string>();
    private readonly List<string> validationWarnings = new List<string>();
    private bool hasValidated;

    private Vector2 mainScroll;
    private Vector2 jsonScroll;

    private static readonly string[] PlayerActorCandidates =
    {
        "BlueWarrior", "Blue Warrior", "Warrior", "Player"
    };

    [MenuItem("Dungeon/AI Quest & NPC Generator", false, 20)]
    public static void OpenWindow()
    {
        var win = GetWindow<AIQuestGeneratorWindow>("AI Quest Generator");
        win.minSize = new Vector2(620f, 700f);
    }

    private void OnGUI()
    {
        mainScroll = EditorGUILayout.BeginScrollView(mainScroll);

        EditorGUILayout.LabelField("AI JSON -> QuestSO, DialogueSO & Auto-NPC Generator", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "1) Copy the live AI Prompt (includes all existing Items, Monsters, Zones, and a Do-Not-Reuse NPC name list).\n" +
            "2) Paste the JSON response below and click Validate JSON.\n" +
            "3) Review warnings/overrides and click Generate Assets & Wire Scene.",
            MessageType.Info);

        if (!string.IsNullOrEmpty(lastSuccessMessage))
        {
            EditorGUILayout.HelpBox(lastSuccessMessage, MessageType.Info);
        }

        DrawPromptBuilderSection();
        EditorGUILayout.Space(8);
        DrawJsonInputSection();
        EditorGUILayout.Space(8);
        DrawPlacementAndOverridesSection();
        EditorGUILayout.Space(8);
        DrawValidationAndGenerateSection();

        EditorGUILayout.EndScrollView();
    }

    private void DrawPromptBuilderSection()
    {
        EditorGUILayout.LabelField("1. Dynamic AI Prompt Builder", EditorStyles.boldLabel);
        using (new EditorGUILayout.VerticalScope("box"))
        {
            promptThemeHint = EditorGUILayout.TextField("Quest Idea / Theme", promptThemeHint);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Copy AI Prompt (With Live Project Catalog)", GUILayout.Height(26)))
                {
                    string prompt = BuildDynamicAiPrompt(promptThemeHint);
                    EditorGUIUtility.systemCopyBuffer = prompt;
                    Debug.Log("[AIQuestGen] Copied live AI Quest prompt to clipboard.");
                }

                if (GUILayout.Button("Load Sample JSON", GUILayout.Width(150), GUILayout.Height(26)))
                {
                    jsonInput = AIQuestSampleProvider.SampleJson;
                    npcNameOverride = string.Empty;
                    lastSuccessMessage = string.Empty;
                    ValidateCurrentJson();
                }
            }
        }
    }

    private void DrawJsonInputSection()
    {
        EditorGUILayout.LabelField("2. Quest & Dialogue JSON", EditorStyles.boldLabel);
        using (new EditorGUILayout.VerticalScope("box"))
        {
            jsonScroll = EditorGUILayout.BeginScrollView(jsonScroll, GUILayout.Height(200));
            EditorGUI.BeginChangeCheck();
            jsonInput = EditorGUILayout.TextArea(jsonInput, GUILayout.ExpandHeight(true));
            if (EditorGUI.EndChangeCheck())
            {
                hasValidated = false;
                lastSuccessMessage = string.Empty;
            }
            EditorGUILayout.EndScrollView();

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Validate & Preview JSON", GUILayout.Height(26)))
                {
                    lastSuccessMessage = string.Empty;
                    ValidateCurrentJson();
                }

                if (GUILayout.Button("Clear", GUILayout.Width(80), GUILayout.Height(26)))
                {
                    jsonInput = string.Empty;
                    npcNameOverride = string.Empty;
                    lastSuccessMessage = string.Empty;
                    parsedPackage = null;
                    validationErrors.Clear();
                    validationWarnings.Clear();
                    hasValidated = false;
                }
            }
        }
    }

    private void DrawPlacementAndOverridesSection()
    {
        EditorGUILayout.LabelField("3. NPC Placement & Overrides", EditorStyles.boldLabel);
        using (new EditorGUILayout.VerticalScope("box"))
        {
            EditorGUI.BeginChangeCheck();

            placementMode = (SpawnPlacementMode)EditorGUILayout.EnumPopup("Spawn Placement (spawnNew)", placementMode);

            if (placementMode == SpawnPlacementMode.AnchorTransform)
            {
                customAnchor = (Transform)EditorGUILayout.ObjectField("Anchor Transform", customAnchor, typeof(Transform), true);
            }

            existingNpcOverride = (NPC)EditorGUILayout.ObjectField(
                new GUIContent("Attach Target Override", "Optional: force attaching dialogues to this specific scene NPC when mode is attachExisting."),
                existingNpcOverride, typeof(NPC), true);

            using (new EditorGUILayout.HorizontalScope())
            {
                npcNameOverride = EditorGUILayout.TextField(
                    new GUIContent("NPC Name Override", "Optional: override JSON npc.name (useful if a name collision is flagged)."),
                    npcNameOverride);

                if (GUILayout.Button("Auto-Unique", GUILayout.Width(95)))
                {
                    string baseName = !string.IsNullOrWhiteSpace(npcNameOverride)
                        ? npcNameOverride.Trim()
                        : parsedPackage?.npc?.name?.Trim();
                    if (!string.IsNullOrWhiteSpace(baseName))
                    {
                        npcNameOverride = SuggestUniqueNpcName(baseName);
                        ValidateCurrentJson();
                    }
                }
            }

            if (EditorGUI.EndChangeCheck() && hasValidated)
                ValidateCurrentJson();

            collisionCheckRadius = EditorGUILayout.Slider("Obstacle Clear Radius", collisionCheckRadius, 0.35f, 1.5f);
            minNpcSpacing = EditorGUILayout.Slider("Min Distance From Other NPCs", minNpcSpacing, 1.0f, 6.0f);

            if (GUILayout.Button("Snap Currently Selected NPC to Walkable Ground Near Player", GUILayout.Height(24)))
            {
                SnapSelectedNpcNearPlayer();
            }
        }
    }


    private void DrawValidationAndGenerateSection()
    {
        EditorGUILayout.LabelField("4. Validation & Generation", EditorStyles.boldLabel);
        using (new EditorGUILayout.VerticalScope("box"))
        {
            if (!hasValidated)
            {
                EditorGUILayout.HelpBox("Click 'Validate & Preview JSON' before generating assets.", MessageType.None);
                return;
            }

            if (parsedPackage != null && parsedPackage.quest != null && parsedPackage.npc != null)
            {
                string effectiveNpcName = GetEffectiveNpcName(parsedPackage.npc);
                string summary =
                    $"Quest: {parsedPackage.quest.questName} (ID: {parsedPackage.quest.questId}, Lv.{parsedPackage.quest.questLevel})\n" +
                    $"Kill Goal: {(string.IsNullOrWhiteSpace(parsedPackage.quest.targetMonsterId) ? "None" : $"{parsedPackage.quest.targetMonsterId} x{parsedPackage.quest.requiredAmount}")}\n" +
                    $"Other Objectives: {parsedPackage.quest.objectives?.Count ?? 0} | Rewards: {parsedPackage.quest.expReward} EXP, {parsedPackage.quest.rewardItems?.Count ?? 0} Item(s)\n" +
                    $"NPC Mode: {parsedPackage.npc.mode} | Name: {effectiveNpcName} | Pawn: {parsedPackage.npc.pawnColor} | State: {parsedPackage.npc.defaultState}\n" +
                    $"Dialogue Nodes: {parsedPackage.dialogueNodes?.Count ?? 0}";
                EditorGUILayout.HelpBox(summary, MessageType.Info);
            }

            foreach (string err in validationErrors)
                EditorGUILayout.HelpBox("ERROR: " + err, MessageType.Error);

            foreach (string warn in validationWarnings)
                EditorGUILayout.HelpBox("WARNING: " + warn, MessageType.Warning);

            if (validationErrors.Count == 0 && validationWarnings.Count == 0)
                EditorGUILayout.HelpBox("Validation passed with 0 errors and 0 warnings.", MessageType.Info);

            EditorGUI.BeginDisabledGroup(validationErrors.Count > 0 || parsedPackage == null);
            if (GUILayout.Button("Generate QuestSO, DialogueSOs & Wire/Spawn NPC", GUILayout.Height(34)))
            {
                GeneratePackage(parsedPackage);
            }
            EditorGUI.EndDisabledGroup();
        }
    }

    private void SnapSelectedNpcNearPlayer()
    {
        if (Selection.activeGameObject == null)
        {
            Debug.LogWarning("[AIQuestGen] Select an NPC GameObject in the Hierarchy first.");
            return;
        }

        NPC selectedNpc = Selection.activeGameObject.GetComponentInParent<NPC>();
        if (selectedNpc == null)
        {
            Debug.LogWarning("[AIQuestGen] Selected object is not an NPC.");
            return;
        }

        Vector2 anchor = GetPlayerOrMapFallbackOrigin();
        Vector2 safePos = FindNearestClearGroundPoint(anchor, selectedNpc);

        Undo.RecordObject(selectedNpc.transform, "Snap NPC to Walkable Ground");
        selectedNpc.transform.position = new Vector3(safePos.x, safePos.y, 0f);

        NPC_Wanderer wanderer = selectedNpc.GetComponent<NPC_Wanderer>();
        if (wanderer != null)
        {
            Undo.RecordObject(wanderer, "Update Wanderer Start Position");
            wanderer.startPosition = safePos;
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = selectedNpc.gameObject;
        SceneView.lastActiveSceneView?.FrameSelected();
        Debug.Log($"[AIQuestGen] Moved '{selectedNpc.name}' to walkable ground at {safePos}. Press Ctrl+S to save.");
    }

    private void ValidateCurrentJson()
    {
        validationErrors.Clear();
        validationWarnings.Clear();
        parsedPackage = null;
        hasValidated = true;

        if (string.IsNullOrWhiteSpace(jsonInput))
        {
            validationErrors.Add("JSON input is empty.");
            return;
        }

        string cleaned = StripMarkdownFences(jsonInput);
        try
        {
            parsedPackage = JsonUtility.FromJson<AIQuestPackage>(cleaned);
        }
        catch (Exception ex)
        {
            validationErrors.Add($"Invalid JSON syntax: {ex.Message}");
            return;
        }

        if (parsedPackage == null || parsedPackage.quest == null || parsedPackage.npc == null)
        {
            validationErrors.Add("JSON is missing required 'quest' or 'npc' objects.");
            return;
        }

        if (string.IsNullOrWhiteSpace(parsedPackage.quest.questId))
            validationErrors.Add("quest.questId is required.");
        else if (FindExistingQuestIds().Contains(parsedPackage.quest.questId.Trim()))
            validationErrors.Add($"quest.questId '{parsedPackage.quest.questId}' already exists in the project. Choose a unique questId.");

        if (string.IsNullOrWhiteSpace(parsedPackage.quest.questName))
            validationErrors.Add("quest.questName is required.");

        if (!string.IsNullOrWhiteSpace(parsedPackage.quest.targetMonsterId))
        {
            if (parsedPackage.quest.requiredAmount <= 0)
                validationErrors.Add("quest.requiredAmount must be > 0 when targetMonsterId is set.");

            var knownMonsters = CollectKnownMonsterIds();
            if (knownMonsters.Count > 0 && !knownMonsters.Contains(parsedPackage.quest.targetMonsterId.Trim()))
                validationWarnings.Add($"Monster ID '{parsedPackage.quest.targetMonsterId}' was not found in known scene/quest IDs ({string.Join(", ", knownMonsters)}). Verify exact spelling.");
        }

        var allItems = LoadAllAssets<ItemSO>();
        if (parsedPackage.quest.rewardItems != null)
        {
            foreach (var r in parsedPackage.quest.rewardItems)
            {
                if (r == null || string.IsNullOrWhiteSpace(r.itemName)) continue;
                if (FindItemByName(allItems, r.itemName) == null)
                    validationErrors.Add($"Reward item '{r.itemName}' does not match any ItemSO asset.");
            }
        }

        var allActors = LoadAllAssets<ActorSO>();
        var allLocations = LoadAllAssets<LocationSO>();
        if (parsedPackage.quest.objectives != null)
        {
            foreach (var obj in parsedPackage.quest.objectives)
            {
                if (obj == null) continue;
                string t = obj.type?.Trim() ?? string.Empty;
                if (string.Equals(t, "Item", StringComparison.OrdinalIgnoreCase))
                {
                    if (FindItemByName(allItems, obj.targetName) == null)
                        validationErrors.Add($"Objective Item '{obj.targetName}' not found in ItemSO assets.");
                }
                else if (string.Equals(t, "Actor", StringComparison.OrdinalIgnoreCase))
                {
                    if (FindActorByName(allActors, obj.targetName) == null)
                        validationErrors.Add($"Objective Actor '{obj.targetName}' not found in ActorSO assets.");
                }
                else if (string.Equals(t, "Location", StringComparison.OrdinalIgnoreCase))
                {
                    if (FindLocationByName(allLocations, obj.targetName) == null)
                        validationErrors.Add($"Objective Location '{obj.targetName}' not found in LocationSO assets.");
                }
                else
                {
                    validationErrors.Add($"Unknown objective type '{obj.type}'. Expected 'Item', 'Actor', or 'Location'.");
                }
            }
        }

        bool isAttach = string.Equals(parsedPackage.npc.mode, "attachExisting", StringComparison.OrdinalIgnoreCase);
        if (isAttach)
        {
            NPC targetNpc = existingNpcOverride != null ? existingNpcOverride : FindSceneNpcByName(parsedPackage.npc.existingNpcName);
            if (targetNpc == null)
                validationErrors.Add($"Existing NPC '{parsedPackage.npc.existingNpcName}' not found in active scene. Drag one into 'Attach Target Override' or check the name.");
        }
        else
        {
            string effectiveName = GetEffectiveNpcName(parsedPackage.npc);
            if (string.IsNullOrWhiteSpace(effectiveName))
            {
                validationErrors.Add("npc.name is required when mode is 'spawnNew'.");
            }
            else if (CollectAllExistingNpcNames().Contains(effectiveName))
            {
                validationErrors.Add($"NPC name '{effectiveName}' is already in use! Use 'NPC Name Override' or click 'Auto-Unique'.");
            }

            if (placementMode == SpawnPlacementMode.AnchorTransform && customAnchor == null)
                validationErrors.Add("Placement mode is AnchorTransform, but no Anchor Transform is assigned.");

            if (FindPlayerActor(allActors) == null)
                validationWarnings.Add("No Player ActorSO ('BlueWarrior'/'Warrior') found; 'Player' lines will have a null actor.");
        }

        if (parsedPackage.dialogueNodes == null || parsedPackage.dialogueNodes.Count == 0)
        {
            validationErrors.Add("dialogueNodes cannot be empty.");
        }
        else
        {
            var nodeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool hasOffer = false;
            bool hasTurnIn = false;

            foreach (var node in parsedPackage.dialogueNodes)
            {
                if (node == null || string.IsNullOrWhiteSpace(node.id))
                {
                    validationErrors.Add("Every dialogue node must have a non-empty 'id'.");
                    continue;
                }

                if (!nodeIds.Add(node.id.Trim()))
                    validationErrors.Add($"Duplicate dialogue node id '{node.id}'.");

                if (string.Equals(node.role, "Offer", StringComparison.OrdinalIgnoreCase)) hasOffer = true;
                if (string.Equals(node.role, "TurnIn", StringComparison.OrdinalIgnoreCase)) hasTurnIn = true;
            }

            if (!hasOffer) validationWarnings.Add("No node with role 'Offer' found. NPC will not offer the quest automatically.");
            if (!hasTurnIn) validationWarnings.Add("No node with role 'TurnIn' found. Quest cannot be turned in via dialogue.");

            foreach (var node in parsedPackage.dialogueNodes)
            {
                if (node?.options == null) continue;
                foreach (var opt in node.options)
                {
                    if (opt == null || string.IsNullOrWhiteSpace(opt.nextNodeId)) continue;
                    if (!nodeIds.Contains(opt.nextNodeId.Trim()))
                        validationErrors.Add($"Dialogue node '{node.id}' option '{opt.optionText}' points to missing nextNodeId '{opt.nextNodeId}'.");
                }
            }
        }
    }

    private void GeneratePackage(AIQuestPackage pkg)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid())
        {
            EditorUtility.DisplayDialog("No Scene Open", "Open SinglePlayerScene (or your target scene) before generating.", "OK");
            return;
        }

        string safeFolderName = SanitizeFileName(pkg.quest.questId);
        EnsureFolder(GeneratedQuestsRoot);
        EnsureFolder($"{GeneratedDialoguesRoot}/{safeFolderName}");
        EnsureFolder(GeneratedActorsRoot);

        var allItems = LoadAllAssets<ItemSO>();
        var allActors = LoadAllAssets<ActorSO>();
        var allLocations = LoadAllAssets<LocationSO>();
        ActorSO playerActor = FindPlayerActor(allActors);

        Undo.SetCurrentGroupName($"Generate AI Quest: {pkg.quest.questName}");
        int undoGroup = Undo.GetCurrentGroup();

        bool isAttach = string.Equals(pkg.npc.mode, "attachExisting", StringComparison.OrdinalIgnoreCase);
        NPC targetNpc = null;
        ActorSO npcActor = null;

        if (isAttach)
        {
            targetNpc = existingNpcOverride != null ? existingNpcOverride : FindSceneNpcByName(pkg.npc.existingNpcName);
            if (targetNpc == null)
            {
                Debug.LogError("[AIQuestGen] Target existing NPC not found.");
                return;
            }
            npcActor = ResolveActorFromExistingNpc(targetNpc, allActors);
        }
        else
        {
            string finalNpcName = GetEffectiveNpcName(pkg.npc);
            npcActor = CreateUniqueActorAsset(finalNpcName, pkg.npc.pawnColor, allActors);
        }

        QuestSO questSO = CreateQuestAsset(pkg.quest, safeFolderName, allItems, allActors, allLocations);
        List<DialogueSO> rootConversations = CreateDialogueAssets(pkg, safeFolderName, questSO, npcActor, playerActor, allActors);

        if (isAttach)
        {
            NPC_Talk talk = targetNpc.GetComponent<NPC_Talk>();
            if (talk == null) talk = Undo.AddComponent<NPC_Talk>(targetNpc.gameObject);
            Undo.RecordObject(talk, "Attach Generated Quest Conversations");
            if (talk.Conversations == null) talk.Conversations = new List<DialogueSO>();
            foreach (DialogueSO root in rootConversations)
            {
                if (root != null && !talk.Conversations.Contains(root))
                    talk.Conversations.Add(root);
            }
            EditorUtility.SetDirty(talk);
        }
        else
        {
            targetNpc = SpawnNewNpcInScene(pkg, npcActor, rootConversations);
        }

        Undo.CollapseUndoOperations(undoGroup);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        EditorSceneManager.MarkSceneDirty(scene);

        if (targetNpc != null)
        {
            Selection.activeGameObject = targetNpc.gameObject;
            SceneView.lastActiveSceneView?.FrameSelected();
        }

        lastSuccessMessage = $"SUCCESS: Generated '{questSO.questName}' ({rootConversations.Count} root dialogues) -> '{(targetNpc ? targetNpc.name : "None")}' at {(targetNpc ? targetNpc.transform.position.ToString("F1") : "N/A")}. Press Ctrl+S to save.";
        Debug.Log("[AIQuestGen] " + lastSuccessMessage);

        // Lock button against accidental double-clicks without flashing red duplicate errors
        hasValidated = false;
        parsedPackage = null;
        validationErrors.Clear();
        validationWarnings.Clear();
    }

    private QuestSO CreateQuestAsset(
        AIQuestData data,
        string safeFolderName,
        List<ItemSO> allItems,
        List<ActorSO> allActors,
        List<LocationSO> allLocations)
    {
        QuestSO quest = ScriptableObject.CreateInstance<QuestSO>();
        quest.questId = data.questId.Trim();
        quest.questName = data.questName.Trim();
        quest.questLevel = Mathf.Max(1, data.questLevel);
        quest.description = data.description ?? string.Empty;
        quest.targetMonsterId = data.targetMonsterId?.Trim() ?? string.Empty;
        quest.requiredAmount = Mathf.Max(0, data.requiredAmount);
        quest.expReward = Mathf.Max(0, data.expReward);

        quest.rewardItems = new List<QuestReward>();
        if (data.rewardItems != null)
        {
            foreach (var r in data.rewardItems)
            {
                ItemSO item = FindItemByName(allItems, r?.itemName);
                if (item != null)
                {
                    quest.rewardItems.Add(new QuestReward
                    {
                        item = item,
                        amount = Mathf.Max(1, r.amount)
                    });
                }
            }
        }

        var objectiveTargets = new List<Object>();
        quest.objectives = new List<OtherObjectives>();
        if (data.objectives != null)
        {
            foreach (var obj in data.objectives)
            {
                if (obj == null) continue;
                Object targetAsset = null;
                if (string.Equals(obj.type, "Item", StringComparison.OrdinalIgnoreCase))
                    targetAsset = FindItemByName(allItems, obj.targetName);
                else if (string.Equals(obj.type, "Actor", StringComparison.OrdinalIgnoreCase))
                    targetAsset = FindActorByName(allActors, obj.targetName);
                else if (string.Equals(obj.type, "Location", StringComparison.OrdinalIgnoreCase))
                    targetAsset = FindLocationByName(allLocations, obj.targetName);

                quest.objectives.Add(new OtherObjectives
                {
                    description = obj.description ?? string.Empty,
                    requiredAmount = Mathf.Max(1, obj.requiredAmount),
                    currentAmount = 0
                });
                objectiveTargets.Add(targetAsset);
            }
        }

        string questPath = AssetDatabase.GenerateUniqueAssetPath($"{GeneratedQuestsRoot}/{safeFolderName}.asset");
        AssetDatabase.CreateAsset(quest, questPath);

        if (objectiveTargets.Count > 0)
        {
            var so = new SerializedObject(quest);
            SerializedProperty objectivesProp = so.FindProperty("objectives");
            for (int i = 0; i < objectiveTargets.Count && i < objectivesProp.arraySize; i++)
            {
                SerializedProperty targetProp = objectivesProp.GetArrayElementAtIndex(i).FindPropertyRelative("target");
                if (targetProp != null)
                    targetProp.objectReferenceValue = objectiveTargets[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorUtility.SetDirty(quest);
        return quest;
    }

    private List<DialogueSO> CreateDialogueAssets(
        AIQuestPackage pkg,
        string safeFolderName,
        QuestSO questSO,
        ActorSO npcActor,
        ActorSO playerActor,
        List<ActorSO> allActors)
    {
        string folder = $"{GeneratedDialoguesRoot}/{safeFolderName}";
        var nodeMap = new Dictionary<string, DialogueSO>(StringComparer.OrdinalIgnoreCase);
        var rootList = new List<DialogueSO>();

        foreach (var nodeData in pkg.dialogueNodes)
        {
            DialogueSO dso = ScriptableObject.CreateInstance<DialogueSO>();
            string fileName = SanitizeFileName($"{safeFolderName}_{nodeData.id}");
            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{fileName}.asset");

            var lines = new List<DialogueLine>();
            if (nodeData.lines != null)
            {
                foreach (var l in nodeData.lines)
                {
                    if (l == null) continue;
                    lines.Add(new DialogueLine
                    {
                        actor = ResolveLineActor(l.speaker, npcActor, playerActor, allActors),
                        text = l.text ?? string.Empty
                    });
                }
            }
            dso.dialogueLines = lines.ToArray();

            string role = nodeData.role?.Trim() ?? string.Empty;
            bool hasOptions = nodeData.options != null && nodeData.options.Count > 0;

            if (string.Equals(role, "Offer", StringComparison.OrdinalIgnoreCase))
            {
                dso.requiredQuestSO = questSO;
                dso.soQuestRequirementState = QuestState.NotStarted;
                dso.priority = 10;
                if (!hasOptions)
                {
                    dso.questSOToTrigger = questSO;
                    dso.soTriggerState = QuestState.InProgress;
                }
                rootList.Add(dso);
            }
            else if (string.Equals(role, "OfferAccept", StringComparison.OrdinalIgnoreCase))
            {
                dso.questSOToTrigger = questSO;
                dso.soTriggerState = QuestState.InProgress;
            }
            else if (string.Equals(role, "InProgress", StringComparison.OrdinalIgnoreCase))
            {
                dso.requiredQuestSO = questSO;
                dso.soQuestRequirementState = QuestState.InProgress;
                dso.priority = 20;
                rootList.Add(dso);
            }
            else if (string.Equals(role, "TurnIn", StringComparison.OrdinalIgnoreCase))
            {
                dso.requiredQuestSO = questSO;
                dso.soQuestRequirementState = QuestState.Completed;
                dso.requiredQuestId = questSO.questId;
                dso.stringQuestRequirementState = QuestState.InProgress;
                dso.priority = 30;
                rootList.Add(dso);
            }
            else if (string.Equals(role, "PostComplete", StringComparison.OrdinalIgnoreCase))
            {
                dso.requiredQuestId = questSO.questId;
                dso.stringQuestRequirementState = QuestState.Completed;
                dso.priority = 40;
                rootList.Add(dso);
            }

            AssetDatabase.CreateAsset(dso, path);
            nodeMap[nodeData.id.Trim()] = dso;
        }

        foreach (var nodeData in pkg.dialogueNodes)
        {
            if (!nodeMap.TryGetValue(nodeData.id.Trim(), out DialogueSO dso)) continue;
            if (nodeData.options == null || nodeData.options.Count == 0)
            {
                dso.dialogueOptions = Array.Empty<DialogueOption>();
            }
            else
            {
                var opts = new List<DialogueOption>();
                foreach (var opt in nodeData.options)
                {
                    if (opt == null) continue;
                    DialogueSO next = null;
                    if (!string.IsNullOrWhiteSpace(opt.nextNodeId))
                        nodeMap.TryGetValue(opt.nextNodeId.Trim(), out next);

                    opts.Add(new DialogueOption
                    {
                        optionText = opt.optionText ?? "Continue",
                        nextDialogue = next
                    });
                }
                dso.dialogueOptions = opts.ToArray();
            }

            EditorUtility.SetDirty(dso);
        }

        return rootList;
    }

    private NPC SpawnNewNpcInScene(AIQuestPackage pkg, ActorSO npcActor, List<DialogueSO> rootConversations)
    {
        NPC template = FindPawnTemplate(pkg.npc.pawnColor);
        if (template == null)
        {
            Debug.LogError("[AIQuestGen] No existing NPC found in the scene to use as a pawn template.");
            return null;
        }

        Vector3 spawnPos = ResolveSafeSpawnPosition(pkg.npc);
        Transform parentContainer = GetOrCreateGeneratedNpcContainer(pkg.quest.questId);

        GameObject clone = Object.Instantiate(template.gameObject, spawnPos, Quaternion.identity, parentContainer);
        clone.name = $"NPC_{SanitizeFileName(npcActor.actorName)}";
        Undo.RegisterCreatedObjectUndo(clone, "Spawn Generated NPC");

        Vector3 ls = clone.transform.localScale;
        clone.transform.localScale = new Vector3(Mathf.Abs(ls.x), ls.y, ls.z);
        clone.transform.localRotation = Quaternion.identity;

        Rigidbody2D rb = clone.GetComponent<Rigidbody2D>();
        if (rb != null) rb.constraints |= RigidbodyConstraints2D.FreezeRotation;

        NPC npc = clone.GetComponent<NPC>();
        bool wantWander = string.Equals(pkg.npc.defaultState, "Wanderer", StringComparison.OrdinalIgnoreCase);
        npc.currentState = wantWander ? NPC.NPCState.Wanderer : NPC.NPCState.Idle;

        if (wantWander)
        {
            NPC_Wanderer wanderer = clone.GetComponent<NPC_Wanderer>();
            if (wanderer == null) wanderer = clone.AddComponent<NPC_Wanderer>();
            wanderer.startPosition = spawnPos;
            npc.npcWanderer = wanderer;
        }

        NPC_Talk talk = clone.GetComponent<NPC_Talk>();
        if (talk == null) talk = clone.AddComponent<NPC_Talk>();
        talk.Conversations = new List<DialogueSO>(rootConversations);
        talk.currentConversation = null;
        npc.npcTalk = talk;

        NPC_NameTag nameTag = clone.GetComponent<NPC_NameTag>();
        if (nameTag == null) nameTag = clone.AddComponent<NPC_NameTag>();
        nameTag.overrideName = string.Empty;
        nameTag.yOffset = 1.35f;
        if (nameTag.fontAsset == null) nameTag.fontAsset = FindBangersFont();
        nameTag.BuildOrRefreshNameTag();

        return npc;
    }

    private Vector3 ResolveSafeSpawnPosition(AINpcData npcData)
    {
        Vector2 desired = GetPlayerOrMapFallbackOrigin();

        switch (placementMode)
        {
            case SpawnPlacementMode.AnchorTransform:
                if (customAnchor != null)
                    return new Vector3(customAnchor.position.x, customAnchor.position.y, 0f);
                break;

            case SpawnPlacementMode.NearPlayer:
                desired = GetPlayerOrMapFallbackOrigin();
                break;

            case SpawnPlacementMode.SceneViewCenter:
                if (SceneView.lastActiveSceneView != null)
                {
                    Vector3 p = SceneView.lastActiveSceneView.pivot;
                    desired = new Vector2(p.x, p.y);
                }
                break;

            case SpawnPlacementMode.JsonCoordinates:
                desired = new Vector2(npcData.spawnX, npcData.spawnY);
                break;

            case SpawnPlacementMode.ZoneOrLandmark:
            default:
                if (npcData.useCoordinates)
                {
                    desired = new Vector2(npcData.spawnX, npcData.spawnY);
                }
                else
                {
                    Transform zoneTr = FindZoneTransform(npcData.spawnZone);
                    if (zoneTr != null)
                        desired = GetZoneVisualCenter(zoneTr);
                    else
                        Debug.LogWarning($"[AIQuestGen] Spawn zone '{npcData.spawnZone}' not found; falling back near Player.");
                }
                break;
        }

        Vector2 safe = FindNearestClearGroundPoint(desired, ignoreNpc: null);
        return new Vector3(safe.x, safe.y, 0f);
    }

    private Vector2 GetPlayerOrMapFallbackOrigin()
    {
        Player_Movement player = Object.FindAnyObjectByType<Player_Movement>();
        if (player != null)
            return player.transform.position;

        GameObject taggedPlayer = GameObject.FindGameObjectWithTag("Player");
        if (taggedPlayer != null)
            return taggedPlayer.transform.position;

        NPC existing = Object.FindAnyObjectByType<NPC>();
        if (existing != null)
            return existing.transform.position;

        return Vector2.zero;
    }

    private static Vector2 GetZoneVisualCenter(Transform zoneTr)
    {
        TilemapRenderer[] renderers = zoneTr.GetComponentsInChildren<TilemapRenderer>();
        if (renderers != null && renderers.Length > 0)
        {
            Bounds combined = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                combined.Encapsulate(renderers[i].bounds);

            if (combined.size.sqrMagnitude > 0.01f)
                return combined.center;
        }
        return zoneTr.position;
    }

    private Vector2 FindNearestClearGroundPoint(Vector2 origin, NPC ignoreNpc)
    {
        NPC[] allNpcs = Object.FindObjectsByType<NPC>(FindObjectsInactive.Include);
        List<Tilemap> groundTilemaps = CollectWalkableGroundTilemaps();

        // Guard against UI Canvas or off-map coordinates (e.g., SceneView zoomed on Canvas)
        if (groundTilemaps.Count > 0 && !IsNearAnyGroundBounds(origin, groundTilemaps, padding: 12f))
        {
            Vector2 fallback = GetPlayerOrMapFallbackOrigin();
            Debug.LogWarning($"[AIQuestGen] Target spawn {origin} is outside the playable map (likely UI Canvas view). Snapping to walkable ground near Player ({fallback}).");
            origin = fallback;
        }

        if (IsPointValidWalkableGround(origin, allNpcs, ignoreNpc, groundTilemaps))
            return origin;

        const float maxRadius = 18f;
        const float ringStep = 0.8f;
        const int angleSteps = 20;

        for (float r = ringStep; r <= maxRadius; r += ringStep)
        {
            for (int i = 0; i < angleSteps; i++)
            {
                float rad = (i / (float)angleSteps) * Mathf.PI * 2f;
                Vector2 candidate = origin + new Vector2(Mathf.Cos(rad) * r, Mathf.Sin(rad) * r);
                if (IsPointValidWalkableGround(candidate, allNpcs, ignoreNpc, groundTilemaps))
                    return candidate;
            }
        }

        Debug.LogWarning($"[AIQuestGen] Could not find an open ground tile within {maxRadius}u of {origin}. Spawned at {origin}; nudge in Scene View if needed.");
        return origin;
    }

    private bool IsPointValidWalkableGround(Vector2 point, NPC[] existingNpcs, NPC ignoreNpc, List<Tilemap> groundTilemaps)
    {
        if (groundTilemaps.Count > 0 && !HasPaintedGroundTile(point, groundTilemaps))
            return false;

        foreach (NPC npc in existingNpcs)
        {
            if (npc == null || npc == ignoreNpc) continue;
            if (Vector2.Distance(point, npc.transform.position) < minNpcSpacing)
                return false;
        }

        Collider2D[] hits = Physics2D.OverlapCircleAll(point, collisionCheckRadius);
        foreach (Collider2D hit in hits)
        {
            if (hit == null || hit.isTrigger) continue;
            if (ignoreNpc != null && hit.transform.IsChildOf(ignoreNpc.transform)) continue;
            return false;
        }

        return true;
    }

    private static List<Tilemap> CollectWalkableGroundTilemaps()
    {
        var result = new List<Tilemap>();
        Tilemap[] allTilemaps = Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Exclude);

        foreach (Tilemap tm in allTilemaps)
        {
            if (tm == null || !tm.gameObject.activeInHierarchy) continue;

            Collider2D col = tm.GetComponent<Collider2D>();
            if (col != null && col.enabled && !col.isTrigger) continue;

            string n = tm.name.ToLowerInvariant();
            if (n.Contains("water") || n.Contains("sea") || n.Contains("ocean") ||
                n.Contains("wall") || n.Contains("collision") || n.Contains("boundary") ||
                n.Contains("cliff") || n.Contains("mountain") || n.Contains("elevat"))
                continue;

            result.Add(tm);
        }

        return result;
    }

    private static bool IsNearAnyGroundBounds(Vector2 point, List<Tilemap> groundTilemaps, float padding)
    {
        foreach (Tilemap tm in groundTilemaps)
        {
            TilemapRenderer tr = tm.GetComponent<TilemapRenderer>();
            if (tr == null) continue;
            Bounds b = tr.bounds;
            b.Expand(padding * 2f);
            if (b.Contains(new Vector3(point.x, point.y, b.center.z)))
                return true;
        }
        return false;
    }

    private static bool HasPaintedGroundTile(Vector2 worldPoint, List<Tilemap> groundTilemaps)
    {
        foreach (Tilemap tm in groundTilemaps)
        {
            Vector3Int cell = tm.WorldToCell(new Vector3(worldPoint.x, worldPoint.y, tm.transform.position.z));
            if (tm.HasTile(cell))
                return true;
        }
        return false;
    }

    private ActorSO CreateUniqueActorAsset(string actorName, string pawnColor, List<ActorSO> existingActors)
    {
        string safeName = SanitizeFileName(actorName);
        string path = AssetDatabase.GenerateUniqueAssetPath($"{GeneratedActorsRoot}/{safeName}.asset");

        ActorSO newActor = ScriptableObject.CreateInstance<ActorSO>();
        newActor.name = safeName;
        newActor.actorName = actorName.Trim();
        newActor.portrait = FindMatchingPortrait(pawnColor, existingActors);

        AssetDatabase.CreateAsset(newActor, path);
        EditorUtility.SetDirty(newActor);
        return newActor;
    }

    private Sprite FindMatchingPortrait(string pawnColor, List<ActorSO> existingActors)
    {
        string colorKey = pawnColor?.Trim() ?? "Blue";

        foreach (var actor in existingActors)
        {
            if (actor == null || actor.portrait == null) continue;
            if (IsIgnoredPlayerName(actor.actorName) || IsIgnoredPlayerName(actor.name)) continue;

            if (actor.name.IndexOf(colorKey, StringComparison.OrdinalIgnoreCase) >= 0 ||
                (actor.actorName != null && actor.actorName.IndexOf(colorKey, StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return actor.portrait;
            }
        }

        if (string.Equals(colorKey, "Yellow", StringComparison.OrdinalIgnoreCase))
        {
            var solomon = FindActorByName(existingActors, "Solomon") ?? FindActorByName(existingActors, "Garrick");
            if (solomon != null && solomon.portrait != null) return solomon.portrait;
        }

        foreach (var actor in existingActors)
        {
            if (actor != null && actor.portrait != null && !IsIgnoredPlayerName(actor.actorName))
                return actor.portrait;
        }

        return null;
    }

    private NPC FindPawnTemplate(string pawnColor)
    {
        NPC[] allNpcs = Object.FindObjectsByType<NPC>(FindObjectsInactive.Include);
        string colorKey = pawnColor?.Trim() ?? "Blue";

        foreach (NPC npc in allNpcs)
        {
            if (npc == null) continue;
            if (npc.name.IndexOf(colorKey, StringComparison.OrdinalIgnoreCase) >= 0)
                return npc;
        }

        foreach (NPC npc in allNpcs)
        {
            if (npc != null && npc.GetComponent<NPC_Talk>() != null)
                return npc;
        }

        return allNpcs.FirstOrDefault();
    }

    private Transform GetOrCreateGeneratedNpcContainer(string questId)
    {
        GameObject allNpcsRoot = GameObject.Find("ALL NPCs");
        Transform genRoot;

        if (allNpcsRoot != null)
        {
            genRoot = allNpcsRoot.transform.Find("Generated NPCs");
            if (genRoot == null)
            {
                GameObject g = new GameObject("Generated NPCs");
                g.transform.SetParent(allNpcsRoot.transform, false);
                Undo.RegisterCreatedObjectUndo(g, "Create Generated NPCs Folder");
                genRoot = g.transform;
            }
        }
        else
        {
            GameObject existing = GameObject.Find("Generated NPCs");
            if (existing == null)
            {
                existing = new GameObject("Generated NPCs");
                Undo.RegisterCreatedObjectUndo(existing, "Create Generated NPCs Folder");
            }
            genRoot = existing.transform;
        }

        string groupName = SanitizeFileName(questId);
        Transform questGroup = genRoot.Find(groupName);
        if (questGroup == null)
        {
            GameObject qObj = new GameObject(groupName);
            qObj.transform.SetParent(genRoot, false);
            Undo.RegisterCreatedObjectUndo(qObj, "Create Quest NPC Group");
            questGroup = qObj.transform;
        }

        return questGroup;
    }

    private string BuildDynamicAiPrompt(string theme)
    {
        var items = LoadAllAssets<ItemSO>().Select(i => !string.IsNullOrWhiteSpace(i.itemName) ? i.itemName : i.name).Distinct().OrderBy(n => n).ToList();
        var locations = LoadAllAssets<LocationSO>().Select(GetLocationDisplayName).Distinct().OrderBy(n => n).ToList();
        var usedNames = CollectAllExistingNpcNames().OrderBy(n => n).ToList();
        var monsters = CollectKnownMonsterIds().OrderBy(n => n).ToList();
        var zones = CollectSceneZones().OrderBy(n => n).ToList();

        var sb = new StringBuilder();
        sb.AppendLine("Generate ONE side quest for my 2D Unity RPG as strictly valid JSON (no commentary outside the JSON block).");
        sb.AppendLine($"Theme / Idea: {theme}");
        sb.AppendLine();
        sb.AppendLine("STRICT PROJECT RULES:");
        sb.AppendLine("- Do NOT reuse any of these existing NPC names: " + (usedNames.Count > 0 ? string.Join(", ", usedNames) : "None"));
        sb.AppendLine("- Valid Monster IDs (for targetMonsterId): " + (monsters.Count > 0 ? string.Join(", ", monsters) : "Torch Goblin"));
        sb.AppendLine("- Valid ItemSO names (for rewardItems or Item objectives): " + (items.Count > 0 ? string.Join(", ", items) : "None"));
        sb.AppendLine("- Valid LocationSO names (for Location objectives): " + (locations.Count > 0 ? string.Join(", ", locations) : "None"));
        sb.AppendLine("- Valid Spawn Zones (for npc.spawnZone): " + (zones.Count > 0 ? string.Join(", ", zones) : "Island_1"));
        sb.AppendLine("- Valid pawnColor values: Blue, Red, Purple, Yellow");
        sb.AppendLine("- Valid defaultState values: Idle, Wanderer");
        sb.AppendLine("- Dialogue roles required: Offer (with OfferAccept + OfferDecline branches, or no options to offer directly), InProgress, TurnIn, PostComplete.");
        sb.AppendLine("- Speaker values must be \"NPC\" or \"Player\".");
        sb.AppendLine();
        sb.AppendLine("EXACT JSON SCHEMA EXAMPLE:");
        sb.AppendLine(AIQuestSampleProvider.SampleJson);
        return sb.ToString();
    }

    private string GetEffectiveNpcName(AINpcData npcData)
    {
        return !string.IsNullOrWhiteSpace(npcNameOverride)
            ? npcNameOverride.Trim()
            : npcData?.name?.Trim() ?? string.Empty;
    }

    private string SuggestUniqueNpcName(string baseName)
    {
        var used = CollectAllExistingNpcNames();
        if (!used.Contains(baseName)) return baseName;

        string[] suffixes = { "the Scout", "the Elder", "the Ranger", "the Keeper", "the Wanderer" };
        foreach (string s in suffixes)
        {
            string candidate = $"{baseName} {s}";
            if (!used.Contains(candidate)) return candidate;
        }

        int idx = 2;
        while (used.Contains($"{baseName} {idx}")) idx++;
        return $"{baseName} {idx}";
    }

    private static HashSet<string> CollectAllExistingNpcNames()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (ActorSO actor in LoadAllAssets<ActorSO>())
        {
            if (actor == null) continue;
            if (!string.IsNullOrWhiteSpace(actor.actorName)) set.Add(actor.actorName.Trim());
            if (!string.IsNullOrWhiteSpace(actor.name)) set.Add(actor.name.Trim());
        }

        foreach (NPC_NameTag tag in Object.FindObjectsByType<NPC_NameTag>(FindObjectsInactive.Include))
        {
            if (tag == null) continue;
            string label = tag.ResolveDisplayName();
            if (!string.IsNullOrWhiteSpace(label)) set.Add(label.Trim());
        }

        return set;
    }

    private static HashSet<string> FindExistingQuestIds()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (QuestSO q in LoadAllAssets<QuestSO>())
        {
            if (q != null && !string.IsNullOrWhiteSpace(q.questId))
                set.Add(q.questId.Trim());
        }
        return set;
    }

    private static HashSet<string> CollectKnownMonsterIds()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (QuestSO q in LoadAllAssets<QuestSO>())
        {
            if (q != null && !string.IsNullOrWhiteSpace(q.targetMonsterId))
                set.Add(q.targetMonsterId.Trim());
        }

        foreach (MonoBehaviour mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
        {
            if (mb == null || mb.GetType().Name != "EnemyHealth") continue;
            var so = new SerializedObject(mb);
            SerializedProperty prop = so.FindProperty("monsterId") ?? so.FindProperty("enemyName");
            if (prop != null && prop.propertyType == SerializedPropertyType.String && !string.IsNullOrWhiteSpace(prop.stringValue))
                set.Add(prop.stringValue.Trim());
        }

        return set;
    }

    private static List<string> CollectSceneZones()
    {
        var zones = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Transform tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            if (tr == null) continue;
            if (tr.name.StartsWith("Island", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(tr.name, "Shop", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(tr.name, "QuestBoard", StringComparison.OrdinalIgnoreCase))
            {
                zones.Add(tr.name);
            }
        }
        return zones.ToList();
    }

    private static Transform FindZoneTransform(string zoneName)
    {
        if (string.IsNullOrWhiteSpace(zoneName)) return null;
        foreach (Transform tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            if (tr != null && string.Equals(tr.name, zoneName.Trim(), StringComparison.OrdinalIgnoreCase))
                return tr;
        }
        return null;
    }

    private static NPC FindSceneNpcByName(string nameOrLabel)
    {
        if (string.IsNullOrWhiteSpace(nameOrLabel)) return null;
        string target = nameOrLabel.Trim();

        foreach (NPC npc in Object.FindObjectsByType<NPC>(FindObjectsInactive.Include))
        {
            if (npc == null) continue;
            if (string.Equals(npc.name, target, StringComparison.OrdinalIgnoreCase))
                return npc;

            NPC_NameTag tag = npc.GetComponent<NPC_NameTag>();
            if (tag != null && string.Equals(tag.ResolveDisplayName(), target, StringComparison.OrdinalIgnoreCase))
                return npc;
        }
        return null;
    }

    private static ActorSO ResolveActorFromExistingNpc(NPC npc, List<ActorSO> allActors)
    {
        NPC_Talk talk = npc.GetComponent<NPC_Talk>();
        if (talk != null && talk.Conversations != null)
        {
            foreach (DialogueSO convo in talk.Conversations)
            {
                if (convo?.dialogueLines == null) continue;
                foreach (DialogueLine line in convo.dialogueLines)
                {
                    if (line?.actor != null && !IsIgnoredPlayerName(line.actor.actorName) && !IsIgnoredPlayerName(line.actor.name))
                        return line.actor;
                }
            }
        }

        NPC_NameTag tag = npc.GetComponent<NPC_NameTag>();
        if (tag != null)
        {
            ActorSO byLabel = FindActorByName(allActors, tag.ResolveDisplayName());
            if (byLabel != null) return byLabel;
        }

        return FindActorByName(allActors, npc.name);
    }

    private static ActorSO ResolveLineActor(string speaker, ActorSO npcActor, ActorSO playerActor, List<ActorSO> allActors)
    {
        if (string.IsNullOrWhiteSpace(speaker) || string.Equals(speaker.Trim(), "NPC", StringComparison.OrdinalIgnoreCase))
            return npcActor;

        if (IsIgnoredPlayerName(speaker))
            return playerActor;

        return FindActorByName(allActors, speaker) ?? npcActor;
    }

    private static ActorSO FindPlayerActor(List<ActorSO> allActors)
    {
        foreach (string candidate in PlayerActorCandidates)
        {
            ActorSO found = FindActorByName(allActors, candidate);
            if (found != null) return found;
        }
        return null;
    }

    private static bool IsIgnoredPlayerName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        string trimmed = name.Trim();
        foreach (string c in PlayerActorCandidates)
        {
            if (string.Equals(trimmed, c, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static ItemSO FindItemByName(List<ItemSO> items, string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return null;
        string q = query.Trim();
        return items.FirstOrDefault(i =>
            i != null && (string.Equals(i.itemName, q, StringComparison.OrdinalIgnoreCase) ||
                          string.Equals(i.name, q, StringComparison.OrdinalIgnoreCase)));
    }

    private static ActorSO FindActorByName(List<ActorSO> actors, string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return null;
        string q = query.Trim();
        return actors.FirstOrDefault(a =>
            a != null && (string.Equals(a.actorName, q, StringComparison.OrdinalIgnoreCase) ||
                          string.Equals(a.name, q, StringComparison.OrdinalIgnoreCase)));
    }

    private static LocationSO FindLocationByName(List<LocationSO> locations, string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return null;
        string q = query.Trim();
        return locations.FirstOrDefault(l =>
            l != null && (string.Equals(l.name, q, StringComparison.OrdinalIgnoreCase) ||
                          string.Equals(GetLocationDisplayName(l), q, StringComparison.OrdinalIgnoreCase)));
    }

    private static string GetLocationDisplayName(LocationSO loc)
    {
        if (loc == null) return string.Empty;
        var so = new SerializedObject(loc);
        SerializedProperty prop = so.FindProperty("locationName") ?? so.FindProperty("displayName");
        if (prop != null && prop.propertyType == SerializedPropertyType.String && !string.IsNullOrWhiteSpace(prop.stringValue))
            return prop.stringValue.Trim();
        return loc.name;
    }

    private static List<T> LoadAllAssets<T>() where T : Object
    {
        var list = new List<T>();
        string[] guids = AssetDatabase.FindAssets($"t:{typeof(T).Name}");
        foreach (string guid in guids)
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
            if (asset != null) list.Add(asset);
        }
        return list;
    }

    private static TMP_FontAsset FindBangersFont()
    {
        string[] guids = AssetDatabase.FindAssets("Bangers SDF t:TMP_FontAsset");
        return guids.Length > 0 ? AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guids[0])) : null;
    }

    private static void EnsureFolder(string assetPath)
    {
        string[] parts = assetPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = $"{current}/{parts[i]}";
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }

    private static string SanitizeFileName(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "GeneratedQuest";
        char[] invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(raw.Length);
        foreach (char c in raw.Trim())
        {
            if (Array.IndexOf(invalid, c) >= 0 || c == '/' || c == '\\')
                sb.Append('_');
            else
                sb.Append(c);
        }
        return sb.ToString();
    }

    private static string StripMarkdownFences(string raw)
    {
        string s = raw.Trim();
        if (s.StartsWith("```"))
        {
            int firstNewline = s.IndexOf('\n');
            if (firstNewline >= 0) s = s.Substring(firstNewline + 1);
            int lastFence = s.LastIndexOf("```", StringComparison.Ordinal);
            if (lastFence >= 0) s = s.Substring(0, lastFence);
        }
        return s.Trim();
    }
}
