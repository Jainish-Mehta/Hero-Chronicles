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
        var dialogueManager = GameManager.Instance.DialogueManager;

#if UNITY_EDITOR || UNITY_STANDALONE
    if (Keyboard.current.fKey.wasPressedThisFrame)
        TryTalk();

    if (Mouse.current.leftButton.wasPressedThisFrame)
    {
        // If dialogue is active, advance it
        if (dialogueManager.isDialogueActive)
            dialogueManager.NextDialogue();
        else
            CheckTap(Mouse.current.position.ReadValue());
    }
#endif

#if UNITY_ANDROID || UNITY_IOS
    if (Touchscreen.current != null &&
        Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
    {
        Vector2 touchPos = Touchscreen.current.primaryTouch.position.ReadValue();
        
        // If dialogue is active, advance it
        if (dialogueManager.isDialogueActive)
            dialogueManager.NextDialogue();
        else
            CheckTap(touchPos);
    }
#endif
    }



    private void CheckTap(Vector2 screenPos)
    {
        Vector2 worldPos = Camera.main.ScreenToWorldPoint(screenPos);
        Collider2D[] hits = Physics2D.OverlapPointAll(worldPos);

        foreach (var hit in hits)
        {
            if (hit.gameObject == gameObject)
            {
                TryTalk();
                break;
            }
        }
    }

    public void TryTalk()
    {
        var dialogueManager = GameManager.Instance.DialogueManager;

        if (dialogueManager.isDialogueActive)
        {
            dialogueManager.NextDialogue();
            return;
        }

        if (!dialogueManager.CanStartDialogue())
            return;

        CheckForNewConversation();

        if (currentConversation == null)
            return;

        if (currentConversation.requiredQuestSO != null &&
            currentConversation.soQuestRequirementState == QuestState.Completed)
        {
            QuestManager.Instance.TryHandInQuest(
                currentConversation.requiredQuestSO,
                transform.position
            );
        }

        currentConversation.ExecuteQuestTriggers();
        dialogueManager.StartDialogue(currentConversation);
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
