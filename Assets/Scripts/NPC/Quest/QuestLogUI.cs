using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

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
    private bool isTurnInMode;
    private QuestSO activeTurnInQuest;

    [SerializeField] private QuestSO noAvailableQuestSO;
    [SerializeField] private QuestLogSlot[] questLogSlots;

    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private CanvasGroup detailsCanvasGroup;
    [SerializeField] private CanvasGroup acceptCanvasGroup;
    [SerializeField] private CanvasGroup declineCanvasGroup;
    [SerializeField] private CanvasGroup completeCanvasGroup;
    [SerializeField] private CanvasGroup trackCanvasGroup;
    [SerializeField] private TMP_Text trackButtonText;

    private readonly List<QuestLogSlot> dynamicSlotPool = new List<QuestLogSlot>(24);
    private readonly HashSet<string> collapsedParentIds = new HashSet<string>();
    private bool lockedSectionExpanded = true;
    private bool poolInitialized;

    private void Awake()
    {
        EnsureSlotPool();
        AlignQuestTitleInRibbon();
    }

    private void AlignQuestTitleInRibbon()
    {
        if (questNameText == null) return;

        // Match QuestLog's QuestRibbon: lift QuestDetailRibbon clear of Backing so full top+bottom wood border shows!
        RectTransform ribbonRt = questNameText.transform.parent as RectTransform;
        if (ribbonRt != null)
        {
            ribbonRt.anchorMin = new Vector2(0.5f, 1f);
            ribbonRt.anchorMax = new Vector2(0.5f, 1f);
            ribbonRt.pivot = new Vector2(0.5f, 1f);
            ribbonRt.anchoredPosition = new Vector2(0f, -32f);
            ribbonRt.sizeDelta = new Vector2(930f, 104f);

            if (ribbonRt.parent != null)
            {
                RectTransform backingRt = ribbonRt.parent.Find("Backing") as RectTransform;
                if (backingRt != null)
                {
                    backingRt.anchoredPosition = new Vector2(56f, -142f);
                    backingRt.sizeDelta = new Vector2(918f, 478f);
                    if (ribbonRt.GetSiblingIndex() < backingRt.GetSiblingIndex())
                        ribbonRt.SetSiblingIndex(backingRt.GetSiblingIndex());
                }
            }
        }

        // Center QuestName identically to QuestLogText inside the blue ribbon
        RectTransform nameRt = questNameText.rectTransform;
        nameRt.anchorMin = Vector2.zero;
        nameRt.anchorMax = Vector2.one;
        nameRt.pivot = new Vector2(0.5f, 0.5f);
        nameRt.anchoredPosition = Vector2.zero;
        nameRt.sizeDelta = new Vector2(-44f, -12f);
        questNameText.margin = Vector4.zero;
        questNameText.alignment = TextAlignmentOptions.Center;
    }

    private void OnEnable()
    {
        QuestEvents.OnQuestOfferRequested += ShowQuestOffer;
        QuestEvents.OnQuestTurnInRequested += ShowQuestTurnIn;
        QuestEvents.OnQuestCompleted += HandleQuestCompleted;
        QuestTracker.OnQuestProgressUpdated += HandleKillProgressUpdated;
        QuestManager.OnTrackedQuestChanged += HandleTrackedQuestChanged;
        ExpManager.OnLevelUp += HandleLevelUp;
    }

    private void OnDisable()
    {
        QuestEvents.OnQuestOfferRequested -= ShowQuestOffer;
        QuestEvents.OnQuestTurnInRequested -= ShowQuestTurnIn;
        QuestEvents.OnQuestCompleted -= HandleQuestCompleted;
        QuestTracker.OnQuestProgressUpdated -= HandleKillProgressUpdated;
        QuestManager.OnTrackedQuestChanged -= HandleTrackedQuestChanged;
        ExpManager.OnLevelUp -= HandleLevelUp;
    }

    private void EnsureSlotPool()
    {
        if (poolInitialized) return;
        poolInitialized = true;
        dynamicSlotPool.Clear();
        if (questLogSlots != null)
        {
            for (int i = 0; i < questLogSlots.Length; i++)
            {
                if (questLogSlots[i] != null)
                {
                    questLogSlots[i].questLogUI = this;
                    dynamicSlotPool.Add(questLogSlots[i]);
                }
            }
        }
    }

    private QuestLogSlot GetSlotAt(int index)
    {
        EnsureSlotPool();
        while (dynamicSlotPool.Count <= index)
        {
            if (dynamicSlotPool.Count == 0) return null;
            QuestLogSlot template = dynamicSlotPool[0];
            QuestLogSlot clone = Instantiate(template, template.transform.parent);
            clone.name = "QuestSlot_Dyn_" + dynamicSlotPool.Count;
            clone.questLogUI = this;
            dynamicSlotPool.Add(clone);
        }
        return dynamicSlotPool[index];
    }

    private void HandleQuestCompleted(QuestSO completedQuest)
    {
        if (completedQuest == activeTurnInQuest)
        {
            isTurnInMode = false;
            activeTurnInQuest = null;
        }
        RefreshQuestList();
    }

    private void HandleLevelUp(int _)
    {
        if (canvasGroup != null && canvasGroup.alpha > 0.5f)
        {
            RefreshQuestList();
            if (questSO != null) HandleQuestClicked(questSO);
        }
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
        isTurnInMode = false;
        activeTurnInQuest = null;
        RefreshQuestList();

        var qm = QuestManager.Instance;
        var activeQuests = qm != null ? qm.GetTopLevelActiveQuests() : new List<QuestSO>();

        if (questSO != null && questSO != noAvailableQuestSO && qm != null && qm.IsQuestAccepted(questSO))
        {
            HandleQuestClicked(questSO);
        }
        else if (activeQuests.Count > 0)
        {
            HandleQuestClicked(activeQuests[0]);
        }
        else if (qm != null && qm.GetLockedQuests().Count > 0)
        {
            HandleQuestClicked(qm.GetLockedQuests()[0]);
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

        isTurnInMode = false;
        activeTurnInQuest = null;

        if (!qm.IsQuestAccepted(incomingQuestSO) && !qm.IsQuestHandedIn(incomingQuestSO) && qm.IsQuestLocked(incomingQuestSO, out _))
        {
            qm.RecordDiscoveredLockedQuest(incomingQuestSO);
        }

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
        isTurnInMode = true;
        activeTurnInQuest = incomingQuestSO;
        RefreshQuestList();
        HandleQuestClicked(incomingQuestSO);
        OpenQuestCanvas();
    }

    public void OnAcceptQuestClicked()
    {
        var qm = QuestManager.Instance;
        if (questSO == null || questSO == noAvailableQuestSO || qm == null) return;
        if (qm.IsQuestLocked(questSO, out string reason))
        {
            if (SFXManager.Instance != null) SFXManager.Instance.PlayUiDeny();
            qm.RecordDiscoveredLockedQuest(questSO);
            GameToastUI.Show("QUEST LOCKED", reason);
            RefreshQuestList();
            return;
        }

        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        isOfferMode = false;
        isTurnInMode = false;
        activeTurnInQuest = null;
        qm.AcceptQuest(questSO);

        RefreshQuestList();
        HandleQuestClicked(questSO);
    }

    public void OnDeclineQuestClicked()
    {
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        isOfferMode = false;
        isTurnInMode = false;
        activeTurnInQuest = null;
        CloseQuestCanvas();
    }

    public void OnCompleteQuestClicked()
    {
        var qm = QuestManager.Instance;
        if (questSO == null || questSO == noAvailableQuestSO || qm == null) return;

        // Level Milestone Challenge Quests have no NPC giver and can be claimed in [J] once completed.
        // All standard NPC quests still strictly require in-person NPC hand-in!
        bool isSelfClaimableTrial = questSO.isLevelMilestoneQuest && qm.IsQuestComplete(questSO);
        if (!isSelfClaimableTrial && (!isTurnInMode || questSO != activeTurnInQuest))
        {
            if (SFXManager.Instance != null) SFXManager.Instance.PlayUiDeny();
            string who = ResolveTurnInNpcName(questSO);
            GameToastUI.Show("RETURN TO NPC", "Deliver to " + who + " to complete this quest.");
            return;
        }

        if (qm.TryGetBusyConflict(questSO, out ActorSO busyActor, out QuestSO blocker))
        {
            if (SFXManager.Instance != null) SFXManager.Instance.PlayUiDeny();
            string who = busyActor != null ? busyActor.actorName : "An NPC";
            GameToastUI.Show("NPC BUSY", who + " is currently occupied in \"" + blocker.questName + "\".");
            return;
        }

        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        if (qm.CompleteQuest(questSO))
        {
            isTurnInMode = false;
            activeTurnInQuest = null;
            RefreshQuestList();
            var remaining = qm.GetTopLevelActiveQuests();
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
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();

        if (qm.TrackedQuest == questSO)
            qm.SetTrackedQuest(null);
        else
            qm.SetTrackedQuest(questSO);

        UpdateActionButtons();
    }

    public void RefreshQuestList()
    {
        EnsureSlotPool();
        var qm = QuestManager.Instance;
        if (qm == null || dynamicSlotPool.Count == 0) return;

        int slotIdx = 0;
        List<QuestSO> topActive = qm.GetTopLevelActiveQuests();

        for (int i = 0; i < topActive.Count; i++)
        {
            QuestSO q = topActive[i];
            if (q == null) continue;

            if (q.HasSubQuests)
            {
                string key = SaveAssetRegistry.GetQuestKey(q);
                bool isCollapsed = collapsedParentIds.Contains(key);

                int doneSubs = 0;
                var visibleSubs = new List<QuestSO>();
                for (int s = 0; s < q.subQuests.Count; s++)
                {
                    QuestSO sub = q.subQuests[s];
                    if (sub == null) continue;
                    bool subDone = qm.IsQuestHandedIn(sub);
                    bool subActive = qm.IsQuestAccepted(sub);
                    if (subDone) doneSubs++;
                    if (subDone || subActive || s <= doneSubs)
                        visibleSubs.Add(sub);
                }

                bool showChildren = !isCollapsed && visibleSubs.Count > 0;
                string toggleIcon = isCollapsed ? "[+]" : "[-]";

                QuestLogSlot parentSlot = GetSlotAt(slotIdx++);
                if (parentSlot != null)
                {
                    QuestSO capturedParent = q;
                    string capturedKey = key;
                    parentSlot.SetTreeEntry(
                        capturedParent,
                        toggleIcon + "  " + q.questName,
                        doneSubs + "/" + q.subQuests.Count,
                        new Color(1.00f, 0.90f, 0.44f, 1f),
                        new Color(0.84f, 0.94f, 1.00f, 1f),
                        new Color(1.00f, 0.97f, 0.88f, 1f),
                        isChildNode: false,
                        isLastChild: true,
                        isExpandedParent: showChildren,
                        onClickOverride: () =>
                        {
                            if (collapsedParentIds.Contains(capturedKey))
                                collapsedParentIds.Remove(capturedKey);
                            else
                                collapsedParentIds.Add(capturedKey);

                            if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
                            RefreshQuestList();
                            HandleQuestClicked(capturedParent);
                        });
                }

                if (showChildren)
                {
                    for (int c = 0; c < visibleSubs.Count; c++)
                    {
                        QuestSO sub = visibleSubs[c];
                        bool isLast = (c == visibleSubs.Count - 1);
                        bool subDone = qm.IsQuestHandedIn(sub);
                        bool subActive = qm.IsQuestAccepted(sub);

                        string subBadge = subDone ? "SAVED" : (subActive ? "ACTIVE" : "NEXT");
                        Color subCol = subDone
                            ? new Color(0.58f, 0.92f, 0.66f, 1f)
                            : (subActive ? Color.white : new Color(0.76f, 0.78f, 0.84f, 0.92f));

                        QuestLogSlot subSlot = GetSlotAt(slotIdx++);
                        if (subSlot == null) continue;

                        QuestSO capturedSub = sub;
                        subSlot.SetTreeEntry(
                            capturedSub,
                            sub.questName,
                            subBadge,
                            subCol,
                            subCol,
                            new Color(0.92f, 0.94f, 0.98f, 0.96f),
                            isChildNode: true,
                            isLastChild: isLast,
                            isExpandedParent: false,
                            onClickOverride: () =>
                            {
                                if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
                                HandleQuestClicked(capturedSub);
                            });
                    }
                }
            }
            else
            {
                QuestLogSlot slot = GetSlotAt(slotIdx++);
                if (slot != null)
                {
                    bool busy = qm.TryGetBusyConflict(q, out _, out _);
                    Color titleCol = busy
                        ? new Color(1.00f, 0.78f, 0.36f, 1f)
                        : (q.UsesGoldenMarker() ? new Color(1.00f, 0.90f, 0.48f, 1f) : Color.white);
                    string badge = busy ? "BUSY" : ("LV. " + q.EffectiveRequiredLevel);
                    Color badgeCol = busy ? new Color(1.00f, 0.74f, 0.34f, 1f) : new Color(0.86f, 0.90f, 0.96f, 1f);

                    QuestSO capturedQ = q;
                    slot.SetTreeEntry(
                        capturedQ,
                        q.questName,
                        badge,
                        titleCol,
                        badgeCol,
                        Color.white,
                        isChildNode: false,
                        isLastChild: true,
                        isExpandedParent: false,
                        onClickOverride: () => { if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick(); HandleQuestClicked(capturedQ); });
                }
            }
        }

        List<QuestSO> lockedQuests = qm.GetLockedQuests();
        if (lockedQuests.Count > 0)
        {
            bool showLockedChildren = lockedSectionExpanded && lockedQuests.Count > 0;
            QuestLogSlot hdrSlot = GetSlotAt(slotIdx++);
            if (hdrSlot != null)
            {
                string hdrArrow = lockedSectionExpanded ? "[-]" : "[+]";
                hdrSlot.SetTreeEntry(
                    null,
                    hdrArrow + "  LOCKED QUESTS (" + lockedQuests.Count + ")",
                    "LOCKED",
                    new Color(1.00f, 0.56f, 0.52f, 1f),
                    new Color(1.00f, 0.56f, 0.52f, 1f),
                    new Color(0.86f, 0.78f, 0.78f, 0.95f),
                    isChildNode: false,
                    isLastChild: true,
                    isExpandedParent: showLockedChildren,
                    onClickOverride: () =>
                    {
                        lockedSectionExpanded = !lockedSectionExpanded;
                        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
                        RefreshQuestList();
                    });
            }

            if (showLockedChildren)
            {
                for (int i = 0; i < lockedQuests.Count; i++)
                {
                    QuestSO lq = lockedQuests[i];
                    bool isLast = (i == lockedQuests.Count - 1);
                    QuestLogSlot lSlot = GetSlotAt(slotIdx++);
                    if (lSlot == null) continue;

                    QuestSO capturedLocked = lq;
                    lSlot.SetTreeEntry(
                        capturedLocked,
                        lq.questName,
                        "REQ LV." + lq.EffectiveRequiredLevel,
                        new Color(0.92f, 0.80f, 0.80f, 1f),
                        new Color(1.00f, 0.56f, 0.52f, 1f),
                        new Color(0.85f, 0.82f, 0.84f, 0.94f),
                        isChildNode: true,
                        isLastChild: isLast,
                        isExpandedParent: false,
                        onClickOverride: () =>
                        {
                            isOfferMode = false;
                            isTurnInMode = false;
                            activeTurnInQuest = null;
                            if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
                            HandleQuestClicked(capturedLocked);
                        });
                }
            }
        }

        for (int i = slotIdx; i < dynamicSlotPool.Count; i++)
        {
            if (dynamicSlotPool[i] != null)
                dynamicSlotPool[i].ClearSlot();
        }
    }

    public void HandleQuestClicked(QuestSO clickedQuest)
    {
        if (clickedQuest == null) return;

        // Switching to a different quest cancels NPC turn-in context so you cannot remote-complete another quest
        if (isTurnInMode && clickedQuest != activeTurnInQuest)
        {
            isTurnInMode = false;
            activeTurnInQuest = null;
        }

        this.questSO = clickedQuest;
        if (questNameText != null) questNameText.text = questSO.questName;

        var qm = QuestManager.Instance;
        questTracker = qm != null ? qm.GetActiveTracker(questSO.questId) : null;

        if (questDescriptionText != null)
        {
            StringBuilder sb = new StringBuilder();
            bool isPlaceholder = questSO == noAvailableQuestSO || questSO.questName == "No Quest Available";

            if (!isPlaceholder && qm != null)
            {
                bool isDone = qm.IsQuestHandedIn(questSO);
                bool isAcc = qm.IsQuestAccepted(questSO);

                if (isDone)
                {
                    sb.AppendLine("<color=#6EFF9A>Chapter Completed & Saved</color>");
                }
                else if (!isAcc && qm.IsQuestLocked(questSO, out string lockReason))
                {
                    sb.AppendLine("<color=#FF746E>" + lockReason + "</color>");
                }

                if (!isDone && qm.TryGetBusyConflict(questSO, out ActorSO busyActor, out QuestSO blocker))
                {
                    string who = busyActor != null ? busyActor.actorName : "An NPC";
                    sb.AppendLine("<color=#FFD466>NPC Busy: " + who + " is currently in \"" + blocker.questName + "\"</color>");
                }

                if (!isDone && isAcc && qm.IsQuestComplete(questSO) && (!isTurnInMode || questSO != activeTurnInQuest))
                {
                    if (questSO.isLevelMilestoneQuest)
                        sb.AppendLine("<color=#6EFF9A>Trial Complete! Press COMPLETE below to claim your rewards.</color>");
                    else
                        sb.AppendLine("<color=#FFD95A>Objectives Complete! Return to " + ResolveTurnInNpcName(questSO) + " to turn in.</color>");
                }

                if (questSO.bonusSkillPoints > 0)
                {
                    sb.AppendLine("<color=#6CEEFF>Bonus Trial Reward: +" + questSO.bonusSkillPoints + " Skill Points</color>");
                }

                if (!isDone && questSO.isEscortQuest && isAcc)
                {
                    if (qm.IsEscortArrived(questSO))
                    {
                        sb.AppendLine("<color=#6EFF9A>Escort Status: Destination Reached</color>");
                    }
                    else
                    {
                        int cp = qm.GetEscortCheckpointIndex(questSO);
                        string cpTxt = cp >= 0 ? ("Save Point " + (cp + 1) + " Reached") : "Start of Route";
                        sb.AppendLine("<color=#6CEEFF>Escort Checkpoint: " + cpTxt + "</color>");
                    }
                }

                if (sb.Length > 0) sb.AppendLine();
            }

            sb.Append(questSO.description);
            questDescriptionText.text = sb.ToString();
        }

        DisplayObjectives();
        DisplayRewards();
        UpdateActionButtons();
        SetCanvasState(detailsCanvasGroup, true);
    }

    private static string ResolveTurnInNpcName(QuestSO q)
    {
        if (q != null && q.involvedActors != null && q.involvedActors.Count > 0 && q.involvedActors[0] != null)
            return q.involvedActors[0].actorName;
        return "the quest giver";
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
        bool isHandedIn = qm.IsQuestHandedIn(questSO);
        bool isLocked = !isAccepted && !isHandedIn && qm.IsQuestLocked(questSO, out _);
        bool isBusy = qm.TryGetBusyConflict(questSO, out _, out _);
        bool isReadyToTurnIn = isAccepted && qm.IsQuestComplete(questSO) && !isBusy;

        // COMPLETE button appears at turn-in NPC, OR in [J] for finished Level Milestone Challenge Quests!
        bool canCompleteNow = isReadyToTurnIn && (questSO.isLevelMilestoneQuest || (isTurnInMode && questSO == activeTurnInQuest));

        SetCanvasState(acceptCanvasGroup, isOfferMode && !isAccepted && !isHandedIn && !isLocked);
        SetCanvasState(declineCanvasGroup, isOfferMode && !isAccepted && !isHandedIn);
        SetCanvasState(completeCanvasGroup, canCompleteNow);
        SetCanvasState(trackCanvasGroup, isAccepted && !isHandedIn && !isBusy);

        if (trackButtonText != null && isAccepted)
        {
            bool isTracked = qm.TrackedQuest == questSO || (questSO.HasSubQuests && qm.TrackedQuest == qm.GetActiveSubQuest(questSO));
            trackButtonText.text = isTracked ? "TRACKING" : "TRACK";
        }
    }

    private void DisplayObjectives()
    {
        if (questSO == null || questObjectiveSlots == null || questObjectiveSlots.Length == 0) return;

        int slotIndex = 0;
        var qm = QuestManager.Instance;
        bool alreadyHandedIn = qm != null && qm.IsQuestHandedIn(questSO);

        if (questSO.HasSubQuests && qm != null)
        {
            for (int i = 0; i < questSO.subQuests.Count && slotIndex < questObjectiveSlots.Length; i++)
            {
                QuestSO sub = questSO.subQuests[i];
                if (sub == null) continue;
                bool done = alreadyHandedIn || qm.IsQuestHandedIn(sub);
                bool active = !done && qm.IsQuestAccepted(sub);
                string status = done ? "Complete" : (active ? "Active" : "Locked");
                questObjectiveSlots[slotIndex].gameObject.SetActive(true);
                questObjectiveSlots[slotIndex].RefreshObjectives("Ch. " + (i + 1) + ": " + sub.questName, status, done);
                slotIndex++;
            }
        }

        if (questSO.isEscortQuest && slotIndex < questObjectiveSlots.Length)
        {
            bool arrived = alreadyHandedIn || (qm != null && qm.IsEscortArrived(questSO));
            string desc = string.IsNullOrWhiteSpace(questSO.escortObjectiveDescription)
                ? "Escort companion safely to the destination"
                : questSO.escortObjectiveDescription;

            questObjectiveSlots[slotIndex].gameObject.SetActive(true);
            questObjectiveSlots[slotIndex].RefreshObjectives(desc, arrived ? "Complete" : "Escorting", arrived);
            slotIndex++;
        }

        if (questSO.objectives != null && qm != null)
        {
            for (int i = 0; i < questSO.objectives.Count && slotIndex < questObjectiveSlots.Length; i++)
            {
                var objective = questSO.objectives[i];
                if (objective == null) continue;

                if (alreadyHandedIn)
                {
                    questObjectiveSlots[slotIndex].gameObject.SetActive(true);
                    questObjectiveSlots[slotIndex].RefreshObjectives(objective.description, "Complete", true);
                    slotIndex++;
                    continue;
                }

                qm.UpdateObjectiveProgress(questSO, objective);

                int currentAmount = qm.GetCurrentAmount(questSO, objective);
                string progress = qm.GetProgressText(questSO, objective);
                bool isComplete = currentAmount >= objective.requiredAmount;

                questObjectiveSlots[slotIndex].gameObject.SetActive(true);
                questObjectiveSlots[slotIndex].RefreshObjectives(objective.description, progress, isComplete);
                slotIndex++;
            }
        }

        if (!string.IsNullOrEmpty(questSO.targetMonsterId) && questSO.requiredAmount > 0 && slotIndex < questObjectiveSlots.Length)
        {
            string progress;
            bool isComplete;
            if (alreadyHandedIn)
            {
                progress = "Complete";
                isComplete = true;
            }
            else
            {
                progress = questTracker != null ? questTracker.GetProgressText() : ("0/" + questSO.requiredAmount);
                isComplete = questTracker != null && questTracker.IsGoalReached();
            }

            questObjectiveSlots[slotIndex].gameObject.SetActive(true);
            questObjectiveSlots[slotIndex].RefreshObjectives(
                "Defeat " + questSO.requiredAmount + " " + questSO.targetMonsterId,
                progress,
                isComplete
            );
            slotIndex++;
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
        isTurnInMode = false;
        activeTurnInQuest = null;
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
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        SetCanvasState(detailsCanvasGroup, false);
    }
}