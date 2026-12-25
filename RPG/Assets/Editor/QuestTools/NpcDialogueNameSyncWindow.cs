using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public class NpcDialogueNameSyncWindow : EditorWindow
{
    private const string SyncedActorsRoot = "Assets/Scripts/NPC/ActorSO/Synced";

    private static readonly string[] PlayerActorNames =
    {
        "BlueWarrior", "Blue Warrior", "Warrior", "Player"
    };

    private static readonly string[] LegacyGenericNames =
    {
        "Bob"
    };

    private bool checkActorNameMismatches = true;
    private bool checkDialogueTextMismatches = true;
    private bool keepMrPrefix = false;

    private readonly List<NpcSyncPlan> plans = new List<NpcSyncPlan>();
    private bool hasScanned;
    private string lastStatusMessage = string.Empty;
    private string lastLogFilePath = string.Empty;
    private Vector2 scrollPos;

    private class TextLineFix
    {
        public bool Include = true;
        public DialogueSO Dialogue;
        public string DialoguePath;
        public int LineIndex;
        public string SpeakerName;
        public string OldText;
        public string NewText;
        public bool IsSharedDialogue;
    }

    private class NpcSyncPlan
    {
        public NPC_Talk NpcTalk;
        public string HierarchyPath;
        public string DisplayName;

        public ActorSO PrimaryActor;
        public bool ActorNeedsSync;
        public bool ActorIsSharedWithOtherNpc;
        public bool IncludeActorFix = true;

        public readonly List<DialogueSO> OwnedDialogues = new List<DialogueSO>();
        public readonly List<TextLineFix> TextFixes = new List<TextLineFix>();

        public bool HasAnyIssue => ActorNeedsSync || TextFixes.Count > 0;
    }

    [MenuItem("Dungeon/Quest Tools/Sync NPC Names & Dialogue Text", false, 29)]
    public static void OpenWindow()
    {
        var win = GetWindow<NpcDialogueNameSyncWindow>("NPC Name & Dialogue Sync");
        win.minSize = new Vector2(660f, 680f);
        win.RunDryRunScan();
    }

    private static string GetLogsDirectory()
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        return Path.Combine(projectRoot, "QuestLogs", "NameSync");
    }

    private static string GetPreviewLogsDirectory()
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        return Path.Combine(projectRoot, "QuestLogs", "Previews");
    }

    private void OnGUI()
    {
        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

        EditorGUILayout.LabelField("NPC NameTag <-> ActorSO & Dialogue Text Sync", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Scans every scene NPC with an NPC_NameTag and compares its overhead name against its ActorSO.actorName " +
            "and hardcoded names in its DialogueSO lines (such as legacy 'Mr.Bob' / 'Bob' references), while preserving " +
            "'Blue Bob', 'Red Bob', and 'Purple Bob'.",
            MessageType.Info);

        if (!string.IsNullOrEmpty(lastStatusMessage))
        {
            EditorGUILayout.HelpBox(lastStatusMessage, MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (!string.IsNullOrEmpty(lastLogFilePath) && File.Exists(lastLogFilePath))
                {
                    if (GUILayout.Button("Reveal Latest Sync Log", GUILayout.Height(24)))
                        EditorUtility.RevealInFinder(lastLogFilePath);
                }

                if (GUILayout.Button("Open QuestLogs/NameSync Folder", GUILayout.Height(24)))
                {
                    string dir = GetLogsDirectory();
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
        EditorGUILayout.LabelField("1. Scan Options", EditorStyles.boldLabel);
        using (new EditorGUILayout.VerticalScope("box"))
        {
            EditorGUI.BeginChangeCheck();
            checkActorNameMismatches = EditorGUILayout.ToggleLeft(
                "Check & sync ActorSO.actorName to match overhead NPC_NameTag (clones ActorSO if shared)",
                checkActorNameMismatches);

            checkDialogueTextMismatches = EditorGUILayout.ToggleLeft(
                "Check & replace stale hardcoded names (e.g., 'Mr.Bob', old ActorSO name) in DialogueSO lines",
                checkDialogueTextMismatches);

            keepMrPrefix = EditorGUILayout.ToggleLeft(
                "Keep 'Mr.' prefix when replacing 'Mr.Bob' (ON = 'Mr. Rowan', OFF = 'Rowan')",
                keepMrPrefix);

            if (EditorGUI.EndChangeCheck() && hasScanned)
                RunDryRunScan();

            EditorGUILayout.Space(4);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Scan Scene NPCs & Dialogue Text", GUILayout.Height(28)))
                    RunDryRunScan();

                if (GUILayout.Button("Open NameSync Logs", GUILayout.Width(155), GUILayout.Height(28)))
                {
                    string dir = GetLogsDirectory();
                    Directory.CreateDirectory(dir);
                    EditorUtility.RevealInFinder(dir);
                }
            }
        }
    }

    private void DrawPreviewAndApplySection()
    {
        EditorGUILayout.LabelField("2. Dry-Run Preview & Editable Replacements", EditorStyles.boldLabel);
        using (new EditorGUILayout.VerticalScope("box"))
        {
            if (!hasScanned)
            {
                EditorGUILayout.HelpBox("Click 'Scan Scene NPCs & Dialogue Text' to find name mismatches.", MessageType.None);
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Copy Preview (Clipboard)", GUILayout.Height(24)))
                {
                    EditorGUIUtility.systemCopyBuffer = BuildPreviewReport();
                    Debug.Log("[NpcNameSync] Copied dry-run preview to clipboard.");
                }

                if (GUILayout.Button("Export Preview (.txt)", GUILayout.Height(24)))
                {
                    ExportPreviewReport();
                }
            }
            EditorGUILayout.Space(4);

            var actionablePlans = plans.Where(p => p.HasAnyIssue).ToList();
            if (actionablePlans.Count == 0)
            {
                EditorGUILayout.HelpBox("0 mismatches found — all scene NPC name tags, ActorSO names, and dialogue lines are in sync!", MessageType.Info);
                return;
            }

            int selectedFixes = 0;

            foreach (NpcSyncPlan plan in actionablePlans)
            {
                using (new EditorGUILayout.VerticalScope("box"))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField(
                            $"NPC Tag: '{plan.DisplayName}'  |  {plan.HierarchyPath}",
                            EditorStyles.boldLabel);

                        if (GUILayout.Button("Select NPC", GUILayout.Width(85)))
                        {
                            Selection.activeGameObject = plan.NpcTalk.gameObject;
                            EditorGUIUtility.PingObject(plan.NpcTalk.gameObject);
                        }
                    }

                    if (plan.ActorNeedsSync && plan.PrimaryActor != null)
                    {
                        string actionLabel = plan.ActorIsSharedWithOtherNpc
                            ? $"Clone shared ActorSO '{plan.PrimaryActor.actorName}' -> new '{plan.DisplayName}.asset' & rebind this NPC's lines"
                            : $"Rename ActorSO '{plan.PrimaryActor.name}': actorName '{plan.PrimaryActor.actorName}' -> '{plan.DisplayName}'";

                        plan.IncludeActorFix = EditorGUILayout.ToggleLeft(actionLabel, plan.IncludeActorFix);
                        if (plan.IncludeActorFix) selectedFixes++;
                    }

                    foreach (TextLineFix fix in plan.TextFixes)
                    {
                        EditorGUILayout.Space(3);
                        using (new EditorGUILayout.VerticalScope("helpbox"))
                        {
                            using (new EditorGUILayout.HorizontalScope())
                            {
                                string sharedTag = fix.IsSharedDialogue ? " [SHARED DIALOGUE]" : string.Empty;
                                fix.Include = EditorGUILayout.ToggleLeft(
                                    $"{fix.Dialogue.name} [Line {fix.LineIndex}, Speaker: {fix.SpeakerName}]{sharedTag}",
                                    fix.Include,
                                    EditorStyles.miniBoldLabel);

                                if (GUILayout.Button("Ping", GUILayout.Width(50)))
                                    EditorGUIUtility.PingObject(fix.Dialogue);
                            }

                            if (fix.Include)
                            {
                                selectedFixes++;
                                EditorGUILayout.LabelField("Before: " + fix.OldText.Replace("\n", " \\n "), EditorStyles.wordWrappedMiniLabel);
                                EditorGUILayout.LabelField("After (editable):", EditorStyles.miniLabel);
                                fix.NewText = EditorGUILayout.TextArea(fix.NewText, GUILayout.MinHeight(34));
                            }
                        }
                    }
                }
            }

            EditorGUILayout.Space(6);
            EditorGUI.BeginDisabledGroup(selectedFixes == 0);
            Color prevBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.55f, 0.9f, 0.6f);
            if (GUILayout.Button($"Apply Selected Name Fixes & Write Log ({selectedFixes} change(s))", GUILayout.Height(34)))
            {
                ApplyFixes();
            }
            GUI.backgroundColor = prevBg;
            EditorGUI.EndDisabledGroup();
        }
    }

    private void RunDryRunScan()
    {
        plans.Clear();
        lastStatusMessage = string.Empty;
        hasScanned = true;

        NPC_Talk[] allTalks = Object.FindObjectsByType<NPC_Talk>(FindObjectsInactive.Include);

        // First pass: map each NPC's display name, reachable dialogues, and primary actor
        var npcDisplayNames = new Dictionary<NPC_Talk, string>();
        var npcDialogues = new Dictionary<NPC_Talk, List<DialogueSO>>();
        var npcPrimaryActors = new Dictionary<NPC_Talk, ActorSO>();

        var dialogueOwnerNames = new Dictionary<DialogueSO, HashSet<string>>();
        var actorOwnerNames = new Dictionary<ActorSO, HashSet<string>>();

        foreach (NPC_Talk talk in allTalks)
        {
            if (talk == null) continue;

            NPC_NameTag nameTag = talk.GetComponent<NPC_NameTag>();
            string displayName = nameTag != null ? nameTag.ResolveDisplayName()?.Trim() : string.Empty;
            if (string.IsNullOrWhiteSpace(displayName))
                continue;

            List<DialogueSO> reachable = CollectReachableDialogues(talk);
            ActorSO primaryActor = ResolvePrimaryNpcActor(reachable);

            npcDisplayNames[talk] = displayName;
            npcDialogues[talk] = reachable;
            npcPrimaryActors[talk] = primaryActor;

            foreach (DialogueSO d in reachable)
            {
                if (!dialogueOwnerNames.TryGetValue(d, out var dSet))
                {
                    dSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    dialogueOwnerNames[d] = dSet;
                }
                dSet.Add(displayName);
            }

            if (primaryActor != null)
            {
                if (!actorOwnerNames.TryGetValue(primaryActor, out var aSet))
                {
                    aSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    actorOwnerNames[primaryActor] = aSet;
                }
                aSet.Add(displayName);
            }
        }

        // Second pass: build sync plans
        foreach (NPC_Talk talk in allTalks.OrderBy(t => GetHierarchyPath(t.transform)))
        {
            if (talk == null || !npcDisplayNames.TryGetValue(talk, out string displayName))
                continue;

            List<DialogueSO> reachable = npcDialogues[talk];
            ActorSO primaryActor = npcPrimaryActors[talk];

            var plan = new NpcSyncPlan
            {
                NpcTalk = talk,
                HierarchyPath = GetHierarchyPath(talk.transform),
                DisplayName = displayName,
                PrimaryActor = primaryActor
            };
            plan.OwnedDialogues.AddRange(reachable);

            if (checkActorNameMismatches && primaryActor != null)
            {
                string currentActorName = primaryActor.actorName?.Trim() ?? string.Empty;
                if (!string.Equals(currentActorName, displayName, StringComparison.OrdinalIgnoreCase))
                {
                    plan.ActorNeedsSync = true;
                    plan.ActorIsSharedWithOtherNpc =
                        actorOwnerNames.TryGetValue(primaryActor, out var owners) && owners.Count > 1;
                }
            }

            if (checkDialogueTextMismatches)
            {
                var oldNameCandidates = CollectOldNameCandidates(displayName, primaryActor);

                foreach (DialogueSO d in reachable)
                {
                    if (d?.dialogueLines == null) continue;
                    bool isShared = dialogueOwnerNames.TryGetValue(d, out var dOwners) && dOwners.Count > 1;

                    for (int i = 0; i < d.dialogueLines.Length; i++)
                    {
                        DialogueLine line = d.dialogueLines[i];
                        if (line == null || string.IsNullOrWhiteSpace(line.text)) continue;

                        string updated = ReplaceStaleNames(line.text, oldNameCandidates, displayName, keepMrPrefix);
                        if (!string.Equals(updated, line.text, StringComparison.Ordinal))
                        {
                            plan.TextFixes.Add(new TextLineFix
                            {
                                Include = !isShared,
                                Dialogue = d,
                                DialoguePath = AssetDatabase.GetAssetPath(d),
                                LineIndex = i,
                                SpeakerName = line.actor != null ? line.actor.actorName : "Unknown",
                                OldText = line.text,
                                NewText = updated,
                                IsSharedDialogue = isShared
                            });
                        }
                    }
                }
            }

            plans.Add(plan);
        }
    }

    private void ApplyFixes()
    {
        Scene scene = SceneManager.GetActiveScene();
        DateTime now = DateTime.Now;

        var log = new StringBuilder();
        log.AppendLine("============================================================");
        log.AppendLine("NPC NAME & DIALOGUE SYNC LOG");
        log.AppendLine("============================================================");
        log.AppendLine($"Timestamp    : {now:yyyy-MM-dd HH:mm:ss}");
        log.AppendLine($"Active Scene : {(scene.IsValid() ? scene.path : "None")}");
        log.AppendLine();

        Undo.SetCurrentGroupName("Sync NPC Names & Dialogue Text");
        int undoGroup = Undo.GetCurrentGroup();

        int actorChanges = 0;
        int lineChanges = 0;

        foreach (NpcSyncPlan plan in plans)
        {
            if (!plan.HasAnyIssue) continue;

            bool planHadChanges = false;
            var npcLog = new StringBuilder();

            // 1. ActorSO sync
            if (plan.ActorNeedsSync && plan.IncludeActorFix && plan.PrimaryActor != null)
            {
                if (plan.ActorIsSharedWithOtherNpc)
                {
                    EnsureFolder(SyncedActorsRoot);
                    string safeName = SanitizeFileName(plan.DisplayName);
                    string newActorPath = AssetDatabase.GenerateUniqueAssetPath($"{SyncedActorsRoot}/{safeName}.asset");

                    ActorSO cloned = ScriptableObject.CreateInstance<ActorSO>();
                    cloned.name = safeName;
                    cloned.actorName = plan.DisplayName;
                    cloned.portrait = plan.PrimaryActor.portrait;

                    AssetDatabase.CreateAsset(cloned, newActorPath);
                    EditorUtility.SetDirty(cloned);

                    int reboundLines = 0;
                    foreach (DialogueSO d in plan.OwnedDialogues)
                    {
                        if (d?.dialogueLines == null) continue;
                        bool dialogueDirty = false;
                        for (int i = 0; i < d.dialogueLines.Length; i++)
                        {
                            if (d.dialogueLines[i] != null && d.dialogueLines[i].actor == plan.PrimaryActor)
                            {
                                if (!dialogueDirty)
                                {
                                    Undo.RecordObject(d, "Rebind Cloned ActorSO");
                                    dialogueDirty = true;
                                }
                                d.dialogueLines[i].actor = cloned;
                                reboundLines++;
                            }
                        }
                        if (dialogueDirty) EditorUtility.SetDirty(d);
                    }

                    actorChanges++;
                    planHadChanges = true;
                    npcLog.AppendLine($"  - Cloned shared ActorSO '{plan.PrimaryActor.name}' -> '{newActorPath}' (actorName='{cloned.actorName}') and rebound {reboundLines} line(s)");
                }
                else
                {
                    string oldActorName = plan.PrimaryActor.actorName;
                    Undo.RecordObject(plan.PrimaryActor, "Sync ActorSO Name");
                    plan.PrimaryActor.actorName = plan.DisplayName;
                    EditorUtility.SetDirty(plan.PrimaryActor);

                    actorChanges++;
                    planHadChanges = true;
                    npcLog.AppendLine($"  - Updated ActorSO '{AssetDatabase.GetAssetPath(plan.PrimaryActor)}': actorName '{oldActorName}' -> '{plan.DisplayName}'");
                }
            }

            // 2. Dialogue line text replacements
            foreach (TextLineFix fix in plan.TextFixes)
            {
                if (!fix.Include || fix.Dialogue == null || fix.Dialogue.dialogueLines == null) continue;
                if (fix.LineIndex < 0 || fix.LineIndex >= fix.Dialogue.dialogueLines.Length) continue;
                if (string.Equals(fix.Dialogue.dialogueLines[fix.LineIndex].text, fix.NewText, StringComparison.Ordinal)) continue;

                Undo.RecordObject(fix.Dialogue, "Sync NPC Name in Dialogue Text");
                fix.Dialogue.dialogueLines[fix.LineIndex].text = fix.NewText;
                EditorUtility.SetDirty(fix.Dialogue);

                lineChanges++;
                planHadChanges = true;
                npcLog.AppendLine($"  - {fix.DialoguePath} [Line {fix.LineIndex}]:");
                npcLog.AppendLine($"      Before: \"{fix.OldText.Replace("\n", "\\n")}\"");
                npcLog.AppendLine($"      After : \"{fix.NewText.Replace("\n", "\\n")}\"");
            }

            if (planHadChanges)
            {
                log.AppendLine($"[NPC] '{plan.DisplayName}' ({plan.HierarchyPath})");
                log.Append(npcLog);
                log.AppendLine();
            }
        }

        Undo.CollapseUndoOperations(undoGroup);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        string logsDir = GetLogsDirectory();
        Directory.CreateDirectory(logsDir);
        string fileName = $"NameSync_{now:yyyyMMdd_HHmmss}.txt";
        lastLogFilePath = Path.Combine(logsDir, fileName);
        File.WriteAllText(lastLogFilePath, log.ToString(), Encoding.UTF8);

        string historyPath = Path.Combine(logsDir, "namesync_history.log");
        File.AppendAllText(
            historyPath,
            $"[{now:yyyy-MM-dd HH:mm:ss}] ActorChanges={actorChanges}, LineChanges={lineChanges} | Log={fileName}{Environment.NewLine}",
            Encoding.UTF8);

        string status = $"Synced {actorChanges} ActorSO(s) and {lineChanges} dialogue line(s). Saved log to QuestLogs/NameSync/{fileName}.";
        Debug.Log("[NpcNameSync] " + status);

        RunDryRunScan();
        lastStatusMessage = status;
    }

    private string BuildPreviewReport()
    {
        Scene scene = SceneManager.GetActiveScene();
        var actionable = plans.Where(p => p.HasAnyIssue).ToList();
        var sb = new StringBuilder();
        sb.AppendLine("============================================================");
        sb.AppendLine("NPC NAME & DIALOGUE SYNC DRY-RUN PREVIEW");
        sb.AppendLine("============================================================");
        sb.AppendLine($"Timestamp    : {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Active Scene : {(scene.IsValid() ? scene.path : "None")}");
        sb.AppendLine($"NPCs Scanned : {plans.Count} | NPCs With Mismatches: {actionable.Count}");
        sb.AppendLine();

        foreach (NpcSyncPlan plan in actionable)
        {
            sb.AppendLine($"[NPC] Tag='{plan.DisplayName}' | Path={plan.HierarchyPath}");
            if (plan.ActorNeedsSync && plan.PrimaryActor != null)
            {
                string mode = plan.ActorIsSharedWithOtherNpc ? "CLONE SHARED" : "RENAME";
                sb.AppendLine($"  - ActorSO ({mode}): '{plan.PrimaryActor.actorName}' ({AssetDatabase.GetAssetPath(plan.PrimaryActor)}) -> '{plan.DisplayName}'");
            }
            foreach (TextLineFix fix in plan.TextFixes)
            {
                string shared = fix.IsSharedDialogue ? " [SHARED]" : "";
                sb.AppendLine($"  - Line ({fix.Dialogue.name}[{fix.LineIndex}], Speaker={fix.SpeakerName}){shared}:");
                sb.AppendLine($"      Before: \"{fix.OldText.Replace("\n", "\\n")}\"");
                sb.AppendLine($"      After : \"{fix.NewText.Replace("\n", "\\n")}\"");
            }
            sb.AppendLine();
        }

        return sb.ToString();
    }

    private void ExportPreviewReport()
    {
        string dir = GetPreviewLogsDirectory();
        Directory.CreateDirectory(dir);
        string fileName = $"NameSyncPreview_{DateTime.Now:yyyyMMdd_HHmmss}.txt";
        string fullPath = Path.Combine(dir, fileName);
        File.WriteAllText(fullPath, BuildPreviewReport(), Encoding.UTF8);
        Debug.Log($"[NpcNameSync] Exported dry-run preview to: {fullPath}");
        EditorUtility.RevealInFinder(fullPath);
    }

    private static List<string> CollectOldNameCandidates(string displayName, ActorSO primaryActor)
    {
        var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        bool displayIsBobVariant = displayName.IndexOf("Bob", StringComparison.OrdinalIgnoreCase) >= 0;

        if (primaryActor != null)
        {
            if (!string.IsNullOrWhiteSpace(primaryActor.actorName) &&
                !string.Equals(primaryActor.actorName.Trim(), displayName, StringComparison.OrdinalIgnoreCase))
                candidates.Add(primaryActor.actorName.Trim());

            if (!string.IsNullOrWhiteSpace(primaryActor.name) &&
                !string.Equals(primaryActor.name.Trim(), displayName, StringComparison.OrdinalIgnoreCase) &&
                primaryActor.name.IndexOf("NPC", StringComparison.OrdinalIgnoreCase) < 0)
                candidates.Add(primaryActor.name.Trim());
        }

        if (!displayIsBobVariant)
        {
            foreach (string legacy in LegacyGenericNames)
                candidates.Add(legacy);
        }

        return candidates.OrderByDescending(s => s.Length).ToList();
    }

    private static string ReplaceStaleNames(string input, List<string> oldNames, string newName, bool keepMr)
    {
        string result = input;
        foreach (string oldName in oldNames)
        {
            if (string.IsNullOrWhiteSpace(oldName) || oldName.Length < 2) continue;

            string escaped = Regex.Escape(oldName);

            // Replace "Mr.Bob" / "Mr. Bob" / "Mr Bob" (excluding Blue/Red/Purple Bob)
            string mrPattern = $@"(?i)(?<!\b(?:Blue|Red|Purple)\s)\bMr\.?\s*{escaped}\b";
            string mrReplacement = keepMr ? $"Mr. {newName}" : newName;
            result = Regex.Replace(result, mrPattern, mrReplacement);

            // Replace standalone old name (excluding Blue/Red/Purple Bob)
            string plainPattern = $@"(?i)(?<!\b(?:Blue|Red|Purple)\s)\b{escaped}\b";
            result = Regex.Replace(result, plainPattern, newName);
        }
        return result;
    }

    private static List<DialogueSO> CollectReachableDialogues(NPC_Talk talk)
    {
        var visited = new HashSet<DialogueSO>();
        var queue = new Queue<DialogueSO>();

        if (talk.Conversations != null)
        {
            foreach (DialogueSO d in talk.Conversations)
            {
                if (d != null && visited.Add(d))
                    queue.Enqueue(d);
            }
        }

        while (queue.Count > 0)
        {
            DialogueSO curr = queue.Dequeue();
            if (curr?.dialogueOptions == null) continue;
            foreach (DialogueOption opt in curr.dialogueOptions)
            {
                if (opt?.nextDialogue != null && visited.Add(opt.nextDialogue))
                    queue.Enqueue(opt.nextDialogue);
            }
        }

        return visited.OrderBy(d => d.name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static ActorSO ResolvePrimaryNpcActor(List<DialogueSO> dialogues)
    {
        foreach (DialogueSO d in dialogues)
        {
            if (d?.dialogueLines == null) continue;
            foreach (DialogueLine line in d.dialogueLines)
            {
                if (line?.actor != null && !IsPlayerActor(line.actor))
                    return line.actor;
            }
        }
        return null;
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
        if (string.IsNullOrWhiteSpace(raw)) return "Actor";
        char[] invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(raw.Length);
        foreach (char c in raw.Trim())
            sb.Append(Array.IndexOf(invalid, c) >= 0 || c == '/' || c == '\\' ? '_' : c);
        return sb.ToString();
    }
}
