using System.Collections;
using UnityEngine;

public class NPC : MonoBehaviour
{
    public enum NPCState
    {
        Default,
        Idle,
        Mover,
        Wanderer,
        Talker
    }

    public NPCState currentState = NPCState.Mover;
    private NPCState defaultState;

    public NPC_Movement npcMovement;
    public NPC_Talk npcTalk;
    public NPC_Wanderer npcWanderer;
    public Animator animator;

    private Rigidbody2D rb;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    private void OnEnable()
    {
        PauseManager.OnPauseStateChanged += HandlePauseStateChanged;
    }

    private void OnDisable()
    {
        PauseManager.OnPauseStateChanged -= HandlePauseStateChanged;
    }

    private void Start()
    {
        // Never allow Talker to be the persistent resting state when the player is away.
        if (currentState == NPCState.Talker)
            currentState = NPCState.Idle;

        defaultState = currentState;
        if (npcTalk != null) npcTalk.SetPlayerInRange(false);
        SwitchState(currentState);
    }

    private void HandlePauseStateChanged(bool isPaused)
    {
        if (isPaused)
        {
            FreezeBody();
            if (npcMovement != null) npcMovement.enabled = false;
            if (npcWanderer != null) npcWanderer.enabled = false;
            if (animator != null && animator.isActiveAndEnabled && gameObject.activeInHierarchy)
                animator.Play("NPC_Idle");
        }
        else
        {
            SwitchState(currentState);
        }
    }

    public void SwitchState(NPCState newState)
    {
        currentState = newState;

        bool isConversationRunning = PauseManager.IsPaused ||
            (GameManager.Instance?.DialogueManager != null && GameManager.Instance.DialogueManager.isDialogueActive);

        if (npcMovement != null) npcMovement.enabled = !isConversationRunning && newState == NPCState.Mover;
        if (npcWanderer != null) npcWanderer.enabled = !isConversationRunning && newState == NPCState.Wanderer;
        if (npcTalk != null) npcTalk.enabled = newState == NPCState.Talker;

        // Keep Idle, Talker, and any paused NPC Kinematic so they can never be pushed or slide.
        bool shouldBeKinematic = isConversationRunning || newState == NPCState.Idle || newState == NPCState.Talker || newState == NPCState.Default;
        if (rb != null)
        {
            if (shouldBeKinematic)
            {
                FreezeBody();
            }
            else
            {
                rb.bodyType = RigidbodyType2D.Dynamic;
                rb.linearVelocity = Vector2.zero;
            }
        }

        if (animator == null || !animator.isActiveAndEnabled || !gameObject.activeInHierarchy) return;

        if (shouldBeKinematic)
        {
            animator.Play("NPC_Idle");
        }
        else
        {
            StartCoroutine(Walk());
        }
    }

    private void FreezeBody()
    {
        if (rb == null) return;
        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;
        rb.bodyType = RigidbodyType2D.Kinematic;
    }

    private IEnumerator Walk()
    {
        yield return new WaitForSeconds(1f);
        bool isConversationRunning = PauseManager.IsPaused ||
            (GameManager.Instance?.DialogueManager != null && GameManager.Instance.DialogueManager.isDialogueActive);

        if (!isConversationRunning &&
            animator != null &&
            animator.isActiveAndEnabled &&
            gameObject.activeInHierarchy &&
            currentState != NPCState.Idle &&
            currentState != NPCState.Talker)
        {
            animator.Play("NPC_Walk");
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            if (npcTalk != null) npcTalk.SetPlayerInRange(true);
            SwitchState(NPCState.Talker);
            if (npcMovement != null) npcMovement.isPaused = true;
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            if (npcTalk != null) npcTalk.SetPlayerInRange(false);
            SwitchState(defaultState);
            if (npcMovement != null) npcMovement.isPaused = false;
        }
    }
}
