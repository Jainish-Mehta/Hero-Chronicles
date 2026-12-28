using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class QuestLogUI : MonoBehaviour
{
    [SerializeField] private TMP_Text questNameText;
    [SerializeField] private TMP_Text questDescriptionText;
    [SerializeField] private QuestObjectiveSlot[] questObjectiveSlots;
    [SerializeField] private QuestRewardSlot[] questRewardSlots;

    [Header("EXP Reward Display Icon")]
    public Sprite expRewardIcon;

    private QuestTracker questTracker;
    private QuestSO questSO;
    private bool isOfferMode;

    [SerializeField] private QuestSO noAvailableQuestSO;
    [SerializeField] private QuestLogSlot[] questLogSlots;

    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private CanvasGroup detailsCanvasGroup;
    [SerializeField] private CanvasGroup acceptCanvasGroup;
    [SerializeField] private CanvasGroup declineCanvasGroup;
    [SerializeField] private CanvasGroup completeCanvasGroup;
    [SerializeField] private CanvasGroup trackCanvasGroup;
    [SerializeField] private TMP_Text trackButtonText;

    private void OnEnable()
    {
        QuestEvents.OnQuestOfferRequested += ShowQuestOffer;
        QuestEvents.OnQuestTurnInRequested += ShowQuestTurnIn;
        QuestEvents.OnQuestCompleted += HandleQuestCompleted;
        QuestTracker.OnQuestProgressUpdated += HandleKillProgressUpdated;
        QuestManager.OnTrackedQuestChanged += HandleTrackedQuestChanged;
    }

    private void OnDisable()
    {
        QuestEvents.OnQuestOfferRequested -= ShowQuestOffer;
        QuestEvents.OnQuestTurnInRequested -= ShowQuestTurnIn;
        QuestEvents.OnQuestCompleted -= HandleQuestCompleted;
        QuestTracker.OnQuestProgressUpdated -= HandleKillProgressUpdated;
        QuestManager.OnTrackedQuestChanged -= HandleTrackedQuestChanged;
    }

    private void HandleQuestCompleted(QuestSO completedQuest)
    {
        RefreshQuestList();
    }

    private void HandleKillProgressUpdated(QuestSO updatedQuest)
    {
        if (questSO == updatedQuest && canvasGroup != null && canvasGroup.alpha > 0.5f)
            HandleQuestClicked(questSO);
    }

    private void HandleTrackedQuestChanged(QuestSO _)
    {
        UpdateActionButtons();
    }

    public void RefreshCurrentQuestView()
    {
        isOfferMode = false;
        RefreshQuestList();

        var qm = QuestManager.Instance;
        var activeQuests = qm != null ? qm.GetActiveQuests() : new List<QuestSO>();

        if (questSO != null && questSO != noAvailableQuestSO && qm != null && qm.IsQuestAccepted(questSO))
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
        var qm = QuestManager.Instance;
        if (incomingQuestSO == null || qm == null) return;

        RefreshQuestList();

        if (qm.IsQuestAccepted(incomingQuestSO) || qm.IsQuestHandedIn(incomingQuestSO))
        {
            isOfferMode = false;
            questSO = noAvailableQuestSO;
        }
        else
        {
            bool isPlaceholder = incomingQuestSO.questName == "No Quest Available";
            isOfferMode = !isPlaceholder;
            questSO = incomingQuestSO;
        }

        HandleQuestClicked(questSO);
        OpenQuestCanvas();
    }

    public void ShowQuestTurnIn(QuestSO incomingQuestSO)
    {
        var qm = QuestManager.Instance;
        if (incomingQuestSO == null || qm == null) return;

        isOfferMode = false;
        RefreshQuestList();
        HandleQuestClicked(incomingQuestSO);
        OpenQuestCanvas();
    }

    public void OnAcceptQuestClicked()
    {
        var qm = QuestManager.Instance;
        if (questSO == null || questSO == noAvailableQuestSO || qm == null) return;

        isOfferMode = false;
        qm.AcceptQuest(questSO);

        RefreshQuestList();
        HandleQuestClicked(questSO);
    }

    public void OnDeclineQuestClicked()
    {
        isOfferMode = false;
        CloseQuestCanvas();
    }

    public void OnCompleteQuestClicked()
    {
        var qm = QuestManager.Instance;
        if (questSO == null || questSO == noAvailableQuestSO || qm == null) return;

        if (qm.CompleteQuest(questSO))
        {
            RefreshQuestList();
            var remaining = qm.GetActiveQuests();
            if (remaining.Count > 0)
                HandleQuestClicked(remaining[0]);
            else if (noAvailableQuestSO != null)
                HandleQuestClicked(noAvailableQuestSO);
        }
    }

    public void OnTrackQuestClicked()
    {
        var qm = QuestManager.Instance;
        if (questSO == null || questSO == noAvailableQuestSO || qm == null) return;
        if (!qm.IsQuestAccepted(questSO)) return;

        if (qm.TrackedQuest == questSO)
            qm.SetTrackedQuest(null);
        else
            qm.SetTrackedQuest(questSO);

        UpdateActionButtons();
    }

    public void RefreshQuestList()
    {
        var qm = QuestManager.Instance;
        if (qm == null || questLogSlots == null) return;

        List<QuestSO> activeQuests = qm.GetActiveQuests();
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

        var qm = QuestManager.Instance;
        questTracker = qm != null ? qm.GetActiveTracker(questSO.questId) : null;

        DisplayObjectives();
        DisplayRewards();
        UpdateActionButtons();
        SetCanvasState(detailsCanvasGroup, true);
    }

    private void UpdateActionButtons()
    {
        var qm = QuestManager.Instance;
        bool isPlaceholder = questSO == null || questSO == noAvailableQuestSO || questSO.questName == "No Quest Available";

        if (isPlaceholder || qm == null)
        {
            SetCanvasState(acceptCanvasGroup, false);
            SetCanvasState(declineCanvasGroup, false);
            SetCanvasState(completeCanvasGroup, false);
            SetCanvasState(trackCanvasGroup, false);
            return;
        }

        bool isAccepted = qm.IsQuestAccepted(questSO);
        bool isReadyToTurnIn = isAccepted && qm.IsQuestComplete(questSO);
        bool isHandedIn = qm.IsQuestHandedIn(questSO);

        SetCanvasState(acceptCanvasGroup, isOfferMode && !isAccepted && !isHandedIn);
        SetCanvasState(declineCanvasGroup, isOfferMode && !isAccepted && !isHandedIn);
        SetCanvasState(completeCanvasGroup, isReadyToTurnIn);
        SetCanvasState(trackCanvasGroup, isAccepted && !isHandedIn);

        if (trackButtonText != null && isAccepted)
        {
            bool isTracked = qm.TrackedQuest == questSO;
            trackButtonText.text = isTracked ? "TRACKING" : "TRACK";
        }
    }

    private void DisplayObjectives()
    {
        if (questSO == null || questObjectiveSlots == null || questObjectiveSlots.Length == 0) return;

        int slotIndex = 0;
        var qm = QuestManager.Instance;

        if (questSO.isEscortQuest && slotIndex < questObjectiveSlots.Length)
        {
            bool arrived = qm != null && qm.IsEscortArrived(questSO);
            string desc = string.IsNullOrWhiteSpace(questSO.escortObjectiveDescription)
                ? "Escort companion safely to the destination"
                : questSO.escortObjectiveDescription;

            questObjectiveSlots[slotIndex].gameObject.SetActive(true);
            questObjectiveSlots[slotIndex].RefreshObjectives(desc, arrived ? "Complete" : "Escorting", arrived);
            slotIndex++;
        }

        if (!string.IsNullOrEmpty(questSO.targetMonsterId) && questSO.requiredAmount > 0 && slotIndex < questObjectiveSlots.Length)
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

        if (questSO.objectives != null && qm != null)
        {
            for (int i = 0; i < questSO.objectives.Count && slotIndex < questObjectiveSlots.Length; i++)
            {
                var objective = questSO.objectives[i];
                if (objective == null) continue;

                qm.UpdateObjectiveProgress(questSO, objective);

                int currentAmount = qm.GetCurrentAmount(questSO, objective);
                string progress = qm.GetProgressText(questSO, objective);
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

        int slotIndex = 0;

        // Show EXP reward inside the Reward Box whenever the quest grants EXP
        if (questSO != null && questSO.expReward > 0 && slotIndex < questRewardSlots.Length && questRewardSlots[slotIndex] != null)
        {
            questRewardSlots[slotIndex].DisplayExpReward(expRewardIcon, questSO.expReward);
            questRewardSlots[slotIndex].gameObject.SetActive(true);
            slotIndex++;
        }

        if (questSO != null && questSO.rewardItems != null)
        {
            for (int i = 0; i < questSO.rewardItems.Count && slotIndex < questRewardSlots.Length; i++)
            {
                var reward = questSO.rewardItems[i];
                if (reward == null || reward.item == null || questRewardSlots[slotIndex] == null) continue;

                questRewardSlots[slotIndex].DisplayReward(reward.item.icon, reward.amount);
                questRewardSlots[slotIndex].gameObject.SetActive(true);
                slotIndex++;
            }
        }

        for (; slotIndex < questRewardSlots.Length; slotIndex++)
        {
            if (questRewardSlots[slotIndex] != null)
                questRewardSlots[slotIndex].gameObject.SetActive(false);
        }
    }

    private void OpenQuestCanvas()
    {
        if (UIManager.Instance != null)
            UIManager.Instance.OpenQuestPanelExternal();
        else
            SetCanvasState(canvasGroup, true);
    }

    private void CloseQuestCanvas()
    {
        if (UIManager.Instance != null)
            UIManager.Instance.CloseQuestPanel();
        else
            SetCanvasState(canvasGroup, false);
    }

    private void SetCanvasState(CanvasGroup group, bool activate)
    {
        if (group == null) return;
        group.alpha = activate ? 1 : 0;
        group.blocksRaycasts = activate;
        group.interactable = activate;
    }

    public void OnCLoseButtonClicked()
    {
        isOfferMode = false;
        CloseQuestCanvas();
    }

    public void OnDetailCLoseButtonClicked()
    {
        SetCanvasState(detailsCanvasGroup, false);
    }
}