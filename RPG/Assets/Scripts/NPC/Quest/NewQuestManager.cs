using UnityEngine;
using System.Collections.Generic;

public class NewQuestManager : MonoBehaviour
{
    private Dictionary<QuestSO, Dictionary<OtherObjectives, int>> questProgress = new();
    private List<QuestSO> completedQuests = new();

    public QuestRewardHandler rewardHandler;

    private void Awake()
    {
        ResolveRewardHandler();
    }

    private void OnEnable()
    {
        QuestEvents.IsQuestComplete += IsQuestComplete;
    }

    private void OnDisable()
    {
        QuestEvents.IsQuestComplete -= IsQuestComplete;
    }

    private void ResolveRewardHandler()
    {
        if (rewardHandler == null && QuestManager.Instance != null)
            rewardHandler = QuestManager.Instance.rewardHandler;
        if (rewardHandler == null)
            rewardHandler = FindAnyObjectByType<QuestRewardHandler>();
    }

    public bool IsQuestAccepted(QuestSO questSO)
    {
        return questSO != null && questProgress.ContainsKey(questSO);
    }

    public List<QuestSO> GetActiveQuests()
    {
        return new List<QuestSO>(questProgress.Keys);
    }

    public void AcceptQuest(QuestSO questSO)
    {
        if (questSO == null || completedQuests.Contains(questSO)) return;

        if (!questProgress.ContainsKey(questSO))
            questProgress[questSO] = new Dictionary<OtherObjectives, int>();

        if (QuestManager.Instance != null)
            QuestManager.Instance.SetQuestState(questSO, QuestState.InProgress);

        if (questSO.objectives != null)
        {
            foreach (var obj in questSO.objectives)
            {
                if (obj != null)
                    UpdateObjectiveProgress(questSO, obj);
            }
        }
    }

    public bool IsQuestComplete(QuestSO questSO)
    {
        if (questSO == null || !questProgress.TryGetValue(questSO, out var progressDict))
            return false;

        // 1. Check kill objective if configured
        if (!string.IsNullOrEmpty(questSO.targetMonsterId) && questSO.requiredAmount > 0)
        {
            if (QuestManager.Instance == null) return false;
            var tracker = QuestManager.Instance.GetActiveTracker(questSO.questId);
            bool killDone = (tracker != null && tracker.IsGoalReached()) ||
                            QuestManager.Instance.GetQuestState(questSO.questId) == QuestState.Completed;
            if (!killDone)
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

    public void CompleteQuest(QuestSO questSO)
    {
        if (questSO == null || completedQuests.Contains(questSO)) return;
        if (!IsQuestComplete(questSO))
        {
            Debug.LogWarning($"[NewQuestManager] Cannot complete '{questSO.questName}' — objectives not met.");
            return;
        }

        questProgress.Remove(questSO);
        completedQuests.Add(questSO);

        if (QuestManager.Instance != null)
        {
            QuestManager.Instance.SetQuestState(questSO, QuestState.Completed);
            QuestManager.Instance.MarkQuestClaimed(questSO.questId);
        }

        if (questSO.objectives != null && GameManager.Instance?.inventoryManager != null)
        {
            foreach (var obj in questSO.objectives)
            {
                if (obj != null && obj.TargetItem != null && obj.requiredAmount > 0)
                    GameManager.Instance.inventoryManager.RemoveItem(obj.TargetItem, obj.requiredAmount);
            }
        }

        ResolveRewardHandler();
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null && rewardHandler != null)
            rewardHandler.DropQuestRewards(questSO, player.transform.position);
        else if (rewardHandler == null)
            Debug.LogWarning($"[NewQuestManager] QuestRewardHandler missing — could not drop rewards for '{questSO.questName}'.");

        if (questSO.expReward > 0 && GameManager.Instance?.expManager != null)
            GameManager.Instance.expManager.GainExp(questSO.questName, questSO.expReward);
    }

    public bool GetCompleteQuest(QuestSO questSO)
    {
        return questSO != null && completedQuests.Contains(questSO);
    }

    public void UpdateObjectiveProgress(QuestSO questSO, OtherObjectives otherObjectives)
    {
        if (questSO == null || otherObjectives == null || !questProgress.ContainsKey(questSO))
            return;

        var progressDictionary = questProgress[questSO];
        int newAmount = 0;

        if (otherObjectives.TargetItem != null && GameManager.Instance?.inventoryManager != null)
        {
            newAmount = GameManager.Instance.inventoryManager.GetItemQuantity(otherObjectives.TargetItem);
        }
        else if (otherObjectives.TargetLocation != null &&
                 GameManager.Instance?.LocationHistoryTracker != null &&
                 GameManager.Instance.LocationHistoryTracker.HasVisited(otherObjectives.TargetLocation))
        {
            newAmount = otherObjectives.requiredAmount;
        }
        else if (otherObjectives.TargetActor != null &&
                 GameManager.Instance?.DialogueHistoryTracker != null &&
                 GameManager.Instance.DialogueHistoryTracker.HasSpokenWith(otherObjectives.TargetActor))
        {
            newAmount = otherObjectives.requiredAmount;
        }

        progressDictionary[otherObjectives] = newAmount;
    }

    public string GetProgressText(QuestSO questSO, OtherObjectives questObjective)
    {
        int currentAmount = GetCurrentAmount(questSO, questObjective);
        if (currentAmount >= questObjective.requiredAmount)
            return "Complete";
        if (questObjective.TargetItem != null)
            return $"{currentAmount}/{questObjective.requiredAmount}";
        return "In Progress";
    }

    public int GetCurrentAmount(QuestSO questSO, OtherObjectives otherObjectives)
    {
        if (questSO != null && otherObjectives != null &&
            questProgress.TryGetValue(questSO, out var otherObjectivesDictionary) &&
            otherObjectivesDictionary.TryGetValue(otherObjectives, out int amount))
        {
            return amount;
        }
        return 0;
    }
}
