using UnityEngine;
using System.Collections.Generic;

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

    private void OnEnable()
    {
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.bodyType = RigidbodyType2D.Kinematic;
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
        if (Input.GetButtonDown("Interact"))
        {
            if (GameManager.Instance.DialogueManager.isDialogueActive)
            {
                GameManager.Instance.DialogueManager.NextDialogue();
            }
            else
            {
                if (GameManager.Instance.DialogueManager.CanStartDialogue())
                {
                    CheckForNewConversation();

                    if (currentConversation != null)
                    {
                        GameManager.Instance.DialogueManager.StartDialogue(currentConversation);
                    }
                    else
                    {
                        Debug.LogWarning("No valid conversation found for this NPC!");
                    }
                }
                else
                {
                    Debug.LogWarning("DialogueManager.Instance.CanStartDialogue False");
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
}
