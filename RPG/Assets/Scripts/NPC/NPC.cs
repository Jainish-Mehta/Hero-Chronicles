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

    private void Start()
    {
        // Never allow Talker to be the persistent resting state when the player is away.
        if (currentState == NPCState.Talker)
            currentState = NPCState.Idle;

        defaultState = currentState;
        if (npcTalk != null) npcTalk.SetPlayerInRange(false);
        SwitchState(currentState);
    }

    public void SwitchState(NPCState newState)
    {
        currentState = newState;

        if (npcMovement != null) npcMovement.enabled = newState == NPCState.Mover;
        if (npcWanderer != null) npcWanderer.enabled = newState == NPCState.Wanderer;
        if (npcTalk != null) npcTalk.enabled = newState == NPCState.Talker;

        if (animator == null || !gameObject.activeInHierarchy) return;

        if (newState == NPCState.Idle || newState == NPCState.Talker)
        {
            animator.Play("NPC_Idle");
        }
        else
        {
            StartCoroutine(Walk());
        }
    }

    private IEnumerator Walk()
    {
        yield return new WaitForSeconds(1f);
        if (animator != null && gameObject.activeInHierarchy &&
            currentState != NPCState.Idle && currentState != NPCState.Talker)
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
