using UnityEngine;

public class NPC_Talk : MonoBehaviour
{
    private Rigidbody2D rb;
    private Animator animator;
    public Animator interactionAnimator;
    public DialogueSO dialogueSO;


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
            animator.Play("NPC_Idle");
            interactionAnimator.Play("Open");
        }
    }

    private void OnDisable()
    {
        if (interactionAnimator != null)
        {
            interactionAnimator.Play("Close");
            rb.bodyType = RigidbodyType2D.Dynamic;
            animator.Play("NPC_Walk");
        }
    }

    private void Update()
    {
        if (Input.GetButtonDown("Interact"))
        {
            if(DialogueManager.Instance.isDialogueActive)
            {
                DialogueManager.Instance.NextDialogue();
            }
            else
            {
                DialogueManager.Instance.StartDialogue(dialogueSO);
            }
        }
    }
}
