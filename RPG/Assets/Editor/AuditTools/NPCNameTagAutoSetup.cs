using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;


public static class NPCNameTagAutoSetup
{
    private const string ActorFolder = "Assets/Scripts/NPC/ActorSO";

    private static readonly string[] IgnoredActorNames =
    {
        "player", "warrior", "bluewarrior", "blue warrior",
        "traveller", "traveler", "hero", "unknown"
    };

    private static readonly (string pathContains, string exactLeafName, string targetActorName)[] UniqueIdentityRules =
    {
        ("Collect Some Materials", null, "Garrick"),
        ("Wanderer NPCs", null, "Rowan"),
        ("Greetings", "Villager", "Bram"),
        ("Greetings", "Villager 1", "Cedric"),
        ("Greetings", "Villager 2", "Mira")
    };

    public static void AddOrRefreshAllNpcNameTags()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid())
        {
            Debug.LogWarning("[NPCNameTag] No active scene loaded.");
            return;
        }

        Undo.SetCurrentGroupName("Add / Refresh All NPC Name Tags");
        int undoGroup = Undo.GetCurrentGroup();

        // 1. Ensure each duplicate NPC has its own ActorSO and non-shared DialogueSOs
        foreach (var rule in UniqueIdentityRules)
        {
            AssignUniqueActorToNpc(scene, rule.pathContains, rule.exactLeafName, rule.targetActorName);
        }

        // 2. Build/refresh overhead tags on all NPCs and report any remaining duplicates
        TMP_FontAsset bangersFont = FindBangersFont();
        NPC[] npcs = Object.FindObjectsByType<NPC>(FindObjectsInactive.Include);

        int count = 0;
        var seenLabels = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var report = new StringBuilder();
        report.AppendLine("[NPCNameTag] Updated NPC Name Tags:");

        foreach (NPC npc in npcs)
        {
            if (npc == null) continue;

            NPC_NameTag tag = npc.GetComponent<NPC_NameTag>();
            if (tag == null)
                tag = Undo.AddComponent<NPC_NameTag>(npc.gameObject);
            else
                Undo.RecordObject(tag, "Refresh NPC Name Tag");

            if (tag.fontAsset == null && bangersFont != null)
                tag.fontAsset = bangersFont;

            if (Mathf.Approximately(tag.yOffset, 1.05f))
                tag.yOffset = 1.35f;

            tag.BuildOrRefreshNameTag();
            string label = tag.ResolveDisplayName();
            report.AppendLine($"  - {npc.gameObject.name} -> \"{label}\"");

            if (!seenLabels.TryGetValue(label, out var owners))
            {
                owners = new List<string>();
                seenLabels[label] = owners;
            }
            owners.Add(npc.gameObject.name);
            count++;
        }

        Undo.CollapseUndoOperations(undoGroup);
        if (count > 0) EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();

        Debug.Log(report.ToString());

        int duplicateCount = 0;
        foreach (var kvp in seenLabels)
        {
            if (kvp.Value.Count > 1)
            {
                duplicateCount++;
                Debug.LogWarning($"[NPCNameTag] Duplicate label \"{kvp.Key}\" shared by: {string.Join(", ", kvp.Value)}");
            }
        }

        if (duplicateCount == 0)
            Debug.Log("[NPCNameTag] All NPCs have unique names (0 duplicates).");
    }

    private static void AssignUniqueActorToNpc(Scene scene, string pathContains, string exactLeafName, string targetActorName)
    {
        NPC_Talk[] allTalks = Object.FindObjectsByType<NPC_Talk>(FindObjectsInactive.Include);
        NPC_Talk targetNpc = null;

        foreach (NPC_Talk talk in allTalks)
        {
            if (talk == null) continue;
            string path = GetHierarchyPath(talk.transform);
            if (!path.Contains(pathContains)) continue;
            if (!string.IsNullOrEmpty(exactLeafName) && !string.Equals(talk.gameObject.name, exactLeafName, StringComparison.Ordinal))
                continue;

            targetNpc = talk;
            break;
        }

        if (targetNpc == null || targetNpc.Conversations == null || targetNpc.Conversations.Count == 0)
            return;

        ActorSO currentActor = FindPrimaryNpcActor(targetNpc);
        if (currentActor == null) return;

        // Already assigned to this unique actor — skip for idempotency
        if (string.Equals(currentActor.actorName?.Trim(), targetActorName, StringComparison.OrdinalIgnoreCase))
            return;

        string newActorPath = $"{ActorFolder}/{targetActorName}.asset";
        ActorSO newActor = AssetDatabase.LoadAssetAtPath<ActorSO>(newActorPath);
        if (newActor == null)
        {
            newActor = Object.Instantiate(currentActor);
            newActor.name = targetActorName;
            newActor.actorName = targetActorName;
            AssetDatabase.CreateAsset(newActor, newActorPath);
            EditorUtility.SetDirty(newActor);
        }
        else if (newActor.actorName != targetActorName)
        {
            newActor.actorName = targetActorName;
            EditorUtility.SetDirty(newActor);
        }

        // Gather DialogueSOs referenced by other NPCs so shared assets are cloned, never mutated in place
        var usedByOthers = new HashSet<DialogueSO>();
        foreach (NPC_Talk other in allTalks)
        {
            if (other == null || other == targetNpc || other.Conversations == null) continue;
            foreach (DialogueSO root in other.Conversations)
                CollectReachableDialogues(root, usedByOthers);
        }

        var clonedMap = new Dictionary<DialogueSO, DialogueSO>();
        Undo.RecordObject(targetNpc, $"Assign {targetActorName} DialogueSOs");

        for (int i = 0; i < targetNpc.Conversations.Count; i++)
        {
            DialogueSO root = targetNpc.Conversations[i];
            if (root == null) continue;

            targetNpc.Conversations[i] = RewriteActorInGraph(
                root, currentActor, newActor, targetActorName, usedByOthers, clonedMap, new HashSet<DialogueSO>());
        }

        if (targetNpc.currentConversation != null && clonedMap.TryGetValue(targetNpc.currentConversation, out DialogueSO mappedCurrent))
            targetNpc.currentConversation = mappedCurrent;

        EditorSceneManager.MarkSceneDirty(scene);
    }

    private static ActorSO FindPrimaryNpcActor(NPC_Talk talk)
    {
        var visited = new HashSet<DialogueSO>();
        foreach (DialogueSO convo in talk.Conversations)
        {
            ActorSO found = FindPrimaryActorInDialogue(convo, visited);
            if (found != null) return found;
        }
        return null;
    }

    private static ActorSO FindPrimaryActorInDialogue(DialogueSO node, HashSet<DialogueSO> visited)
    {
        if (node == null || !visited.Add(node)) return null;

        if (node.dialogueLines != null)
        {
            foreach (DialogueLine line in node.dialogueLines)
            {
                if (line?.actor == null) continue;
                if (!IsIgnoredActor(line.actor.actorName) && !IsIgnoredActor(line.actor.name))
                    return line.actor;
            }
        }

        if (node.dialogueOptions != null)
        {
            foreach (DialogueOption opt in node.dialogueOptions)
            {
                ActorSO found = FindPrimaryActorInDialogue(opt?.nextDialogue, visited);
                if (found != null) return found;
            }
        }

        return null;
    }

    private static DialogueSO RewriteActorInGraph(
        DialogueSO node,
        ActorSO oldActor,
        ActorSO newActor,
        string suffix,
        HashSet<DialogueSO> usedByOthers,
        Dictionary<DialogueSO, DialogueSO> clonedMap,
        HashSet<DialogueSO> visited)
    {
        if (node == null) return null;
        if (clonedMap.TryGetValue(node, out DialogueSO alreadyCloned)) return alreadyCloned;

        DialogueSO target = node;
        if (usedByOthers.Contains(node) && ReferencesActor(node, oldActor))
        {
            string origPath = AssetDatabase.GetAssetPath(node);
            string dir = Path.GetDirectoryName(origPath)?.Replace("\\", "/") ?? "Assets/Scripts/NPC/DialogueSO";
            string fileName = Path.GetFileNameWithoutExtension(origPath);
            string newPath = AssetDatabase.GenerateUniqueAssetPath($"{dir}/{fileName}_{suffix}.asset");

            target = Object.Instantiate(node);
            target.name = $"{fileName}_{suffix}";
            AssetDatabase.CreateAsset(target, newPath);
            clonedMap[node] = target;
        }

        if (!visited.Add(target)) return target;

        bool changed = false;
        if (target.dialogueLines != null)
        {
            for (int i = 0; i < target.dialogueLines.Length; i++)
            {
                if (target.dialogueLines[i] != null && target.dialogueLines[i].actor == oldActor)
                {
                    target.dialogueLines[i].actor = newActor;
                    changed = true;
                }
            }
        }

        if (target.dialogueOptions != null)
        {
            for (int i = 0; i < target.dialogueOptions.Length; i++)
            {
                if (target.dialogueOptions[i]?.nextDialogue != null)
                {
                    DialogueSO updatedNext = RewriteActorInGraph(
                        target.dialogueOptions[i].nextDialogue,
                        oldActor, newActor, suffix, usedByOthers, clonedMap, visited);

                    if (updatedNext != target.dialogueOptions[i].nextDialogue)
                    {
                        target.dialogueOptions[i].nextDialogue = updatedNext;
                        changed = true;
                    }
                }
            }
        }

        if (changed) EditorUtility.SetDirty(target);
        return target;
    }

    private static bool IsIgnoredActor(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return true;
        string trimmed = name.Trim();
        foreach (string ignored in IgnoredActorNames)
        {
            if (string.Equals(trimmed, ignored, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static bool ReferencesActor(DialogueSO node, ActorSO actor)
    {
        if (node?.dialogueLines == null) return false;
        foreach (DialogueLine line in node.dialogueLines)
        {
            if (line != null && line.actor == actor) return true;
        }
        return false;
    }

    private static void CollectReachableDialogues(DialogueSO node, HashSet<DialogueSO> set)
    {
        if (node == null || !set.Add(node)) return;
        if (node.dialogueOptions == null) return;
        foreach (DialogueOption opt in node.dialogueOptions)
        {
            if (opt?.nextDialogue != null)
                CollectReachableDialogues(opt.nextDialogue, set);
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

    private static TMP_FontAsset FindBangersFont()
    {
        string[] guids = AssetDatabase.FindAssets("Bangers SDF t:TMP_FontAsset");
        if (guids.Length > 0)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[0]);
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        }
        return null;
    }
}
