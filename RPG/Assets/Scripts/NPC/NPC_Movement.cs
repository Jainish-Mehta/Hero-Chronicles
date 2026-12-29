using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class NPC_Movement : MonoBehaviour
{
    public Vector2[] patrolPoints;
    public Vector2 target;

    public float speed = 2f;
    public float pauseDuration = 2.2f;
    public float facingDirection = 1f;
    private int currentPointIndex;

    public bool isPaused;

    [Header("Smart A* Patrol Navigation")]
    public bool usePathfinding = true;
    public float waypointReachDistance = 0.34f;
    public float stuckRecoverySeconds = 1.6f;

    private Rigidbody2D rb;
    private Animator animator;
    private Coroutine patrolRoutine;
    private string currentAnim = string.Empty;

    private readonly List<Vector2> activePath = new List<Vector2>(24);
    private int pathIndex;
    private float repathTimer;
    private Vector2 lastProgressPos;
    private float stuckTimer;

    // Real displacement tracking to guarantee zero stand-walking
    private Vector2 prevFramePos;
    private float stationaryAnimTimer;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponentInChildren<Animator>();
        if (rb != null) rb.freezeRotation = true;
    }

    private void OnEnable()
    {
        currentAnim = string.Empty;
        activePath.Clear();
        pathIndex = 0;
        repathTimer = 0f;
        stuckTimer = 0f;
        stationaryAnimTimer = 0f;
        lastProgressPos = transform.position;
        prevFramePos = transform.position;

        if (patrolPoints == null || patrolPoints.Length == 0)
        {
            isPaused = true;
            PlayAnim("NPC_Idle");
            return;
        }

        currentPointIndex = Mathf.Clamp(currentPointIndex, 0, patrolPoints.Length - 1);
        target = patrolPoints[currentPointIndex];

        if (Vector2.Distance(transform.position, target) < 0.25f)
        {
            BeginPatrolPause();
        }
        else
        {
            isPaused = false;
            RequestPathToTarget();
            PlayAnim("NPC_Idle");
        }
    }

    private void OnDisable()
    {
        if (patrolRoutine != null)
        {
            StopCoroutine(patrolRoutine);
            patrolRoutine = null;
        }
        isPaused = false;
        activePath.Clear();
        if (rb != null) rb.linearVelocity = Vector2.zero;
        PlayAnim("NPC_Idle");
    }

    private void Update()
    {
        if (rb == null || patrolPoints == null || patrolPoints.Length == 0) return;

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

        if (Vector2.Distance(currentPos, target) <= 0.28f)
        {
            BeginPatrolPause();
            return;
        }

        if (Vector2.Distance(currentPos, lastProgressPos) < 0.04f)
        {
            stuckTimer += dt;
            if (stuckTimer >= stuckRecoverySeconds * 0.45f && stuckTimer - dt < stuckRecoverySeconds * 0.45f)
            {
                Grid2DPathfinder pfAlt = usePathfinding ? Grid2DPathfinder.Instance : null;
                if (pfAlt != null)
                {
                    Vector2 ahead = (target - currentPos).normalized;
                    pathIndex = 0;
                    repathTimer = 1.25f;
                    pfAlt.TryFindSmartAlternatePath(currentPos, target, currentPos + ahead * 0.55f, Grid2DPathfinder.IsTransformElevated(transform), activePath);
                }
                else
                {
                    RequestPathToTarget();
                }
            }
            else if (stuckTimer >= stuckRecoverySeconds)
            {
                stuckTimer = 0f;
                BeginPatrolPause();
                return;
            }
        }
        else
        {
            stuckTimer = 0f;
            lastProgressPos = currentPos;
        }

        Vector2 moveDir = ComputeMoveDirection(currentPos);
        if ((moveDir.x < -0.05f && transform.localScale.x > 0f) ||
            (moveDir.x > 0.05f && transform.localScale.x < 0f))
        {
            transform.localScale = new Vector3(-transform.localScale.x, transform.localScale.y, transform.localScale.z);
            facingDirection = transform.localScale.x >= 0f ? 1f : -1f;
        }

        rb.linearVelocity = moveDir * speed;

        // Drive animation strictly from actual movement so NPCs NEVER walk in place
        if (moveDir.sqrMagnitude > 0.01f && actualSpeed > 0.14f)
        {
            stationaryAnimTimer = 0f;
            PlayAnim("NPC_Walk");
        }
        else
        {
            stationaryAnimTimer += dt;
            if (stationaryAnimTimer >= 0.12f || moveDir.sqrMagnitude <= 0.01f)
                PlayAnim("NPC_Idle");
        }
    }

    private Vector2 ComputeMoveDirection(Vector2 currentPos)
    {
        Grid2DPathfinder pf = usePathfinding ? Grid2DPathfinder.Instance : null;
        if (pf == null)
        {
            Vector2 d = target - currentPos;
            return d.sqrMagnitude > 0.0001f ? d.normalized : Vector2.zero;
        }

        bool isElevated = Grid2DPathfinder.IsTransformElevated(transform);

        repathTimer -= Time.deltaTime;
        if (activePath.Count == 0 || pathIndex >= activePath.Count || repathTimer <= 0f)
        {
            RequestPathToTarget();
        }

        while (pathIndex < activePath.Count &&
               Vector2.Distance(currentPos, activePath[pathIndex]) <= waypointReachDistance)
        {
            pathIndex++;
        }

        Vector2 steerTo = pathIndex < activePath.Count ? activePath[pathIndex] : target;
        Vector2 dir = steerTo - currentPos;
        if (dir.sqrMagnitude <= 0.0001f) return Vector2.zero;
        dir.Normalize();

        return pf.ApplyCornerSlideFeelers(currentPos, dir, isElevated, 0.65f, 0.22f);
    }

    private void RequestPathToTarget()
    {
        repathTimer = 1.25f;
        activePath.Clear();
        pathIndex = 0;

        Grid2DPathfinder pf = usePathfinding ? Grid2DPathfinder.Instance : null;
        if (pf == null) return;

        bool isElevated = Grid2DPathfinder.IsTransformElevated(transform);
        pf.TryFindPath(transform.position, target, isElevated, activePath);
    }

    private static Vector2 RotateDir(Vector2 v, float degrees)
    {
        float rad = degrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(rad);
        float sin = Mathf.Sin(rad);
        return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos).normalized;
    }

    private void BeginPatrolPause()
    {
        if (!isActiveAndEnabled) return;
        if (patrolRoutine != null) StopCoroutine(patrolRoutine);
        patrolRoutine = StartCoroutine(SetPatrolIndex());
    }

    private IEnumerator SetPatrolIndex()
    {
        isPaused = true;
        activePath.Clear();
        if (rb != null) rb.linearVelocity = Vector2.zero;
        PlayAnim("NPC_Idle");

        yield return new WaitForSeconds(Mathf.Max(0.25f, pauseDuration));

        if (!enabled || patrolPoints == null || patrolPoints.Length == 0)
        {
            patrolRoutine = null;
            yield break;
        }

        currentPointIndex = (currentPointIndex + 1) % patrolPoints.Length;
        target = patrolPoints[currentPointIndex];
        lastProgressPos = transform.position;
        prevFramePos = transform.position;
        stuckTimer = 0f;
        stationaryAnimTimer = 0f;
        isPaused = false;
        RequestPathToTarget();
        patrolRoutine = null;
    }

    private void PlayAnim(string animName)
    {
        if (animator == null || !animator.isActiveAndEnabled || !gameObject.activeInHierarchy) return;
        if (currentAnim == animName) return;
        currentAnim = animName;
        animator.Play(animName);
    }

    private void OnDrawGizmosSelected()
    {
        if (patrolPoints == null || patrolPoints.Length < 2) return;
        Gizmos.color = new Color(0.25f, 0.90f, 0.55f, 0.85f);
        for (int i = 0; i < patrolPoints.Length; i++)
        {
            Vector3 a = patrolPoints[i];
            Vector3 b = patrolPoints[(i + 1) % patrolPoints.Length];
            Gizmos.DrawWireSphere(a, 0.22f);
            Gizmos.DrawLine(a, b);
        }
    }
}