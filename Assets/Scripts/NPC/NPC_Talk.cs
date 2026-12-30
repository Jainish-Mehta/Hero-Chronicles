using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class NPC_Talk : MonoBehaviour
{
    private static NPC_Talk activeTalkingNpc;

    private Rigidbody2D rb;
    private Animator animator;
    public Animator interactionAnimator;

    [Header("Dialogue Setup")]
    public List<DialogueSO> Conversations = new List<DialogueSO>();
    public DialogueSO currentConversation;

    private bool playerInRange;
    private NPC_NameTag nameTag;
    private NPC npcOwnerRef;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        activeTalkingNpc = null;
    }

    public bool HasEligibleConversation()
    {
        if (npcOwnerRef == null) npcOwnerRef = GetComponent<NPC>();
        if (npcOwnerRef != null && npcOwnerRef.IsEscorting) return false;
        if (Conversations == null || Conversations.Count == 0) return false;
        for (int i = 0; i < Conversations.Count; i++)
        {
            DialogueSO convo = Conversations[i];
            if (convo != null && convo.isConditionMet())
                return true;
        }
        return false;
    }

    public void SetPlayerInRange(bool inRange)
    {
        playerInRange = inRange;
        if (inRange)
        {
            InteractPromptUI.RegisterTarget(
                this,
                InteractPromptUI.PromptKind.Talk,
                GetPromptLabel,
                TryTalk,
                HasEligibleConversation);
        }
        else
        {
            InteractPromptUI.UnregisterTarget(this);
            if (activeTalkingNpc == this) activeTalkingNpc = null;
        }
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponentInChildren<Animator>();
        nameTag = GetComponent<NPC_NameTag>();
        npcOwnerRef = GetComponent<NPC>();
        HideLegacySpeechBubble();
        QuestEvents.OnQuestAccepted += OnQuestAccepted_RemoveOfferings;
    }

    private void OnDestroy()
    {
        QuestEvents.OnQuestAccepted -= OnQuestAccepted_RemoveOfferings;
        InteractPromptUI.UnregisterTarget(this);
        if (activeTalkingNpc == this) activeTalkingNpc = null;
    }

    private void OnEnable()
    {
        HideLegacySpeechBubble();

        if (rb != null)
        {
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.linearVelocity = Vector2.zero;
        }

        if (animator != null && animator.isActiveAndEnabled && animator.gameObject.activeInHierarchy)
            animator.Play("NPC_Idle");

        if (playerInRange)
        {
            InteractPromptUI.RegisterTarget(
                this,
                InteractPromptUI.PromptKind.Talk,
                GetPromptLabel,
                TryTalk,
                HasEligibleConversation);
        }
    }

    private void OnDisable()
    {
        if (!playerInRange)
            InteractPromptUI.UnregisterTarget(this);
    }

    private void HideLegacySpeechBubble()
    {
        if (interactionAnimator != null && interactionAnimator.gameObject != gameObject)
            interactionAnimator.gameObject.SetActive(false);
    }

    private string GetPromptLabel()
    {
        if (nameTag == null) nameTag = GetComponent<NPC_NameTag>();
        string who = nameTag != null ? nameTag.ResolveDisplayName() : gameObject.name;
        return $"TALK  -  {who.ToUpperInvariant()}";
    }

    public void PruneOfferingsForSavedQuests()
    {
        QuestManager qm = QuestManager.Instance;
        if (qm == null || Conversations == null) return;

        Conversations.RemoveAll(convo =>
            convo != null &&
            convo.questSOToTrigger != null &&
            (qm.IsQuestAccepted(convo.questSOToTrigger) || qm.IsQuestHandedIn(convo.questSOToTrigger)));
    }

    private void Update()
    {
        if (!playerInRange) return;

        var dialogueManager = GameManager.Instance != null ? GameManager.Instance.DialogueManager : null;
        if (dialogueManager == null) return;

        if (!dialogueManager.isDialogueActive && PauseManager.IsPaused) return;

        if (dialogueManager.isDialogueActive && activeTalkingNpc != null && activeTalkingNpc != this)
            return;

#if UNITY_EDITOR || UNITY_STANDALONE
        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
        {
            if (dialogueManager.isDialogueActive || (InteractPromptUI.IsCurrentTarget(this) && HasEligibleConversation()))
                TryTalk();
        }

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            if (dialogueManager.isDialogueActive)
            {
                if (!dialogueManager.AreChoicesVisible)
                    dialogueManager.NextDialogue();
            }
            else if (HasEligibleConversation() && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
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
            else if (HasEligibleConversation() && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject(touchId)))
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

        activeTalkingNpc = this;
        dialogueManager.StartDialogue(currentConversation);
    }

    private void CheckForNewConversation()
    {
        currentConversation = null;
        if (Conversations == null || Conversations.Count == 0) return;

        // Determine if an active FIFO quest currently owns this NPC's primary actor
        QuestSO fifoOwner = null;
        QuestManager qm = QuestManager.Instance;
        if (qm != null)
        {
            ActorSO primaryActor = ResolvePrimaryNpcActor();
            if (primaryActor != null)
                fifoOwner = qm.GetFifoOwnerQuestForActor(primaryActor);
        }

        DialogueSO best = null;
        int bestScore = int.MinValue;

        for (int i = 0; i < Conversations.Count; i++)
        {
            DialogueSO convo = Conversations[i];
            if (convo == null || !convo.isConditionMet()) continue;

            int score = convo.priority;

            // Boost dialogue belonging to the earliest FIFO quest that owns this NPC
            if (fifoOwner != null &&
                (convo.requiredQuestSO == fifoOwner || convo.questSOToTrigger == fifoOwner ||
                 (fifoOwner.parentQuest != null && (convo.requiredQuestSO == fifoOwner.parentQuest || convo.questSOToTrigger == fifoOwner.parentQuest))))
            {
                score += 1000;
            }

            // Slightly deprioritize offers for level-locked quests if an unlocked quest is also ready
            if (qm != null && convo.questSOToTrigger != null && qm.IsQuestLocked(convo.questSOToTrigger, out _))
            {
                score -= 50;
            }

            if (score > bestScore)
            {
                bestScore = score;
                best = convo;
            }
        }

        currentConversation = best;
    }

    private ActorSO ResolvePrimaryNpcActor()
    {
        if (Conversations == null) return null;
        for (int i = 0; i < Conversations.Count; i++)
        {
            DialogueSO c = Conversations[i];
            if (c == null || c.dialogueLines == null) continue;
            for (int j = 0; j < c.dialogueLines.Length; j++)
            {
                ActorSO a = c.dialogueLines[j] != null ? c.dialogueLines[j].actor : null;
                if (a == null || string.IsNullOrWhiteSpace(a.actorName)) continue;
                string an = a.actorName.Trim();
                if (!an.Equals("Warrior", System.StringComparison.OrdinalIgnoreCase) &&
                    !an.Equals("Player", System.StringComparison.OrdinalIgnoreCase) &&
                    an != "???")
                {
                    return a;
                }
            }
        }
        return null;
    }

    private void OnQuestAccepted_RemoveOfferings(QuestSO acceptedQuest)
    {
        if (Conversations == null || acceptedQuest == null) return;
        Conversations.RemoveAll(convo => convo != null && convo.questSOToTrigger == acceptedQuest);
    }
}