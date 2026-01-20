using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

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

    private float lastDialogueEndTime;
    private float dialogueCooldown = 0.1f;

    private void Awake()
    {
        dialogueCanvas.alpha = 0;
        dialogueCanvas.interactable = false;
        dialogueCanvas.blocksRaycasts = false;

        ClearChoices();
    }

    private void Update()
    {
        if (isDialogueActive && Keyboard.current.fKey.wasPressedThisFrame)
        {
            foreach (var button in choiceButtons)
            {
                if (button.gameObject.activeSelf && button.GetComponentInChildren<TMP_Text>().text == "End")
                {
                    button.onClick.Invoke();
                    break;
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

        currentDialogue = dialogue;
        dialogueIndex = 0;
        isDialogueActive = true;
        
        TriggerQuestStates();

        ShowDialogue();
    }

    private void TriggerQuestStates()
    {
        if (QuestManager.Instance == null) return;

        if (currentDialogue.questSOToTrigger != null)
        {
            QuestManager.Instance.SetQuestState(currentDialogue.questSOToTrigger, currentDialogue.soTriggerState);
        }

        if (!string.IsNullOrEmpty(currentDialogue.questIdToTrigger))
        {
            QuestManager.Instance.SetQuestState(currentDialogue.questIdToTrigger, currentDialogue.stringTriggerState);
        }
    }

    public void NextDialogue()
    {
        if (!isDialogueActive || currentDialogue == null || currentDialogue.dialogueLines == null)
        {
            Debug.LogWarning("NextDialogue called but dialogue not ready!");
            return;
        }

        if (dialogueIndex < currentDialogue.dialogueLines.Length)
        {
            ShowDialogue();
        }
        else
        {
            ShowChoices();
        }
    }

    private void ShowDialogue()
    {
        if (currentDialogue == null || currentDialogue.dialogueLines == null || dialogueIndex >= currentDialogue.dialogueLines.Length)
        {
            return;
        }

        DialogueLine line = currentDialogue.dialogueLines[dialogueIndex];

        if (line.actor != null)
        {
            if (GameManager.Instance.DialogueHistoryTracker != null)
                GameManager.Instance.DialogueHistoryTracker.RecordNPC(line.actor);

            insideImage.sprite = line.actor.portrait;
            actorName.text = line.actor.actorName;
        }
        else
        {
            actorName.text = "Unknown";
        }

        dialogueText.text = line.text;
        dialogueIndex++;

        dialogueCanvas.alpha = 1;
        dialogueCanvas.interactable = true;
        dialogueCanvas.blocksRaycasts = true;
    }

    private void ShowChoices()
    {
        ClearChoices();

        if (currentDialogue.dialogueOptions != null && currentDialogue.dialogueOptions.Length > 0)
        {
            for (int i = 0; i < currentDialogue.dialogueOptions.Length && i < choiceButtons.Length; i++)
            {
                var option = currentDialogue.dialogueOptions[i];
                var localOption = option;

                bool meetsRequirements = localOption.nextDialogue == null || localOption.nextDialogue.isConditionMet();

                if (meetsRequirements)
                {
                    choiceButtons[i].GetComponentInChildren<TMP_Text>().text = localOption.optionText;
                    choiceButtons[i].gameObject.SetActive(true);

                    choiceButtons[i].onClick.AddListener(() =>
                    {
                        ChooseOption(localOption.nextDialogue);
                    });
                }
                else
                {
                    choiceButtons[i].gameObject.SetActive(false);
                }
            }

            if (choiceButtons[0].gameObject.activeSelf)
                EventSystem.current.SetSelectedGameObject(choiceButtons[0].gameObject);
        }
        else
        {
            if(currentDialogue.requiredQuestSO != null && GameManager.Instance.newQuestManager.IsQuestComplete(currentDialogue.requiredQuestSO))
            {
                QuestEvents.OnQuestTurnInRequested?.Invoke(currentDialogue.requiredQuestSO);
                EndDialogue();
            }

            else if (currentDialogue.questSOToTrigger != null)
            {
                EndDialogue();
                QuestEvents.OnQuestOfferRequested?.Invoke(currentDialogue.questSOToTrigger);
            }
            else
            {
                choiceButtons[0].GetComponentInChildren<TMP_Text>().text = "End";
                choiceButtons[0].onClick.AddListener(EndDialogue);
                choiceButtons[0].gameObject.SetActive(true);
                EventSystem.current.SetSelectedGameObject(choiceButtons[0].gameObject);
                if (choiceButtons[0].gameObject.activeSelf)
                    EventSystem.current.SetSelectedGameObject(choiceButtons[0].gameObject);
            }

        }
    }

    private void ChooseOption(DialogueSO nextDialogue)
    {
        ClearChoices();
        if (nextDialogue != null && nextDialogue != currentDialogue)
        {
            StartDialogue(nextDialogue);
        }
        else
        {
            EndDialogue();
        }
    }

    private void EndDialogue()
    {
        TriggerQuestStates();

        isDialogueActive = false;
        dialogueIndex = 0;
        ClearChoices();

        dialogueCanvas.alpha = 0;
        dialogueCanvas.interactable = false;
        dialogueCanvas.blocksRaycasts = false;

        lastDialogueEndTime = Time.unscaledTime;
    }

    private void ClearChoices()
    {
        foreach (var button in choiceButtons)
        {
            button.onClick.RemoveAllListeners();
            button.gameObject.SetActive(false);
        }
    }
}