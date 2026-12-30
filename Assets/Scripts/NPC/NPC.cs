using UnityEngine;

public class NPC : MonoBehaviour
{
    public enum NPCState
    {
        Default = 0,
        Idle = 1,
        Mover = 2,
        Wanderer = 3,
        Talker = 4,
        Escorting = 5
    }

    public NPCState currentState = NPCState.Mover;
    private NPCState defaultState;

    public NPC_Movement npcMovement;
    public NPC_Talk npcTalk;
    public NPC_Wanderer npcWanderer;
    public EscortCompanion escortCompanion;
    public Animator animator;

    private Rigidbody2D rb;

    public bool IsEscorting => currentState == NPCState.Escorting;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (npcMovement == null) npcMovement = GetComponent<NPC_Movement>();
        if (npcTalk == null) npcTalk = GetComponent<NPC_Talk>();
        if (npcWanderer == null) npcWanderer = GetComponent<NPC_Wanderer>();
        if (escortCompanion == null) escortCompanion = GetComponent<EscortCompanion>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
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
        if (currentState == NPCState.Talker)
            currentState = NPCState.Idle;

        defaultState = currentState;
        if (npcTalk != null) npcTalk.SetPlayerInRange(false);
        NewElevationEntry.IgnoreGroundBoundariesFor(gameObject);
        SetPlayerSolidCollisionIgnored(currentState == NPCState.Escorting);
        SwitchState(currentState);
    }

    private void HandlePauseStateChanged(bool isPaused)
    {
        if (isPaused)
        {
            FreezeBody();
            if (npcMovement != null) npcMovement.enabled = false;
            if (npcWanderer != null) npcWanderer.enabled = false;
            if (escortCompanion != null) escortCompanion.SetPaused(true);
            PlayIdleSafe();
        }
        else
        {
            if (escortCompanion != null) escortCompanion.SetPaused(false);
            SwitchState(currentState);
        }
    }

    public void BeginEscort()
    {
        if (escortCompanion == null) escortCompanion = GetComponent<EscortCompanion>();
        SwitchState(NPCState.Escorting);
    }

    public void EndEscort(NPCState postState = NPCState.Idle)
    {
        defaultState = postState;
        SwitchState(postState);
    }

    public void SwitchState(NPCState newState)
    {
        currentState = newState;

        bool isConversationRunning = PauseManager.IsPaused ||
            (GameManager.Instance != null &&
             GameManager.Instance.DialogueManager != null &&
             GameManager.Instance.DialogueManager.isDialogueActive);

        if (npcMovement != null) npcMovement.enabled = !isConversationRunning && newState == NPCState.Mover;
        if (npcWanderer != null) npcWanderer.enabled = !isConversationRunning && newState == NPCState.Wanderer;
        if (escortCompanion != null) escortCompanion.enabled = newState == NPCState.Escorting;
        if (npcTalk != null) npcTalk.enabled = newState == NPCState.Talker || newState == NPCState.Escorting;

        bool shouldBeKinematic = isConversationRunning ||
                                 newState == NPCState.Idle ||
                                 newState == NPCState.Talker ||
                                 newState == NPCState.Default;

        // Solid collision with Player for all normal NPCs; ignore only while actively Escorting so bridges never deadlock
        SetPlayerSolidCollisionIgnored(newState == NPCState.Escorting);

        if (rb != null)
        {
            if (shouldBeKinematic)
            {
                FreezeBody();
            }
            else
            {
                rb.bodyType = RigidbodyType2D.Dynamic;
                rb.mass = Mathf.Max(rb.mass, 500f);
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;
                rb.linearVelocity = Vector2.zero;
            }
        }

        if (shouldBeKinematic)
            PlayIdleSafe();
    }

    private void PlayIdleSafe()
    {
        if (animator != null && animator.isActiveAndEnabled && gameObject.activeInHierarchy)
            animator.Play("NPC_Idle");
    }

    private void FreezeBody()
    {
        if (rb == null) return;
        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;
        rb.bodyType = RigidbodyType2D.Kinematic;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        if (npcTalk != null) npcTalk.SetPlayerInRange(true);

        if (currentState == NPCState.Escorting)
            return;

        // Only pause into Talker state if this NPC actually has an eligible dialogue right now
        if (npcTalk == null || !npcTalk.HasEligibleConversation())
            return;

        SwitchState(NPCState.Talker);
        if (npcMovement != null) npcMovement.isPaused = true;
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        if (npcTalk != null) npcTalk.SetPlayerInRange(false);

        if (currentState == NPCState.Escorting)
            return;

        if (currentState == NPCState.Talker)
            SwitchState(defaultState);

        if (npcMovement != null) npcMovement.isPaused = false;
    }

    private void SetPlayerSolidCollisionIgnored(bool ignore)
    {
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj == null) return;

        Collider2D[] npcCols = GetComponentsInChildren<Collider2D>(true);
        Collider2D[] playerCols = playerObj.GetComponentsInChildren<Collider2D>(true);
        for (int i = 0; i < npcCols.Length; i++)
        {
            if (npcCols[i] == null || npcCols[i].isTrigger) continue;
            for (int j = 0; j < playerCols.Length; j++)
            {
                if (playerCols[j] == null || playerCols[j].isTrigger) continue;
                Physics2D.IgnoreCollision(npcCols[i], playerCols[j], ignore);
            }
        }
    }
}