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
    private readonly HashSet<QuestSO> completedQuests = new HashSet<QuestSO>();
    private readonly HashSet<string> claimedQuests = new HashSet<string>();
    private readonly HashSet<string> completedEscortQuests = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public QuestSO TrackedQuest { get; private set; }
    public static event Action<QuestSO> OnTrackedQuestChanged;
    public static event Action<QuestSO> OnEscortObjectiveCompleted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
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
    }

    private void OnDisable()
    {
        EnemyHealth.OnMonsterDead -= HandleMonsterDead;
        QuestEvents.IsQuestComplete -= IsQuestComplete;
    }

    private void ResolveRewardHandler()
    {
        if (rewardHandler == null)
            rewardHandler = GetComponent<QuestRewardHandler>();
        if (rewardHandler == null)
            rewardHandler = FindAnyObjectByType<QuestRewardHandler>();
    }

    // --- Escort Objective Completion ---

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
            Debug.Log($"[QuestManager] Escort destination reached for quest: {questSO.questName}");
        }
    }

    // --- Deterministic Save / Load (Never Re-Grants Rewards) ---

    public void ExportSaveData(GameSaveData data)
    {
        if (data == null) return;
        data.activeQuests.Clear();
        data.completedQuestIds.Clear();
        data.claimedQuestIds.Clear();
        data.completedEscortQuestIds.Clear();

        foreach (QuestSO q in activeQuests.Keys)
        {
            if (q == null || q.questName == "No Quest Available") continue;
            string qKey = SaveAssetRegistry.GetQuestKey(q);
            if (string.IsNullOrEmpty(qKey)) continue;

            int kills = 0;
            QuestTracker tracker = GetActiveTracker(q.questId);
            if (tracker != null) kills = tracker.currentAmount;

            data.activeQuests.Add(new ActiveQuestSaveEntry { questId = qKey, killProgress = kills });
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

        foreach (string esc in completedEscortQuests)
        {
            if (!string.IsNullOrEmpty(esc))
                data.completedEscortQuestIds.Add(esc);
        }

        data.trackedQuestId = TrackedQuest != null ? SaveAssetRegistry.GetQuestKey(TrackedQuest) : "";
    }

    public void ImportSaveData(GameSaveData data, SaveAssetRegistry registry)
    {
        questStates.Clear();
        activeTrackers.Clear();
        activeQuests.Clear();
        completedQuests.Clear();
        claimedQuests.Clear();
        completedEscortQuests.Clear();
        TrackedQuest = null;

        if (data == null || registry == null)
        {
            OnTrackedQuestChanged?.Invoke(null);
            return;
        }

        if (data.completedEscortQuestIds != null)
        {
            for (int i = 0; i < data.completedEscortQuestIds.Count; i++)
            {
                if (!string.IsNullOrEmpty(data.completedEscortQuestIds[i]))
                    completedEscortQuests.Add(data.completedEscortQuestIds[i]);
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
            TrackedQuest = tracked;
        else
            TrackedQuest = activeQuests.Keys.FirstOrDefault();

        OnTrackedQuestChanged?.Invoke(TrackedQuest);

        QuestLogUI logUI = FindAnyObjectByType<QuestLogUI>(FindObjectsInactive.Include);
        if (logUI != null) logUI.RefreshQuestList();
    }

    public void SetTrackedQuest(QuestSO questSO)
    {
        if (questSO != null && !activeQuests.ContainsKey(questSO))
            return;

        if (TrackedQuest == questSO) return;
        TrackedQuest = questSO;
        OnTrackedQuestChanged?.Invoke(TrackedQuest);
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
                    Debug.Log($"<color=green>GOAL REACHED!</color> {tracker.questSO.questName}");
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

    public List<QuestSO> GetActiveQuests() => new List<QuestSO>(activeQuests.Keys);

    public void AcceptQuest(QuestSO questSO)
    {
        if (questSO == null || IsQuestHandedIn(questSO) || activeQuests.ContainsKey(questSO))
            return;

        activeQuests[questSO] = new Dictionary<OtherObjectives, int>();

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

        if (TrackedQuest == null)
            SetTrackedQuest(questSO);

        QuestEvents.OnQuestAccepted?.Invoke(questSO);
        Debug.Log($"[QuestManager] Accepted quest: {questSO.questName}");
    }

    public bool IsQuestComplete(QuestSO questSO)
    {
        if (questSO == null || !activeQuests.TryGetValue(questSO, out var progressDict))
            return false;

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
            Debug.LogWarning($"[QuestManager] Cannot complete '{questSO.questName}' - objectives not yet met.");
            return false;
        }

        activeQuests.Remove(questSO);
        completedQuests.Add(questSO);

        if (TrackedQuest == questSO)
        {
            QuestSO nextActive = activeQuests.Keys.FirstOrDefault();
            SetTrackedQuest(nextActive);
        }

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
        else
            Debug.LogWarning($"[QuestManager] QuestRewardHandler missing - could not drop rewards for '{questSO.questName}'.");

        if (questSO.expReward > 0 && GameManager.Instance != null && GameManager.Instance.expManager != null)
            GameManager.Instance.expManager.GainExp(questSO.questName, questSO.expReward);

        QuestEvents.OnQuestCompleted?.Invoke(questSO);
        Debug.Log($"[QuestManager] Completed quest & granted rewards: {questSO.questName}");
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

        int currentAmount = GetCurrentAmount(questSO, objective);
        if (currentAmount >= objective.requiredAmount)
            return "Complete";

        if (objective.TargetItem != null)
            return $"{currentAmount}/{objective.requiredAmount}";

        return "In Progress";
    }

    public int GetCurrentAmount(QuestSO questSO, OtherObjectives objective)
    {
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