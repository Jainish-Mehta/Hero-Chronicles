using UnityEngine;
using System.Collections;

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

    public static bool IsSameElevation(Transform a, Transform b, int threshold = 15)
    {
        if (a == null || b == null) return true;

        SpriteRenderer srA = a.GetComponent<SpriteRenderer>() ?? a.GetComponentInChildren<SpriteRenderer>();
        SpriteRenderer srB = b.GetComponent<SpriteRenderer>() ?? b.GetComponentInChildren<SpriteRenderer>();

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
        return enemyCombat != null ? Mathf.Max(0.15f, enemyCombat.maxVerticalOffset - 0.05f) : 0.40f;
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
        return dist <= attackRange && dy <= GetMaxAttackVerticalOffset();
    }

    private void Chase()
    {
        if (requireSameElevation && !IsSameElevation(transform, player, elevationSortingThreshold))
        {
            player = null;
            if (rb != null) rb.linearVelocity = Vector2.zero;
            ChangeState(EnemyState.Idle, false);
            return;
        }

        if (IsInAttackPosition(player) && attackCooldownTimer <= 0f)
        {
            StartAttack();
            return;
        }

        FacePosition(player.position);

        if (rb != null)
        {
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;

            float dist = Vector2.Distance(transform.position, player.position);
            Vector2 targetPos = player.position;
            if (dist <= attackRange && GetVerticalOffsetTo(player) > GetMaxAttackVerticalOffset())
            {
                float side = transform.position.x <= player.position.x ? -0.55f : 0.55f;
                targetPos = new Vector2(player.position.x + side, player.position.y);
            }

            Vector2 toTarget = targetPos - (Vector2)transform.position;
            Vector2 moveDir = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : Vector2.zero;
            Vector2 separation = GetEnemySeparationVector();

            Vector2 combined = moveDir + separation * enemySeparationStrength;
            rb.linearVelocity = combined.sqrMagnitude > 0.0001f ? combined.normalized * GetEffectiveMoveSpeed() : Vector2.zero;
        }
    }

    private void MoveTowardHome()
    {
        Vector2 toHome = (Vector2)(homePosition - transform.position);
        float dist = toHome.magnitude;

        if (dist <= homeStopDistance)
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            ChangeState(EnemyState.Idle, false);
            return;
        }

        FacePosition(homePosition);

        if (rb != null)
        {
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            rb.linearVelocity = (toHome / dist) * (GetEffectiveMoveSpeed() * returnHomeSpeedMultiplier);
        }

        ChangeState(EnemyState.Chasing, false);
    }

    public void InterruptForStatus()
    {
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

    private void FacePosition(Vector3 targetPos)
    {
        facingDirection = transform.localScale.x < 0f ? -1 : 1;
        if ((targetPos.x < transform.position.x && facingDirection == 1) ||
            (targetPos.x > transform.position.x && facingDirection == -1))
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
        enemyCombat?.BeginAttackSwing();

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

            if (enemyState == EnemyState.Attacking)
                enemyCombat?.PerformSwingHit();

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
                    statusController?.ClearAllStatusEffects();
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
                if (rb != null) rb.linearVelocity = Vector2.zero;
                ChangeState(EnemyState.Idle, false);
            }
        }
    }

    private Transform FindPlayerInRange(Vector2 detectOrigin)
    {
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
                    return candidate;
            }
        }

        GameObject taggedPlayer = GameObject.FindGameObjectWithTag("Player");
        if (taggedPlayer != null &&
            taggedPlayer.activeInHierarchy &&
            Vector2.Distance(detectOrigin, taggedPlayer.transform.position) <= playerDetectionRange &&
            (!requireSameElevation || IsSameElevation(transform, taggedPlayer.transform, elevationSortingThreshold)))
        {
            return taggedPlayer.transform;
        }

        if (provokedTimer > 0f && provokedTarget != null && provokedTarget.gameObject.activeInHierarchy)
        {
            float maxProvokeRange = Mathf.Max(playerDetectionRange + 2.5f, 10f);
            if (Vector2.Distance(transform.position, provokedTarget.position) <= maxProvokeRange &&
                (!requireSameElevation || IsSameElevation(transform, provokedTarget, elevationSortingThreshold)))
            {
                return provokedTarget;
            }
        }

        return null;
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
    }
}

public enum EnemyState
{
    Idle,
    Chasing,
    Attacking,
    Knockback
}