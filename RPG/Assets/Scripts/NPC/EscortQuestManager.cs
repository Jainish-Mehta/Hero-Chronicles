using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EscortQuestManager : MonoBehaviour
{
    public static EscortQuestManager Instance { get; private set; }

    public EscortCompanion ActiveCompanion { get; private set; }
    public QuestSO ActiveEscortQuest { get; private set; }
    public Vector3 ActiveDestination { get; private set; }
    public bool HasActiveEscort => ActiveCompanion != null && ActiveEscortQuest != null && ActiveCompanion.IsActiveEscort;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    public static EscortQuestManager EnsureInstance()
    {
        if (Instance != null) return Instance;
        EscortQuestManager existing = FindAnyObjectByType<EscortQuestManager>(FindObjectsInactive.Include);
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }

        GameObject go = new GameObject("EscortQuestManager");
        return go.AddComponent<EscortQuestManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void OnEnable()
    {
        QuestEvents.OnQuestAccepted += HandleQuestAccepted;
        QuestEvents.OnQuestCompleted += HandleQuestCompleted;
    }

    private void OnDisable()
    {
        QuestEvents.OnQuestAccepted -= HandleQuestAccepted;
        QuestEvents.OnQuestCompleted -= HandleQuestCompleted;
        UnsubscribeCompanion();
    }

    private void Start()
    {
        StartCoroutine(ResumeAnySavedEscortAfterRestore());
    }

    private IEnumerator ResumeAnySavedEscortAfterRestore()
    {
        // Wait until SaveSystem finishes restoring active quests
        yield return null;
        float wait = 0f;
        while (SaveSystem.IsRestoring && wait < 3f)
        {
            wait += Time.unscaledDeltaTime;
            yield return null;
        }
        yield return null;

        QuestManager qm = QuestManager.Instance;
        if (qm == null) yield break;

        List<QuestSO> active = qm.GetActiveQuests();
        for (int i = 0; i < active.Count; i++)
        {
            QuestSO q = active[i];
            if (q != null && q.isEscortQuest && !qm.IsEscortArrived(q))
            {
                TryStartEscortForQuest(q, teleportCompanionNearPlayer: true);
                break;
            }
        }
    }

    private void HandleQuestAccepted(QuestSO quest)
    {
        if (quest == null || !quest.isEscortQuest) return;
        TryStartEscortForQuest(quest, teleportCompanionNearPlayer: false);
    }

    private void HandleQuestCompleted(QuestSO quest)
    {
        if (quest != null && quest == ActiveEscortQuest)
            StopActiveEscort();
    }

    public bool TryStartEscortForQuest(QuestSO quest, bool teleportCompanionNearPlayer = false)
    {
        if (quest == null || !quest.isEscortQuest) return false;

        NPC targetNpc = FindEscortNpc(quest);
        if (targetNpc == null)
        {
            Debug.LogWarning($"[EscortQuestManager] Could not find escort NPC for quest '{quest.questName}'.");
            return false;
        }

        if (!TryResolveDestination(quest, out Vector3 destPos))
            destPos = new Vector3(quest.escortDestinationPoint.x, quest.escortDestinationPoint.y, 0f);

        StopActiveEscort();

        EscortCompanion comp = targetNpc.GetComponent<EscortCompanion>();
        if (comp == null) comp = targetNpc.gameObject.AddComponent<EscortCompanion>();
        targetNpc.escortCompanion = comp;

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        Transform playerTf = playerObj != null ? playerObj.transform : null;

        if (teleportCompanionNearPlayer && playerTf != null)
        {
            Vector2 nearPos = (Vector2)playerTf.position + new Vector2(-1.4f, -0.35f);
            bool pElev = Grid2DPathfinder.IsTransformElevated(playerTf);
            if (Grid2DPathfinder.Instance != null &&
                Grid2DPathfinder.Instance.TryFindNearestWalkablePoint(nearPos, pElev, 5, out Vector2 safe))
            {
                nearPos = safe;
            }
            targetNpc.transform.position = new Vector3(nearPos.x, nearPos.y, targetNpc.transform.position.z);
        }

        ActiveEscortQuest = quest;
        ActiveCompanion = comp;
        ActiveDestination = destPos;

        comp.OnArrivedAtDestination += HandleCompanionArrived;
        targetNpc.BeginEscort();
        comp.StartEscorting(playerTf, destPos, quest.escortArrivalRadius > 0.5f ? quest.escortArrivalRadius : 3.2f);

        if (QuestManager.Instance != null)
            QuestManager.Instance.SetTrackedQuest(quest);

        WorldMapController map = FindAnyObjectByType<WorldMapController>(FindObjectsInactive.Include);
        if (map != null) map.RefreshQuestSearchZone();

        string companionName = ResolveCompanionDisplayName(targetNpc, quest);
        GameToastUI.Show("ESCORT STARTED", $"Guide {companionName} safely to the marked destination.");
        return true;
    }

    public static bool TryResolveDestination(QuestSO quest, out Vector3 destPos)
    {
        destPos = Vector3.zero;
        if (quest == null) return false;

        if (quest.escortDestinationLocation != null)
        {
            LocationVisitedTrigger[] triggers = FindObjectsByType<LocationVisitedTrigger>(FindObjectsInactive.Include);
            for (int i = 0; i < triggers.Length; i++)
            {
                if (triggers[i] == null || triggers[i].Location != quest.escortDestinationLocation) continue;
                if (triggers[i].TryGetComponent(out Collider2D col))
                    destPos = col.bounds.center;
                else
                    destPos = triggers[i].transform.position;
                return true;
            }
        }

        if (quest.escortDestinationPoint.sqrMagnitude > 0.01f)
        {
            destPos = new Vector3(quest.escortDestinationPoint.x, quest.escortDestinationPoint.y, 0f);
            return true;
        }

        return false;
    }

    private void HandleCompanionArrived(EscortCompanion companion)
    {
        QuestSO finishedQuest = ActiveEscortQuest;
        NPC npc = companion != null ? companion.GetComponent<NPC>() : null;
        string companionName = ResolveCompanionDisplayName(npc, finishedQuest);

        UnsubscribeCompanion();
        ActiveCompanion = null;
        ActiveEscortQuest = null;

        if (npc != null)
            npc.EndEscort(NPC.NPCState.Idle);

        if (finishedQuest != null && QuestManager.Instance != null)
            QuestManager.Instance.MarkEscortArrived(finishedQuest);

        if (SFXManager.Instance != null) SFXManager.Instance.PlayMenuOpen();
        GameToastUI.Show("ESCORT COMPLETE", $"{companionName} arrived safely! Speak to turn in the quest.");

        WorldMapController map = FindAnyObjectByType<WorldMapController>(FindObjectsInactive.Include);
        if (map != null) map.RefreshQuestSearchZone();
    }

    public void StopActiveEscort()
    {
        if (ActiveCompanion != null)
        {
            UnsubscribeCompanion();
            ActiveCompanion.StopEscorting();
            NPC npc = ActiveCompanion.GetComponent<NPC>();
            if (npc != null) npc.EndEscort(NPC.NPCState.Idle);
        }

        ActiveCompanion = null;
        ActiveEscortQuest = null;
    }

    private void UnsubscribeCompanion()
    {
        if (ActiveCompanion != null)
            ActiveCompanion.OnArrivedAtDestination -= HandleCompanionArrived;
    }

    private static NPC FindEscortNpc(QuestSO quest)
    {
        NPC[] allNpcs = FindObjectsByType<NPC>(FindObjectsInactive.Include);

        // 1. Match by ActorSO in NPC_Talk conversations
        if (quest.escortActor != null)
        {
            for (int i = 0; i < allNpcs.Length; i++)
            {
                NPC npc = allNpcs[i];
                if (npc == null || !npc.gameObject.activeInHierarchy) continue;
                NPC_Talk talk = npc.GetComponent<NPC_Talk>();
                if (talk != null && talk.Conversations != null)
                {
                    for (int c = 0; c < talk.Conversations.Count; c++)
                    {
                        DialogueSO d = talk.Conversations[c];
                        if (d == null || d.dialogueLines == null) continue;
                        for (int l = 0; l < d.dialogueLines.Length; l++)
                        {
                            if (d.dialogueLines[l] != null && d.dialogueLines[l].actor == quest.escortActor)
                                return npc;
                        }
                    }
                }
            }
        }

        // 2. Match by override name or ActorSO name against GameObject or NPC_NameTag
        string targetName = !string.IsNullOrWhiteSpace(quest.escortNpcNameOverride)
            ? quest.escortNpcNameOverride.Trim()
            : (quest.escortActor != null ? quest.escortActor.actorName : "");

        if (!string.IsNullOrWhiteSpace(targetName))
        {
            for (int i = 0; i < allNpcs.Length; i++)
            {
                NPC npc = allNpcs[i];
                if (npc == null || !npc.gameObject.activeInHierarchy) continue;

                if (npc.gameObject.name.IndexOf(targetName, StringComparison.OrdinalIgnoreCase) >= 0)
                    return npc;

                NPC_NameTag tag = npc.GetComponent<NPC_NameTag>();
                if (tag != null && tag.ResolveDisplayName().IndexOf(targetName, StringComparison.OrdinalIgnoreCase) >= 0)
                    return npc;
            }
        }

        return null;
    }

    private static string ResolveCompanionDisplayName(NPC npc, QuestSO quest)
    {
        if (quest != null && quest.escortActor != null && !string.IsNullOrWhiteSpace(quest.escortActor.actorName))
            return quest.escortActor.actorName;
        if (npc != null)
        {
            NPC_NameTag tag = npc.GetComponent<NPC_NameTag>();
            if (tag != null) return tag.ResolveDisplayName();
            return npc.gameObject.name;
        }
        return "your companion";
    }
}