using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EscortQuestManager : MonoBehaviour
{
    public static EscortQuestManager Instance { get; private set; }

    [Header("Ambush Enemy Prefab (Auto-Resolves From EnemyRespawnManager)")]
    public GameObject ambushEnemyPrefab;

    public EscortCompanion ActiveCompanion { get; private set; }
    public QuestSO ActiveEscortQuest { get; private set; }
    public Vector3 ActiveDestination { get; private set; }
    public bool HasActiveEscort => ActiveCompanion != null && ActiveEscortQuest != null && ActiveCompanion.IsActiveEscort;
    public bool HasVulnerableEscort => HasActiveEscort && ActiveCompanion.IsVulnerableToEnemies;

    private Vector2 escortStartPosition;
    private readonly HashSet<int> triggeredAmbushIndices = new HashSet<int>();
    private readonly List<EnemyHealth> activeAmbushEnemies = new List<EnemyHealth>(8);
    private float nextRevertAllowedTime;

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
        ResolveAmbushPrefab();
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
        DespawnAllAmbushEnemies();
    }

    private void Start()
    {
        StartCoroutine(RestoreEscortsAndSettledPatrolsAfterLoad());
    }

    private void Update()
    {
        if (!HasVulnerableEscort || ActiveEscortQuest == null || PauseManager.IsPaused)
            return;

        CheckTwoZoneAmbushTriggers();
    }

    private void ResolveAmbushPrefab()
    {
        if (ambushEnemyPrefab != null) return;
        EnemyRespawnManager rm = FindAnyObjectByType<EnemyRespawnManager>(FindObjectsInactive.Include);
        if (rm != null && rm.enemyPrefab != null)
            ambushEnemyPrefab = rm.enemyPrefab;
    }

    private IEnumerator RestoreEscortsAndSettledPatrolsAfterLoad()
    {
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

        // 1. Apply permanent destination patrols for completed one-time story escorts
        IReadOnlyList<SettledEscortNpcSaveEntry> settled = qm.GetSettledEscortNpcs();
        for (int i = 0; i < settled.Count; i++)
        {
            SettledEscortNpcSaveEntry entry = settled[i];
            if (entry == null || string.IsNullOrEmpty(entry.npcName)) continue;
            GameObject npcGo = GameObject.Find(entry.npcName);
            if (npcGo != null && npcGo.TryGetComponent(out NPC npc))
                ApplyDestinationPatrol(npc, new Vector2(entry.destX, entry.destY), warpImmediately: true);
        }

        // 2. Resume any active saved escort at its last reached Save Point (or start if none reached)
        List<QuestSO> active = qm.GetActiveQuests();
        for (int i = 0; i < active.Count; i++)
        {
            QuestSO q = active[i];
            if (q != null && q.isEscortQuest && !qm.IsEscortArrived(q))
            {
                TryStartEscortForQuest(q, resumingFromSave: true);
                break;
            }
        }
    }

    private void HandleQuestAccepted(QuestSO quest)
    {
        if (quest == null || !quest.isEscortQuest) return;
        TryStartEscortForQuest(quest, resumingFromSave: false);
    }

    private void HandleQuestCompleted(QuestSO quest)
    {
        if (quest != null && quest == ActiveEscortQuest)
            StopActiveEscort();
    }

    public bool TryStartEscortForQuest(QuestSO quest, bool resumingFromSave = false)
    {
        if (quest == null || !quest.isEscortQuest) return false;

        NPC targetNpc = FindEscortNpc(quest);
        if (targetNpc == null)
        {
            Debug.LogWarning("[EscortQuestManager] Could not find escort NPC for quest '" + quest.questName + "'.");
            return false;
        }

        if (!TryResolveDestination(quest, out Vector3 destPos))
            destPos = new Vector3(quest.escortDestinationPoint.x, quest.escortDestinationPoint.y, 0f);

        StopActiveEscort();
        ResolveAmbushPrefab();

        EscortCompanion comp = targetNpc.GetComponent<EscortCompanion>();
        if (comp == null) comp = targetNpc.gameObject.AddComponent<EscortCompanion>();
        targetNpc.escortCompanion = comp;

        escortStartPosition = targetNpc.transform.position;
        triggeredAmbushIndices.Clear();

        List<Vector2> route = BuildRouteCheckpoints(quest, destPos);
        int savedCpIdx = QuestManager.Instance != null ? QuestManager.Instance.GetEscortCheckpointIndex(quest) : -1;
        int startRouteIdx = 0;

        // If resuming from a reached Quest Save Point, place NPC at that Save Point and mark prior segments cleared
        if (savedCpIdx >= 0 && savedCpIdx < route.Count)
        {
            startRouteIdx = Mathf.Min(savedCpIdx + 1, route.Count - 1);
            Vector2 cpPos = route[savedCpIdx];
            targetNpc.transform.position = new Vector3(cpPos.x, cpPos.y, targetNpc.transform.position.z);

            if (quest.escortAmbushZones != null)
            {
                for (int i = 0; i < quest.escortAmbushZones.Count; i++)
                {
                    if (quest.escortAmbushZones[i].segmentIndex <= savedCpIdx)
                        triggeredAmbushIndices.Add(i);
                }
            }
        }

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        Transform playerTf = playerObj != null ? playerObj.transform : null;

        ActiveEscortQuest = quest;
        ActiveCompanion = comp;
        ActiveDestination = destPos;

        comp.OnArrivedAtDestination += HandleCompanionArrived;
        comp.OnCheckpointReached += HandleCheckpointReached;
        comp.OnCompanionDefeated += HandleCompanionDefeated;
        comp.OnPlayerDiedDuringEscort += HandlePlayerDiedDuringEscort;

        targetNpc.BeginEscort();
        comp.StartGuidedEscort(
            playerTf,
            route,
            startRouteIdx,
            destPos,
            quest.escortArrivalRadius > 0.5f ? quest.escortArrivalRadius : 3.2f,
            quest.escortMaxHealth > 0 ? quest.escortMaxHealth : 60);

        if (resumingFromSave)
        {
            string resumeMsg = savedCpIdx >= 0
                ? "Waiting at Checkpoint " + (savedCpIdx + 1) + " - come lead the way!"
                : "Ready at the start whenever you are!";
            comp.ShowSpeechBubble(resumeMsg, 3.6f);
        }

        if (QuestManager.Instance != null)
            QuestManager.Instance.SetTrackedQuest(quest);

        WorldMapController map = FindAnyObjectByType<WorldMapController>(FindObjectsInactive.Include);
        if (map != null) map.RefreshQuestSearchZone();

        string companionName = ResolveCompanionDisplayName(targetNpc, quest);
        GameToastUI.Show("ESCORT STARTED", "Stay beside " + companionName + " and protect them along the route!");
        return true;
    }

    private static List<Vector2> BuildRouteCheckpoints(QuestSO quest, Vector3 destPos)
    {
        var route = new List<Vector2>();
        if (quest.escortCheckpoints != null && quest.escortCheckpoints.Count > 0)
        {
            for (int i = 0; i < quest.escortCheckpoints.Count; i++)
                route.Add(quest.escortCheckpoints[i]);
        }

        Vector2 finalPt = new Vector2(destPos.x, destPos.y);
        if (route.Count == 0 || Vector2.Distance(route[route.Count - 1], finalPt) > 1.5f)
            route.Add(finalPt);

        return route;
    }

    // --- Two-Zone Runtime Ambush Spawner ---

    private void CheckTwoZoneAmbushTriggers()
    {
        if (ActiveEscortQuest.escortAmbushZones == null || ActiveEscortQuest.escortAmbushZones.Count == 0)
            return;

        Vector2 npcPos = ActiveCompanion.transform.position;
        for (int i = 0; i < ActiveEscortQuest.escortAmbushZones.Count; i++)
        {
            if (triggeredAmbushIndices.Contains(i)) continue;
            EscortAmbushZone zone = ActiveEscortQuest.escortAmbushZones[i];
            if (zone == null) continue;

            float bigRad = Mathf.Max(3.5f, zone.bigTriggerRadius);
            if (Vector2.Distance(npcPos, zone.bigTriggerCenter) <= bigRad)
            {
                triggeredAmbushIndices.Add(i);
                SpawnAmbushWave(zone);
            }
        }
    }

    private void SpawnAmbushWave(EscortAmbushZone zone)
    {
        ResolveAmbushPrefab();
        if (ambushEnemyPrefab == null)
        {
            Debug.LogWarning("[EscortQuestManager] Cannot spawn ambush wave: ambushEnemyPrefab is null.");
            return;
        }

        int count = Mathf.Clamp(zone.enemyCount, 1, 5);
        int npcFocused = Mathf.Clamp(zone.npcFocusedCount, 0, count);
        Grid2DPathfinder pf = Grid2DPathfinder.Instance;

        for (int i = 0; i < count; i++)
        {
            float angle = (i / (float)count) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.4f, 0.4f);
            float r = UnityEngine.Random.Range(0.4f, Mathf.Max(0.8f, zone.dropZoneRadius));
            Vector2 spawnPos = zone.dropZoneCenter + new Vector2(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r);

            if (pf != null && pf.TryFindNearestWalkablePoint(spawnPos, false, 6, out Vector2 safe))
                spawnPos = safe;

            GameObject clone = Instantiate(ambushEnemyPrefab, new Vector3(spawnPos.x, spawnPos.y, 0f), Quaternion.identity);
            clone.name = "EscortAmbush_Goblin_" + (i + 1);
            clone.SetActive(true);

            EnemyHealth eh = clone.GetComponent<EnemyHealth>();
            if (eh != null)
            {
                eh.useGlobalRespawnManager = false;
                eh.OnDied += HandleAmbushEnemyDied;
                activeAmbushEnemies.Add(eh);
            }

            Enemy_Movement em = clone.GetComponent<Enemy_Movement>();
            if (em != null)
            {
                em.isEscortAmbushEnemy = true;
                em.preferEscortTarget = i < npcFocused;
                em.playerDetectionRange = Mathf.Max(em.playerDetectionRange, 10.5f);
            }
        }

        string compName = ResolveCompanionDisplayName(ActiveCompanion != null ? ActiveCompanion.GetComponent<NPC>() : null, ActiveEscortQuest);
        if (SFXManager.Instance != null) SFXManager.Instance.PlayAmbushAlert();
        if (ActiveCompanion != null)
            ActiveCompanion.ShowSpeechBubble("Ambush ahead! Protect me!", 3.0f);
        GameToastUI.Show("AMBUSH AHEAD", "Goblins dropped ahead of " + compName + "! Intercept them!");
    }

    private void HandleAmbushEnemyDied(EnemyHealth eh)
    {
        if (eh != null)
        {
            eh.OnDied -= HandleAmbushEnemyDied;
            activeAmbushEnemies.Remove(eh);
        }
    }

    public bool HasAmbushEnemyNear(Vector2 pos, float radius)
    {
        float radSq = radius * radius;
        for (int i = activeAmbushEnemies.Count - 1; i >= 0; i--)
        {
            EnemyHealth e = activeAmbushEnemies[i];
            if (e == null || e.IsDead)
            {
                activeAmbushEnemies.RemoveAt(i);
                continue;
            }
            if (Vector2.SqrMagnitude((Vector2)e.transform.position - pos) <= radSq)
                return true;
        }
        return false;
    }

    private void DespawnAllAmbushEnemies()
    {
        for (int i = 0; i < activeAmbushEnemies.Count; i++)
        {
            EnemyHealth e = activeAmbushEnemies[i];
            if (e != null)
            {
                e.OnDied -= HandleAmbushEnemyDied;
                Destroy(e.gameObject);
            }
        }
        activeAmbushEnemies.Clear();
    }

    // --- Checkpoints & Failure Revert ---

    private void HandleCheckpointReached(EscortCompanion companion, int checkpointIndex)
    {
        if (ActiveEscortQuest == null) return;
        if (QuestManager.Instance != null)
            QuestManager.Instance.SetEscortCheckpointIndex(ActiveEscortQuest, checkpointIndex);

        string compName = ResolveCompanionDisplayName(companion != null ? companion.GetComponent<NPC>() : null, ActiveEscortQuest);
        if (SFXManager.Instance != null) SFXManager.Instance.PlayWaypointUnlock();
        GameToastUI.Show("QUEST SAVE POINT", compName + " reached Checkpoint " + (checkpointIndex + 1) + "! Progress saved.");
    }

    private void HandleCompanionDefeated(EscortCompanion companion)
    {
        RevertEscortToLastSavePoint(companion, "was overwhelmed");
    }

    private void HandlePlayerDiedDuringEscort(EscortCompanion companion)
    {
        RevertEscortToLastSavePoint(companion, "lost sight of you");
    }

    private void RevertEscortToLastSavePoint(EscortCompanion companion, string reasonPhrase)
    {
        if (Time.unscaledTime < nextRevertAllowedTime) return;
        nextRevertAllowedTime = Time.unscaledTime + 1.5f;

        if (companion == null || ActiveEscortQuest == null) return;

        DespawnAllAmbushEnemies();

        int savedCpIdx = QuestManager.Instance != null ? QuestManager.Instance.GetEscortCheckpointIndex(ActiveEscortQuest) : -1;
        List<Vector2> route = BuildRouteCheckpoints(ActiveEscortQuest, ActiveDestination);
        string compName = ResolveCompanionDisplayName(companion.GetComponent<NPC>(), ActiveEscortQuest);

        // Reset only ambush zones on/after the checkpoint we are reverting to
        if (ActiveEscortQuest.escortAmbushZones != null)
        {
            for (int i = 0; i < ActiveEscortQuest.escortAmbushZones.Count; i++)
            {
                if (ActiveEscortQuest.escortAmbushZones[i].segmentIndex > savedCpIdx)
                    triggeredAmbushIndices.Remove(i);
            }
        }

        if (savedCpIdx >= 0 && savedCpIdx < route.Count)
        {
            Vector2 cpPos = route[savedCpIdx];
            int nextRouteIdx = Mathf.Min(savedCpIdx + 1, route.Count - 1);
            companion.WarpToSavePointAndWait(cpPos, nextRouteIdx, "Falling back to Checkpoint " + (savedCpIdx + 1) + "!");
            GameToastUI.Show("REVERTED TO SAVE POINT", compName + " " + reasonPhrase + " and returned to Checkpoint " + (savedCpIdx + 1) + ".");
        }
        else
        {
            triggeredAmbushIndices.Clear();
            companion.WarpToSavePointAndWait(escortStartPosition, 0, "Retreating to the start! Meet me here.");
            GameToastUI.Show("ESCORT RESET", compName + " " + reasonPhrase + ". Meet them at the start to try again.");
        }
    }

    // --- Destination Resolution & Post-Escort Patrol ---

    public static bool TryResolveDestination(QuestSO quest, out Vector3 destPos)
    {
        destPos = Vector3.zero;
        if (quest == null) return false;

        // Prefer exact walkable destination point when authored (prevents unreachable island center)
        if (quest.escortDestinationPoint.sqrMagnitude > 0.01f)
        {
            destPos = new Vector3(quest.escortDestinationPoint.x, quest.escortDestinationPoint.y, 0f);
            return true;
        }

        if (quest.escortCheckpoints != null && quest.escortCheckpoints.Count > 0)
        {
            Vector2 last = quest.escortCheckpoints[quest.escortCheckpoints.Count - 1];
            destPos = new Vector3(last.x, last.y, 0f);
            return true;
        }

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

        return false;
    }

    private void HandleCompanionArrived(EscortCompanion companion)
    {
        QuestSO finishedQuest = ActiveEscortQuest;
        Vector3 finalDest = ActiveDestination;
        NPC npc = companion != null ? companion.GetComponent<NPC>() : null;
        string companionName = ResolveCompanionDisplayName(npc, finishedQuest);

        DespawnAllAmbushEnemies();
        UnsubscribeCompanion();
        ActiveCompanion = null;
        ActiveEscortQuest = null;

        if (npc != null && finishedQuest != null)
        {
            if (!finishedQuest.isRepeatableOrDaily)
            {
                // Story escort: permanently patrol around the final destination
                Vector2 patrolCenter = new Vector2(finalDest.x, finalDest.y);
                ApplyDestinationPatrol(npc, patrolCenter, warpImmediately: false);
                if (QuestManager.Instance != null)
                    QuestManager.Instance.RecordSettledEscortNpc(finishedQuest, npc.gameObject.name, patrolCenter);
            }
            else
            {
                npc.EndEscort(NPC.NPCState.Idle);
            }
        }

        if (finishedQuest != null && QuestManager.Instance != null)
            QuestManager.Instance.MarkEscortArrived(finishedQuest);

        if (SFXManager.Instance != null) SFXManager.Instance.PlayQuestFanfare();
        GameToastUI.Show("ESCORT COMPLETE", companionName + " arrived safely! Speak to turn in the quest.");

        WorldMapController map = FindAnyObjectByType<WorldMapController>(FindObjectsInactive.Include);
        if (map != null) map.RefreshQuestSearchZone();
    }

    public static void ApplyDestinationPatrol(NPC npc, Vector2 center, bool warpImmediately)
    {
        if (npc == null) return;
        Grid2DPathfinder pf = Grid2DPathfinder.Instance;

        Vector2 safeCenter = center;
        if (pf != null && pf.TryFindNearestWalkablePoint(center, false, 6, out Vector2 cSafe))
            safeCenter = cSafe;

        if (warpImmediately)
        {
            npc.transform.position = new Vector3(safeCenter.x, safeCenter.y, npc.transform.position.z);
            NewElevationEntry.SyncActorElevation(npc.gameObject, false, 9);
        }

        var pts = new List<Vector2> { safeCenter };
        Vector2[] offsets = new[]
        {
            new Vector2(2.4f, 0.4f),
            new Vector2(-2.2f, 0.6f),
            new Vector2(0.4f, -2.0f),
            new Vector2(-1.6f, -1.6f)
        };

        for (int i = 0; i < offsets.Length && pts.Count < 3; i++)
        {
            Vector2 cand = safeCenter + offsets[i];
            if (pf == null || pf.IsWalkableWorld(cand, false))
                pts.Add(cand);
        }

        NPC_Movement mover = npc.GetComponent<NPC_Movement>();
        if (mover == null) mover = npc.gameObject.AddComponent<NPC_Movement>();
        mover.patrolPoints = pts.ToArray();
        mover.speed = 1.85f;
        mover.pauseDuration = 2.6f;
        mover.usePathfinding = true;
        npc.npcMovement = mover;

        npc.EndEscort(pts.Count >= 2 ? NPC.NPCState.Mover : NPC.NPCState.Idle);
    }

    public void StopActiveEscort()
    {
        DespawnAllAmbushEnemies();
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
        {
            ActiveCompanion.OnArrivedAtDestination -= HandleCompanionArrived;
            ActiveCompanion.OnCheckpointReached -= HandleCheckpointReached;
            ActiveCompanion.OnCompanionDefeated -= HandleCompanionDefeated;
            ActiveCompanion.OnPlayerDiedDuringEscort -= HandlePlayerDiedDuringEscort;
        }
    }

    private static NPC FindEscortNpc(QuestSO quest)
    {
        NPC[] allNpcs = FindObjectsByType<NPC>(FindObjectsInactive.Include);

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

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        SaveAssetRegistry reg = SaveAssetRegistry.Load();
        if (reg == null || reg.quests == null) return;

        for (int i = 0; i < reg.quests.Count; i++)
        {
            QuestSO q = reg.quests[i];
            if (q == null || !q.isEscortQuest) continue;

            // Green spheres + cyan path lines for Escort Checkpoints / Save Points
            if (q.escortCheckpoints != null && q.escortCheckpoints.Count > 0)
            {
                for (int c = 0; c < q.escortCheckpoints.Count; c++)
                {
                    Vector3 pt = new Vector3(q.escortCheckpoints[c].x, q.escortCheckpoints[c].y, 0f);
                    Gizmos.color = (c == q.escortCheckpoints.Count - 1) ? Color.cyan : Color.green;
                    Gizmos.DrawWireSphere(pt, 1.1f);
                    if (c > 0)
                    {
                        Vector3 prev = new Vector3(q.escortCheckpoints[c - 1].x, q.escortCheckpoints[c - 1].y, 0f);
                        Gizmos.color = new Color(0.4f, 0.95f, 1f, 0.85f);
                        Gizmos.DrawLine(prev, pt);
                    }
                }
            }

            // Yellow = Outer Big Trigger Zone | Red = Inner Enemy Drop Zone
            if (q.escortAmbushZones != null)
            {
                for (int z = 0; z < q.escortAmbushZones.Count; z++)
                {
                    EscortAmbushZone az = q.escortAmbushZones[z];
                    if (az == null) continue;
                    Gizmos.color = new Color(1.0f, 0.85f, 0.15f, 0.9f);
                    Gizmos.DrawWireSphere(new Vector3(az.bigTriggerCenter.x, az.bigTriggerCenter.y, 0f), az.bigTriggerRadius);
                    Gizmos.color = new Color(1.0f, 0.25f, 0.25f, 0.95f);
                    Gizmos.DrawWireSphere(new Vector3(az.dropZoneCenter.x, az.dropZoneCenter.y, 0f), az.dropZoneRadius);
                }
            }
        }
    }
#endif
}