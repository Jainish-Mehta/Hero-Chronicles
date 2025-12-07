using UnityEngine;

public class NPC_Talk : MonoBehaviour
{
    private Rigidbody2D rb;
    private Animator animator;
    public Animator interactionAnimator;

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
}
