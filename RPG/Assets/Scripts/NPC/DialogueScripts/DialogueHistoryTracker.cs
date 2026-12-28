using System.Collections.Generic;
using UnityEngine;

public class DialogueHistoryTracker : MonoBehaviour
{
    private readonly HashSet<ActorSO> spokenNPCs = new HashSet<ActorSO>();

    public void RecordNPC(ActorSO npc)
    {
        if (npc != null && !spokenNPCs.Contains(npc))
            spokenNPCs.Add(npc);
    }

    public bool HasSpokenWith(ActorSO actorSO)
    {
        return actorSO != null && spokenNPCs.Contains(actorSO);
    }

    public List<string> ExportSpokenActorIds()
    {
        List<string> ids = new List<string>();
        foreach (ActorSO actor in spokenNPCs)
        {
            if (actor == null) continue;
            string key = SaveAssetRegistry.GetActorKey(actor);
            if (!string.IsNullOrEmpty(key)) ids.Add(key);
        }
        return ids;
    }

    public void ImportSpokenActorIds(List<string> ids, SaveAssetRegistry registry)
    {
        spokenNPCs.Clear();
        if (ids == null || registry == null) return;
        for (int i = 0; i < ids.Count; i++)
        {
            ActorSO actor = registry.FindActor(ids[i]);
            if (actor != null) spokenNPCs.Add(actor);
        }
    }

    public void ClearAll()
    {
        spokenNPCs.Clear();
    }
}