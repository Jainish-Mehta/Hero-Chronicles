using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Enemy_Movement : MonoBehaviour
{
    private Rigidbody2D rb;
    private int facingDirection = 1;
    private EnemyState enemyState;
    public EnemyState CurrentState => enemyState;

    public float attackRange = 1.0f;
    public float speed = 3f;
    public float attackCooldown = 1.6f;
    public float attackDuration = 1.02f;

    [Tooltip("Fallback hit delay used only when Enemy_Combat.useAnimationEvent is OFF.")]
    public float attackHitDelay = 0.80f;

    public float playerDetectionRange = 5f;
    public Transform DetectionPoint;
    public LayerMask playerLayer;

    [Header("Out-of-Range Reset & Boss Leash")]
    [Tooltip("Heals enemy back to 100% HP if the player stays out of detection range for this many seconds.")]
    public float outOfRangeHealDelay = 5f;

    [Tooltip("Auto-enabled on Bosses: walks back to initial spawn position when player runs away.")]
    public bool returnToHomeWhenIdle = false;
    public float returnHomeDelay = 7f;
    public float homeStopDistance = 0.25f;
    public float returnHomeSpeedMultiplier = 1.15f;

    [Header("Elevation Guard")]
    [Tooltip("Ignores players on a different floor (ground < 15 vs plateau >= 15).")]
    public bool requireSameElevation = true;
    public int elevationSortingThreshold = 15;

    [Header("Crowd Separation")]
    public float enemySeparationRadius = 1.15f;
    public float enemySeparationStrength = 0.65f;

    [Header("Escort Ambush Targeting")]
    public bool isEscortAmbushEnemy = false;
    public bool preferEscortTarget = false;

    [Header("Smart A* Obstacle Pathfinding")]
    public bool usePathfinding = true;
    public float repathInterval = 0.35f;
    public float waypointReachDistance = 0.36f;

    private float attackCooldownTimer;
    private float knockbackWatchdogTimer;
    private float outOfRangeTimer;
    private Vector3 homePosition;
    private Animator animator;
    private Enemy_Combat enemyCombat;
    private EnemyHealth enemyHealth;
    private EnemyStatusController statusController;
    private EnemyTierController tierController;
    private Transform player;
    private Transform provokedTarget;
    private float provokedTimer;
    private Coroutine attackRoutine;

    // A* Path State
    private readonly List<Vector2> currentPath = new List<Vector2>(24);
    private int currentWaypointIndex;
    private float nextRepathTime;
    private Vector2 lastPathGoal;
    private Vector2 lastProgressCheckPos;
    private float progressCheckTimer;

    public static bool IsSameElevation(Transform a, Transform b, int threshold = 15)
    {
        if (a == null || b == null) return true;

        SpriteRenderer srA = a.GetComponent<SpriteRenderer>();
        if (srA == null) srA = a.GetComponentInChildren<SpriteRenderer>();
        SpriteRenderer srB = b.GetComponent<SpriteRenderer>();
        if (srB == null) srB = b.GetComponentInChildren<SpriteRenderer>();

        if (srA == null || srB == null) return true;

        bool aElevated = srA.sortingOrder >= threshold;
        bool bElevated = srB.sortingOrder >= threshold;
        return aElevated == bElevated;
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        enemyCombat = GetComponent<Enemy_Combat>();
        enemyHealth = GetComponent<EnemyHealth>();
        statusController = GetComponent<EnemyStatusController>();
        tierController = GetComponent<EnemyTierController>();
        homePosition = transform.position;

        if (DetectionPoint == null) DetectionPoint = transform.Find("DetectionPoint");
        if (playerLayer.value == 0) playerLayer = LayerMask.GetMask("Player");
        if (playerDetectionRange <= 0.1f) playerDetectionRange = 5f;
        if (speed <= 0.1f) speed = 3f;
    }

    private void Start()
    {
        homePosition = transform.position;
        lastProgressCheckPos = transform.position;
        facingDirection = transform.localScale.x < 0f ? -1 : 1;
        if (rb != null)
        {
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        }
        NewElevationEntry.IgnoreGroundBoundariesFor(gameObject);
        ChangeState(EnemyState.Idle, true);
    }

    private void Update()
    {
        if (statusController == null) statusController = GetComponent<EnemyStatusController>();
        if (statusController != null && statusController.IsIncapacitated)
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            return;
        }

        if (enemyState == EnemyState.Knockback)
        {
            knockbackWatchdogTimer += Time.deltaTime;
            if (knockbackWatchdogTimer > 2f)
            {
                knockbackWatchdogTimer = 0f;
                ChangeState(EnemyState.Idle, true);
            }
            return;
        }

        knockbackWatchdogTimer = 0f;

        if (attackCooldownTimer > 0f)
            attackCooldownTimer -= Time.deltaTime;

        if (enemyState == EnemyState.Attacking)
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            return;
        }

        if (provokedTimer > 0f)
        {
            provokedTimer -= Time.deltaTime;
            if (provokedTimer <= 0f) provokedTarget = null;
        }

        checkForPlayer();

        if (enemyState == EnemyState.Chasing && player != null)
        {
            Chase();
        }
    }

    private float GetEffectiveMoveSpeed()
    {
        float baseSpd = speed;
        if (tierController != null && tierController.ShouldMatchPlayerSpeed && StatsManager.instance != null)
            baseSpd = StatsManager.instance.speed * tierController.PlayerSpeedRatio;

        float statusMult = statusController != null ? statusController.MoveSpeedMultiplier : 1f;
        return baseSpd * statusMult;
    }

    private bool ShouldReturnHome()
    {
        return returnToHomeWhenIdle || (tierController != null && tierController.ShouldReturnToHome);
    }

    private float GetMaxAttackVerticalOffset()
    {
        float combatVert = enemyCombat != null ? Mathf.Max(enemyCombat.maxVerticalOffset, 0.72f) : 0.72f;
        return Mathf.Max(0.45f, combatVert - 0.08f);
    }

    private float GetVerticalOffsetTo(Transform target)
    {
        float originY = (enemyCombat != null && enemyCombat.attackPoint != null)
            ? enemyCombat.attackPoint.position.y
            : transform.position.y;
        return Mathf.Abs(target.position.y - originY);
    }

    private bool IsInAttackPosition(Transform target)
    {
        if (target == null) return false;
        float dist = Vector2.Distance(transform.position, target.position);
        float dy = GetVerticalOffsetTo(target);
        return dist <= (attackRange * 0.92f) && dy <= GetMaxAttackVerticalOffset();
    }

    private void Chase()
    {
        if (requireSameElevation && !IsSameElevation(transform, player, elevationSortingThreshold))
        {
            player = null;
            ClearPath();
            if (rb != null) rb.linearVelocity = Vector2.zero;
            ChangeState(EnemyState.Idle, false);
            return;
        }

        if (IsInAttackPosition(player) && attackCooldownTimer <= 0f)
        {
            ClearPath();
            StartAttack();
            return;
        }

        if (rb == null) return;

        rb.constraints = RigidbodyConstraints2D.FreezeRotation;

        float dist = Vector2.Distance(transform.position, player.position);
        Vector2 goalPos = player.position;
        if (dist <= attackRange && GetVerticalOffsetTo(player) > GetMaxAttackVerticalOffset())
        {
            float side = transform.position.x <= player.position.x ? -0.55f : 0.55f;
            goalPos = new Vector2(player.position.x + side, player.position.y);
        }

        Vector2 moveDir = ComputeSmartSteeringDirection(goalPos);
        FacePosition(moveDir.sqrMagnitude > 0.01f ? (Vector3)((Vector2)transform.position + moveDir) : player.position);

        Vector2 separation = GetEnemySeparationVector();
        Vector2 npcAvoid = GetNpcObstacleAvoidanceVector(moveDir, player);
        Vector2 combined = moveDir + separation * enemySeparationStrength + npcAvoid * 1.35f;
        rb.linearVelocity = combined.sqrMagnitude > 0.0001f ? combined.normalized * GetEffectiveMoveSpeed() : Vector2.zero;
    }

    private void MoveTowardHome()
    {
        Vector2 toHome = (Vector2)(homePosition - transform.position);
        float dist = toHome.magnitude;

        if (dist <= homeStopDistance)
        {
            ClearPath();
            if (rb != null) rb.linearVelocity = Vector2.zero;
            ChangeState(EnemyState.Idle, false);
            return;
        }

        Vector2 moveDir = ComputeSmartSteeringDirection(homePosition);
        FacePosition(moveDir.sqrMagnitude > 0.01f ? (Vector3)((Vector2)transform.position + moveDir) : homePosition);

        if (rb != null)
        {
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            rb.linearVelocity = moveDir * (GetEffectiveMoveSpeed() * returnHomeSpeedMultiplier);
        }

        ChangeState(EnemyState.Chasing, false);
    }

    private Vector2 ComputeSmartSteeringDirection(Vector2 goalPos)
    {
        Vector2 currentPos = transform.position;
        Vector2 direct = goalPos - currentPos;
        if (direct.sqrMagnitude <= 0.0004f) return Vector2.zero;

        if (!usePathfinding)
            return direct.normalized;

        Grid2DPathfinder pf = Grid2DPathfinder.Instance;
        if (pf == null)
            return direct.normalized;

        bool isElevated = Grid2DPathfinder.IsTransformElevated(transform, elevationSortingThreshold);

        bool npcBlocksDirect = TryFindBlockingNpcOnSegment(currentPos, goalPos, player, out Vector2 blockingNpcPos);

        // If completely unobstructed (no walls AND no peaceful NPC in between), steer straight for snappy melee tracking
        if (!npcBlocksDirect && direct.sqrMagnitude <= 4.0f && pf.HasClearLineOfSight(currentPos, goalPos, isElevated, 0.34f))
        {
            ClearPath();
            return direct.normalized;
        }

        // Check stuck progress so corners or NPCs force an immediate alternate A* repath
        progressCheckTimer += Time.deltaTime;
        bool forcedRepath = false;
        if (progressCheckTimer >= 0.35f)
        {
            if (Vector2.SqrMagnitude(currentPos - lastProgressCheckPos) < 0.025f)
                forcedRepath = true;
            lastProgressCheckPos = currentPos;
            progressCheckTimer = 0f;
        }

        bool goalShifted = Vector2.SqrMagnitude(goalPos - lastPathGoal) > 0.36f;
        bool needPath = forcedRepath ||
                        (npcBlocksDirect && Time.time >= nextRepathTime) ||
                        currentPath.Count == 0 ||
                        currentWaypointIndex >= currentPath.Count ||
                        (Time.time >= nextRepathTime && goalShifted);

        if (needPath)
        {
            nextRepathTime = Time.time + repathInterval;
            lastPathGoal = goalPos;
            currentWaypointIndex = 0;
            if (npcBlocksDirect)
            {
                pf.ReportTemporaryObstacle(blockingNpcPos, 0.90f, 1.4f, 420);
                pf.TryFindSmartAlternatePath(currentPos, goalPos, blockingNpcPos, isElevated, currentPath);
            }
            else if (forcedRepath)
            {
                Vector2 aheadDir = (currentPath.Count > 0 ? (currentPath[0] - currentPos) : direct).normalized;
                Vector2 snagSpot = TryFindNearestBlockingNpc(currentPos, player, 1.35f, out Vector2 nearNpc)
                    ? nearNpc
                    : (currentPos + aheadDir * 0.55f);
                pf.TryFindSmartAlternatePath(currentPos, goalPos, snagSpot, isElevated, currentPath);
            }
            else
            {
                pf.TryFindPath(currentPos, goalPos, isElevated, currentPath);
            }
        }

        // Advance along smoothed waypoints
        while (currentWaypointIndex < currentPath.Count &&
               Vector2.Distance(currentPos, currentPath[currentWaypointIndex]) <= waypointReachDistance)
        {
            currentWaypointIndex++;
        }

        Vector2 steerTarget = (currentWaypointIndex < currentPath.Count) ? currentPath[currentWaypointIndex] : goalPos;
        Vector2 dir = steerTarget - currentPos;
        if (dir.sqrMagnitude <= 0.0001f) return Vector2.zero;
        dir.Normalize();

        return pf.ApplyCornerSlideFeelers(currentPos, dir, isElevated, 0.68f, 0.22f);
    }

    private static Vector2 RotateDir(Vector2 v, float degrees)
    {
        float rad = degrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(rad);
        float sin = Mathf.Sin(rad);
        return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos).normalized;
    }

    private void ClearPath()
    {
        currentPath.Clear();
        currentWaypointIndex = 0;
    }

    public void InterruptForStatus()
    {
        ClearPath();
        if (attackRoutine != null)
        {
            StopCoroutine(attackRoutine);
            attackRoutine = null;
        }

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        }

        enemyState = EnemyState.Idle;
        if (animator != null)
        {
            animator.SetBool("isIdle", true);
            animator.SetBool("isChasing", false);
            animator.SetBool("isAttacking", false);
        }
    }

    public void AlertToAttacker(Transform attacker, float duration = 6f)
    {
        if (attacker == null) return;
        if (requireSameElevation && !IsSameElevation(transform, attacker, elevationSortingThreshold)) return;

        provokedTarget = attacker;
        provokedTimer = Mathf.Max(provokedTimer, duration);
        outOfRangeTimer = 0f;
    }

    private Vector2 GetEnemySeparationVector()
    {
        if (enemySeparationRadius <= 0.05f) return Vector2.zero;

        Vector2 push = Vector2.zero;
        int count = 0;

        Collider2D[] nearby = Physics2D.OverlapCircleAll(transform.position, enemySeparationRadius);
        for (int i = 0; i < nearby.Length; i++)
        {
            Collider2D c = nearby[i];
            if (c == null || c.isTrigger) continue;

            Enemy_Movement other = c.GetComponentInParent<Enemy_Movement>();
            if (other == null || other == this) continue;

            Vector2 diff = (Vector2)(transform.position - other.transform.position);
            float d = diff.magnitude;
            if (d > 0.001f)
            {
                push += (diff / d) * (1f - (d / enemySeparationRadius));
                count++;
            }
            else
            {
                push += Random.insideUnitCircle.normalized;
                count++;
            }
        }

        return count > 0 ? push / count : Vector2.zero;
    }


    private bool IsNonTargetBlockingNpc(Collider2D col, Transform currentTarget, out Transform npcRoot)
    {
        npcRoot = null;
        if (col == null || col.isTrigger) return false;
        NPC npc = col.GetComponentInParent<NPC>();
        if (npc == null) return false;
        npcRoot = npc.transform;
        if (currentTarget != null && (npcRoot == currentTarget || currentTarget.IsChildOf(npcRoot)))
            return false;
        return true;
    }

    private bool TryFindBlockingNpcOnSegment(Vector2 from, Vector2 to, Transform currentTarget, out Vector2 blockingNpcPos)
    {
        blockingNpcPos = Vector2.zero;
        Vector2 seg = to - from;
        float segLen = seg.magnitude;
        if (segLen < 0.25f) return false;

        Vector2 segDir = seg / segLen;
        Collider2D[] hits = Physics2D.OverlapCircleAll((from + to) * 0.5f, (segLen * 0.5f) + 0.85f);
        float bestAlong = float.MaxValue;
        bool found = false;

        for (int i = 0; i < hits.Length; i++)
        {
            if (!IsNonTargetBlockingNpc(hits[i], currentTarget, out Transform npcTf)) continue;
            Vector2 rel = (Vector2)npcTf.position - from;
            float along = Vector2.Dot(rel, segDir);
            if (along < 0.05f || along > segLen - 0.15f) continue;

            float perpSq = (rel - segDir * along).sqrMagnitude;
            if (perpSq <= 0.82f * 0.82f && along < bestAlong)
            {
                bestAlong = along;
                blockingNpcPos = npcTf.position;
                found = true;
            }
        }
        return found;
    }

    private bool TryFindNearestBlockingNpc(Vector2 origin, Transform currentTarget, float radius, out Vector2 npcPos)
    {
        npcPos = Vector2.zero;
        Collider2D[] hits = Physics2D.OverlapCircleAll(origin, radius);
        float bestSq = float.MaxValue;
        bool found = false;
        for (int i = 0; i < hits.Length; i++)
        {
            if (!IsNonTargetBlockingNpc(hits[i], currentTarget, out Transform npcTf)) continue;
            float sq = ((Vector2)npcTf.position - origin).sqrMagnitude;
            if (sq < bestSq)
            {
                bestSq = sq;
                npcPos = npcTf.position;
                found = true;
            }
        }
        return found;
    }

    private Vector2 GetNpcObstacleAvoidanceVector(Vector2 desiredDir, Transform currentTarget)
    {
        const float avoidRadius = 1.45f;
        Vector2 origin = transform.position;
        Vector2 steer = Vector2.zero;
        int count = 0;

        Collider2D[] nearby = Physics2D.OverlapCircleAll(origin, avoidRadius);
        for (int i = 0; i < nearby.Length; i++)
        {
            if (!IsNonTargetBlockingNpc(nearby[i], currentTarget, out Transform npcTf)) continue;

            Vector2 away = origin - (Vector2)npcTf.position;
            float d = away.magnitude;
            if (d < 0.001f)
            {
                away = new Vector2(-desiredDir.y, desiredDir.x);
                d = 0.01f;
            }

            Vector2 awayNorm = away / d;
            float weight = Mathf.Clamp01(1f - (d / avoidRadius));

            // Pick tangential orbit side around the NPC that aligns best with desiredDir so enemy glides around cleanly!
            Vector2 cw  = new Vector2(awayNorm.y, -awayNorm.x);
            Vector2 ccw = new Vector2(-awayNorm.y, awayNorm.x);
            Vector2 tangent = Vector2.Dot(cw, desiredDir) >= Vector2.Dot(ccw, desiredDir) ? cw : ccw;

            // Stronger tangential glide when NPC is directly in front of enemy
            float aheadFactor = Mathf.Clamp01(Vector2.Dot(-awayNorm, desiredDir));
            steer += (awayNorm * 0.65f + tangent * (0.95f + aheadFactor * 0.75f)) * (0.45f + weight);
            count++;
        }

        return count > 0 ? (steer / count) : Vector2.zero;
    }

    private void FacePosition(Vector3 targetPos)
    {
        facingDirection = transform.localScale.x < 0f ? -1 : 1;
        if ((targetPos.x < transform.position.x - 0.05f && facingDirection == 1) ||
            (targetPos.x > transform.position.x + 0.05f && facingDirection == -1))
        {
            flip();
        }
    }

    private void FacePlayer()
    {
        if (player == null) return;
        FacePosition(player.position);
    }

    private void StartAttack()
    {
        FacePlayer();
        attackCooldownTimer = attackCooldown;
        ChangeState(EnemyState.Attacking, false);
        if (enemyCombat != null) enemyCombat.BeginAttackSwing();

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.constraints = RigidbodyConstraints2D.FreezeAll;
        }

        if (attackRoutine != null) StopCoroutine(attackRoutine);
        attackRoutine = StartCoroutine(FinishAttackAfterDelay());
    }

    private IEnumerator FinishAttackAfterDelay()
    {
        bool drivenByAnimEvent = enemyCombat != null && enemyCombat.useAnimationEvent;

        if (!drivenByAnimEvent)
        {
            float hitDelay = Mathf.Clamp(attackHitDelay, 0.05f, Mathf.Max(0.05f, attackDuration));
            yield return new WaitForSeconds(hitDelay);

            if (enemyState == EnemyState.Attacking && enemyCombat != null)
                enemyCombat.PerformSwingHit();

            float remaining = Mathf.Max(0f, attackDuration - hitDelay);
            if (remaining > 0f) yield return new WaitForSeconds(remaining);
        }
        else
        {
            yield return new WaitForSeconds(attackDuration + 0.05f);
        }

        if (rb != null) rb.constraints = RigidbodyConstraints2D.FreezeRotation;

        if (enemyState == EnemyState.Attacking)
            ChangeState(EnemyState.Idle, false);

        attackRoutine = null;
    }

    private void flip()
    {
        facingDirection *= -1;
        transform.localScale = new Vector3(transform.localScale.x * -1, transform.localScale.y, transform.localScale.z);
    }

    private void checkForPlayer()
    {
        Vector2 detectOrigin = DetectionPoint != null ? (Vector2)DetectionPoint.position : (Vector2)transform.position;
        Transform detected = FindPlayerInRange(detectOrigin);

        if (detected != null)
        {
            outOfRangeTimer = 0f;
            player = detected;

            if (IsInAttackPosition(player))
            {
                if (attackCooldownTimer <= 0f)
                {
                    StartAttack();
                }
                else
                {
                    FacePlayer();
                    if (rb != null) rb.linearVelocity = Vector2.zero;
                    ChangeState(EnemyState.Idle, false);
                }
            }
            else
            {
                ChangeState(EnemyState.Chasing, false);
            }
        }
        else
        {
            player = null;

            outOfRangeTimer += Time.deltaTime;
            if (outOfRangeHealDelay > 0f && outOfRangeTimer >= outOfRangeHealDelay)
            {
                if (enemyHealth != null && enemyHealth.IsDamaged)
                {
                    if (statusController != null) statusController.ClearAllStatusEffects();
                    enemyHealth.HealToFull();
                }
                outOfRangeTimer = outOfRangeHealDelay;
            }

            if (ShouldReturnHome() && outOfRangeTimer >= returnHomeDelay)
            {
                MoveTowardHome();
            }
            else
            {
                ClearPath();
                if (rb != null) rb.linearVelocity = Vector2.zero;
                ChangeState(EnemyState.Idle, false);
            }
        }
    }

    private Transform FindPlayerInRange(Vector2 detectOrigin)
    {
        // 1. If actively provoked (e.g. Player struck this enemy), prioritize attacker so Player can tank!
        if (provokedTimer > 0f && provokedTarget != null && provokedTarget.gameObject.activeInHierarchy)
        {
            float maxProvokeRange = Mathf.Max(playerDetectionRange + 2.5f, 10f);
            if (Vector2.Distance(transform.position, provokedTarget.position) <= maxProvokeRange &&
                (!requireSameElevation || IsSameElevation(transform, provokedTarget, elevationSortingThreshold)))
            {
                return provokedTarget;
            }
        }

        // 2. Detect Player in range
        Transform detectedPlayer = null;
        if (playerLayer.value != 0)
        {
            Collider2D[] hits = Physics2D.OverlapCircleAll(detectOrigin, playerDetectionRange, playerLayer);
            foreach (Collider2D h in hits)
            {
                if (h == null) continue;
                Transform candidate = null;
                if (h.CompareTag("Player")) candidate = h.transform;
                else if (h.attachedRigidbody != null && h.attachedRigidbody.CompareTag("Player"))
                    candidate = h.attachedRigidbody.transform;

                if (candidate != null && (!requireSameElevation || IsSameElevation(transform, candidate, elevationSortingThreshold)))
                {
                    detectedPlayer = candidate;
                    break;
                }
            }
        }

        if (detectedPlayer == null)
        {
            GameObject taggedPlayer = GameObject.FindGameObjectWithTag("Player");
            if (taggedPlayer != null &&
                taggedPlayer.activeInHierarchy &&
                Vector2.Distance(detectOrigin, taggedPlayer.transform.position) <= playerDetectionRange &&
                (!requireSameElevation || IsSameElevation(transform, taggedPlayer.transform, elevationSortingThreshold)))
            {
                detectedPlayer = taggedPlayer.transform;
            }
        }

        // 3. Detect active, vulnerable Escort NPC (only targetable while Player is nearby!)
        Transform detectedEscort = null;
        if (EscortQuestManager.Instance != null && EscortQuestManager.Instance.HasVulnerableEscort)
        {
            EscortCompanion comp = EscortQuestManager.Instance.ActiveCompanion;
            if (comp != null && comp.gameObject.activeInHierarchy)
            {
                float escortDetectRange = isEscortAmbushEnemy ? Mathf.Max(playerDetectionRange, 11.5f) : playerDetectionRange;
                if (Vector2.Distance(detectOrigin, comp.transform.position) <= escortDetectRange &&
                    (!requireSameElevation || IsSameElevation(transform, comp.transform, elevationSortingThreshold)))
                {
                    detectedEscort = comp.transform;
                }
            }
        }

        // 4. Target selection: NPC-focused ambushers prioritize Escort; others attack closest contact
        if (detectedEscort != null && detectedPlayer != null)
        {
            if (preferEscortTarget)
                return detectedEscort;

            float dPlayer = Vector2.SqrMagnitude((Vector2)detectedPlayer.position - detectOrigin);
            float dEscort = Vector2.SqrMagnitude((Vector2)detectedEscort.position - detectOrigin);
            return dEscort < dPlayer ? detectedEscort : detectedPlayer;
        }

        if (detectedEscort != null) return detectedEscort;
        return detectedPlayer;
    }

    public void ChangeState(EnemyState newState)
    {
        ChangeState(newState, false);
    }

    public void ChangeState(EnemyState newState, bool force)
    {
        if (!force && enemyState == newState && animator != null) return;

        if (enemyState == EnemyState.Attacking && newState != EnemyState.Attacking && attackRoutine != null)
        {
            StopCoroutine(attackRoutine);
            attackRoutine = null;
        }

        enemyState = newState;
        if (newState == EnemyState.Knockback) knockbackWatchdogTimer = 0f;

        if (newState != EnemyState.Attacking && rb != null)
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;

        if (animator != null)
        {
            animator.SetBool("isIdle", enemyState == EnemyState.Idle);
            animator.SetBool("isChasing", enemyState == EnemyState.Chasing);
            animator.SetBool("isAttacking", enemyState == EnemyState.Attacking);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 origin = DetectionPoint != null ? DetectionPoint.position : transform.position;
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(origin, playerDetectionRange);
        Gizmos.color = Color.blue;
        Gizmos.DrawWireSphere(transform.position, attackRange);

        if (currentPath != null && currentPath.Count > 0)
        {
            Gizmos.color = Color.cyan;
            Vector3 prev = transform.position;
            for (int i = currentWaypointIndex; i < currentPath.Count; i++)
            {
                Vector3 wp = currentPath[i];
                Gizmos.DrawLine(prev, wp);
                Gizmos.DrawWireSphere(wp, 0.12f);
                prev = wp;
            }
        }
    }
}

public enum EnemyState
{
    Idle,
    Chasing,
    Attacking,
    Knockback
}