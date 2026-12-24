using UnityEngine;
using System.Collections;

public class Enemy_Movement : MonoBehaviour
{
    private Rigidbody2D rb;
    private int facingDirection = 1;
    private EnemyState enemyState;

    public float attackRange = 2f;
    public float speed = 5f;
    public float attackCooldown = 5f;
    public float attackDuration = 0.6f;
    public float playerDetectionRange = 5f;
    public Transform DetectionPoint;
    public LayerMask playerLayer;

    private float attackCooldownTimer;
    private Animator animator;
    private Transform player;
    private Coroutine attackRoutine;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        if (transform.localScale.x < 0f) facingDirection = -1;
        ChangeState(EnemyState.Idle);
    }

    void Update()
    {
        if (enemyState == EnemyState.Knockback) return;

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

    void Chase()
    {
        float dist = Vector2.Distance(transform.position, player.position);

        if (dist <= attackRange + 0.5f && attackCooldownTimer <= 0f)
        {
            StartAttack();
            return;
        }

        if ((player.position.x < transform.position.x && facingDirection == 1) ||
            (player.position.x > transform.position.x && facingDirection == -1))
        {
            flip();
        }

        if (rb != null)
        {
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            Vector2 direction = (player.position - transform.position).normalized;
            rb.linearVelocity = direction * speed;
        }
    }

    private void StartAttack()
    {
        attackCooldownTimer = attackCooldown;
        ChangeState(EnemyState.Attacking);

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
        yield return new WaitForSeconds(attackDuration);

        if (rb != null) rb.constraints = RigidbodyConstraints2D.FreezeRotation;

        if (enemyState == EnemyState.Attacking)
        {
            ChangeState(EnemyState.Idle);
        }

        attackRoutine = null;
    }

    void flip()
    {
        facingDirection *= -1;
        transform.localScale = new Vector3(transform.localScale.x * -1, transform.localScale.y, transform.localScale.z);
    }

    private void checkForPlayer()
    {
        if (DetectionPoint == null) return;

        Collider2D[] hits = Physics2D.OverlapCircleAll(DetectionPoint.position, playerDetectionRange, playerLayer);
        if (hits.Length > 0)
        {
            player = hits[0].transform;
            float dist = Vector2.Distance(transform.position, player.position);

            if (dist <= attackRange && attackCooldownTimer <= 0f)
            {
                StartAttack();
            }
            else if (dist > attackRange)
            {
                ChangeState(EnemyState.Chasing);
            }
            else if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                ChangeState(EnemyState.Idle);
            }
        }
        else
        {
            player = null;
            if (rb != null) rb.linearVelocity = Vector2.zero;
            ChangeState(EnemyState.Idle);
        }
    }

    public void ChangeState(EnemyState newState)
    {
        if (enemyState == newState && animator != null) return;

        if (animator != null)
        {
            if (enemyState == EnemyState.Idle) animator.SetBool("isIdle", false);
            else if (enemyState == EnemyState.Chasing) animator.SetBool("isChasing", false);
            else if (enemyState == EnemyState.Attacking) animator.SetBool("isAttacking", false);
        }

        enemyState = newState;

        if (newState != EnemyState.Attacking && rb != null)
        {
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        }

        if (animator != null)
        {
            if (enemyState == EnemyState.Idle) animator.SetBool("isIdle", true);
            else if (enemyState == EnemyState.Chasing) animator.SetBool("isChasing", true);
            else if (enemyState == EnemyState.Attacking) animator.SetBool("isAttacking", true);
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (DetectionPoint == null) return;
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(DetectionPoint.position, playerDetectionRange);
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