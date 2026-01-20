using UnityEngine;
using System.Collections.Generic;
using UnityEngine.InputSystem;

public class NPC_Talk : MonoBehaviour
{
    private Rigidbody2D rb;
    private Animator animator;
    public Animator interactionAnimator;

    [Header("Dialogue Setup")]
    public List<DialogueSO> Conversations = new List<DialogueSO>();
    public DialogueSO currentConversation;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponentInChildren<Animator>();
    }

    private void Start()
    {
        QuestEvents.OnQuestAccepted += OnQuestAccepted_RemoveOfferings;
    }

    private void OnDestroy()
    {
        QuestEvents.OnQuestAccepted -= OnQuestAccepted_RemoveOfferings;
    }

    private void OnEnable()
    {
        if (rb != null)
        {
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.linearVelocity = Vector2.zero;
            if (animator != null) animator.Play("NPC_Idle");
            if (interactionAnimator != null) interactionAnimator.Play("Open");
        }
    }

    private void OnDisable()
    {
        if (interactionAnimator != null) interactionAnimator.Play("Close");
        if (rb != null) rb.bodyType = RigidbodyType2D.Dynamic;
        if (animator != null) animator.Play("NPC_Walk");
    }

    private void Update()
    {
        if (Keyboard.current.fKey.wasPressedThisFrame)
        {
            if (GameManager.Instance.DialogueManager.isDialogueActive)
            {
                GameManager.Instance.DialogueManager.NextDialogue();
            }
            else if (GameManager.Instance.DialogueManager.CanStartDialogue())
            {
                CheckForNewConversation();

                if (currentConversation != null)
                {
                    if (currentConversation.requiredQuestSO != null &&
                        currentConversation.soQuestRequirementState == QuestState.Completed)
                    {
                        QuestManager.Instance.TryHandInQuest(currentConversation.requiredQuestSO, transform.position);
                    }

                    currentConversation.ExecuteQuestTriggers();
                    GameManager.Instance.DialogueManager.StartDialogue(currentConversation);
                }
            }
        }
    }

    private void CheckForNewConversation()
    {
        currentConversation = null;
        Conversations.Sort((a, b) => b.priority.CompareTo(a.priority));
        foreach (var convo in Conversations)
        {
            if (convo != null && convo.isConditionMet())
            {
                currentConversation = convo;
                break;
            }
        }
    }

    private void OnQuestAccepted_RemoveOfferings(QuestSO acceptedQuest)
    {
        if (Conversations == null) return;

        Conversations.RemoveAll(convo => convo != null && convo.questSOToTrigger == acceptedQuest);
    }

}