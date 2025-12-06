using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class NPC_Wanderer : MonoBehaviour
{
    [Header("Wandering Area")]
    public float wanderHeight = 5f;
    public float wanderWidth = 5f;
    public float speed = 2f;
    public float waitTime = 1f;

    private bool isPaused;

    public Vector2 startPosition;
    public Vector2 target;

    private Rigidbody2D rb;
    private Animator animator;

    // --- Stuck check variables ---
    public float stuckThreshold = 2f;     // seconds before considered stuck
    public float minMoveDistance = 0.05f; // tolerance for movement
    private float stuckTimer = 0f;
    private Vector2 lastPosition;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponentInChildren<Animator>();
    }

    private void OnEnable()
    {
        StartCoroutine(PauseAndPickNewTarget());
        lastPosition = transform.position; // initialize
    }

    private void Update()
    {
        if (isPaused)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }
        if (Vector2.Distance(transform.position, target) < 0.1f)
        {
            StartCoroutine(PauseAndPickNewTarget());
            return;
        }
        Move();
        CheckIfStuck(); // <-- added stuck check
    }

    private void Move()
    {
        Vector2 direction = target - (Vector2)transform.position;
        if (direction.x < 0 && transform.localScale.x > 0 || direction.x > 0 && transform.localScale.x < 0)
        {
            transform.localScale = new Vector3(transform.localScale.x * -1, transform.localScale.y, transform.localScale.z);
        }
        rb.linearVelocity = direction.normalized * speed;
    }

    private void CheckIfStuck()
    {
        float distanceMoved = Vector2.Distance(transform.position, lastPosition);

        if (distanceMoved < minMoveDistance)
        {
            stuckTimer += Time.deltaTime;
            if (stuckTimer >= stuckThreshold)
            {
                // NPC is stuck → pick new target
                StartCoroutine(PauseAndPickNewTarget());
                stuckTimer = 0f;
            }
        }
        else
        {
            stuckTimer = 0f; // reset if moving
        }

        lastPosition = transform.position;
    }

    IEnumerator PauseAndPickNewTarget()
    {
        isPaused = true;
        animator.SetBool("isWalking", false);
        rb.linearVelocity = Vector2.zero;
        yield return new WaitForSeconds(waitTime);
        target = GetRandomTarget();
        isPaused = false;
        animator.SetBool("isWalking", true);
    }

    public void OnCollision2D(Collision2D collision)
    {
        StartCoroutine(PauseAndPickNewTarget());
    }

    private Vector2 GetRandomTarget()
    {
        float halfwidth = wanderWidth / 2f;
        float halfheight = wanderHeight / 2f;
        int edge = Random.Range(0, 4);
        return edge switch
        {
            0 => new Vector2(startPosition.x - halfwidth, Random.Range(startPosition.y - halfheight, startPosition.y + halfheight)), // Left
            1 => new Vector2(startPosition.x + halfwidth, Random.Range(startPosition.y - halfheight, startPosition.y + halfheight)), // Right
            2 => new Vector2(Random.Range(startPosition.x - halfwidth, startPosition.x + halfwidth), startPosition.y + halfheight), // Top
            3 => new Vector2(Random.Range(startPosition.x - halfwidth, startPosition.x + halfwidth), startPosition.y - halfheight), // Bottom
            _ => startPosition,
        };
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.blue;
        Gizmos.DrawWireCube(startPosition, new Vector3(wanderWidth, wanderHeight, 0));
    }
}
