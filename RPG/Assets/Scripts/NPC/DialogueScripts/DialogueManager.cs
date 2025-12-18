using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class DialogueManager : MonoBehaviour
{
    public static DialogueManager Instance;

    [Header("UI References")]
    public Image insideImage;
    public TMP_Text actorName;
    public TMP_Text dialogueText;   
    public Button[] choiceButtons;

    private DialogueSO currentDialogue;
    public CanvasGroup dialogueCanvas;

    private int dialogueIndex;
    public bool isDialogueActive;

    private void Awake()
    {
        if(Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }

        dialogueCanvas.alpha = 0;
        dialogueCanvas.interactable = false;
        dialogueCanvas.blocksRaycasts = false;

        foreach(var buttons in choiceButtons)
        {
            buttons.gameObject.SetActive(false);
        }
    }

    public void StartDialogue(DialogueSO dialogue)
    {
        currentDialogue = dialogue;
        dialogueIndex = 0;
        isDialogueActive = true;
        ShowDialogue();
    }

    public void NextDialogue()
    {
        if(dialogueIndex < currentDialogue.dialogueLines.Length)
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
        if (currentDialogue == null || dialogueIndex >= currentDialogue.dialogueLines.Length)
        {
            Debug.LogWarning("No dialogue to show or index out of range.");
            return;
        }
        DialogueLine line = currentDialogue.dialogueLines[dialogueIndex];
        insideImage.sprite = line.actor.portrait;
        actorName.text = line.actor.actorName;
        dialogueText.text = line.text;
        dialogueIndex++;

        dialogueCanvas.alpha = 1;
        dialogueCanvas.interactable = true;
        dialogueCanvas.blocksRaycasts = true;
    }

    private void ShowChoices()
    {
        ClearChoices();
        if (currentDialogue.dialogueOptions.Length >0)
        {
            for(int i = 0; i < currentDialogue.dialogueOptions.Length; i++)
            {
                var option = currentDialogue.dialogueOptions[i];
                choiceButtons[i].GetComponentInChildren<TMP_Text>().text = option.optionText;
                choiceButtons[i].gameObject.SetActive(true);
                choiceButtons[i].onClick.AddListener(() => 
                {
                    ChooseOption(option.nextDialogue);
                });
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
        foreach(var button in choiceButtons)
        {
            button.onClick.RemoveAllListeners();
            button.gameObject.SetActive(false);
        }
        if(nextDialogue != null)
        {
            ClearChoices();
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
    }

    private void ClearChoices()
    {
        foreach(var button in choiceButtons)
        {
            button.onClick.RemoveAllListeners();
            button.gameObject.SetActive(false);
        }
    }
}
