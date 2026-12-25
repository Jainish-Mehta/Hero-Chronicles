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

public class QuestAutoFixWindow : EditorWindow
{
    private const string AutoFixedDialoguesRoot = "Assets/Scripts/NPC/DialogueSO/AutoFixed";

    private static readonly string[] PlayerActorNames =
    {
        "BlueWarrior", "Blue Warrior", "Warrior", "Player"
    };

    private bool fixTurnInGuardsWhenSafe = true;
    private bool createMissingInProgressNodes = true;
    private bool createMissingPostCompleteNodes = true;
    private bool resolveNpcPriorityCollisions = true;
    private bool cleanNullConversationSlots = true;

    private readonly List<QuestFixPlan> plans = new List<QuestFixPlan>();
    private readonly List<NpcPriorityFix> priorityFixes = new List<NpcPriorityFix>();
    private readonly List<NPC_Talk> npcsWithNullSlots = new List<NPC_Talk>();

    private bool hasScanned;
    private string lastStatusMessage = string.Empty;
    private string lastLogFilePath = string.Empty;
    private Vector2 scrollPos;

    private class QuestFixPlan
    {
        public QuestSO Quest;
        public string QuestPath;
        public string SafeQuestFolderName;
        public bool Include = true;
        public bool IsPlaceholderSkipped;
        public string SkipReason;

        public NPC_Talk QuestGiverNpc;
        public ActorSO QuestGiverActor;

        public DialogueSO TurnInNode;
        public bool ShouldAddTurnInGuard;
        public string TurnInGuardNote;

        public bool NeedsInProgressNode;
        public int SuggestedInProgressPriority;
        public string InProgressLine;

        public bool NeedsPostCompleteNode;
        public int SuggestedPostCompletePriority;
        public string PostCompleteLine;

        public bool HasAnyWork =>
            !IsPlaceholderSkipped &&
            (ShouldAddTurnInGuard || NeedsInProgressNode || NeedsPostCompleteNode);
    }

    private class NpcPriorityFix
    {
        public NPC_Talk Npc;
        public DialogueSO NodeToBump;
        public int OldPriority;
        public int NewPriority;
        public string Reason;
    }

    [MenuItem("Dungeon/Quest Tools/Auto-Fix Existing Quests", false, 27)]
    public static void OpenWindow()
    {
        var win = GetWindow<QuestAutoFixWindow>("Quest Auto-Fixer");
        win.minSize = new Vector2(640f, 680f);
    }

    private static string GetAutoFixLogsDirectory()
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        return Path.Combine(projectRoot, "QuestLogs", "AutoFixes");
    }

    private static string GetPreviewLogsDirectory()
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        return Path.Combine(projectRoot, "QuestLogs", "Previews");
    }

    private void OnGUI()
    {
        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

        EditorGUILayout.LabelField("Existing Quest Auto-Fixer (Dry-Run & Logger)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Upgrades existing quests to match the 4-stage runtime standard (Offer -> InProgress -> TurnIn -> PostComplete) " +
            "without overwriting custom story flags (such as 'Greetings' or 'RedFound') or touching UI placeholders.",
            MessageType.Info);

        if (!string.IsNullOrEmpty(lastStatusMessage))
        {
            EditorGUILayout.HelpBox(lastStatusMessage, MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (!string.IsNullOrEmpty(lastLogFilePath) && File.Exists(lastLogFilePath))
                {
                    if (GUILayout.Button("Reveal Latest AutoFix Log", GUILayout.Height(24)))
                        EditorUtility.RevealInFinder(lastLogFilePath);
                }

                if (GUILayout.Button("Open QuestLogs/AutoFixes Folder", GUILayout.Height(24)))
                {
                    string dir = GetAutoFixLogsDirectory();
                    Directory.CreateDirectory(dir);
                    EditorUtility.RevealInFinder(dir);
                }
            }
            EditorGUILayout.Space(6);
        }

        DrawOptionsSection();
        EditorGUILayout.Space(8);
        DrawPreviewAndApplySection();

        EditorGUILayout.EndScrollView();
    }

    private void DrawOptionsSection()
    {
        EditorGUILayout.LabelField("1. Auto-Fix Rules", EditorStyles.boldLabel);
        using (new EditorGUILayout.VerticalScope("box"))
        {
            fixTurnInGuardsWhenSafe = EditorGUILayout.ToggleLeft(
                "Add TurnIn hand-in guard (requiredQuestId = questId [InProgress]) ONLY when TurnIn has no custom story flag",
                fixTurnInGuardsWhenSafe);

            createMissingInProgressNodes = EditorGUILayout.ToggleLeft(
                "Generate missing InProgress reminder DialogueSO & attach to quest-giver NPC",
                createMissingInProgressNodes);

            createMissingPostCompleteNodes = EditorGUILayout.ToggleLeft(
                "Generate missing PostComplete thank-you DialogueSO (shadows TurnIn after hand-in)",
                createMissingPostCompleteNodes);

            resolveNpcPriorityCollisions = EditorGUILayout.ToggleLeft(
                "Resolve same-priority ties on scene NPCs (e.g., RedBob 'Unknown' vs 'RED No Quest')",
                resolveNpcPriorityCollisions);

            cleanNullConversationSlots = EditorGUILayout.ToggleLeft(
                "Remove any null entries from scene NPC_Talk.Conversations",
                cleanNullConversationSlots);

            EditorGUILayout.Space(4);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Scan Active Scene & Preview Auto-Fixes", GUILayout.Height(28)))
                    RunDryRunScan();

                if (GUILayout.Button("Open AutoFixes Logs", GUILayout.Width(150), GUILayout.Height(28)))
                {
                    string dir = GetAutoFixLogsDirectory();
                    Directory.CreateDirectory(dir);
                    EditorUtility.RevealInFinder(dir);
                }
            }
        }
    }

    private void DrawPreviewAndApplySection()
    {
        EditorGUILayout.LabelField("2. Dry-Run Preview & Editable Lines", EditorStyles.boldLabel);
        using (new EditorGUILayout.VerticalScope("box"))
        {
            if (!hasScanned)
            {
                EditorGUILayout.HelpBox("Click 'Scan Active Scene & Preview Auto-Fixes' to inspect planned changes.", MessageType.None);
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Copy Preview (Clipboard)", GUILayout.Height(24)))
                {
                    EditorGUIUtility.systemCopyBuffer = BuildDryRunPreviewReport();
                    Debug.Log("[QuestAutoFix] Copied dry-run preview to clipboard.");
                }

                if (GUILayout.Button("Export Preview (.txt)", GUILayout.Height(24)))
                {
                    ExportDryRunPreview();
                }
            }
            EditorGUILayout.Space(4);

            int totalActionable = plans.Count(p => p.Include && p.HasAnyWork) + priorityFixes.Count + npcsWithNullSlots.Count;

            foreach (QuestFixPlan plan in plans)
            {
                using (new EditorGUILayout.VerticalScope("box"))
                {
                    if (plan.IsPlaceholderSkipped)
                    {
                        EditorGUILayout.LabelField($"[SKIPPED] {plan.Quest.questName} â€” {plan.SkipReason}", EditorStyles.miniBoldLabel);
                        continue;
                    }

                    if (!plan.HasAnyWork)
                    {
                        EditorGUILayout.LabelField($"[OK] {plan.Quest.questName} ({plan.Quest.questId}) â€” Already compliant", EditorStyles.miniBoldLabel);
                        continue;
                    }

                    plan.Include = EditorGUILayout.ToggleLeft(
                        $"{plan.Quest.questName}  (ID: '{plan.Quest.questId}')  |  NPC: {(plan.QuestGiverNpc != null ? plan.QuestGiverNpc.name : "NONE")}",
                        plan.Include,
                        EditorStyles.boldLabel);

                    if (!plan.Include) continue;

                    EditorGUI.indentLevel++;

                    if (!string.IsNullOrEmpty(plan.TurnInGuardNote))
                    {
                        EditorGUILayout.LabelField("â€¢ TurnIn Guard: " + plan.TurnInGuardNote, EditorStyles.wordWrappedMiniLabel);
                    }

                    if (plan.NeedsInProgressNode)
                    {
                        EditorGUILayout.LabelField(
                            $"â€¢ Create InProgress DialogueSO (priority = {plan.SuggestedInProgressPriority}, actor = {(plan.QuestGiverActor ? plan.QuestGiverActor.actorName : "None")}):",
                            EditorStyles.miniBoldLabel);
                        plan.InProgressLine = EditorGUILayout.TextField("  Line Text", plan.InProgressLine);
                    }

                    if (plan.NeedsPostCompleteNode)
                    {
                        EditorGUILayout.LabelField(
                            $"â€¢ Create PostComplete DialogueSO (priority = {plan.SuggestedPostCompletePriority}, actor = {(plan.QuestGiverActor ? plan.QuestGiverActor.actorName : "None")}):",
                            EditorStyles.miniBoldLabel);
                        plan.PostCompleteLine = EditorGUILayout.TextField("  Line Text", plan.PostCompleteLine);
                    }

                    EditorGUI.indentLevel--;
                }
            }

            if (priorityFixes.Count > 0)
            {
                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField($"NPC Priority Tie Fixes ({priorityFixes.Count}):", EditorStyles.boldLabel);
                foreach (var pf in priorityFixes)
                {
                    EditorGUILayout.LabelField(
                        $"  â€¢ {GetHierarchyPath(pf.Npc.transform)} -> '{pf.NodeToBump.name}': priority {pf.OldPriority} -> {pf.NewPriority} ({pf.Reason})",
                        EditorStyles.wordWrappedMiniLabel);
                }
            }

            if (npcsWithNullSlots.Count > 0)
            {
                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField($"Null Conversation Slots to Clean ({npcsWithNullSlots.Count}):", EditorStyles.boldLabel);
                foreach (var talk in npcsWithNullSlots)
                    EditorGUILayout.LabelField("  â€¢ " + GetHierarchyPath(talk.transform), EditorStyles.miniLabel);
            }

            EditorGUILayout.Space(8);

            if (totalActionable == 0)
            {
                EditorGUILayout.HelpBox("No fixes needed â€” all playable quests match the 4-stage standard!", MessageType.Info);
            }
            else
            {
                Color prevBg = GUI.backgroundColor;
                GUI.backgroundColor = new Color(0.55f, 0.9f, 0.6f);
                if (GUILayout.Button($"Apply Selected Auto-Fixes & Write Log ({totalActionable} item(s))", GUILayout.Height(34)))
                {
                    ApplyFixes();
                }
                GUI.backgroundColor = prevBg;
            }
        }
    }

    private string BuildDryRunPreviewReport()
    {
        Scene scene = SceneManager.GetActiveScene();
        var sb = new StringBuilder();
        sb.AppendLine("============================================================");
        sb.AppendLine("QUEST AUTO-FIX DRY-RUN PREVIEW");
        sb.AppendLine("============================================================");
        sb.AppendLine($"Timestamp    : {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Active Scene : {(scene.IsValid() ? scene.path : "None")}");
        sb.AppendLine($"Quests Found : {plans.Count} | Actionable: {plans.Count(p => p.Include && p.HasAnyWork)} | Priority Ties: {priorityFixes.Count} | Null Slots: {npcsWithNullSlots.Count}");
        sb.AppendLine();

        foreach (QuestFixPlan plan in plans)
        {
            if (plan.IsPlaceholderSkipped)
            {
                sb.AppendLine($"[SKIPPED] {plan.Quest.questName} â€” {plan.SkipReason}");
                continue;
            }

            if (!plan.HasAnyWork)
            {
                sb.AppendLine($"[OK] {plan.Quest.questName} (ID: '{plan.Quest.questId}') â€” Already compliant");
                continue;
            }

            string check = plan.Include ? "[x]" : "[ ]";
            sb.AppendLine($"{check} {plan.Quest.questName} (ID: '{plan.Quest.questId}') | NPC: {(plan.QuestGiverNpc != null ? GetHierarchyPath(plan.QuestGiverNpc.transform) : "NONE")}");

            if (!string.IsNullOrEmpty(plan.TurnInGuardNote))
                sb.AppendLine($"  - TurnIn Guard : {plan.TurnInGuardNote}");

            if (plan.NeedsInProgressNode)
                sb.AppendLine($"  - InProgress   : prio={plan.SuggestedInProgressPriority}, actor={(plan.QuestGiverActor ? plan.QuestGiverActor.actorName : "None")} | \"{plan.InProgressLine}\"");

            if (plan.NeedsPostCompleteNode)
                sb.AppendLine($"  - PostComplete : prio={plan.SuggestedPostCompletePriority}, actor={(plan.QuestGiverActor ? plan.QuestGiverActor.actorName : "None")} | \"{plan.PostCompleteLine}\"");

            sb.AppendLine();
        }

        if (priorityFixes.Count > 0)
        {
            sb.AppendLine($"NPC Priority Tie Fixes ({priorityFixes.Count}):");
            foreach (var pf in priorityFixes)
                sb.AppendLine($"  - {GetHierarchyPath(pf.Npc.transform)} -> '{pf.NodeToBump.name}': {pf.OldPriority} -> {pf.NewPriority} ({pf.Reason})");
            sb.AppendLine();
        }

        if (npcsWithNullSlots.Count > 0)
        {
            sb.AppendLine($"Null Conversation Slots to Clean ({npcsWithNullSlots.Count}):");
            foreach (var talk in npcsWithNullSlots)
                sb.AppendLine($"  - {GetHierarchyPath(talk.transform)}");
            sb.AppendLine();
        }

        return sb.ToString();
    }

    private void ExportDryRunPreview()
    {
        string dir = GetPreviewLogsDirectory();
        Directory.CreateDirectory(dir);
        string fileName = $"AutoFixPreview_{DateTime.Now:yyyyMMdd_HHmmss}.txt";
        string fullPath = Path.Combine(dir, fileName);
        File.WriteAllText(fullPath, BuildDryRunPreviewReport(), Encoding.UTF8);

        Debug.Log($"[QuestAutoFix] Exported dry-run preview to: {fullPath}");
        EditorUtility.RevealInFinder(fullPath);
    }

    private void RunDryRunScan()
    {
        plans.Clear();
        priorityFixes.Clear();
        npcsWithNullSlots.Clear();
        lastStatusMessage = string.Empty;
        hasScanned = true;

        List<QuestSO> allQuests = LoadAllAssets<QuestSO>().OrderBy(AssetDatabase.GetAssetPath).ToList();
        List<DialogueSO> allDialogues = LoadAllAssets<DialogueSO>();
        NPC_Talk[] allTalks = Object.FindObjectsByType<NPC_Talk>(FindObjectsInactive.Include);

        var dialogueOwners = new Dictionary<DialogueSO, List<NPC_Talk>>();
        foreach (NPC_Talk talk in allTalks)
        {
            if (talk == null || talk.Conversations == null) continue;
            if (cleanNullConversationSlots && talk.Conversations.Any(c => c == null))
                npcsWithNullSlots.Add(talk);

            foreach (DialogueSO d in talk.Conversations)
            {
                if (d == null) continue;
                if (!dialogueOwners.TryGetValue(d, out var list))
                {
                    list = new List<NPC_Talk>();
                    dialogueOwners[d] = list;
                }
                if (!list.Contains(talk)) list.Add(talk);
            }
        }

        foreach (QuestSO quest in allQuests)
        {
            if (quest == null) continue;

            var plan = new QuestFixPlan
            {
                Quest = quest,
                QuestPath = AssetDatabase.GetAssetPath(quest),
                SafeQuestFolderName = SanitizeFileName(!string.IsNullOrWhiteSpace(quest.questId) ? quest.questId : quest.name)
            };

            List<DialogueSO> linkedDialogues = CollectQuestDialogues(quest, allDialogues);

            bool hasNoObjectives = string.IsNullOrWhiteSpace(quest.targetMonsterId) &&
                                   (quest.objectives == null || quest.objectives.Count == 0);
            if (hasNoObjectives && linkedDialogues.Count == 0)
            {
                plan.IsPlaceholderSkipped = true;
                plan.SkipReason = "UI Placeholder (0 objectives & 0 linked dialogues)";
                plans.Add(plan);
                continue;
            }

            if (string.IsNullOrWhiteSpace(quest.questId))
            {
                plan.IsPlaceholderSkipped = true;
                plan.SkipReason = "Missing questId (set a unique questId on the QuestSO first)";
                plans.Add(plan);
                continue;
            }

            DialogueSO turnInNode = linkedDialogues.FirstOrDefault(d =>
                d.requiredQuestSO == quest && d.soQuestRequirementState == QuestState.Completed);

            DialogueSO offerNode = linkedDialogues.FirstOrDefault(d =>
                d.questSOToTrigger == quest && d.soTriggerState == QuestState.InProgress);

            bool hasInProgress = linkedDialogues.Any(d =>
                d.requiredQuestSO == quest && d.soQuestRequirementState == QuestState.InProgress);

            bool hasPostComplete = linkedDialogues.Any(d =>
                d.requiredQuestSO == null &&
                string.Equals(d.requiredQuestId?.Trim(), quest.questId.Trim(), StringComparison.OrdinalIgnoreCase) &&
                d.stringQuestRequirementState == QuestState.Completed);

            NPC_Talk questGiver = FindPrimaryOwner(turnInNode, dialogueOwners) ?? FindPrimaryOwner(offerNode, dialogueOwners);
            plan.QuestGiverNpc = questGiver;
            plan.QuestGiverActor = ResolvePrimaryNpcActor(questGiver, turnInNode ?? offerNode);
            plan.TurnInNode = turnInNode;

            if (questGiver == null)
            {
                plan.IsPlaceholderSkipped = true;
                plan.SkipReason = "No scene NPC owns this quest's Offer/TurnIn dialogues in the active scene";
                plans.Add(plan);
                continue;
            }

            if (fixTurnInGuardsWhenSafe && turnInNode != null)
            {
                bool alreadyHasSelfGuard =
                    string.Equals(turnInNode.requiredQuestId?.Trim(), quest.questId.Trim(), StringComparison.OrdinalIgnoreCase) &&
                    turnInNode.stringQuestRequirementState == QuestState.InProgress;

                if (!alreadyHasSelfGuard)
                {
                    if (string.IsNullOrWhiteSpace(turnInNode.requiredQuestId))
                    {
                        plan.ShouldAddTurnInGuard = true;
                        plan.TurnInGuardNote = $"Set requiredQuestId = '{quest.questId}' (InProgress) on '{turnInNode.name}'.";
                    }
                    else
                    {
                        plan.ShouldAddTurnInGuard = false;
                        plan.TurnInGuardNote =
                            $"Preserving existing story flag '{turnInNode.requiredQuestId}' ({turnInNode.stringQuestRequirementState}) on '{turnInNode.name}'; " +
                            "higher-priority PostComplete node will safely take over after hand-in.";
                    }
                }
            }

            int turnInPrio = turnInNode != null ? turnInNode.priority : 10;
            int offerPrio = offerNode != null ? offerNode.priority : 1;
            int maxNpcPrio = questGiver.Conversations != null && questGiver.Conversations.Any(c => c != null)
                ? questGiver.Conversations.Where(c => c != null).Max(c => c.priority)
                : turnInPrio;

            if (createMissingInProgressNodes && !hasInProgress)
            {
                plan.NeedsInProgressNode = true;
                plan.SuggestedInProgressPriority = PickSafeInProgressPriority(questGiver, offerPrio, turnInPrio);
                plan.InProgressLine = BuildDefaultInProgressLine(quest);
            }

            if (createMissingPostCompleteNodes && !hasPostComplete)
            {
                plan.NeedsPostCompleteNode = true;
                plan.SuggestedPostCompletePriority = Mathf.Max(maxNpcPrio + 10, turnInPrio + 10);
                plan.PostCompleteLine = BuildDefaultPostCompleteLine(quest);
            }

            plans.Add(plan);
        }

        if (resolveNpcPriorityCollisions)
        {
            foreach (NPC_Talk talk in allTalks)
            {
                if (talk == null || talk.Conversations == null || talk.Conversations.Count < 2) continue;

                var byPrio = talk.Conversations
                    .Where(c => c != null)
                    .GroupBy(c => c.priority)
                    .Where(g => g.Count() > 1);

                var usedPrios = new HashSet<int>(talk.Conversations.Where(c => c != null).Select(c => c.priority));

                foreach (var group in byPrio)
                {
                    List<DialogueSO> ordered = group
                        .OrderBy(d => d.stringQuestRequirementState == QuestState.NotStarted && d.soQuestRequirementState == QuestState.NotStarted ? 0 : 1)
                        .ThenBy(d => d.name)
                        .ToList();

                    for (int i = 1; i < ordered.Count; i++)
                    {
                        DialogueSO node = ordered[i];
                        int newPrio = node.priority + 1;
                        while (usedPrios.Contains(newPrio)) newPrio++;
                        usedPrios.Add(newPrio);

                        priorityFixes.Add(new NpcPriorityFix
                        {
                            Npc = talk,
                            NodeToBump = node,
                            OldPriority = node.priority,
                            NewPriority = newPrio,
                            Reason = $"tied at priority {node.priority} with '{ordered[0].name}'"
                        });
                    }
                }
            }
        }
    }

    private void ApplyFixes()
    {
        Scene scene = SceneManager.GetActiveScene();
        bool sceneModified = false;
        DateTime now = DateTime.Now;

        var log = new StringBuilder();
        log.AppendLine("============================================================");
        log.AppendLine("EXISTING QUEST AUTO-FIX LOG");
        log.AppendLine("============================================================");
        log.AppendLine($"Timestamp    : {now:yyyy-MM-dd HH:mm:ss}");
        log.AppendLine($"Active Scene : {(scene.IsValid() ? scene.path : "None")}");
        log.AppendLine();

        Undo.SetCurrentGroupName("Auto-Fix Existing Quests");
        int undoGroup = Undo.GetCurrentGroup();

        int questsFixed = 0;
        int dialoguesCreated = 0;
        int turnInGuardsAdded = 0;

        foreach (QuestFixPlan plan in plans)
        {
            if (!plan.Include || !plan.HasAnyWork) continue;

            questsFixed++;
            string folder = $"{AutoFixedDialoguesRoot}/{plan.SafeQuestFolderName}";
            EnsureFolder(folder);

            log.AppendLine($"[QUEST] {plan.Quest.questName} (ID: '{plan.Quest.questId}') -> NPC: {GetHierarchyPath(plan.QuestGiverNpc.transform)}");

            if (plan.ShouldAddTurnInGuard && plan.TurnInNode != null)
            {
                Undo.RecordObject(plan.TurnInNode, "Add TurnIn Hand-In Guard");
                plan.TurnInNode.requiredQuestId = plan.Quest.questId.Trim();
                plan.TurnInNode.stringQuestRequirementState = QuestState.InProgress;
                EditorUtility.SetDirty(plan.TurnInNode);
                turnInGuardsAdded++;
                log.AppendLine($"  - TurnIn Guard: '{plan.TurnInNode.name}' -> requiredQuestId='{plan.Quest.questId}' (InProgress)");
            }
            else if (!string.IsNullOrEmpty(plan.TurnInGuardNote))
            {
                log.AppendLine($"  - TurnIn Guard: {plan.TurnInGuardNote}");
            }

            Undo.RecordObject(plan.QuestGiverNpc, "Attach AutoFixed Quest Dialogues");
            if (plan.QuestGiverNpc.Conversations == null)
                plan.QuestGiverNpc.Conversations = new List<DialogueSO>();

            if (plan.NeedsInProgressNode)
            {
                DialogueSO inProg = ScriptableObject.CreateInstance<DialogueSO>();
                inProg.requiredQuestSO = plan.Quest;
                inProg.soQuestRequirementState = QuestState.InProgress;
                inProg.priority = plan.SuggestedInProgressPriority;
                inProg.dialogueLines = new[]
                {
                    new DialogueLine
                    {
                        actor = plan.QuestGiverActor,
                        text = plan.InProgressLine
                    }
                };
                inProg.dialogueOptions = Array.Empty<DialogueOption>();

                string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{plan.SafeQuestFolderName}_InProgress.asset");
                AssetDatabase.CreateAsset(inProg, path);
                EditorUtility.SetDirty(inProg);

                plan.QuestGiverNpc.Conversations.Add(inProg);
                EditorUtility.SetDirty(plan.QuestGiverNpc);
                sceneModified = true;
                dialoguesCreated++;

                log.AppendLine($"  - Created InProgress: {path} (prio={inProg.priority}) | \"{plan.InProgressLine}\"");
            }

            if (plan.NeedsPostCompleteNode)
            {
                DialogueSO postComp = ScriptableObject.CreateInstance<DialogueSO>();
                postComp.requiredQuestId = plan.Quest.questId.Trim();
                postComp.stringQuestRequirementState = QuestState.Completed;
                postComp.priority = plan.SuggestedPostCompletePriority;
                postComp.dialogueLines = new[]
                {
                    new DialogueLine
                    {
                        actor = plan.QuestGiverActor,
                        text = plan.PostCompleteLine
                    }
                };
                postComp.dialogueOptions = Array.Empty<DialogueOption>();

                string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{plan.SafeQuestFolderName}_PostComplete.asset");
                AssetDatabase.CreateAsset(postComp, path);
                EditorUtility.SetDirty(postComp);

                plan.QuestGiverNpc.Conversations.Add(postComp);
                EditorUtility.SetDirty(plan.QuestGiverNpc);
                sceneModified = true;
                dialoguesCreated++;

                log.AppendLine($"  - Created PostComplete: {path} (prio={postComp.priority}) | \"{plan.PostCompleteLine}\"");
            }

            log.AppendLine();
        }

        if (priorityFixes.Count > 0)
        {
            log.AppendLine($"[PRIORITY TIE FIXES] ({priorityFixes.Count}):");
            foreach (var pf in priorityFixes)
            {
                if (pf.NodeToBump == null) continue;
                Undo.RecordObject(pf.NodeToBump, "Resolve Dialogue Priority Tie");
                pf.NodeToBump.priority = pf.NewPriority;
                EditorUtility.SetDirty(pf.NodeToBump);
                log.AppendLine($"  - {GetHierarchyPath(pf.Npc.transform)} -> '{pf.NodeToBump.name}': {pf.OldPriority} -> {pf.NewPriority} ({pf.Reason})");
            }
            log.AppendLine();
        }

        if (npcsWithNullSlots.Count > 0)
        {
            log.AppendLine($"[CLEANED NULL SLOTS] ({npcsWithNullSlots.Count}):");
            foreach (NPC_Talk talk in npcsWithNullSlots)
            {
                if (talk == null || talk.Conversations == null) continue;
                Undo.RecordObject(talk, "Remove Null Conversation Slots");
                int removed = talk.Conversations.RemoveAll(c => c == null);
                EditorUtility.SetDirty(talk);
                sceneModified = true;
                log.AppendLine($"  - {GetHierarchyPath(talk.transform)}: removed {removed} null slot(s)");
            }
            log.AppendLine();
        }

        Undo.CollapseUndoOperations(undoGroup);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (sceneModified && scene.IsValid())
            EditorSceneManager.MarkSceneDirty(scene);

        string logsDir = GetAutoFixLogsDirectory();
        Directory.CreateDirectory(logsDir);
        string fileName = $"AutoFix_{now:yyyyMMdd_HHmmss}.txt";
        lastLogFilePath = Path.Combine(logsDir, fileName);
        File.WriteAllText(lastLogFilePath, log.ToString(), Encoding.UTF8);

        string historyPath = Path.Combine(logsDir, "autofix_history.log");
        string summaryLine =
            $"[{now:yyyy-MM-dd HH:mm:ss}] QuestsFixed={questsFixed}, DialoguesCreated={dialoguesCreated}, " +
            $"TurnInGuards={turnInGuardsAdded}, PriorityFixes={priorityFixes.Count} | Log={fileName}";
        File.AppendAllText(historyPath, summaryLine + Environment.NewLine, Encoding.UTF8);

        string status =
            $"Auto-fixed {questsFixed} quest(s) ({dialoguesCreated} DialogueSOs created, {turnInGuardsAdded} TurnIn guard(s), " +
            $"{priorityFixes.Count} priority tie(s)). Saved log to QuestLogs/AutoFixes/{fileName}. Press Ctrl+S to save scene.";

        Debug.Log("[QuestAutoFix] " + status);

        RunDryRunScan();
        lastStatusMessage = status;
    }

    private static int PickSafeInProgressPriority(NPC_Talk npc, int offerPrio, int turnInPrio)
    {
        var usedPrios = new HashSet<int>();
        if (npc.Conversations != null)
        {
            foreach (DialogueSO d in npc.Conversations)
            {
                if (d != null) usedPrios.Add(d.priority);
            }
        }

        int candidate = offerPrio + 1;
        while (candidate < turnInPrio && usedPrios.Contains(candidate))
            candidate++;

        if (candidate < turnInPrio && !usedPrios.Contains(candidate))
            return candidate;

        for (int p = turnInPrio - 1; p > 0; p--)
        {
            if (!usedPrios.Contains(p)) return p;
        }

        return Mathf.Max(offerPrio + 1, 2);
    }

    private static string BuildDefaultInProgressLine(QuestSO quest)
    {
        if (!string.IsNullOrWhiteSpace(quest.targetMonsterId) && quest.requiredAmount > 0)
            return $"Have you defeated {quest.requiredAmount} {quest.targetMonsterId}(s) yet? Come back when you're done.";

        if (quest.objectives != null && quest.objectives.Count > 0)
        {
            var itemNames = quest.objectives.Where(o => o?.TargetItem != null).Select(o => $"{o.requiredAmount} {o.TargetItem.itemName}").ToList();
            if (itemNames.Count > 0)
                return $"Still gathering {string.Join(" and ", itemNames)}? Return to me once you have everything.";

            var actorNames = quest.objectives.Where(o => o?.TargetActor != null).Select(o => o.TargetActor.actorName).ToList();
            if (actorNames.Count > 0)
                return $"Any luck finding {string.Join(" and ", actorNames)} yet? Let me know as soon as you've spoken with them.";
        }

        return $"How is '{quest.questName}' coming along? Come back once you've finished.";
    }

    private static string BuildDefaultPostCompleteLine(QuestSO quest)
    {
        return $"Thanks again for your help with {quest.questName}, traveler!";
    }

    private static NPC_Talk FindPrimaryOwner(DialogueSO dialogue, Dictionary<DialogueSO, List<NPC_Talk>> ownersMap)
    {
        if (dialogue != null && ownersMap.TryGetValue(dialogue, out var list) && list.Count > 0)
            return list[0];
        return null;
    }

    private static ActorSO ResolvePrimaryNpcActor(NPC_Talk talk, DialogueSO fallbackDialogue)
    {
        if (fallbackDialogue?.dialogueLines != null)
        {
            foreach (DialogueLine line in fallbackDialogue.dialogueLines)
            {
                if (line?.actor != null && !IsPlayerActor(line.actor))
                    return line.actor;
            }
        }

        if (talk?.Conversations != null)
        {
            foreach (DialogueSO d in talk.Conversations)
            {
                if (d?.dialogueLines == null) continue;
                foreach (DialogueLine line in d.dialogueLines)
                {
                    if (line?.actor != null && !IsPlayerActor(line.actor))
                        return line.actor;
                }
            }
        }

        return null;
    }

    private static List<DialogueSO> CollectQuestDialogues(QuestSO quest, List<DialogueSO> allDialogues)
    {
        var seeds = new HashSet<DialogueSO>();
        string qId = quest.questId?.Trim() ?? string.Empty;

        foreach (DialogueSO d in allDialogues)
        {
            if (d == null) continue;
            bool match =
                d.requiredQuestSO == quest ||
                d.questSOToTrigger == quest ||
                (!string.IsNullOrEmpty(qId) &&
                 (string.Equals(d.requiredQuestId?.Trim(), qId, StringComparison.OrdinalIgnoreCase) ||
                  string.Equals(d.questIdToTrigger?.Trim(), qId, StringComparison.OrdinalIgnoreCase)));

            if (match) seeds.Add(d);
        }

        return seeds.OrderBy(d => d.priority).ThenBy(d => d.name).ToList();
    }

    private static bool IsPlayerActor(ActorSO actor)
    {
        if (actor == null) return false;
        foreach (string c in PlayerActorNames)
        {
            if (string.Equals(actor.actorName?.Trim(), c, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(actor.name?.Trim(), c, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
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
