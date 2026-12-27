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

    public QuestSO TrackedQuest { get; private set; }
    public static event Action<QuestSO> OnTrackedQuestChanged;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            if (transform.parent == null)
                DontDestroyOnLoad(gameObject);

            ResolveRewardHandler();
        }
        else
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
            if (tracker?.questSO == null) continue;
            if (!activeQuests.ContainsKey(tracker.questSO)) continue;
            if (tracker.IsGoalReached()) continue;

            if (string.Equals(tracker.questSO.targetMonsterId, monsterId, StringComparison.OrdinalIgnoreCase))
            {
                tracker.RegisterKill(monsterId);
                if (tracker.IsGoalReached())
                {
                    Debug.Log($"<color=green>GOAL REACHED!</color> {tracker.questSO.questName}");
                }
            }
        }
    }

    public bool IsQuestAccepted(QuestSO questSO)
    {
        return questSO != null && activeQuests.ContainsKey(questSO);
    }

    public bool IsQuestHandedIn(QuestSO questSO)
    {
        if (questSO == null) return false;
        return completedQuests.Contains(questSO) ||
               (!string.IsNullOrEmpty(questSO.questId) && claimedQuests.Contains(questSO.questId));
    }

    public bool GetCompleteQuest(QuestSO questSO) => IsQuestHandedIn(questSO);

    public List<QuestSO> GetActiveQuests()
    {
        return new List<QuestSO>(activeQuests.Keys);
    }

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
                if (obj != null)
                    UpdateObjectiveProgress(questSO, obj);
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

        // 1. Check kill objective if configured
        if (!string.IsNullOrEmpty(questSO.targetMonsterId) && questSO.requiredAmount > 0)
        {
            var tracker = GetActiveTracker(questSO.questId);
            if (tracker == null || !tracker.IsGoalReached())
                return false;
        }

        // 2. Check item, location, and actor objectives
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

        // Consume required inventory items
        if (questSO.objectives != null && GameManager.Instance?.inventoryManager != null)
        {
            foreach (var obj in questSO.objectives)
            {
                if (obj != null && obj.TargetItem != null && obj.requiredAmount > 0)
                {
                    GameManager.Instance.inventoryManager.RemoveItem(obj.TargetItem, obj.requiredAmount);
                }
            }
        }

        // Drop item/gold rewards
        ResolveRewardHandler();
        Vector3 rewardPos = dropOrigin ?? Vector3.zero;
        if (!dropOrigin.HasValue)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) rewardPos = player.transform.position;
        }

        if (rewardHandler != null)
        {
            rewardHandler.DropQuestRewards(questSO, rewardPos);
        }
        else
        {
            Debug.LogWarning($"[QuestManager] QuestRewardHandler missing - could not drop rewards for '{questSO.questName}'.");
        }

        // Grant EXP reward
        if (questSO.expReward > 0 && GameManager.Instance?.expManager != null)
        {
            GameManager.Instance.expManager.GainExp(questSO.questName, questSO.expReward);
        }

        QuestEvents.OnQuestCompleted?.Invoke(questSO);
        Debug.Log($"[QuestManager] Completed quest & granted rewards: {questSO.questName}");
        return true;
    }

    public void TryHandInQuest(QuestSO quest, Vector3 npcPosition)
    {
        CompleteQuest(quest, npcPosition);
    }

    public void UpdateObjectiveProgress(QuestSO questSO, OtherObjectives objective)
    {
        if (questSO == null || objective == null || !activeQuests.TryGetValue(questSO, out var progressDict))
            return;

        int newAmount = 0;

        if (objective.TargetItem != null && GameManager.Instance?.inventoryManager != null)
        {
            newAmount = GameManager.Instance.inventoryManager.GetItemQuantity(objective.TargetItem);
        }
        else if (objective.TargetLocation != null &&
                 GameManager.Instance?.LocationHistoryTracker != null &&
                 GameManager.Instance.LocationHistoryTracker.HasVisited(objective.TargetLocation))
        {
            newAmount = objective.requiredAmount;
        }
        else if (objective.TargetActor != null &&
                 GameManager.Instance?.DialogueHistoryTracker != null &&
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

        if (state == QuestState.InProgress)
        {
            AcceptQuest(questSO);
            return;
        }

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

    public QuestState GetQuestState(QuestSO questSO) => GetQuestState(questSO?.questId);

    public QuestTracker GetActiveTracker(string questId)
    {
        if (!string.IsNullOrEmpty(questId) && activeTrackers.TryGetValue(questId, out var tracker))
            return tracker;
        return null;
    }
}
