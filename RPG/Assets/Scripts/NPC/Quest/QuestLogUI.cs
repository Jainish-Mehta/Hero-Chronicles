using UnityEngine;
using TMPro;

public class QuestLogUI : MonoBehaviour
{
    [SerializeField] private NewQuestManager newQuestManager;
    [SerializeField] private TMP_Text questNameText;
    [SerializeField] private TMP_Text questDescriptionText;
    [SerializeField] private QuestObjectiveSlot[] questObjectiveSlots;
    [SerializeField] private QuestRewardSlot[] questRewardSlots;

    private QuestTracker questTracker;
    private QuestSO questSO;

    [SerializeField] private CanvasGroup canvasGroup;

    [SerializeField] private CanvasGroup acceptCanvasGroup;
    [SerializeField] private CanvasGroup declineCanvasGroup;
    [SerializeField] private CanvasGroup completeCanvasGroup;


    private void OnEnable()
    {
        QuestEvents.OnQuestOfferRequested += ShowQuestOffer;
    }

    private void OnDisable()
    {
        QuestEvents.OnQuestOfferRequested -= ShowQuestOffer;
    }

    public void ShowQuestOffer(QuestSO incomingQuestSO)
    {
        HandleQuestClicked(incomingQuestSO);

        SetCanvasState(canvasGroup, true);
        SetCanvasState(acceptCanvasGroup, true);
        SetCanvasState(declineCanvasGroup, true);
        SetCanvasState(completeCanvasGroup, false);
    }

    private void SetCanvasState(CanvasGroup group, bool activate)
    {
        group.alpha = activate ? 1 : 0;
        group.blocksRaycasts = activate;
        group.interactable = activate;
    }

    public void HandleQuestClicked(QuestSO questSO)
    {
        this.questSO = questSO;
        questNameText.text = questSO.questName;
        questDescriptionText.text = questSO.description;

        if (QuestManager.Instance != null)
        {
            questTracker = QuestManager.Instance.GetActiveTracker(questSO.questId);
        }

        DisplayObjectives();
        DisplayRewards();
    }

    private void DisplayObjectives()
    {
        if (questSO == null) return;
        if (questObjectiveSlots == null || questObjectiveSlots.Length == 0) return;

        int slotIndex = 0;

        if (!string.IsNullOrEmpty(questSO.targetMonsterId))
        {
            if (questTracker != null)
            {
                int currentAmount = questTracker.GetCurrentAmount();
                string progress = questTracker.GetProgressText();
                bool isComplete = questTracker.IsGoalReached();

                questObjectiveSlots[slotIndex].gameObject.SetActive(true);
                questObjectiveSlots[slotIndex].RefreshObjectives(
                    $"Defeat {questSO.requiredAmount} {questSO.targetMonsterId}",
                    progress,
                    isComplete
                );
                slotIndex++;
            }
        }

        for (int i = 0; i < questSO.objectives.Count && slotIndex < questObjectiveSlots.Length; i++)
        {
            var objective = questSO.objectives[i];
            if (objective == null) continue;
            if (newQuestManager == null) return;

            newQuestManager.UpdateObjectiveProgress(questSO, objective);

            int currentAmount = newQuestManager.GetCurrentAmount(questSO, objective);
            string progress = newQuestManager.GetProgressText(questSO, objective);
            bool isComplete = currentAmount >= objective.requiredAmount;

            questObjectiveSlots[slotIndex].gameObject.SetActive(true);
            questObjectiveSlots[slotIndex].RefreshObjectives(objective.description, progress, isComplete);
            slotIndex++;
        }

        for (; slotIndex < questObjectiveSlots.Length; slotIndex++)
        {
            if (questObjectiveSlots[slotIndex] != null)
            {
                questObjectiveSlots[slotIndex].gameObject.SetActive(false);
            }
        }
    }

    private void DisplayRewards()
    {
        for (int i = 0; i < questRewardSlots.Length; i++) 
        {
            if(i< questSO.rewardItems.Count)
            {
                var reward = questSO.rewardItems[i];
                questRewardSlots[i].DisplayReward(reward.item.icon, reward.amount);
                questRewardSlots[i].gameObject.SetActive(true);
            }
            else
            {
                questRewardSlots[i].gameObject.SetActive(false);
            }
        }
    }
}
