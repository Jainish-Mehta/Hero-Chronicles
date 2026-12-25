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

    private float attackCooldownTimer;
    private float knockbackWatchdogTimer;
    private Animator animator;
    private Enemy_Combat enemyCombat;
    private Transform player;
    private Coroutine attackRoutine;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        enemyCombat = GetComponent<Enemy_Combat>();

        if (DetectionPoint == null) DetectionPoint = transform.Find("DetectionPoint");
        if (playerLayer.value == 0) playerLayer = LayerMask.GetMask("Player");
        if (playerDetectionRange <= 0.1f) playerDetectionRange = 5f;
        if (speed <= 0.1f) speed = 3f;
    }

    private void Start()
    {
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
        {
            attackCooldownTimer -= Time.deltaTime;
        }

        if (enemyState == EnemyState.Attacking)
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            return;
        }

        checkForPlayer();

        if (enemyState == EnemyState.Chasing && player != null)
        {
            Chase();
        }
    }

    private void Chase()
    {
        float dist = Vector2.Distance(transform.position, player.position);
        if (dist <= attackRange && attackCooldownTimer <= 0f)
        {
            StartAttack();
            return;
        }

        FacePlayer();

        if (rb != null)
        {
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            Vector2 direction = (player.position - transform.position).normalized;
            rb.linearVelocity = direction * speed;
        }
    }

    private void FacePlayer()
    {
        if (player == null) return;
        facingDirection = transform.localScale.x < 0f ? -1 : 1;
        if ((player.position.x < transform.position.x && facingDirection == 1) ||
            (player.position.x > transform.position.x && facingDirection == -1))
        {
            flip();
        }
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
            {
                enemyCombat?.PerformSwingHit();
            }

            float remaining = Mathf.Max(0f, attackDuration - hitDelay);
            if (remaining > 0f) yield return new WaitForSeconds(remaining);
        }
        else
        {
            yield return new WaitForSeconds(attackDuration + 0.05f);
        }

        if (rb != null) rb.constraints = RigidbodyConstraints2D.FreezeRotation;

        if (enemyState == EnemyState.Attacking)
        {
            ChangeState(EnemyState.Idle, false);
        }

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
            player = detected;
            float dist = Vector2.Distance(transform.position, player.position);

            if (dist <= attackRange && attackCooldownTimer <= 0f)
            {
                StartAttack();
            }
            else if (dist > attackRange)
            {
                ChangeState(EnemyState.Chasing, false);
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
            player = null;
            if (rb != null) rb.linearVelocity = Vector2.zero;
            ChangeState(EnemyState.Idle, false);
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
                if (h.CompareTag("Player")) return h.transform;
                if (h.attachedRigidbody != null && h.attachedRigidbody.CompareTag("Player"))
                    return h.attachedRigidbody.transform;
            }
        }

        // Tag fallback so a misconfigured prefab LayerMask never leaves a spawned enemy blind
        GameObject taggedPlayer = GameObject.FindGameObjectWithTag("Player");
        if (taggedPlayer != null &&
            taggedPlayer.activeInHierarchy &&
            Vector2.Distance(detectOrigin, taggedPlayer.transform.position) <= playerDetectionRange)
        {
            return taggedPlayer.transform;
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
        {
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        }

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