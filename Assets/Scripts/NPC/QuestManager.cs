using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class QuestManager : MonoBehaviour
{
    public static QuestManager Instance;
    public QuestRewardHandler rewardHandler;

    private readonly Dictionary<string, QuestState> questStates = new Dictionary<string, QuestState>();
    private readonly Dictionary<string, QuestTracker> activeTrackers = new Dictionary<string, QuestTracker>();
    private readonly Dictionary<QuestSO, Dictionary<OtherObjectives, int>> activeQuests = new Dictionary<QuestSO, Dictionary<OtherObjectives, int>>();
    private readonly List<QuestSO> activeQuestOrder = new List<QuestSO>();
    private readonly HashSet<QuestSO> completedQuests = new HashSet<QuestSO>();
    private readonly HashSet<string> claimedQuests = new HashSet<string>();
    private readonly HashSet<string> discoveredLockedQuestIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> completedEscortQuests = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> escortCheckpointIndices = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    private readonly List<SettledEscortNpcSaveEntry> settledEscortNpcs = new List<SettledEscortNpcSaveEntry>();

    public QuestSO TrackedQuest { get; private set; }
    public static event Action<QuestSO> OnTrackedQuestChanged;
    public static event Action<QuestSO> OnEscortObjectiveCompleted;
    public static event Action<QuestSO, int> OnEscortCheckpointSaved;

    // Live zero-GC watcher so map/minimap tracking always updates immediately on visit/pickup/talk/kill
    private float nextLiveCheckTime;
    private float nextKillMapRefreshTime;
    private int lastTrackedFingerprint = int.MinValue;
    private WorldMapController cachedWorldMap;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        OnTrackedQuestChanged = null;
        OnEscortObjectiveCompleted = null;
        OnEscortCheckpointSaved = null;
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            if (transform.parent == null)
                DontDestroyOnLoad(gameObject);

            ResolveRewardHandler();
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
        }
    }

    private void OnEnable()
    {
        EnemyHealth.OnMonsterDead += HandleMonsterDead;
        QuestEvents.IsQuestComplete += IsQuestComplete;
        ExpManager.OnLevelUp += HandlePlayerLevelUp;
    }

    private void OnDisable()
    {
        EnemyHealth.OnMonsterDead -= HandleMonsterDead;
        QuestEvents.IsQuestComplete -= IsQuestComplete;
        ExpManager.OnLevelUp -= HandlePlayerLevelUp;
    }

    private void Update()
    {
        if (Time.unscaledTime < nextLiveCheckTime) return;
        nextLiveCheckTime = Time.unscaledTime + 0.35f;

        QuestSO effective = GetEffectiveTrackedQuest();
        if (effective == null)
        {
            if (lastTrackedFingerprint != 0)
            {
                lastTrackedFingerprint = 0;
                RefreshMapSearchZoneSafe();
            }
            return;
        }

        // Compute deterministic objective progress fingerprint (allocates zero garbage)
        string fpKey = !string.IsNullOrEmpty(effective.questId) ? effective.questId : effective.name; int fp = fpKey != null ? fpKey.GetHashCode() : 17;
        unchecked
        {
            if (effective.objectives != null)
            {
                for (int i = 0; i < effective.objectives.Count; i++)
                {
                    OtherObjectives obj = effective.objectives[i];
                    if (obj == null) continue;
                    UpdateObjectiveProgress(effective, obj);
                    int amt = GetCurrentAmount(effective, obj);
                    fp = (fp * 397) ^ amt;
                }
            }

            if (!string.IsNullOrEmpty(effective.targetMonsterId) && effective.requiredAmount > 0)
            {
                QuestTracker tr = GetActiveTracker(effective.questId);
                fp = (fp * 397) ^ (tr != null ? tr.currentAmount : -1);
            }

            fp = (fp * 397) ^ (IsEscortArrived(effective) ? 1 : 0);
            fp = (fp * 397) ^ (IsQuestComplete(effective) ? 7 : 0);
        }

        if (fp != lastTrackedFingerprint)
        {
            lastTrackedFingerprint = fp;
            QuestTracker.NotifyProgressUpdated(effective);
            RefreshMapSearchZoneSafe();
            return;
        }

        // Continuously re-anchor live quest target & A* guide trail as NPCs, Escorts, or enemies move!
        if (Time.unscaledTime >= nextKillMapRefreshTime)
        {
            nextKillMapRefreshTime = Time.unscaledTime + 0.45f;
            RefreshMapSearchZoneSafe();
        }
    }

    private QuestSO GetEffectiveTrackedQuest()
    {
        QuestSO q = TrackedQuest;
        if (q == null || !activeQuests.ContainsKey(q))
        {
            q = GetTopLevelActiveQuests().FirstOrDefault() ?? activeQuestOrder.FirstOrDefault();
        }
        if (q != null && q.HasSubQuests)
        {
            QuestSO activeSub = GetActiveSubQuest(q);
            if (activeSub != null) q = activeSub;
        }
        return q;
    }

    private void RefreshMapSearchZoneSafe()
    {
        if (cachedWorldMap == null)
            cachedWorldMap = FindAnyObjectByType<WorldMapController>(FindObjectsInactive.Include);
        if (cachedWorldMap != null)
            cachedWorldMap.RefreshQuestSearchZone();
    }

    private void ResolveRewardHandler()
    {
        if (rewardHandler == null)
            rewardHandler = GetComponent<QuestRewardHandler>();
        if (rewardHandler == null)
            rewardHandler = FindAnyObjectByType<QuestRewardHandler>();
    }

    // --- Level-Up Quest Unlock Notification ---

    private void HandlePlayerLevelUp(int _)
    {
        int currentLevel = ExpManager.CurrentPlayerLevel;
        SaveAssetRegistry reg = SaveAssetRegistry.Load();
        if (reg == null || reg.quests == null) return;

        for (int i = 0; i < reg.quests.Count; i++)
        {
            QuestSO q = reg.quests[i];
            if (q == null || q.IsSubQuest || q.isLevelMilestoneQuest || q.questName == "No Quest Available") continue;
            if (IsQuestAccepted(q) || IsQuestHandedIn(q)) continue;
            if (q.EffectiveRequiredLevel == currentLevel && IsPrerequisiteMet(q))
            {
                GameToastUI.Show("NEW QUEST UNLOCKED", q.questName + " (Lv. " + currentLevel + ") is now available!");
            }
        }
    }

    // --- Level-Lock & Prerequisite Gating ---

    public bool IsPrerequisiteMet(QuestSO questSO)
    {
        if (questSO == null || questSO.prerequisiteQuest == null) return true;
        return IsQuestHandedIn(questSO.prerequisiteQuest);
    }

    public bool IsQuestLevelLocked(QuestSO questSO, out int requiredLevel)
    {
        requiredLevel = questSO != null ? questSO.EffectiveRequiredLevel : 1;
        if (questSO == null) return false;
        return ExpManager.CurrentPlayerLevel < requiredLevel;
    }

    public bool IsQuestLocked(QuestSO questSO, out string lockReason)
    {
        lockReason = "";
        if (questSO == null) return false;

        if (IsQuestLevelLocked(questSO, out int reqLvl))
        {
            lockReason = "LOCKED: Requires Player Lv. " + reqLvl + " (Current: Lv. " + ExpManager.CurrentPlayerLevel + ")";
            return true;
        }

        if (!IsPrerequisiteMet(questSO))
        {
            string preName = questSO.prerequisiteQuest != null ? questSO.prerequisiteQuest.questName : "a prior quest";
            lockReason = "LOCKED: Complete \"" + preName + "\" first";
            return true;
        }

        return false;
    }

    public void RecordDiscoveredLockedQuest(QuestSO questSO)
    {
        if (questSO == null || questSO.IsSubQuest || questSO.questName == "No Quest Available") return;
        if (IsQuestAccepted(questSO) || IsQuestHandedIn(questSO)) return;
        if (!IsQuestLocked(questSO, out _)) return;

        string key = SaveAssetRegistry.GetQuestKey(questSO);
        if (!string.IsNullOrEmpty(key) && discoveredLockedQuestIds.Add(key))
        {
            if (SaveSystem.Instance != null) SaveSystem.Instance.MarkDirty();
        }
    }

    public List<QuestSO> GetLockedQuests()
    {
        var result = new List<QuestSO>();
        if (discoveredLockedQuestIds.Count == 0) return result;

        SaveAssetRegistry reg = SaveAssetRegistry.Load();
        if (reg == null || reg.quests == null) return result;

        for (int i = 0; i < reg.quests.Count; i++)
        {
            QuestSO q = reg.quests[i];
            if (q == null || q.IsSubQuest || string.IsNullOrWhiteSpace(q.questName) || q.questName == "No Quest Available")
                continue;
            if (IsQuestAccepted(q) || IsQuestHandedIn(q))
                continue;

            string key = SaveAssetRegistry.GetQuestKey(q);
            if (string.IsNullOrEmpty(key) || !discoveredLockedQuestIds.Contains(key))
                continue;

            if (IsQuestLocked(q, out _))
                result.Add(q);
        }

        result.Sort((a, b) => a.EffectiveRequiredLevel.CompareTo(b.EffectiveRequiredLevel));
        return result;
    }

    // --- Smart Chapter-Aware FIFO NPC Busy Detection ---

    private List<ActorSO> GetCurrentlyOccupiedActors(QuestSO q)
    {
        if (q == null) return null;

        // For multi-chapter parent quests, ONLY occupy the CURRENTLY ACTIVE chapter's NPCs!
        // Once Shin's Chapter 1 finishes, Shin is immediately released for his own quests.
        if (q.HasSubQuests)
        {
            QuestSO activeSub = GetActiveSubQuest(q);
            if (activeSub != null)
                return activeSub.involvedActors;
        }

        return q.involvedActors;
    }

    public bool TryGetBusyConflict(QuestSO queryQuest, out ActorSO busyActor, out QuestSO blockingQuest)
    {
        busyActor = null;
        blockingQuest = null;
        if (queryQuest == null) return false;

        List<ActorSO> queryActors = GetCurrentlyOccupiedActors(queryQuest);
        if (queryActors == null || queryActors.Count == 0) return false;

        QuestSO queryRoot = queryQuest.IsSubQuest && queryQuest.parentQuest != null ? queryQuest.parentQuest : queryQuest;

        for (int i = 0; i < activeQuestOrder.Count; i++)
        {
            QuestSO earlier = activeQuestOrder[i];
            if (earlier == null || !activeQuests.ContainsKey(earlier)) continue;

            // Stop once we reach queryQuest (or its parent/child family) in FIFO order
            if (earlier == queryQuest || earlier == queryRoot || earlier.parentQuest == queryRoot)
                break;

            // Skip sub-quests directly since their parent evaluates GetCurrentlyOccupiedActors() cleanly
            if (earlier.IsSubQuest && earlier.parentQuest != null && activeQuests.ContainsKey(earlier.parentQuest))
                continue;

            List<ActorSO> earlierActors = GetCurrentlyOccupiedActors(earlier);
            if (earlierActors == null || earlierActors.Count == 0) continue;

            for (int a = 0; a < queryActors.Count; a++)
            {
                ActorSO candidate = queryActors[a];
                if (candidate == null) continue;
                if (earlierActors.Contains(candidate))
                {
                    busyActor = candidate;
                    blockingQuest = earlier.IsSubQuest && earlier.parentQuest != null ? earlier.parentQuest : earlier;
                    return true;
                }
            }
        }

        return false;
    }

    public QuestSO GetFifoOwnerQuestForActor(ActorSO actor)
    {
        if (actor == null) return null;
        for (int i = 0; i < activeQuestOrder.Count; i++)
        {
            QuestSO q = activeQuestOrder[i];
            if (q == null || !activeQuests.ContainsKey(q)) continue;
            if (q.IsSubQuest && q.parentQuest != null && activeQuests.ContainsKey(q.parentQuest))
                continue;

            List<ActorSO> occ = GetCurrentlyOccupiedActors(q);
            if (occ != null && occ.Contains(actor))
            {
                if (q.HasSubQuests)
                {
                    QuestSO activeSub = GetActiveSubQuest(q);
                    if (activeSub != null) return activeSub;
                }
                return q;
            }
        }
        return null;
    }

    // --- Escort Checkpoints (Quest Save Points) & Permanent Destination Patrol ---

    public int GetEscortCheckpointIndex(QuestSO questSO)
    {
        if (questSO == null) return -1;
        string key = SaveAssetRegistry.GetQuestKey(questSO);
        if (!string.IsNullOrEmpty(key) && escortCheckpointIndices.TryGetValue(key, out int idx))
            return idx;
        return -1;
    }

    public void SetEscortCheckpointIndex(QuestSO questSO, int checkpointIndex)
    {
        if (questSO == null) return;
        string key = SaveAssetRegistry.GetQuestKey(questSO);
        if (string.IsNullOrEmpty(key)) return;

        int prev = GetEscortCheckpointIndex(questSO);
        if (checkpointIndex > prev)
        {
            escortCheckpointIndices[key] = checkpointIndex;
            OnEscortCheckpointSaved?.Invoke(questSO, checkpointIndex);
            if (SaveSystem.Instance != null) SaveSystem.Instance.MarkDirty();
        }
    }

    public void RecordSettledEscortNpc(QuestSO questSO, string npcGameObjectName, Vector2 destination)
    {
        if (questSO == null || string.IsNullOrWhiteSpace(npcGameObjectName)) return;
        string qKey = SaveAssetRegistry.GetQuestKey(questSO);
        for (int i = 0; i < settledEscortNpcs.Count; i++)
        {
            if (string.Equals(settledEscortNpcs[i].questId, qKey, StringComparison.OrdinalIgnoreCase))
            {
                settledEscortNpcs[i].npcName = npcGameObjectName;
                settledEscortNpcs[i].destX = destination.x;
                settledEscortNpcs[i].destY = destination.y;
                if (SaveSystem.Instance != null) SaveSystem.Instance.MarkDirty();
                return;
            }
        }

        settledEscortNpcs.Add(new SettledEscortNpcSaveEntry
        {
            questId = qKey,
            npcName = npcGameObjectName,
            destX = destination.x,
            destY = destination.y
        });
        if (SaveSystem.Instance != null) SaveSystem.Instance.MarkDirty();
    }

    public IReadOnlyList<SettledEscortNpcSaveEntry> GetSettledEscortNpcs() => settledEscortNpcs;

    public bool IsEscortArrived(QuestSO questSO)
    {
        if (questSO == null || !questSO.isEscortQuest) return true;
        string key = SaveAssetRegistry.GetQuestKey(questSO);
        return !string.IsNullOrEmpty(key) && completedEscortQuests.Contains(key);
    }

    public void MarkEscortArrived(QuestSO questSO)
    {
        if (questSO == null || !questSO.isEscortQuest) return;
        string key = SaveAssetRegistry.GetQuestKey(questSO);
        if (string.IsNullOrEmpty(key)) return;

        if (completedEscortQuests.Add(key))
        {
            if (questSO.escortDestinationLocation != null &&
                GameManager.Instance != null &&
                GameManager.Instance.LocationHistoryTracker != null)
            {
                GameManager.Instance.LocationHistoryTracker.RecordLocations(questSO.escortDestinationLocation);
            }

            OnEscortObjectiveCompleted?.Invoke(questSO);
            QuestTracker.NotifyProgressUpdated(questSO);
            RefreshMapSearchZoneSafe();
        }
    }

    // --- Deterministic Save / Load ---

    public void ExportSaveData(GameSaveData data)
    {
        if (data == null) return;
        data.activeQuests.Clear();
        data.activeQuestOrder.Clear();
        data.completedQuestIds.Clear();
        data.claimedQuestIds.Clear();
        data.discoveredLockedQuestIds.Clear();
        data.completedEscortQuestIds.Clear();
        data.escortCheckpoints.Clear();
        data.settledEscortNpcs.Clear();

        for (int i = 0; i < activeQuestOrder.Count; i++)
        {
            QuestSO q = activeQuestOrder[i];
            if (q == null || !activeQuests.ContainsKey(q) || q.questName == "No Quest Available") continue;
            string qKey = SaveAssetRegistry.GetQuestKey(q);
            if (string.IsNullOrEmpty(qKey)) continue;

            data.activeQuestOrder.Add(qKey);
            int kills = 0;
            QuestTracker tracker = GetActiveTracker(q.questId);
            if (tracker != null) kills = tracker.currentAmount;

            data.activeQuests.Add(new ActiveQuestSaveEntry { questId = qKey, killProgress = kills });
        }

        foreach (QuestSO q in activeQuests.Keys)
        {
            if (q == null || q.questName == "No Quest Available") continue;
            string qKey = SaveAssetRegistry.GetQuestKey(q);
            if (string.IsNullOrEmpty(qKey) || data.activeQuestOrder.Contains(qKey)) continue;
            data.activeQuestOrder.Add(qKey);
            QuestTracker tr = GetActiveTracker(q.questId);
            data.activeQuests.Add(new ActiveQuestSaveEntry { questId = qKey, killProgress = tr != null ? tr.currentAmount : 0 });
        }

        foreach (QuestSO cq in completedQuests)
        {
            if (cq == null) continue;
            string qKey = SaveAssetRegistry.GetQuestKey(cq);
            if (!string.IsNullOrEmpty(qKey) && !data.completedQuestIds.Contains(qKey))
                data.completedQuestIds.Add(qKey);
        }

        foreach (string cl in claimedQuests)
        {
            if (!string.IsNullOrEmpty(cl) && !data.claimedQuestIds.Contains(cl))
                data.claimedQuestIds.Add(cl);
        }

        foreach (string dl in discoveredLockedQuestIds)
        {
            if (!string.IsNullOrEmpty(dl))
                data.discoveredLockedQuestIds.Add(dl);
        }

        foreach (string esc in completedEscortQuests)
        {
            if (!string.IsNullOrEmpty(esc))
                data.completedEscortQuestIds.Add(esc);
        }

        foreach (var kv in escortCheckpointIndices)
        {
            data.escortCheckpoints.Add(new EscortCheckpointSaveEntry
            {
                questId = kv.Key,
                checkpointIndex = kv.Value
            });
        }

        for (int i = 0; i < settledEscortNpcs.Count; i++)
            data.settledEscortNpcs.Add(settledEscortNpcs[i]);

        data.trackedQuestId = TrackedQuest != null ? SaveAssetRegistry.GetQuestKey(TrackedQuest) : "";
    }

    public void ImportSaveData(GameSaveData data, SaveAssetRegistry registry)
    {
        questStates.Clear();
        activeTrackers.Clear();
        activeQuests.Clear();
        activeQuestOrder.Clear();
        completedQuests.Clear();
        claimedQuests.Clear();
        discoveredLockedQuestIds.Clear();
        completedEscortQuests.Clear();
        escortCheckpointIndices.Clear();
        settledEscortNpcs.Clear();
        TrackedQuest = null;
        lastTrackedFingerprint = int.MinValue;

        if (data == null || registry == null)
        {
            OnTrackedQuestChanged?.Invoke(null);
            return;
        }

        if (data.discoveredLockedQuestIds != null)
        {
            for (int i = 0; i < data.discoveredLockedQuestIds.Count; i++)
            {
                if (!string.IsNullOrEmpty(data.discoveredLockedQuestIds[i]))
                    discoveredLockedQuestIds.Add(data.discoveredLockedQuestIds[i]);
            }
        }

        if (data.completedEscortQuestIds != null)
        {
            for (int i = 0; i < data.completedEscortQuestIds.Count; i++)
            {
                if (!string.IsNullOrEmpty(data.completedEscortQuestIds[i]))
                    completedEscortQuests.Add(data.completedEscortQuestIds[i]);
            }
        }

        if (data.escortCheckpoints != null)
        {
            for (int i = 0; i < data.escortCheckpoints.Count; i++)
            {
                EscortCheckpointSaveEntry cp = data.escortCheckpoints[i];
                if (cp != null && !string.IsNullOrEmpty(cp.questId))
                    escortCheckpointIndices[cp.questId] = cp.checkpointIndex;
            }
        }

        if (data.settledEscortNpcs != null)
        {
            for (int i = 0; i < data.settledEscortNpcs.Count; i++)
            {
                if (data.settledEscortNpcs[i] != null)
                    settledEscortNpcs.Add(data.settledEscortNpcs[i]);
            }
        }

        if (data.completedQuestIds != null)
        {
            for (int i = 0; i < data.completedQuestIds.Count; i++)
            {
                QuestSO q = registry.FindQuest(data.completedQuestIds[i]);
                if (q != null)
                {
                    completedQuests.Add(q);
                    if (!string.IsNullOrEmpty(q.questId))
                    {
                        claimedQuests.Add(q.questId);
                        questStates[q.questId] = QuestState.Completed;
                    }
                }
            }
        }

        if (data.claimedQuestIds != null)
        {
            for (int i = 0; i < data.claimedQuestIds.Count; i++)
            {
                string cid = data.claimedQuestIds[i];
                if (string.IsNullOrEmpty(cid)) continue;
                claimedQuests.Add(cid);
                questStates[cid] = QuestState.Completed;
                QuestSO q = registry.FindQuest(cid);
                if (q != null) completedQuests.Add(q);
            }
        }

        if (data.activeQuests != null)
        {
            for (int i = 0; i < data.activeQuests.Count; i++)
            {
                ActiveQuestSaveEntry entry = data.activeQuests[i];
                if (entry == null || string.IsNullOrEmpty(entry.questId)) continue;
                QuestSO q = registry.FindQuest(entry.questId);
                if (q == null || q.questName == "No Quest Available" || IsQuestHandedIn(q)) continue;

                activeQuests[q] = new Dictionary<OtherObjectives, int>();
                if (!activeQuestOrder.Contains(q)) activeQuestOrder.Add(q);

                if (!string.IsNullOrEmpty(q.questId))
                {
                    questStates[q.questId] = QuestState.InProgress;
                    if (!string.IsNullOrEmpty(q.targetMonsterId) && q.requiredAmount > 0)
                    {
                        QuestTracker tr = new QuestTracker(q);
                        tr.currentAmount = Mathf.Clamp(entry.killProgress, 0, q.requiredAmount);
                        activeTrackers[q.questId] = tr;
                    }
                }

                if (q.objectives != null)
                {
                    foreach (OtherObjectives obj in q.objectives)
                    {
                        if (obj != null) UpdateObjectiveProgress(q, obj);
                    }
                }
            }
        }

        QuestSO tracked = !string.IsNullOrEmpty(data.trackedQuestId) ? registry.FindQuest(data.trackedQuestId) : null;
        if (tracked != null && activeQuests.ContainsKey(tracked))
            SetTrackedQuest(tracked);
        else
            SetTrackedQuest(GetTopLevelActiveQuests().FirstOrDefault() ?? activeQuestOrder.FirstOrDefault());

        QuestLogUI logUI = FindAnyObjectByType<QuestLogUI>(FindObjectsInactive.Include);
        if (logUI != null) logUI.RefreshQuestList();
    }

    public void SetTrackedQuest(QuestSO questSO)
    {
        if (questSO != null && !activeQuests.ContainsKey(questSO))
            return;

        if (questSO != null && questSO.HasSubQuests)
        {
            QuestSO activeSub = GetActiveSubQuest(questSO);
            if (activeSub != null) questSO = activeSub;
        }

        TrackedQuest = questSO;
        lastTrackedFingerprint = int.MinValue;
        OnTrackedQuestChanged?.Invoke(TrackedQuest);
        RefreshMapSearchZoneSafe();
    }

    public QuestSO GetActiveSubQuest(QuestSO parentQuest)
    {
        if (parentQuest == null || !parentQuest.HasSubQuests) return null;
        for (int i = 0; i < parentQuest.subQuests.Count; i++)
        {
            QuestSO sub = parentQuest.subQuests[i];
            if (sub != null && IsQuestAccepted(sub) && !IsQuestHandedIn(sub))
                return sub;
        }
        return null;
    }

    private void HandleMonsterDead(string monsterId, int expWorth)
    {
        foreach (var tracker in activeTrackers.Values.ToList())
        {
            if (tracker == null || tracker.questSO == null) continue;
            if (!activeQuests.ContainsKey(tracker.questSO)) continue;
            if (tracker.IsGoalReached()) continue;

            if (string.Equals(tracker.questSO.targetMonsterId, monsterId, StringComparison.OrdinalIgnoreCase))
            {
                tracker.RegisterKill(monsterId);
                if (tracker.IsGoalReached())
                {
                    Debug.Log("<color=green>GOAL REACHED!</color> " + tracker.questSO.questName);
                    RefreshMapSearchZoneSafe();
                }
            }
        }
    }

    public bool IsQuestAccepted(QuestSO questSO) => questSO != null && activeQuests.ContainsKey(questSO);

    public bool IsQuestHandedIn(QuestSO questSO)
    {
        if (questSO == null) return false;
        return completedQuests.Contains(questSO) ||
               (!string.IsNullOrEmpty(questSO.questId) && claimedQuests.Contains(questSO.questId));
    }

    public bool GetCompleteQuest(QuestSO questSO) => IsQuestHandedIn(questSO);

    public List<QuestSO> GetActiveQuests()
    {
        var list = new List<QuestSO>(activeQuestOrder.Count);
        for (int i = 0; i < activeQuestOrder.Count; i++)
        {
            QuestSO q = activeQuestOrder[i];
            if (q != null && activeQuests.ContainsKey(q))
                list.Add(q);
        }
        return list;
    }

    public List<QuestSO> GetTopLevelActiveQuests()
    {
        var list = new List<QuestSO>();
        for (int i = 0; i < activeQuestOrder.Count; i++)
        {
            QuestSO q = activeQuestOrder[i];
            if (q != null && activeQuests.ContainsKey(q) && !q.IsSubQuest)
                list.Add(q);
        }
        return list;
    }

    public void AcceptQuest(QuestSO questSO)
    {
        if (questSO == null || IsQuestHandedIn(questSO) || activeQuests.ContainsKey(questSO))
            return;

        if (!questSO.IsSubQuest && IsQuestLocked(questSO, out string lockReason))
        {
            if (SFXManager.Instance != null) SFXManager.Instance.PlayUiDeny();
            GameToastUI.Show("QUEST LOCKED", lockReason);
            return;
        }

        string accKey = SaveAssetRegistry.GetQuestKey(questSO);
        if (!string.IsNullOrEmpty(accKey)) discoveredLockedQuestIds.Remove(accKey);

        activeQuests[questSO] = new Dictionary<OtherObjectives, int>();
        if (!activeQuestOrder.Contains(questSO))
            activeQuestOrder.Add(questSO);

        if (!string.IsNullOrEmpty(questSO.questId))
        {
            questStates[questSO.questId] = QuestState.InProgress;

            if (!string.IsNullOrEmpty(questSO.targetMonsterId) &&
                questSO.requiredAmount > 0 &&
                !activeTrackers.ContainsKey(questSO.questId))
            {
                activeTrackers[questSO.questId] = new QuestTracker(questSO);
            }
        }

        if (questSO.objectives != null)
        {
            foreach (var obj in questSO.objectives)
            {
                if (obj != null) UpdateObjectiveProgress(questSO, obj);
            }
        }

        if (questSO.HasSubQuests)
        {
            for (int i = 0; i < questSO.subQuests.Count; i++)
            {
                QuestSO sub = questSO.subQuests[i];
                if (sub != null && !IsQuestHandedIn(sub))
                {
                    AcceptQuest(sub);
                    break;
                }
            }
        }

        if (TrackedQuest == null)
            SetTrackedQuest(questSO);
        else
            RefreshMapSearchZoneSafe();

        QuestEvents.OnQuestAccepted?.Invoke(questSO);
        Debug.Log("[QuestManager] Accepted quest: " + questSO.questName);
    }

    public bool IsQuestComplete(QuestSO questSO)
    {
        if (questSO == null || !activeQuests.TryGetValue(questSO, out var progressDict))
            return false;

        if (questSO.HasSubQuests)
        {
            for (int i = 0; i < questSO.subQuests.Count; i++)
            {
                QuestSO sub = questSO.subQuests[i];
                if (sub != null && !IsQuestHandedIn(sub))
                    return false;
            }
        }

        if (questSO.isEscortQuest && !IsEscortArrived(questSO))
            return false;

        if (!string.IsNullOrEmpty(questSO.targetMonsterId) && questSO.requiredAmount > 0)
        {
            var tracker = GetActiveTracker(questSO.questId);
            if (tracker == null || !tracker.IsGoalReached())
                return false;
        }

        if (questSO.objectives != null)
        {
            foreach (var obj in questSO.objectives)
            {
                if (obj == null) continue;
                UpdateObjectiveProgress(questSO, obj);
                if (!progressDict.TryGetValue(obj, out int current) || current < obj.requiredAmount)
                    return false;
            }
        }

        return true;
    }

    public bool CompleteQuest(QuestSO questSO, Vector3? dropOrigin = null)
    {
        if (questSO == null || IsQuestHandedIn(questSO))
            return false;

        if (!IsQuestComplete(questSO))
        {
            Debug.LogWarning("[QuestManager] Cannot complete '" + questSO.questName + "' - objectives not yet met.");
            return false;
        }

        activeQuests.Remove(questSO);
        activeQuestOrder.Remove(questSO);
        completedQuests.Add(questSO);

        if (!string.IsNullOrEmpty(questSO.questId))
        {
            claimedQuests.Add(questSO.questId);
            activeTrackers.Remove(questSO.questId);
            questStates[questSO.questId] = QuestState.Completed;
        }

        if (questSO.objectives != null && GameManager.Instance != null && GameManager.Instance.inventoryManager != null)
        {
            foreach (var obj in questSO.objectives)
            {
                if (obj != null && obj.TargetItem != null && obj.requiredAmount > 0)
                    GameManager.Instance.inventoryManager.RemoveItem(obj.TargetItem, obj.requiredAmount);
            }
        }

        ResolveRewardHandler();
        Vector3 rewardPos = dropOrigin.HasValue ? dropOrigin.Value : Vector3.zero;
        if (!dropOrigin.HasValue)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) rewardPos = player.transform.position;
        }

        if (rewardHandler != null)
            rewardHandler.DropQuestRewards(questSO, rewardPos);

        if (questSO.bonusSkillPoints > 0)
        {
            SkillTreeManager stm = SkillTreeManager.Instance != null
                ? SkillTreeManager.Instance
                : FindAnyObjectByType<SkillTreeManager>(FindObjectsInactive.Include);
            if (stm != null) stm.UpdateAbilityPoints(questSO.bonusSkillPoints);
        }

        if (questSO.expReward > 0 && GameManager.Instance != null && GameManager.Instance.expManager != null)
            GameManager.Instance.expManager.GainExp(questSO.questName, questSO.expReward);

        // Advance multi-chapter sub-quest chain & track next chapter automatically
        if (questSO.IsSubQuest && questSO.parentQuest != null)
        {
            QuestSO parent = questSO.parentQuest;
            QuestSO nextSub = null;
            for (int i = 0; i < parent.subQuests.Count; i++)
            {
                QuestSO s = parent.subQuests[i];
                if (s != null && !IsQuestHandedIn(s) && !IsQuestAccepted(s))
                {
                    nextSub = s;
                    break;
                }
            }

            if (nextSub != null)
            {
                GameToastUI.Show("CHAPTER SAVED", "Completed \"" + questSO.questName + "\"! Next: " + nextSub.questName);
                AcceptQuest(nextSub);
                SetTrackedQuest(nextSub);
            }
            else if (IsQuestAccepted(parent) && IsQuestComplete(parent))
            {
                bool parentHasOwnObjectives = (parent.objectives != null && parent.objectives.Count > 0) ||
                                              (!string.IsNullOrEmpty(parent.targetMonsterId) && parent.requiredAmount > 0);
                if (!parentHasOwnObjectives)
                {
                    CompleteQuest(parent, rewardPos);
                }
                else
                {
                    SetTrackedQuest(parent);
                }
            }
        }

        if (TrackedQuest == questSO || (TrackedQuest != null && !activeQuests.ContainsKey(TrackedQuest)))
        {
            QuestSO nextActive = GetTopLevelActiveQuests().FirstOrDefault() ?? activeQuestOrder.FirstOrDefault();
            SetTrackedQuest(nextActive);
        }
        else
        {
            RefreshMapSearchZoneSafe();
        }

        QuestEvents.OnQuestCompleted?.Invoke(questSO);
        Debug.Log("[QuestManager] Completed quest & granted rewards: " + questSO.questName);
        return true;
    }

    public void TryHandInQuest(QuestSO quest, Vector3 npcPosition) => CompleteQuest(quest, npcPosition);

    public void UpdateObjectiveProgress(QuestSO questSO, OtherObjectives objective)
    {
        if (questSO == null || objective == null || !activeQuests.TryGetValue(questSO, out var progressDict))
            return;

        int newAmount = 0;

        if (objective.TargetItem != null && GameManager.Instance != null && GameManager.Instance.inventoryManager != null)
        {
            newAmount = GameManager.Instance.inventoryManager.GetItemQuantity(objective.TargetItem);
        }
        else if (objective.TargetLocation != null &&
                 GameManager.Instance != null && GameManager.Instance.LocationHistoryTracker != null &&
                 GameManager.Instance.LocationHistoryTracker.HasVisited(objective.TargetLocation))
        {
            newAmount = objective.requiredAmount;
        }
        else if (objective.TargetActor != null &&
                 GameManager.Instance != null && GameManager.Instance.DialogueHistoryTracker != null &&
                 GameManager.Instance.DialogueHistoryTracker.HasSpokenWith(objective.TargetActor))
        {
            newAmount = objective.requiredAmount;
        }

        progressDict[objective] = newAmount;
    }

    public string GetProgressText(QuestSO questSO, OtherObjectives objective)
    {
        if (objective == null) return "";
        if (IsQuestHandedIn(questSO)) return "Complete";

        int currentAmount = GetCurrentAmount(questSO, objective);
        if (currentAmount >= objective.requiredAmount)
            return "Complete";

        if (objective.TargetItem != null)
            return currentAmount + "/" + objective.requiredAmount;

        return "In Progress";
    }

    public int GetCurrentAmount(QuestSO questSO, OtherObjectives objective)
    {
        if (objective != null && IsQuestHandedIn(questSO))
            return objective.requiredAmount;

        if (questSO != null && objective != null &&
            activeQuests.TryGetValue(questSO, out var progressDict) &&
            progressDict.TryGetValue(objective, out int amount))
        {
            return amount;
        }
        return 0;
    }

    public void SetQuestState(QuestSO questSO, QuestState state)
    {
        if (questSO == null) return;
        if (state == QuestState.InProgress) { AcceptQuest(questSO); return; }
        SetQuestState(questSO.questId, state);
    }

    public void SetQuestState(string questId, QuestState state)
    {
        if (!string.IsNullOrEmpty(questId))
            questStates[questId] = state;
    }

    public QuestState GetQuestState(string questId) =>
        !string.IsNullOrEmpty(questId) && questStates.TryGetValue(questId, out var state)
            ? state
            : QuestState.NotStarted;

    public QuestState GetQuestState(QuestSO questSO) => GetQuestState(questSO != null ? questSO.questId : null);

    public QuestTracker GetActiveTracker(string questId)
    {
        if (!string.IsNullOrEmpty(questId) && activeTrackers.TryGetValue(questId, out var tracker))
            return tracker;
        return null;
    }
}