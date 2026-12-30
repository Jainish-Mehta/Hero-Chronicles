using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class NPC_Wanderer : MonoBehaviour
{
    [Header("Wandering Area")]
    public float wanderHeight = 5f;
    public float wanderWidth = 5f;
    public float speed = 2f;
    public float waitTime = 1.6f;

    private bool isPaused;

    public Vector2 startPosition;
    public Vector2 target;

    private Rigidbody2D rb;
    private Animator animator;

    public float stuckThreshold = 1.8f;
    public float minMoveDistance = 0.05f;
    private float stuckTimer;
    private float sampleTimer;
    private Vector2 lastSamplePosition;
    private Vector2 prevFramePos;
    private float stationaryAnimTimer;

    private Coroutine pauseRoutine;
    private string currentAnim = string.Empty;

    private readonly List<Vector2> activePath = new List<Vector2>(24);
    private int pathIndex;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponentInChildren<Animator>();
        if (rb != null) rb.freezeRotation = true;

        if (startPosition == Vector2.zero && ((Vector2)transform.position).sqrMagnitude > 4f)
            startPosition = transform.position;
    }

    private void OnEnable()
    {
        currentAnim = string.Empty;
        stuckTimer = 0f;
        sampleTimer = 0f;
        stationaryAnimTimer = 0f;
        activePath.Clear();
        pathIndex = 0;
        lastSamplePosition = transform.position;
        prevFramePos = transform.position;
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
        activePath.Clear();
        if (rb != null) rb.linearVelocity = Vector2.zero;
        PlayAnim("NPC_Idle");
    }

    private void Update()
    {
        if (rb == null) return;

        Vector2 currentPos = transform.position;
        float dt = Mathf.Max(0.0001f, Time.deltaTime);
        float actualSpeed = Vector2.Distance(currentPos, prevFramePos) / dt;
        prevFramePos = currentPos;

        if (isPaused || PauseManager.IsPaused)
        {
            rb.linearVelocity = Vector2.zero;
            stationaryAnimTimer = 0f;
            PlayAnim("NPC_Idle");
            return;
        }

        if (Vector2.Distance(currentPos, target) < 0.25f)
        {
            BeginPauseAndPickTarget();
            return;
        }

        Move(actualSpeed, dt);
        CheckIfStuck();
    }

    private void Move(float actualSpeed, float dt)
    {
        Vector2 currentPos = transform.position;

        while (pathIndex < activePath.Count &&
               Vector2.Distance(currentPos, activePath[pathIndex]) <= 0.34f)
        {
            pathIndex++;
        }

        Vector2 steerGoal = pathIndex < activePath.Count ? activePath[pathIndex] : target;
        Vector2 direction = steerGoal - currentPos;

        if ((direction.x < -0.05f && transform.localScale.x > 0f) ||
            (direction.x > 0.05f && transform.localScale.x < 0f))
        {
            transform.localScale = new Vector3(-transform.localScale.x, transform.localScale.y, transform.localScale.z);
        }

        Vector2 moveDir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.zero;
        Grid2DPathfinder pfW = Grid2DPathfinder.Instance;
        if (pfW != null && moveDir.sqrMagnitude > 0.0001f)
            moveDir = pfW.ApplyCornerSlideFeelers(currentPos, moveDir, Grid2DPathfinder.IsTransformElevated(transform), 0.60f, 0.20f);
        rb.linearVelocity = moveDir * speed;

        if (direction.sqrMagnitude > 0.0004f && actualSpeed > 0.14f)
        {
            stationaryAnimTimer = 0f;
            PlayAnim("NPC_Walk");
        }
        else
        {
            stationaryAnimTimer += dt;
            if (stationaryAnimTimer >= 0.12f)
                PlayAnim("NPC_Idle");
        }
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
        activePath.Clear();
        pathIndex = 0;
        if (rb != null) rb.linearVelocity = Vector2.zero;
        PlayAnim("NPC_Idle");

        yield return new WaitForSeconds(Mathf.Max(0.3f, waitTime));

        if (!enabled)
        {
            pauseRoutine = null;
            yield break;
        }

        target = GetWalkableRandomTarget();
        Grid2DPathfinder pf = Grid2DPathfinder.Instance;
        if (pf != null)
        {
            bool isElevated = Grid2DPathfinder.IsTransformElevated(transform);
            pf.TryFindPath(transform.position, target, isElevated, activePath);
        }

        lastSamplePosition = transform.position;
        prevFramePos = transform.position;
        stuckTimer = 0f;
        sampleTimer = 0f;
        stationaryAnimTimer = 0f;
        isPaused = false;
        pauseRoutine = null;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (!enabled || isPaused) return;
        if (collision != null && collision.collider != null && collision.collider.CompareTag("Player")) return;
        BeginPauseAndPickTarget();
    }

    private void PlayAnim(string animName)
    {
        if (animator == null || !animator.isActiveAndEnabled || !gameObject.activeInHierarchy) return;
        if (currentAnim == animName) return;
        currentAnim = animName;
        animator.Play(animName);
    }

    private Vector2 GetWalkableRandomTarget()
    {
        Grid2DPathfinder pf = Grid2DPathfinder.Instance;
        bool isElevated = Grid2DPathfinder.IsTransformElevated(transform);
        float halfW = wanderWidth * 0.5f;
        float halfH = wanderHeight * 0.5f;

        for (int attempt = 0; attempt < 10; attempt++)
        {
            Vector2 candidate = new Vector2(
                startPosition.x + Random.Range(-halfW, halfW),
                startPosition.y + Random.Range(-halfH, halfH));

            if (Vector2.Distance(candidate, transform.position) < 0.75f && attempt < 7)
                continue;

            if (pf == null || pf.IsWalkableWorld(candidate, isElevated))
                return candidate;
        }

        if (pf != null && pf.TryFindNearestWalkablePoint(startPosition, isElevated, 5, out Vector2 safe))
            return safe;

        return startPosition;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.blue;
        Gizmos.DrawWireCube(startPosition, new Vector3(wanderWidth, wanderHeight, 0f));
    }
}