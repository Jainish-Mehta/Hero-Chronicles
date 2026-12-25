using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class NPC_Talk : MonoBehaviour
{
    private Rigidbody2D rb;
    private Animator animator;
    public Animator interactionAnimator;

    [Header("Dialogue Setup")]
    public List<DialogueSO> Conversations = new List<DialogueSO>();
    public DialogueSO currentConversation;

    private bool playerInRange;

    public void SetPlayerInRange(bool inRange)
    {
        playerInRange = inRange;
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponentInChildren<Animator>();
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
        }

        if (animator != null && animator.isActiveAndEnabled && animator.gameObject.activeInHierarchy)
            animator.Play("NPC_Idle");

        if (interactionAnimator != null && interactionAnimator.isActiveAndEnabled && interactionAnimator.gameObject.activeInHierarchy)
            interactionAnimator.Play("Open");
    }

    private void OnDisable()
    {
        if (interactionAnimator != null && interactionAnimator.isActiveAndEnabled && interactionAnimator.gameObject.activeInHierarchy)
            interactionAnimator.Play("Close");
    }

    private void Update()
    {
        if (!playerInRange) return;

        var dialogueManager = GameManager.Instance != null ? GameManager.Instance.DialogueManager : null;
        if (dialogueManager == null) return;

        // Ignore NPC interaction input while another modal UI (QuestCanvas, Menu, Shop, etc.) has the game paused
        if (!dialogueManager.isDialogueActive && PauseManager.IsPaused) return;

#if UNITY_EDITOR || UNITY_STANDALONE
        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            TryTalk();

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            if (dialogueManager.isDialogueActive)
            {
                if (!dialogueManager.AreChoicesVisible)
                    dialogueManager.NextDialogue();
            }
            else if (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject())
            {
                CheckTap(Mouse.current.position.ReadValue());
            }
        }
#endif

#if UNITY_ANDROID || UNITY_IOS
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
        {
            Vector2 touchPos = Touchscreen.current.primaryTouch.position.ReadValue();
            int touchId = Touchscreen.current.primaryTouch.touchId.ReadValue();

            if (dialogueManager.isDialogueActive)
            {
                if (!dialogueManager.AreChoicesVisible)
                    dialogueManager.NextDialogue();
            }
            else if (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject(touchId))
            {
                CheckTap(touchPos);
            }
        }
#endif
    }

    private void CheckTap(Vector2 screenPos)
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        Vector2 worldPos = cam.ScreenToWorldPoint(screenPos);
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
        if (!playerInRange) return;

        var dialogueManager = GameManager.Instance != null ? GameManager.Instance.DialogueManager : null;
        if (dialogueManager == null) return;

        if (!dialogueManager.isDialogueActive && PauseManager.IsPaused) return;

        if (dialogueManager.isDialogueActive)
        {
            if (!dialogueManager.AreChoicesVisible)
                dialogueManager.NextDialogue();
            return;
        }

        if (!dialogueManager.CanStartDialogue()) return;

        CheckForNewConversation();
        if (currentConversation == null) return;

        dialogueManager.StartDialogue(currentConversation);
    }

    private void CheckForNewConversation()
    {
        currentConversation = null;
        if (Conversations == null || Conversations.Count == 0) return;

        Conversations.Sort((a, b) =>
        {
            int pa = a != null ? a.priority : int.MinValue;
            int pb = b != null ? b.priority : int.MinValue;
            return pb.CompareTo(pa);
        });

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
        if (Conversations == null || acceptedQuest == null) return;
        Conversations.RemoveAll(convo => convo != null && convo.questSOToTrigger == acceptedQuest);
    }
}