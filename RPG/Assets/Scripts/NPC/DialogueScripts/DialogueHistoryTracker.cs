using UnityEngine;
using System.Collections.Generic;
using System.Collections;

public class DialogueHistoryTracker : MonoBehaviour
{
    private readonly HashSet<ActorSO> spokenNPCs = new HashSet<ActorSO>();


    public void RecordNPC(ActorSO npc)
    {
        if (!spokenNPCs.Contains(npc))
        {
            spokenNPCs.Add(npc);
            //Debug.Log($"Recorded NPC: {npc.actorName}");
        }
    }

    public bool HasSpokenWith(ActorSO actorSO)
    {
        return spokenNPCs.Contains(actorSO);
    }
}
