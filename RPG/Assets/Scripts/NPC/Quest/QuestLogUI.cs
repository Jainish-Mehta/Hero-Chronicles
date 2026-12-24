using UnityEngine;
using TMPro;
using System.Collections.Generic;

public class QuestLogUI : MonoBehaviour
{
    [SerializeField] private NewQuestManager newQuestManager;
    [SerializeField] private TMP_Text questNameText;
    [SerializeField] private TMP_Text questDescriptionText;
    [SerializeField] private QuestObjectiveSlot[] questObjectiveSlots;
    [SerializeField] private QuestRewardSlot[] questRewardSlots;

    private QuestTracker questTracker;
    private QuestSO questSO;

    [SerializeField] private QuestSO noAvailableQuestSO;
    [SerializeField] private QuestLogSlot[] questLogSlots;

    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private CanvasGroup detailsCanvasGroup;
    [SerializeField] private CanvasGroup acceptCanvasGroup;
    [SerializeField] private CanvasGroup declineCanvasGroup;
    [SerializeField] private CanvasGroup completeCanvasGroup;

    private void OnEnable()
    {
        QuestEvents.OnQuestOfferRequested += ShowQuestOffer;
        QuestEvents.OnQuestTurnInRequested += ShowQuestTurnIn;
    }

    private void OnDisable()
    {
        QuestEvents.OnQuestOfferRequested -= ShowQuestOffer;
        QuestEvents.OnQuestTurnInRequested -= ShowQuestTurnIn;
    }

    public void RefreshCurrentQuestView()
    {
        RefreshQuestList();
        var activeQuests = newQuestManager != null ? newQuestManager.GetActiveQuests() : new List<QuestSO>();

        if (questSO != null && questSO != noAvailableQuestSO && newQuestManager != null && newQuestManager.IsQuestAccepted(questSO))
        {
            HandleQuestClicked(questSO);
        }
        else if (activeQuests.Count > 0)
        {
            HandleQuestClicked(activeQuests[0]);
        }
        else if (noAvailableQuestSO != null)
        {
            HandleQuestClicked(noAvailableQuestSO);
        }
    }

    public void ShowQuestOffer(QuestSO incomingQuestSO)
    {
        if (incomingQuestSO == null || newQuestManager == null) return;

        if (newQuestManager.IsQuestAccepted(incomingQuestSO) || newQuestManager.GetCompleteQuest(incomingQuestSO))
        {
            questSO = noAvailableQuestSO;
            SetCanvasState(acceptCanvasGroup, false);
            SetCanvasState(declineCanvasGroup, true);
            SetCanvasState(completeCanvasGroup, false);
        }
        else
        {
            questSO = incomingQuestSO;
            bool isPlaceholder = questSO.questName == "No Quest Available";
            SetCanvasState(acceptCanvasGroup, !isPlaceholder);
            SetCanvasState(declineCanvasGroup, !isPlaceholder);
            SetCanvasState(completeCanvasGroup, false);
        }

        HandleQuestClicked(questSO);
        SetCanvasState(canvasGroup, true);
    }

    public void ShowQuestTurnIn(QuestSO incomingQuestSO)
    {
        if (incomingQuestSO == null || newQuestManager == null) return;

        questSO = incomingQuestSO;
        HandleQuestClicked(questSO);

        bool canComplete = newQuestManager.IsQuestComplete(questSO);
        SetCanvasState(completeCanvasGroup, canComplete);
        SetCanvasState(acceptCanvasGroup, false);
        SetCanvasState(declineCanvasGroup, !canComplete);
        SetCanvasState(canvasGroup, true);
    }

    public void OnAcceptQuestClicked()
    {
        if (questSO == null || questSO == noAvailableQuestSO || newQuestManager == null) return;

        QuestEvents.OnQuestAccepted?.Invoke(questSO);
        newQuestManager.AcceptQuest(questSO);

        SetCanvasState(acceptCanvasGroup, false);
        SetCanvasState(completeCanvasGroup, false);
        SetCanvasState(declineCanvasGroup, false);

        RefreshQuestList();
        HandleQuestClicked(questSO);
    }

    public void OnDeclineQuestClicked()
    {
        SetCanvasState(canvasGroup, false);
    }

    public void OnCompleteQuestClicked()
    {
        if (questSO == null || questSO == noAvailableQuestSO || newQuestManager == null) return;

        newQuestManager.CompleteQuest(questSO);
        RefreshQuestList();
        HandleQuestClicked(noAvailableQuestSO);
        SetCanvasState(completeCanvasGroup, false);
    }

    private void SetCanvasState(CanvasGroup group, bool activate)
    {
        if (group == null) return;
        group.alpha = activate ? 1 : 0;
        group.blocksRaycasts = activate;
        group.interactable = activate;
    }

    public void RefreshQuestList()
    {
        if (newQuestManager == null || questLogSlots == null) return;
        List<QuestSO> activeQuests = newQuestManager.GetActiveQuests();

        for (int i = 0; i < questLogSlots.Length; i++)
        {
            if (questLogSlots[i] == null) continue;
            if (i < activeQuests.Count)
                questLogSlots[i].SetQuest(activeQuests[i]);
            else
                questLogSlots[i].ClearSlot();
        }
    }

    public void HandleQuestClicked(QuestSO clickedQuest)
    {
        if (clickedQuest == null) return;

        this.questSO = clickedQuest;
        if (questNameText != null) questNameText.text = questSO.questName;
        if (questDescriptionText != null) questDescriptionText.text = questSO.description;

        questTracker = QuestManager.Instance != null
            ? QuestManager.Instance.GetActiveTracker(questSO.questId)
            : null;

        DisplayObjectives();
        DisplayRewards();
        SetCanvasState(detailsCanvasGroup, true);
    }

    private void DisplayObjectives()
    {
        if (questSO == null || questObjectiveSlots == null || questObjectiveSlots.Length == 0) return;

        int slotIndex = 0;

        if (!string.IsNullOrEmpty(questSO.targetMonsterId) && questSO.requiredAmount > 0)
        {
            string progress = questTracker != null
                ? questTracker.GetProgressText()
                : $"0/{questSO.requiredAmount}";
            bool isComplete = questTracker != null && questTracker.IsGoalReached();

            questObjectiveSlots[slotIndex].gameObject.SetActive(true);
            questObjectiveSlots[slotIndex].RefreshObjectives(
                $"Defeat {questSO.requiredAmount} {questSO.targetMonsterId}",
                progress,
                isComplete
            );
            slotIndex++;
        }

        if (questSO.objectives != null && newQuestManager != null)
        {
            for (int i = 0; i < questSO.objectives.Count && slotIndex < questObjectiveSlots.Length; i++)
            {
                var objective = questSO.objectives[i];
                if (objective == null) continue;

                newQuestManager.UpdateObjectiveProgress(questSO, objective);

                int currentAmount = newQuestManager.GetCurrentAmount(questSO, objective);
                string progress = newQuestManager.GetProgressText(questSO, objective);
                bool isComplete = currentAmount >= objective.requiredAmount;

                questObjectiveSlots[slotIndex].gameObject.SetActive(true);
                questObjectiveSlots[slotIndex].RefreshObjectives(objective.description, progress, isComplete);
                slotIndex++;
            }
        }

        for (; slotIndex < questObjectiveSlots.Length; slotIndex++)
        {
            if (questObjectiveSlots[slotIndex] != null)
                questObjectiveSlots[slotIndex].gameObject.SetActive(false);
        }
    }

    private void DisplayRewards()
    {
        if (questRewardSlots == null) return;
        int rewardCount = (questSO != null && questSO.rewardItems != null) ? questSO.rewardItems.Count : 0;

        for (int i = 0; i < questRewardSlots.Length; i++)
        {
            if (questRewardSlots[i] == null) continue;
            if (i < rewardCount && questSO.rewardItems[i] != null && questSO.rewardItems[i].item != null)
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

    public void OnCLoseButtonClicked()
    {
        SetCanvasState(canvasGroup, false);
    }

    public void OnDetailCLoseButtonClicked()
    {
        SetCanvasState(detailsCanvasGroup, false);
    }
}
