using System.Collections;
using UnityEngine;

public class NPC_Movement : MonoBehaviour
{
    public Vector2[] patrolPoints;
    public Vector2 target;

    public float speed = 2f;
    public float pauseDuration = 1f;
    public float facingDirection = 1;
    private int currentPointIndex = 0;

    public bool isPaused =false;

    private Rigidbody2D rb;
    private Animator animator;

    private void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponentInChildren<Animator>();
        StartCoroutine(SetPatrolIndex());
    }

    void Update()
    {
        if(isPaused)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }
        Vector2 direction = (Vector3)target - transform.position;
        if(direction.x < 0 && transform.localScale.x > 0 || direction.x > 0 && transform.localScale.x < 0)
        {
            transform.localScale = new Vector3(transform.localScale.x * -1, transform.localScale.y, transform.localScale.z);
        }
        rb.linearVelocity = direction.normalized * speed;

        if(Vector2.Distance(transform.position, target) < 0.1f)
        {
            StartCoroutine(SetPatrolIndex());
        }
    }

    IEnumerator SetPatrolIndex()
    {
        isPaused = true;
        animator.Play("NPC_Idle");
        yield return new WaitForSeconds(pauseDuration);
        currentPointIndex = (currentPointIndex + 1)%patrolPoints.Length;
        target = patrolPoints[currentPointIndex];
        if (!enabled)
            yield break;
        isPaused = false;
        animator.Play("NPC_Walk");
    }

}
