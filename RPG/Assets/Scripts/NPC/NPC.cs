using UnityEngine;
using System.Collections;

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


    void Start()
    {
        defaultState = currentState;
        SwitchState(currentState);
    }

    public void SwitchState(NPCState newState)
    {
        currentState = newState;

        npcMovement.enabled = newState == NPCState.Mover;
        npcWanderer.enabled = newState == NPCState.Wanderer;
        npcTalk.enabled = newState == NPCState.Talker;

        if (newState == NPCState.Idle || newState == NPCState.Talker)
        {
            animator.Play("NPC_Idle", 0, 0f); // force Idle from start
        }
        else
        {
            animator.Play("NPC_Walk", 0, 0f); // force Walk from start
        }
    }


    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            SwitchState(NPCState.Talker);
            npcMovement.isPaused = true;
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            SwitchState(defaultState);
            npcMovement.isPaused = false;
        }
    }
}
