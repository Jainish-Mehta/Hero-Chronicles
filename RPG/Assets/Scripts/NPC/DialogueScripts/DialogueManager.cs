using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;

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
        if (isDialogueActive && Input.GetButtonDown("Submit"))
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

        if (!string.IsNullOrEmpty(dialogue.questId))
        {
            QuestManager.Instance.SetQuestState(dialogue.questId, dialogue.questState);
            Debug.Log($"Quest Triggered: {dialogue.questId} set to {dialogue.questState}");
        }

        ShowDialogue();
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
            Debug.LogWarning("No dialogue to show or index out of range.");
            return;
        }

        DialogueLine line = currentDialogue.dialogueLines[dialogueIndex];

        if (line.actor != null)
        {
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

                // Check if the next dialogue meets its conditions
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
                    // Optionally hide or disable
                    choiceButtons[i].gameObject.SetActive(false);

                    // choiceButtons[i].GetComponentInChildren<TMP_Text>().text = localOption.optionText + " (Locked)";
                    // choiceButtons[i].interactable = false;
                }
                EventSystem.current.SetSelectedGameObject(choiceButtons[0].gameObject);
            }
        }
        else
        {
            choiceButtons[0].GetComponentInChildren<TMP_Text>().text = "End";
            choiceButtons[0].onClick.AddListener(EndDialogue);
            choiceButtons[0].gameObject.SetActive(true);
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
