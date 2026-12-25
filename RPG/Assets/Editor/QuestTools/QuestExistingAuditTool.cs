using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class QuestExistingAuditTool
{
    private static string GetAuditLogsDirectory()
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        return Path.Combine(projectRoot, "QuestLogs", "Audits");
    }

    [MenuItem("Dungeon/Quest Tools/Audit Existing Quests (Read-Only)", false, 26)]
    public static void RunReadOnlyQuestAudit()
    {
        Scene scene = SceneManager.GetActiveScene();
        List<QuestSO> allQuests = LoadAllAssets<QuestSO>().OrderBy(AssetDatabase.GetAssetPath).ToList();
        List<DialogueSO> allDialogues = LoadAllAssets<DialogueSO>();
        NPC_Talk[] allNpcTalks = Object.FindObjectsByType<NPC_Talk>(FindObjectsInactive.Include);
        HashSet<string> sceneMonsterIds = CollectSceneMonsterIds();

        var sb = new StringBuilder();
        DateTime now = DateTime.Now;
        int totalIssues = 0;

        sb.AppendLine("============================================================");
        sb.AppendLine("EXISTING QUEST & DIALOGUE READ-ONLY AUDIT");
        sb.AppendLine("============================================================");
        sb.AppendLine($"Timestamp       : {now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Active Scene    : {(scene.IsValid() ? scene.path : "None")}");
        sb.AppendLine($"Total QuestSOs  : {allQuests.Count}");
        sb.AppendLine($"Total Dialogues : {allDialogues.Count}");
        sb.AppendLine($"Scene NPC_Talks : {allNpcTalks.Length}");
        sb.AppendLine($"Scene Monsters  : {(sceneMonsterIds.Count > 0 ? string.Join(", ", sceneMonsterIds.OrderBy(x => x)) : "(None detected)")}");
        sb.AppendLine();

        // Check duplicate questIds across all quests
        var questIdCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (QuestSO q in allQuests)
        {
            if (q == null || string.IsNullOrWhiteSpace(q.questId)) continue;
            string id = q.questId.Trim();
            questIdCounts[id] = questIdCounts.TryGetValue(id, out int c) ? c + 1 : 1;
        }

        // Map each DialogueSO to the Scene NPCs that include it in Conversations
        var dialogueToNpcPaths = new Dictionary<DialogueSO, List<string>>();
        var npcsWithNullSlots = new List<string>();
        foreach (NPC_Talk talk in allNpcTalks)
        {
            if (talk == null) continue;
            string npcPath = GetHierarchyPath(talk.transform);
            if (talk.Conversations == null) continue;

            int nullCount = 0;
            foreach (DialogueSO root in talk.Conversations)
            {
                if (root == null)
                {
                    nullCount++;
                    continue;
                }

                if (!dialogueToNpcPaths.TryGetValue(root, out var owners))
                {
                    owners = new List<string>();
                    dialogueToNpcPaths[root] = owners;
                }
                if (!owners.Contains(npcPath)) owners.Add(npcPath);
            }

            if (nullCount > 0)
            {
                npcsWithNullSlots.Add($"{npcPath} ({nullCount} null slot(s))");
                totalIssues++;
            }
        }

        // Audit each QuestSO
        var knownQuestIds = new HashSet<string>(questIdCounts.Keys, StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < allQuests.Count; i++)
        {
            QuestSO q = allQuests[i];
            if (q == null) continue;

            string questPath = AssetDatabase.GetAssetPath(q);
            bool isGenerated = questPath.IndexOf("/Generated/", StringComparison.OrdinalIgnoreCase) >= 0;
            var issues = new List<string>();

            sb.AppendLine("------------------------------------------------------------");
            sb.AppendLine($"QUEST #{i + 1}: {q.questName}  [{(isGenerated ? "GENERATED" : "EXISTING")}]");
            sb.AppendLine($"  AssetPath  : {questPath}");
            sb.AppendLine($"  QuestID    : '{q.questId}' | Level: {q.questLevel} | EXP: {q.expReward}");

            if (string.IsNullOrWhiteSpace(q.questId))
                issues.Add("Missing questId (string state tracking & PostComplete guards cannot work).");
            else if (questIdCounts.TryGetValue(q.questId.Trim(), out int dupCount) && dupCount > 1)
                issues.Add($"Duplicate questId '{q.questId}' shared by {dupCount} QuestSO assets.");

            if (string.IsNullOrWhiteSpace(q.questName))
                issues.Add("Missing questName.");

            // Kill objective check
            if (!string.IsNullOrWhiteSpace(q.targetMonsterId))
            {
                sb.AppendLine($"  Kill Goal  : '{q.targetMonsterId}' x{q.requiredAmount}");
                if (q.requiredAmount <= 0)
                    issues.Add("targetMonsterId is set but requiredAmount <= 0.");
                if (sceneMonsterIds.Count > 0 && !sceneMonsterIds.Contains(q.targetMonsterId.Trim()))
                    issues.Add($"targetMonsterId '{q.targetMonsterId}' does not match any scene EnemyHealth monsterId.");
            }
            else if (q.requiredAmount > 0)
            {
                issues.Add($"requiredAmount is {q.requiredAmount} but targetMonsterId is empty.");
            }

            // Other objectives check
            int objCount = q.objectives != null ? q.objectives.Count : 0;
            sb.AppendLine($"  Objectives : {objCount}");
            if (q.objectives != null)
            {
                for (int o = 0; o < q.objectives.Count; o++)
                {
                    OtherObjectives obj = q.objectives[o];
                    if (obj == null)
                    {
                        issues.Add($"Objective[{o}] is null.");
                        continue;
                    }

                    string targetDesc =
                        obj.TargetItem != null ? $"Item:{obj.TargetItem.itemName}" :
                        obj.TargetActor != null ? $"Actor:{obj.TargetActor.actorName}" :
                        obj.TargetLocation != null ? $"Location:{obj.TargetLocation.name}" : "NULL";

                    sb.AppendLine($"    - [{o}] {targetDesc} x{obj.requiredAmount} | desc='{obj.description}'");

                    if (targetDesc == "NULL")
                        issues.Add($"Objective[{o}] has no TargetItem, TargetActor, or TargetLocation assigned.");
                    if (obj.requiredAmount <= 0)
                        issues.Add($"Objective[{o}] has requiredAmount <= 0.");
                }
            }

            if (string.IsNullOrWhiteSpace(q.targetMonsterId) && objCount == 0)
                issues.Add("Quest has no kill objective and no OtherObjectives (completes immediately on accept).");

            // Rewards check
            int rewardCount = q.rewardItems != null ? q.rewardItems.Count : 0;
            sb.AppendLine($"  Rewards    : {q.expReward} EXP, {rewardCount} item(s)");
            if (q.rewardItems != null)
            {
                for (int r = 0; r < q.rewardItems.Count; r++)
                {
                    QuestReward rew = q.rewardItems[r];
                    if (rew == null || rew.item == null)
                        issues.Add($"rewardItems[{r}] has a null ItemSO.");
                    else if (rew.amount <= 0)
                        issues.Add($"rewardItems[{r}] ('{rew.item.itemName}') has amount <= 0.");
                }
            }

            // Collect all dialogues referencing this quest (seeds + BFS branches)
            List<DialogueSO> linkedDialogues = CollectQuestDialogues(q, allDialogues);
            if (string.IsNullOrWhiteSpace(q.targetMonsterId) && objCount == 0 && linkedDialogues.Count == 0)
            {
                sb.AppendLine("  [SKIPPED - UI Placeholder QuestSO (0 objectives, 0 linked dialogues)]");
                sb.AppendLine();
                continue;
            }

            var npcOwners = new HashSet<string>();
            var rootPrioritiesByNpc = new Dictionary<string, Dictionary<int, List<string>>>();

            bool hasOffer = false;
            bool hasInProgress = false;
            bool hasTurnIn = false;
            bool hasPostComplete = false;

            sb.AppendLine($"  Linked DialogueSOs ({linkedDialogues.Count}):");
            foreach (DialogueSO d in linkedDialogues)
            {
                string dPath = AssetDatabase.GetAssetPath(d);
                dialogueToNpcPaths.TryGetValue(d, out var owners);
                bool isRootOnNpc = owners != null && owners.Count > 0;
                if (isRootOnNpc)
                {
                    foreach (string owner in owners)
                    {
                        npcOwners.Add(owner);
                        if (!rootPrioritiesByNpc.TryGetValue(owner, out var prioMap))
                        {
                            prioMap = new Dictionary<int, List<string>>();
                            rootPrioritiesByNpc[owner] = prioMap;
                        }
                        if (!prioMap.TryGetValue(d.priority, out var names))
                        {
                            names = new List<string>();
                            prioMap[d.priority] = names;
                        }
                        names.Add(d.name);
                    }
                }

                // Stage classification
                if (d.questSOToTrigger == q && d.soTriggerState == QuestState.InProgress)
                    hasOffer = true;

                if (d.requiredQuestSO == q && d.soQuestRequirementState == QuestState.InProgress)
                    hasInProgress = true;

                bool isTurnInCandidate = d.requiredQuestSO == q && d.soQuestRequirementState == QuestState.Completed;
                if (isTurnInCandidate)
                {
                    hasTurnIn = true;
                    bool hasHandInGuard =
                        !string.IsNullOrWhiteSpace(q.questId) &&
                        string.Equals(d.requiredQuestId?.Trim(), q.questId.Trim(), StringComparison.OrdinalIgnoreCase) &&
                        d.stringQuestRequirementState == QuestState.InProgress;

                    bool shadowedByHigherPostComplete = !string.IsNullOrWhiteSpace(q.questId) &&
                        linkedDialogues.Any(other =>
                            other != null &&
                            other.requiredQuestSO == null &&
                            string.Equals(other.requiredQuestId?.Trim(), q.questId.Trim(), StringComparison.OrdinalIgnoreCase) &&
                            other.stringQuestRequirementState == QuestState.Completed &&
                            other.priority > d.priority);

                    if (!hasHandInGuard && !shadowedByHigherPostComplete)
                        issues.Add($"TurnIn node '{d.name}' lacks requiredQuestId='{q.questId}' (InProgress) guard and has no higher-priority PostComplete node.");
                }


                if (!string.IsNullOrWhiteSpace(q.questId) &&
                    d.requiredQuestSO == null &&
                    string.Equals(d.requiredQuestId?.Trim(), q.questId.Trim(), StringComparison.OrdinalIgnoreCase) &&
                    d.stringQuestRequirementState == QuestState.Completed)
                {
                    hasPostComplete = true;
                }

                // Check lines & options hygiene
                int lineCount = d.dialogueLines != null ? d.dialogueLines.Length : 0;
                int optCount = d.dialogueOptions != null ? d.dialogueOptions.Length : 0;
                if (lineCount == 0)
                    issues.Add($"DialogueSO '{d.name}' has 0 dialogueLines.");
                else
                {
                    for (int l = 0; l < lineCount; l++)
                    {
                        if (d.dialogueLines[l] == null || d.dialogueLines[l].actor == null)
                            issues.Add($"DialogueSO '{d.name}' line[{l}] has null actor.");
                        else if (string.IsNullOrWhiteSpace(d.dialogueLines[l].text))
                            issues.Add($"DialogueSO '{d.name}' line[{l}] has empty text.");
                    }
                }

                if (d.dialogueOptions != null)
                {
                    for (int o = 0; o < d.dialogueOptions.Length; o++)
                    {
                        var opt = d.dialogueOptions[o];
                        if (opt == null || string.IsNullOrWhiteSpace(opt.optionText))
                            issues.Add($"DialogueSO '{d.name}' option[{o}] has empty optionText.");
                        if (opt != null && opt.nextDialogue == d)
                            issues.Add($"DialogueSO '{d.name}' option[{o}] loops back to itself.");
                    }
                }

                string reqSoStr = d.requiredQuestSO != null ? $"{d.requiredQuestSO.name}:{d.soQuestRequirementState}" : "None";
                string reqIdStr = !string.IsNullOrEmpty(d.requiredQuestId) ? $"'{d.requiredQuestId}':{d.stringQuestRequirementState}" : "None";
                string trigSoStr = d.questSOToTrigger != null ? $"{d.questSOToTrigger.name}->{d.soTriggerState}" : "None";
                string trigIdStr = !string.IsNullOrEmpty(d.questIdToTrigger) ? $"'{d.questIdToTrigger}'->{d.stringTriggerState}" : "None";
                string ownerTag = isRootOnNpc ? $" [ROOT on: {string.Join(", ", owners)}]" : " [Branch/Unassigned]";

                sb.AppendLine($"    - {d.name} (prio={d.priority}, lines={lineCount}, opts={optCount}){ownerTag}");
                sb.AppendLine($"      Path={dPath} | ReqSO={reqSoStr} | ReqID={reqIdStr} | TrigSO={trigSoStr} | TrigID={trigIdStr}");
            }

            // Stage & NPC ownership summary checks
            if (npcOwners.Count == 0)
                issues.Add("No scene NPC_Talk references any DialogueSO for this quest (orphaned in active scene).");
            if (!hasOffer)
                issues.Add("Missing Offer trigger (no linked DialogueSO sets questSOToTrigger -> InProgress).");
            if (!hasInProgress)
                issues.Add("Missing InProgress reminder node (requiredQuestSO = InProgress).");
            if (!hasTurnIn)
                issues.Add("Missing TurnIn node (requiredQuestSO = Completed).");
            if (!hasPostComplete)
                issues.Add("Missing PostComplete thank-you node (requiredQuestId = Completed).");

            // Priority collision check per NPC
            foreach (var npcEntry in rootPrioritiesByNpc)
            {
                foreach (var prioEntry in npcEntry.Value)
                {
                    if (prioEntry.Value.Count > 1)
                        issues.Add($"Priority collision ({prioEntry.Key}) on NPC '{npcEntry.Key}' between: {string.Join(", ", prioEntry.Value)}.");
                }
            }

            sb.AppendLine($"  Issues Found ({issues.Count}):");
            if (issues.Count == 0)
            {
                sb.AppendLine("    (None - matches 4-stage standard)");
            }
            else
            {
                foreach (string iss in issues)
                {
                    sb.AppendLine("    ! " + iss);
                    totalIssues++;
                }
            }
            sb.AppendLine();
        }

        // Check Scene NPC_Talk null slots
        sb.AppendLine("============================================================");
        sb.AppendLine($"SCENE NPC_TALK NULL CONVERSATION SLOTS ({npcsWithNullSlots.Count}):");
        if (npcsWithNullSlots.Count == 0) sb.AppendLine("  (None)");
        else foreach (string s in npcsWithNullSlots) sb.AppendLine("  ! " + s);
        sb.AppendLine();

        // Check standalone string-only quest IDs in DialogueSOs (not backed by a QuestSO)
        var stringOnlyFlags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (DialogueSO d in allDialogues)
        {
            if (d == null) continue;
            if (!string.IsNullOrWhiteSpace(d.requiredQuestId) && !knownQuestIds.Contains(d.requiredQuestId.Trim()))
                stringOnlyFlags.Add($"{d.requiredQuestId.Trim()} (required by {d.name})");
            if (!string.IsNullOrWhiteSpace(d.questIdToTrigger) && !knownQuestIds.Contains(d.questIdToTrigger.Trim()))
                stringOnlyFlags.Add($"{d.questIdToTrigger.Trim()} (triggered by {d.name})");
        }

        sb.AppendLine($"STANDALONE STRING-FLAG DIALOGUES (No QuestSO, informational): {stringOnlyFlags.Count}");
        foreach (string flag in stringOnlyFlags.OrderBy(x => x))
            sb.AppendLine("  - " + flag);

        // Save report to QuestLogs/Audits/
        string dir = GetAuditLogsDirectory();
        Directory.CreateDirectory(dir);
        string fileName = $"ExistingQuestAudit_{now:yyyyMMdd_HHmmss}.txt";
        string fullPath = Path.Combine(dir, fileName);
        File.WriteAllText(fullPath, sb.ToString(), Encoding.UTF8);

        Debug.Log($"[QuestAudit] Audited {allQuests.Count} QuestSO(s) -> {totalIssues} issue(s) found.\nSaved full report to: {fullPath}");
        EditorUtility.RevealInFinder(fullPath);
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

        // Include parent roots that branch into a seed (e.g., Offer root -> OfferAccept node that triggers QuestSO)
        bool addedParent;
        do
        {
            addedParent = false;
            foreach (DialogueSO d in allDialogues)
            {
                if (d == null || seeds.Contains(d) || d.dialogueOptions == null) continue;
                foreach (DialogueOption opt in d.dialogueOptions)
                {
                    if (opt?.nextDialogue != null && seeds.Contains(opt.nextDialogue))
                    {
                        seeds.Add(d);
                        addedParent = true;
                        break;
                    }
                }
            }
        } while (addedParent);

        // Include downstream branches (e.g., OfferDecline)
        var result = new HashSet<DialogueSO>(seeds);
        var queue = new Queue<DialogueSO>(seeds);
        while (queue.Count > 0)
        {
            DialogueSO curr = queue.Dequeue();
            if (curr?.dialogueOptions == null) continue;
            foreach (DialogueOption opt in curr.dialogueOptions)
            {
                if (opt?.nextDialogue != null && result.Add(opt.nextDialogue))
                    queue.Enqueue(opt.nextDialogue);
            }
        }

        return result.OrderBy(d => d.priority).ThenBy(d => d.name).ToList();
    }

    private static HashSet<string> CollectSceneMonsterIds()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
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
}
