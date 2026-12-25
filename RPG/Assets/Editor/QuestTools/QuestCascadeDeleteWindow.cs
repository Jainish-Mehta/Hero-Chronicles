using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public class QuestCascadeDeleteWindow : EditorWindow
{
    private const string GeneratedDialoguesRoot = "Assets/Scripts/NPC/DialogueSO/Generated";
    private const string GeneratedActorsRoot = "Assets/Scripts/NPC/ActorSO/Generated";

    private static readonly string[] PlayerActorNames =
    {
        "BlueWarrior", "Blue Warrior", "Warrior", "Player"
    };

    private QuestSO selectedQuest;
    private bool deleteSpawnedNpcs = true;
    private bool deleteUnusedGeneratedActors = true;
    private bool deleteAnyUnusedActor;
    private bool deleteEmptyGeneratedFolders = true;

    private DeletionPlan currentPlan;
    private string lastLogFilePath = string.Empty;
    private string lastStatusMessage = string.Empty;
    private Vector2 scrollPos;

    private class DeletionPlan
    {
        public QuestSO Quest;
        public string QuestAssetPath;
        public string QuestId;
        public string QuestName;
        public string SafeQuestFolderName;

        public readonly List<DialogueSO> DialoguesToDelete = new List<DialogueSO>();
        public readonly List<string> ProtectedSharedDialogues = new List<string>();
        public readonly List<ActorSO> ActorsToDelete = new List<ActorSO>();
        public readonly List<string> ProtectedActors = new List<string>();
        public readonly List<GameObject> SceneNpcsToDelete = new List<GameObject>();
        public readonly List<GameObject> EmptySceneContainersToDelete = new List<GameObject>();
        public readonly Dictionary<NPC_Talk, List<DialogueSO>> SceneNpcsToUnwire = new Dictionary<NPC_Talk, List<DialogueSO>>();
        public string EmptyDialogueFolderToDelete;
    }

    [MenuItem("Dungeon/Quest Tools/Delete Quest & All Roots", false, 25)]
    public static void OpenWindow()
    {
        var win = GetWindow<QuestCascadeDeleteWindow>("Delete Quest & Roots");
        win.minSize = new Vector2(580f, 640f);
    }

    private static string GetLogsDirectory()
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        return Path.Combine(projectRoot, "QuestLogs", "Deletions");
    }

    private static string GetPreviewLogsDirectory()
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        return Path.Combine(projectRoot, "QuestLogs", "Previews");
    }

    private void OnGUI()
    {
        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

        EditorGUILayout.LabelField("Quest Cascade Delete & Logger", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Safely removes a QuestSO together with its root & branched DialogueSOs, scene NPC references/spawns, " +
            "and quest-exclusive ActorSOs, then writes a full log inside QuestLogs/Deletions/.",
            MessageType.Info);

        if (!string.IsNullOrEmpty(lastStatusMessage))
        {
            EditorGUILayout.HelpBox(lastStatusMessage, MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (!string.IsNullOrEmpty(lastLogFilePath) && File.Exists(lastLogFilePath))
                {
                    if (GUILayout.Button("Reveal Latest Log File", GUILayout.Height(24)))
                        EditorUtility.RevealInFinder(lastLogFilePath);
                }

                if (GUILayout.Button("Open QuestLogs/Deletions Folder", GUILayout.Height(24)))
                {
                    string dir = GetLogsDirectory();
                    Directory.CreateDirectory(dir);
                    EditorUtility.RevealInFinder(dir);
                }
            }
            EditorGUILayout.Space(6);
        }

        DrawSelectionSection();
        EditorGUILayout.Space(8);
        DrawOptionsSection();
        EditorGUILayout.Space(8);
        DrawPreviewAndExecuteSection();

        EditorGUILayout.EndScrollView();
    }

    private void DrawSelectionSection()
    {
        EditorGUILayout.LabelField("1. Select Quest to Delete", EditorStyles.boldLabel);
        using (new EditorGUILayout.VerticalScope("box"))
        {
            EditorGUI.BeginChangeCheck();
            selectedQuest = (QuestSO)EditorGUILayout.ObjectField("Target QuestSO", selectedQuest, typeof(QuestSO), false);
            if (EditorGUI.EndChangeCheck())
                currentPlan = null;

            List<QuestSO> generatedQuests = LoadGeneratedQuests();
            if (generatedQuests.Count > 0)
            {
                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("Quick Pick (Generated Quests):", EditorStyles.miniBoldLabel);
                foreach (QuestSO q in generatedQuests)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField($"{q.questName}  ({q.questId})");
                        if (GUILayout.Button("Select", GUILayout.Width(70)))
                        {
                            selectedQuest = q;
                            currentPlan = BuildDeletionPlan(selectedQuest);
                        }
                    }
                }
            }
        }
    }

    private void DrawOptionsSection()
    {
        EditorGUILayout.LabelField("2. Cascade Options", EditorStyles.boldLabel);
        using (new EditorGUILayout.VerticalScope("box"))
        {
            EditorGUI.BeginChangeCheck();
            deleteSpawnedNpcs = EditorGUILayout.ToggleLeft(
                "Delete quest-exclusive NPCs spawned under 'Generated NPCs'",
                deleteSpawnedNpcs);

            deleteUnusedGeneratedActors = EditorGUILayout.ToggleLeft(
                "Delete unused ActorSO assets in 'ActorSO/Generated'",
                deleteUnusedGeneratedActors);

            deleteAnyUnusedActor = EditorGUILayout.ToggleLeft(
                "Also delete unused non-generated ActorSOs referenced only by this quest (use with care)",
                deleteAnyUnusedActor);

            deleteEmptyGeneratedFolders = EditorGUILayout.ToggleLeft(
                "Remove empty Generated dialogue folder & scene container after deletion",
                deleteEmptyGeneratedFolders);

            if (EditorGUI.EndChangeCheck() && selectedQuest != null)
                currentPlan = BuildDeletionPlan(selectedQuest);

            EditorGUILayout.Space(4);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginDisabledGroup(selectedQuest == null);
                if (GUILayout.Button("Scan & Preview All Roots", GUILayout.Height(28)))
                    currentPlan = BuildDeletionPlan(selectedQuest);
                EditorGUI.EndDisabledGroup();

                if (GUILayout.Button("Open Logs Folder", GUILayout.Width(130), GUILayout.Height(28)))
                {
                    string dir = GetLogsDirectory();
                    Directory.CreateDirectory(dir);
                    EditorUtility.RevealInFinder(dir);
                }
            }
        }
    }

    private void DrawPreviewAndExecuteSection()
    {
        EditorGUILayout.LabelField("3. Dry-Run Preview & Delete", EditorStyles.boldLabel);
        using (new EditorGUILayout.VerticalScope("box"))
        {
            if (selectedQuest == null)
            {
                EditorGUILayout.HelpBox("Assign or pick a QuestSO, then click 'Scan & Preview All Roots'.", MessageType.None);
                return;
            }

            if (currentPlan == null || currentPlan.Quest != selectedQuest)
            {
                EditorGUILayout.HelpBox("Click 'Scan & Preview All Roots' to inspect everything that will be deleted.", MessageType.None);
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Copy Preview (Clipboard)", GUILayout.Height(24)))
                {
                    EditorGUIUtility.systemCopyBuffer = BuildDryRunPreviewReport(currentPlan);
                    Debug.Log("[QuestCascadeDelete] Copied dry-run preview to clipboard.");
                }

                if (GUILayout.Button("Export Preview (.txt)", GUILayout.Height(24)))
                {
                    string dir = GetPreviewLogsDirectory();
                    Directory.CreateDirectory(dir);
                    string fileName = $"DeletePreview_{currentPlan.SafeQuestFolderName}_{DateTime.Now:yyyyMMdd_HHmmss}.txt";
                    string fullPath = Path.Combine(dir, fileName);
                    File.WriteAllText(fullPath, BuildDryRunPreviewReport(currentPlan), Encoding.UTF8);
                    Debug.Log($"[QuestCascadeDelete] Exported dry-run preview to: {fullPath}");
                    EditorUtility.RevealInFinder(fullPath);
                }
            }
            EditorGUILayout.Space(4);

            EditorGUILayout.LabelField($"Quest Asset: {currentPlan.QuestAssetPath}", EditorStyles.miniBoldLabel);

            DrawPreviewList(
                $"DialogueSOs to Delete ({currentPlan.DialoguesToDelete.Count})",
                currentPlan.DialoguesToDelete.Select(AssetDatabase.GetAssetPath));

            DrawPreviewList(
                $"ActorSOs to Delete ({currentPlan.ActorsToDelete.Count})",
                currentPlan.ActorsToDelete.Select(a => $"{a.actorName} ({AssetDatabase.GetAssetPath(a)})"));

            DrawPreviewList(
                $"Scene NPCs to Delete ({currentPlan.SceneNpcsToDelete.Count})",
                currentPlan.SceneNpcsToDelete.Select(go => GetHierarchyPath(go.transform)));

            DrawPreviewList(
                $"Scene NPCs to Unwire Only ({currentPlan.SceneNpcsToUnwire.Count})",
                currentPlan.SceneNpcsToUnwire.Select(kvp => $"{GetHierarchyPath(kvp.Key.transform)} (remove {kvp.Value.Count} dialogue ref(s))"));

            if (currentPlan.EmptySceneContainersToDelete.Count > 0 || !string.IsNullOrEmpty(currentPlan.EmptyDialogueFolderToDelete))
            {
                var folders = new List<string>();
                folders.AddRange(currentPlan.EmptySceneContainersToDelete.Select(go => "Scene Container: " + GetHierarchyPath(go.transform)));
                if (!string.IsNullOrEmpty(currentPlan.EmptyDialogueFolderToDelete))
                    folders.Add("Asset Folder: " + currentPlan.EmptyDialogueFolderToDelete);
                DrawPreviewList($"Empty Folders / Containers to Clean ({folders.Count})", folders);
            }

            if (currentPlan.ProtectedSharedDialogues.Count > 0 || currentPlan.ProtectedActors.Count > 0)
            {
                var skipped = new List<string>();
                skipped.AddRange(currentPlan.ProtectedSharedDialogues.Select(s => "DialogueSO (shared): " + s));
                skipped.AddRange(currentPlan.ProtectedActors.Select(s => "ActorSO (still used / protected): " + s));
                EditorGUILayout.HelpBox("Protected & Kept:\n- " + string.Join("\n- ", skipped), MessageType.Warning);
            }

            EditorGUILayout.Space(6);
            Color prevBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(1f, 0.45f, 0.45f);
            if (GUILayout.Button("Delete Quest, All Roots & Write Log", GUILayout.Height(34)))
            {
                bool confirm = EditorUtility.DisplayDialog(
                    "Confirm Cascade Quest Deletion",
                    $"Permanently delete quest '{currentPlan.QuestName}' ({currentPlan.QuestId})?\n\n" +
                    $"- 1 QuestSO\n" +
                    $"- {currentPlan.DialoguesToDelete.Count} DialogueSO(s)\n" +
                    $"- {currentPlan.ActorsToDelete.Count} ActorSO(s)\n" +
                    $"- {currentPlan.SceneNpcsToDelete.Count} Scene NPC(s) deleted\n" +
                    $"- {currentPlan.SceneNpcsToUnwire.Count} Scene NPC(s) unwired\n\n" +
                    "A full log will be saved in QuestLogs/Deletions/.",
                    "Delete & Log",
                    "Cancel");

                if (confirm)
                    ExecuteDeletion(currentPlan);
            }
            GUI.backgroundColor = prevBg;
        }
    }

    private static string BuildDryRunPreviewReport(DeletionPlan plan)
    {
        var sb = new StringBuilder();
        sb.AppendLine("============================================================");
        sb.AppendLine("QUEST CASCADE DELETE DRY-RUN PREVIEW");
        sb.AppendLine("============================================================");
        sb.AppendLine($"Timestamp   : {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Quest       : {plan.QuestName} (ID: '{plan.QuestId}')");
        sb.AppendLine($"Quest Asset : {plan.QuestAssetPath}");
        sb.AppendLine();

        sb.AppendLine($"DialogueSOs to Delete ({plan.DialoguesToDelete.Count}):");
        foreach (DialogueSO d in plan.DialoguesToDelete)
            sb.AppendLine("  - " + AssetDatabase.GetAssetPath(d));

        sb.AppendLine($"\nActorSOs to Delete ({plan.ActorsToDelete.Count}):");
        foreach (ActorSO a in plan.ActorsToDelete)
            sb.AppendLine($"  - {a.actorName} ({AssetDatabase.GetAssetPath(a)})");

        sb.AppendLine($"\nScene NPCs to Delete ({plan.SceneNpcsToDelete.Count}):");
        foreach (GameObject go in plan.SceneNpcsToDelete)
            sb.AppendLine("  - " + GetHierarchyPath(go.transform));

        sb.AppendLine($"\nScene NPCs to Unwire Only ({plan.SceneNpcsToUnwire.Count}):");
        foreach (var kvp in plan.SceneNpcsToUnwire)
            sb.AppendLine($"  - {GetHierarchyPath(kvp.Key.transform)} (remove {kvp.Value.Count} ref(s))");

        if (plan.EmptySceneContainersToDelete.Count > 0 || !string.IsNullOrEmpty(plan.EmptyDialogueFolderToDelete))
        {
            sb.AppendLine("\nEmpty Containers / Folders to Clean:");
            foreach (GameObject go in plan.EmptySceneContainersToDelete)
                sb.AppendLine("  - Scene: " + GetHierarchyPath(go.transform));
            if (!string.IsNullOrEmpty(plan.EmptyDialogueFolderToDelete))
                sb.AppendLine("  - Folder: " + plan.EmptyDialogueFolderToDelete);
        }

        if (plan.ProtectedSharedDialogues.Count > 0 || plan.ProtectedActors.Count > 0)
        {
            sb.AppendLine("\nProtected & Kept:");
            foreach (string s in plan.ProtectedSharedDialogues) sb.AppendLine("  - DialogueSO: " + s);
            foreach (string s in plan.ProtectedActors) sb.AppendLine("  - ActorSO: " + s);
        }

        return sb.ToString();
    }

    private void DrawPreviewList(string header, IEnumerable<string> entries)
    {
        List<string> list = entries.ToList();
        EditorGUILayout.LabelField(header, EditorStyles.boldLabel);
        if (list.Count == 0)
        {
            EditorGUILayout.LabelField("  (None)", EditorStyles.miniLabel);
            return;
        }

        foreach (string item in list)
            EditorGUILayout.LabelField("  â€¢ " + item, EditorStyles.miniLabel);
    }

    private DeletionPlan BuildDeletionPlan(QuestSO quest)
    {
        var plan = new DeletionPlan
        {
            Quest = quest,
            QuestAssetPath = AssetDatabase.GetAssetPath(quest),
            QuestId = quest.questId?.Trim() ?? string.Empty,
            QuestName = !string.IsNullOrWhiteSpace(quest.questName) ? quest.questName.Trim() : quest.name,
            SafeQuestFolderName = SanitizeFileName(!string.IsNullOrWhiteSpace(quest.questId) ? quest.questId : quest.name)
        };

        List<DialogueSO> allDialogues = LoadAllAssets<DialogueSO>();
        string generatedDialogueFolder = $"{GeneratedDialoguesRoot}/{plan.SafeQuestFolderName}";

        var seedDialogues = new HashSet<DialogueSO>();
        foreach (DialogueSO d in allDialogues)
        {
            if (d == null) continue;
            string path = AssetDatabase.GetAssetPath(d);

            bool matchesQuestRef =
                d.requiredQuestSO == quest ||
                d.questSOToTrigger == quest ||
                (!string.IsNullOrEmpty(plan.QuestId) &&
                 (string.Equals(d.requiredQuestId?.Trim(), plan.QuestId, StringComparison.OrdinalIgnoreCase) ||
                  string.Equals(d.questIdToTrigger?.Trim(), plan.QuestId, StringComparison.OrdinalIgnoreCase)));

            bool insideGeneratedFolder =
                !string.IsNullOrEmpty(path) &&
                path.StartsWith(generatedDialogueFolder + "/", StringComparison.OrdinalIgnoreCase);

            if (matchesQuestRef || insideGeneratedFolder)
                seedDialogues.Add(d);
        }

        var candidateDialogues = new HashSet<DialogueSO>(seedDialogues);
        var queue = new Queue<DialogueSO>(seedDialogues);

        while (queue.Count > 0)
        {
            DialogueSO current = queue.Dequeue();
            if (current?.dialogueOptions == null) continue;

            foreach (DialogueOption opt in current.dialogueOptions)
            {
                if (opt?.nextDialogue != null && candidateDialogues.Add(opt.nextDialogue))
                    queue.Enqueue(opt.nextDialogue);
            }
        }

        var externalReferences = new HashSet<DialogueSO>();
        foreach (DialogueSO d in allDialogues)
        {
            if (d == null || candidateDialogues.Contains(d) || d.dialogueOptions == null) continue;
            foreach (DialogueOption opt in d.dialogueOptions)
            {
                if (opt?.nextDialogue != null)
                    externalReferences.Add(opt.nextDialogue);
            }
        }

        var finalDialoguesToDelete = new HashSet<DialogueSO>();
        foreach (DialogueSO d in candidateDialogues)
        {
            if (!seedDialogues.Contains(d) && externalReferences.Contains(d))
            {
                plan.ProtectedSharedDialogues.Add(AssetDatabase.GetAssetPath(d));
            }
            else
            {
                finalDialoguesToDelete.Add(d);
            }
        }
        plan.DialoguesToDelete.AddRange(finalDialoguesToDelete.OrderBy(AssetDatabase.GetAssetPath));

        NPC_Talk[] allTalks = Object.FindObjectsByType<NPC_Talk>(FindObjectsInactive.Include);
        var containersToCheck = new HashSet<Transform>();

        foreach (NPC_Talk talk in allTalks)
        {
            if (talk == null) continue;

            string hierarchyPath = GetHierarchyPath(talk.transform);
            bool isUnderThisQuestGeneratedGroup =
                hierarchyPath.IndexOf($"Generated NPCs/{plan.SafeQuestFolderName}/", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isUnderAnyGeneratedGroup =
                hierarchyPath.IndexOf("Generated NPCs/", StringComparison.OrdinalIgnoreCase) >= 0;

            var matchedConvos = new List<DialogueSO>();
            if (talk.Conversations != null)
            {
                foreach (DialogueSO convo in talk.Conversations)
                {
                    if (convo != null && finalDialoguesToDelete.Contains(convo))
                        matchedConvos.Add(convo);
                }
            }

            bool currentMatches = talk.currentConversation != null && finalDialoguesToDelete.Contains(talk.currentConversation);
            if (!isUnderThisQuestGeneratedGroup && matchedConvos.Count == 0 && !currentMatches)
                continue;

            int remainingCount = talk.Conversations != null
                ? talk.Conversations.Count(c => c != null && !finalDialoguesToDelete.Contains(c))
                : 0;

            bool shouldDeleteNpc = deleteSpawnedNpcs &&
                (isUnderThisQuestGeneratedGroup || (isUnderAnyGeneratedGroup && remainingCount == 0));

            if (shouldDeleteNpc)
            {
                plan.SceneNpcsToDelete.Add(talk.gameObject);
                if (isUnderThisQuestGeneratedGroup && talk.transform.parent != null)
                    containersToCheck.Add(talk.transform.parent);
            }
            else
            {
                plan.SceneNpcsToUnwire[talk] = matchedConvos;
            }
        }

        if (deleteEmptyGeneratedFolders)
        {
            foreach (Transform container in containersToCheck)
            {
                bool allChildrenBeingDeleted = true;
                for (int i = 0; i < container.childCount; i++)
                {
                    if (!plan.SceneNpcsToDelete.Contains(container.GetChild(i).gameObject))
                    {
                        allChildrenBeingDeleted = false;
                        break;
                    }
                }
                if (allChildrenBeingDeleted)
                    plan.EmptySceneContainersToDelete.Add(container.gameObject);
            }

            if (AssetDatabase.IsValidFolder(generatedDialogueFolder))
            {
                string[] guidsInFolder = AssetDatabase.FindAssets(string.Empty, new[] { generatedDialogueFolder });
                bool allAssetsInFolderDeleted = true;
                foreach (string guid in guidsInFolder)
                {
                    string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                    if (AssetDatabase.IsValidFolder(assetPath)) continue;
                    DialogueSO d = AssetDatabase.LoadAssetAtPath<DialogueSO>(assetPath);
                    if (d == null || !finalDialoguesToDelete.Contains(d))
                    {
                        allAssetsInFolderDeleted = false;
                        break;
                    }
                }

                if (allAssetsInFolderDeleted)
                    plan.EmptyDialogueFolderToDelete = generatedDialogueFolder;
            }
        }

        if (deleteUnusedGeneratedActors || deleteAnyUnusedActor)
        {
            var candidateActors = new HashSet<ActorSO>();
            foreach (DialogueSO d in finalDialoguesToDelete)
            {
                if (d?.dialogueLines == null) continue;
                foreach (DialogueLine line in d.dialogueLines)
                {
                    if (line?.actor != null && !IsPlayerActor(line.actor))
                        candidateActors.Add(line.actor);
                }
            }

            var stillReferencedActors = new HashSet<ActorSO>();
            foreach (DialogueSO d in allDialogues)
            {
                if (d == null || finalDialoguesToDelete.Contains(d) || d.dialogueLines == null) continue;
                foreach (DialogueLine line in d.dialogueLines)
                {
                    if (line?.actor != null) stillReferencedActors.Add(line.actor);
                }
                if (d.requiredActors != null)
                {
                    foreach (ActorSO req in d.requiredActors)
                    {
                        if (req != null) stillReferencedActors.Add(req);
                    }
                }
            }

            foreach (QuestSO otherQuest in LoadAllAssets<QuestSO>())
            {
                if (otherQuest == null || otherQuest == quest || otherQuest.objectives == null) continue;
                foreach (OtherObjectives obj in otherQuest.objectives)
                {
                    if (obj?.TargetActor != null) stillReferencedActors.Add(obj.TargetActor);
                }
            }

            foreach (ActorSO actor in candidateActors)
            {
                string actorPath = AssetDatabase.GetAssetPath(actor);
                bool isGeneratedActor = !string.IsNullOrEmpty(actorPath) &&
                    actorPath.StartsWith(GeneratedActorsRoot + "/", StringComparison.OrdinalIgnoreCase);

                if (stillReferencedActors.Contains(actor))
                {
                    plan.ProtectedActors.Add($"{actor.actorName} ({actorPath})");
                }
                else if (isGeneratedActor && deleteUnusedGeneratedActors)
                {
                    plan.ActorsToDelete.Add(actor);
                }
                else if (!isGeneratedActor && deleteAnyUnusedActor)
                {
                    plan.ActorsToDelete.Add(actor);
                }
                else
                {
                    plan.ProtectedActors.Add($"{actor.actorName} ({actorPath})");
                }
            }
        }

        return plan;
    }

    private void ExecuteDeletion(DeletionPlan plan)
    {
        Scene activeScene = SceneManager.GetActiveScene();
        bool sceneModified = false;

        var log = new StringBuilder();
        DateTime now = DateTime.Now;
        log.AppendLine("============================================================");
        log.AppendLine("QUEST CASCADE DELETION LOG");
        log.AppendLine("============================================================");
        log.AppendLine($"Timestamp    : {now:yyyy-MM-dd HH:mm:ss}");
        log.AppendLine($"Active Scene : {(activeScene.IsValid() ? activeScene.path : "None")}");
        log.AppendLine($"Quest Name   : {plan.QuestName}");
        log.AppendLine($"Quest ID     : {plan.QuestId}");
        log.AppendLine($"Quest Asset  : {plan.QuestAssetPath}");
        log.AppendLine();

        Undo.SetCurrentGroupName($"Delete Quest & Roots: {plan.QuestName}");
        int undoGroup = Undo.GetCurrentGroup();

        log.AppendLine($"[1] Unwired Scene NPCs ({plan.SceneNpcsToUnwire.Count}):");
        foreach (var kvp in plan.SceneNpcsToUnwire)
        {
            NPC_Talk talk = kvp.Key;
            if (talk == null) continue;

            Undo.RecordObject(talk, "Unwire Deleted Quest Dialogues");
            int removed = 0;
            if (talk.Conversations != null)
                removed = talk.Conversations.RemoveAll(c => c == null || plan.DialoguesToDelete.Contains(c));

            if (talk.currentConversation != null && plan.DialoguesToDelete.Contains(talk.currentConversation))
                talk.currentConversation = null;

            EditorUtility.SetDirty(talk);
            sceneModified = true;
            log.AppendLine($"  - {GetHierarchyPath(talk.transform)} | removed {removed} conversation ref(s)");
        }
        log.AppendLine();

        log.AppendLine($"[2] Deleted Scene NPCs ({plan.SceneNpcsToDelete.Count}):");
        foreach (GameObject npcGo in plan.SceneNpcsToDelete)
        {
            if (npcGo == null) continue;
            string path = GetHierarchyPath(npcGo.transform);
            Undo.DestroyObjectImmediate(npcGo);
            sceneModified = true;
            log.AppendLine($"  - {path}");
        }

        foreach (GameObject container in plan.EmptySceneContainersToDelete)
        {
            if (container == null) continue;
            string path = GetHierarchyPath(container.transform);
            Undo.DestroyObjectImmediate(container);
            sceneModified = true;
            log.AppendLine($"  - [Empty Container] {path}");
        }
        log.AppendLine();

        Undo.CollapseUndoOperations(undoGroup);

        log.AppendLine($"[3] Deleted DialogueSO Assets ({plan.DialoguesToDelete.Count}):");
        foreach (DialogueSO d in plan.DialoguesToDelete)
        {
            string path = AssetDatabase.GetAssetPath(d);
            if (string.IsNullOrEmpty(path)) continue;
            bool ok = AssetDatabase.DeleteAsset(path);
            log.AppendLine($"  - {(ok ? "[OK]" : "[FAILED]")} {path}");
        }
        log.AppendLine();

        log.AppendLine($"[4] Deleted ActorSO Assets ({plan.ActorsToDelete.Count}):");
        foreach (ActorSO a in plan.ActorsToDelete)
        {
            string path = AssetDatabase.GetAssetPath(a);
            if (string.IsNullOrEmpty(path)) continue;
            bool ok = AssetDatabase.DeleteAsset(path);
            log.AppendLine($"  - {(ok ? "[OK]" : "[FAILED]")} {path}");
        }
        log.AppendLine();

        log.AppendLine("[5] Deleted QuestSO Asset:");
        if (!string.IsNullOrEmpty(plan.QuestAssetPath))
        {
            bool ok = AssetDatabase.DeleteAsset(plan.QuestAssetPath);
            log.AppendLine($"  - {(ok ? "[OK]" : "[FAILED]")} {plan.QuestAssetPath}");
        }
        log.AppendLine();

        log.AppendLine("[6] Cleaned Asset Folders:");
        if (!string.IsNullOrEmpty(plan.EmptyDialogueFolderToDelete) &&
            AssetDatabase.IsValidFolder(plan.EmptyDialogueFolderToDelete))
        {
            bool ok = AssetDatabase.DeleteAsset(plan.EmptyDialogueFolderToDelete);
            log.AppendLine($"  - {(ok ? "[OK]" : "[FAILED]")} {plan.EmptyDialogueFolderToDelete}");
        }
        else
        {
            log.AppendLine("  - (None)");
        }
        log.AppendLine();

        if (plan.ProtectedSharedDialogues.Count > 0 || plan.ProtectedActors.Count > 0)
        {
            log.AppendLine("[7] Protected & Kept (Shared References):");
            foreach (string s in plan.ProtectedSharedDialogues) log.AppendLine("  - DialogueSO: " + s);
            foreach (string s in plan.ProtectedActors) log.AppendLine("  - ActorSO: " + s);
            log.AppendLine();
        }

        if (sceneModified && activeScene.IsValid())
            EditorSceneManager.MarkSceneDirty(activeScene);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        string logsDir = GetLogsDirectory();
        Directory.CreateDirectory(logsDir);

        string fileName = $"Deleted_{plan.SafeQuestFolderName}_{now:yyyyMMdd_HHmmss}.txt";
        lastLogFilePath = Path.Combine(logsDir, fileName);
        File.WriteAllText(lastLogFilePath, log.ToString(), Encoding.UTF8);

        string historyPath = Path.Combine(logsDir, "deletion_history.log");
        string summaryLine =
            $"[{now:yyyy-MM-dd HH:mm:ss}] Quest='{plan.QuestName}' (ID='{plan.QuestId}') | " +
            $"Dialogues={plan.DialoguesToDelete.Count}, Actors={plan.ActorsToDelete.Count}, " +
            $"NPCsDeleted={plan.SceneNpcsToDelete.Count}, NPCsUnwired={plan.SceneNpcsToUnwire.Count} | Log={fileName}";
        File.AppendAllText(historyPath, summaryLine + Environment.NewLine, Encoding.UTF8);

        lastStatusMessage =
            $"Deleted '{plan.QuestName}' ({plan.DialoguesToDelete.Count} dialogues, {plan.ActorsToDelete.Count} actors, " +
            $"{plan.SceneNpcsToDelete.Count} NPCs). Saved log to QuestLogs/Deletions/{fileName}. Press Ctrl+S to save scene.";

        Debug.Log($"[QuestCascadeDelete] {lastStatusMessage}");

        selectedQuest = null;
        currentPlan = null;
    }

    private static List<QuestSO> LoadGeneratedQuests()
    {
        var list = new List<QuestSO>();
        if (!AssetDatabase.IsValidFolder("Assets/GameQuests/Generated"))
            return list;

        string[] guids = AssetDatabase.FindAssets("t:QuestSO", new[] { "Assets/GameQuests/Generated" });
        foreach (string guid in guids)
        {
            QuestSO q = AssetDatabase.LoadAssetAtPath<QuestSO>(AssetDatabase.GUIDToAssetPath(guid));
            if (q != null) list.Add(q);
        }
        return list.OrderBy(q => q.questName).ToList();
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

    private static bool IsPlayerActor(ActorSO actor)
    {
        if (actor == null) return false;
        foreach (string candidate in PlayerActorNames)
        {
            if (string.Equals(actor.actorName?.Trim(), candidate, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(actor.name?.Trim(), candidate, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static string GetHierarchyPath(Transform tr)
    {
        string path = tr.name;
        while (tr.parent != null)
        {
            tr = tr.parent;
            path = tr.name + "/" + path;
        }
        return path;
    }

    private static string SanitizeFileName(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "Quest";
        char[] invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(raw.Length);
        foreach (char c in raw.Trim())
            sb.Append(Array.IndexOf(invalid, c) >= 0 || c == '/' || c == '\\' ? '_' : c);
        return sb.ToString();
    }
}
