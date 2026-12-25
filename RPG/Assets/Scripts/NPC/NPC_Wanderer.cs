using System.Collections;
using UnityEngine;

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

    public float stuckThreshold = 2f;
    public float minMoveDistance = 0.05f;
    private float stuckTimer;
    private float sampleTimer;
    private Vector2 lastSamplePosition;

    private Coroutine pauseRoutine;
    private string currentAnim = string.Empty;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponentInChildren<Animator>();
        if (rb != null) rb.freezeRotation = true;
    }

    private void OnEnable()
    {
        currentAnim = string.Empty;
        stuckTimer = 0f;
        sampleTimer = 0f;
        lastSamplePosition = transform.position;
        BeginPauseAndPickTarget();
    }

    private void OnDisable()
    {
        if (pauseRoutine != null)
        {
            StopCoroutine(pauseRoutine);
            pauseRoutine = null;
        }
        isPaused = false;
        if (rb != null) rb.linearVelocity = Vector2.zero;
    }

    private void Update()
    {
        if (rb == null) return;

        if (isPaused)
        {
            rb.linearVelocity = Vector2.zero;
            PlayAnim("NPC_Idle");
            return;
        }

        if (Vector2.Distance(transform.position, target) < 0.15f)
        {
            BeginPauseAndPickTarget();
            return;
        }

        Move();
        CheckIfStuck();
    }

    private void Move()
    {
        Vector2 direction = target - (Vector2)transform.position;
        if ((direction.x < -0.05f && transform.localScale.x > 0f) ||
            (direction.x > 0.05f && transform.localScale.x < 0f))
        {
            transform.localScale = new Vector3(-transform.localScale.x, transform.localScale.y, transform.localScale.z);
        }

        rb.linearVelocity = direction.normalized * speed;
        PlayAnim("NPC_Walk");
    }

    private void CheckIfStuck()
    {
        sampleTimer += Time.deltaTime;
        if (sampleTimer < 0.25f) return;

        float distanceMoved = Vector2.Distance(transform.position, lastSamplePosition);
        if (distanceMoved < minMoveDistance)
        {
            stuckTimer += sampleTimer;
            if (stuckTimer >= stuckThreshold)
            {
                stuckTimer = 0f;
                BeginPauseAndPickTarget();
            }
        }
        else
        {
            stuckTimer = 0f;
        }

        lastSamplePosition = transform.position;
        sampleTimer = 0f;
    }

    private void BeginPauseAndPickTarget()
    {
        if (!isActiveAndEnabled) return;
        if (pauseRoutine != null) StopCoroutine(pauseRoutine);
        pauseRoutine = StartCoroutine(PauseAndPickNewTarget());
    }

    private IEnumerator PauseAndPickNewTarget()
    {
        isPaused = true;
        if (rb != null) rb.linearVelocity = Vector2.zero;
        PlayAnim("NPC_Idle");

        yield return new WaitForSeconds(waitTime);

        if (!enabled)
        {
            pauseRoutine = null;
            yield break;
        }

        target = GetRandomTarget();
        lastSamplePosition = transform.position;
        stuckTimer = 0f;
        sampleTimer = 0f;
        isPaused = false;
        PlayAnim("NPC_Walk");
        pauseRoutine = null;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (!enabled || isPaused) return;
        BeginPauseAndPickTarget();
    }

    private void PlayAnim(string animName)
    {
        if (animator == null || !animator.isActiveAndEnabled || !gameObject.activeInHierarchy) return;
        if (currentAnim == animName) return;
        currentAnim = animName;
        animator.Play(animName);
    }

    private Vector2 GetRandomTarget()
    {
        float halfWidth = wanderWidth / 2f;
        float halfHeight = wanderHeight / 2f;
        int edge = Random.Range(0, 4);
        return edge switch
        {
            0 => new Vector2(startPosition.x - halfWidth, Random.Range(startPosition.y - halfHeight, startPosition.y + halfHeight)),
            1 => new Vector2(startPosition.x + halfWidth, Random.Range(startPosition.y - halfHeight, startPosition.y + halfHeight)),
            2 => new Vector2(Random.Range(startPosition.x - halfWidth, startPosition.x + halfWidth), startPosition.y + halfHeight),
            3 => new Vector2(Random.Range(startPosition.x - halfWidth, startPosition.x + halfWidth), startPosition.y - halfHeight),
            _ => startPosition,
        };
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.blue;
        Gizmos.DrawWireCube(startPosition, new Vector3(wanderWidth, wanderHeight, 0f));
    }
}
