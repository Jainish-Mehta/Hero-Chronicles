using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class DialogueManager : MonoBehaviour
{
    [Header("UI References")]
    public Image insideImage;
    public TMP_Text actorName;
    public TMP_Text dialogueText;
    public Button[] choiceButtons;
    public CanvasGroup dialogueCanvas;

    private DialogueSO currentDialogue;
    private int dialogueIndex;
    public bool isDialogueActive;
    public bool AreChoicesVisible { get; private set; }

    private bool hasRequestedPause;
    private float lastDialogueEndTime;
    private float dialogueCooldown = 0.1f;

    private void Awake()
    {
        if (dialogueCanvas != null)
        {
            dialogueCanvas.alpha = 0;
            dialogueCanvas.interactable = false;
            dialogueCanvas.blocksRaycasts = false;
        }

        ClearChoices();
    }

    private void OnDisable()
    {
        if (hasRequestedPause)
        {
            hasRequestedPause = false;
            PauseManager.ReleasePause();
        }
    }

    private void Update()
    {
        if (isDialogueActive && AreChoicesVisible && Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
        {
            foreach (var button in choiceButtons)
            {
                if (button != null && button.gameObject.activeSelf)
                {
                    var label = button.GetComponentInChildren<TMP_Text>();
                    if (label != null && label.text == "End")
                    {
                        button.onClick.Invoke();
                        break;
                    }
                }
            }
        }
    }

    public bool CanStartDialogue()
    {
        return Time.unscaledTime - lastDialogueEndTime >= dialogueCooldown;
    }

    public void StartDialogue(DialogueSO dialogue)
    {
        if (dialogue == null)
        {
            Debug.LogWarning("StartDialogue called with null DialogueSO!");
            return;
        }

        ClearChoices();
        currentDialogue = dialogue;
        dialogueIndex = 0;
        isDialogueActive = true;

        if (!hasRequestedPause)
        {
            hasRequestedPause = true;
            PauseManager.RequestPause();
        }

        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        ShowDialogue();
    }

    public void NextDialogue()
    {
        if (!isDialogueActive || AreChoicesVisible || currentDialogue == null || currentDialogue.dialogueLines == null)
            return;

        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        if (dialogueIndex < currentDialogue.dialogueLines.Length)
            ShowDialogue();
        else
            ShowChoices();
    }

    private void ShowDialogue()
    {
        if (currentDialogue == null || currentDialogue.dialogueLines == null || dialogueIndex >= currentDialogue.dialogueLines.Length)
            return;

        DialogueLine line = currentDialogue.dialogueLines[dialogueIndex];

        if (line.actor != null)
        {
            bool maskMysterySpeaker = ShouldMaskMysterySpeaker(line.actor, currentDialogue, dialogueIndex);

            if (!maskMysterySpeaker && GameManager.Instance?.DialogueHistoryTracker != null)
                GameManager.Instance.DialogueHistoryTracker.RecordNPC(line.actor);

            if (insideImage != null) insideImage.sprite = line.actor.portrait;
            if (actorName != null) actorName.text = maskMysterySpeaker ? "???" : line.actor.actorName;
        }
        else
        {
            if (actorName != null) actorName.text = "Unknown";
        }

        if (dialogueText != null) dialogueText.text = line.text;
        dialogueIndex++;

        if (dialogueCanvas != null)
        {
            dialogueCanvas.alpha = 1;
            dialogueCanvas.interactable = true;
            dialogueCanvas.blocksRaycasts = true;
        }
    }

    private void ShowChoices()
    {
        ClearChoices();

        if (currentDialogue.dialogueOptions != null && currentDialogue.dialogueOptions.Length > 0)
        {
            Button firstVisible = null;

            for (int i = 0; i < currentDialogue.dialogueOptions.Length && i < choiceButtons.Length; i++)
            {
                var localOption = currentDialogue.dialogueOptions[i];
                bool meetsRequirements = localOption.nextDialogue == null ||
                                         localOption.nextDialogue.isConditionMet(
                                             currentDialogue.questIdToTrigger,
                                             currentDialogue.stringTriggerState);

                if (meetsRequirements)
                {
                    choiceButtons[i].GetComponentInChildren<TMP_Text>().text = localOption.optionText;
                    choiceButtons[i].gameObject.SetActive(true);
                    choiceButtons[i].onClick.AddListener(() => ChooseOption(localOption.nextDialogue));
                    if (firstVisible == null) firstVisible = choiceButtons[i];
                }
                else
                {
                    choiceButtons[i].gameObject.SetActive(false);
                }
            }

            if (firstVisible != null)
            {
                AreChoicesVisible = true;
                if (EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(firstVisible.gameObject);
                return;
            }
        }

        var qm = QuestManager.Instance;

        if (currentDialogue.requiredQuestSO != null &&
            qm != null &&
            qm.IsQuestComplete(currentDialogue.requiredQuestSO))
        {
            QuestSO turnInQuest = currentDialogue.requiredQuestSO;
            EndDialogue(triggerQuestSO: false);
            if (qm.TryGetBusyConflict(turnInQuest, out ActorSO busyActor, out QuestSO blocker))
            {
                string who = busyActor != null ? busyActor.actorName : "This NPC";
                GameToastUI.Show("NPC BUSY", who + " is currently occupied in \"" + blocker.questName + "\".");
            }
            QuestEvents.OnQuestTurnInRequested?.Invoke(turnInQuest);
        }
        else if (currentDialogue.questSOToTrigger != null &&
                 qm != null &&
                 !qm.IsQuestAccepted(currentDialogue.questSOToTrigger) &&
                 !qm.IsQuestHandedIn(currentDialogue.questSOToTrigger))
        {
            QuestSO offerQuest = currentDialogue.questSOToTrigger;
            EndDialogue(triggerQuestSO: false);
            QuestEvents.OnQuestOfferRequested?.Invoke(offerQuest);
        }
        else if (choiceButtons != null && choiceButtons.Length > 0 && choiceButtons[0] != null)
        {
            choiceButtons[0].GetComponentInChildren<TMP_Text>().text = "End";
            choiceButtons[0].onClick.AddListener(() => { if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick(); EndDialogue(triggerQuestSO: true); });
            choiceButtons[0].gameObject.SetActive(true);
            AreChoicesVisible = true;

            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(choiceButtons[0].gameObject);
        }
        else
        {
            EndDialogue(triggerQuestSO: true);
        }
    }

    private void ChooseOption(DialogueSO nextDialogue)
    {
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        if (currentDialogue != null && !string.IsNullOrEmpty(currentDialogue.questIdToTrigger))
        {
            bool nextResetsSameFlag = nextDialogue != null &&
                                      nextDialogue.questIdToTrigger == currentDialogue.questIdToTrigger &&
                                      nextDialogue.stringTriggerState == QuestState.NotStarted;

            if (!nextResetsSameFlag && QuestManager.Instance != null)
            {
                QuestManager.Instance.SetQuestState(currentDialogue.questIdToTrigger, currentDialogue.stringTriggerState);
                Debug.Log($"Triggered String Quest: {currentDialogue.questIdToTrigger} to {currentDialogue.stringTriggerState}");
            }
        }

        ClearChoices();

        if (nextDialogue != null && nextDialogue != currentDialogue)
            StartDialogue(nextDialogue);
        else
            EndDialogue(triggerQuestSO: true);
    }

    private void EndDialogue(bool triggerQuestSO = true)
    {
        if (currentDialogue != null)
        {
            currentDialogue.ExecuteQuestTriggers(includeQuestSO: triggerQuestSO);
        }

        isDialogueActive = false;
        dialogueIndex = 0;
        currentDialogue = null;
        ClearChoices();

        if (dialogueCanvas != null)
        {
            dialogueCanvas.alpha = 0;
            dialogueCanvas.interactable = false;
            dialogueCanvas.blocksRaycasts = false;
        }

        if (hasRequestedPause)
        {
            hasRequestedPause = false;
            PauseManager.ReleasePause();
        }

        lastDialogueEndTime = Time.unscaledTime;
    }

    private void ClearChoices()
    {
        AreChoicesVisible = false;

        if (choiceButtons == null) return;
        foreach (var button in choiceButtons)
        {
            if (button == null) continue;
            button.onClick.RemoveAllListeners();
            button.gameObject.SetActive(false);
        }
    }

    private static bool ShouldMaskMysterySpeaker(ActorSO actor, DialogueSO convo, int lineIdx)
    {
        if (actor == null) return false;
        string an = actor.actorName != null ? actor.actorName.Trim() : "";
        bool isBlueBob = string.Equals(an, "Blue Bob", System.StringComparison.OrdinalIgnoreCase);
        bool isRedBob  = string.Equals(an, "Red Bob",  System.StringComparison.OrdinalIgnoreCase);
        if (!isBlueBob && !isRedBob) return false;

        DialogueHistoryTracker hist = GameManager.Instance != null ? GameManager.Instance.DialogueHistoryTracker : null;
        if (hist != null && hist.HasSpokenWith(actor)) return false;

        string expectedFlag = isBlueBob ? "BlueFound" : "RedFound";
        if (QuestManager.Instance != null && QuestManager.Instance.GetQuestState(expectedFlag) == QuestState.Completed)
            return false;

        // If this is the actual reveal conversation, keep '???' on line 0 and reveal real name on line 1+
        if (convo != null && string.Equals(convo.questIdToTrigger, expectedFlag, System.StringComparison.OrdinalIgnoreCase))
            return lineIdx == 0 && convo.dialogueLines != null && convo.dialogueLines.Length > 1;

        // Any pre-quest casual chatter before meeting them stays masked as '???'
        return true;
    }
}