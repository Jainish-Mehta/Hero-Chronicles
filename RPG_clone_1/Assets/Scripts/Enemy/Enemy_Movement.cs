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
    public float playerDetectionRange = 5f;
    public Transform DetectionPoint;
    public LayerMask playerLayer;

    private float attackCooldownTimer;
    private Animator animator;
    private Transform player;

    void Start()
    {
        
        rb =GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        ChangeState(EnemyState.Idle);
    }

    void Update()
    {
        if (enemyState != EnemyState.Knockback)
        {
            checkForPlayer();
            if (attackCooldownTimer > 0)
            {
                attackCooldownTimer -= Time.deltaTime;
            }

            if (enemyState == EnemyState.Chasing)
            {
                Chase();
            }
            else if (enemyState == EnemyState.Attacking)
            {
                // Attack logic can be implemented here
                rb.linearVelocity = Vector2.zero;
            }
        }
    }

    void Chase()
    {
        if(Vector2.Distance(transform.position, player.position) <= attackRange+0.5 && attackCooldownTimer <= 0 )
        {
            attackCooldownTimer= attackCooldown;
            ChangeState(EnemyState.Attacking);
            //Debug.Log("Enemy in range to attack!");
            rb.constraints = RigidbodyConstraints2D.FreezeAll;
        }
        if(enemyState == EnemyState.Chasing)
        {
            if ((player.position.x < transform.position.x && facingDirection == 1) || (player.position.x > transform.position.x && facingDirection == -1))
            {
                flip();
            }
        }
        if (Vector2.Distance(transform.position, player.position) > attackRange)
        {
            rb.constraints = RigidbodyConstraints2D.None;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;

        }
        if (enemyState != EnemyState.Attacking)
        {
            Vector2 direction = (player.position - transform.position).normalized;
            rb.linearVelocity = direction * speed;
        }
    }

    void flip()
    {
        facingDirection *= -1;
        transform.localScale = new Vector3(transform.localScale.x * -1, transform.localScale.y, transform.localScale.z);
    }

    private void checkForPlayer()
    {
        Collider2D[] hits= Physics2D.OverlapCircleAll(DetectionPoint.position, playerDetectionRange, playerLayer);
        if(hits.Length > 0)
        {
            player = hits[0].transform;
            if (Vector2.Distance(transform.position, player.position) <= attackRange && attackCooldownTimer <= 0)
            {
                attackCooldownTimer = attackCooldown;
                ChangeState(EnemyState.Attacking);
                //Debug.Log("Enemy in range to attack!");
                rb.constraints = RigidbodyConstraints2D.FreezeAll;
            }
            else if(Vector2.Distance(transform.position, player.position) > attackRange && enemyState != EnemyState.Attacking)
            {
                ChangeState(EnemyState.Chasing);
            }
        }
        else
        {
            rb.linearVelocity = Vector2.zero;
            ChangeState(EnemyState.Idle);
        }

    }

    public void ChangeState(EnemyState newState)
    {
        if (enemyState == EnemyState.Idle)
        {
            animator.SetBool("isIdle", false);
        }
        else if (enemyState == EnemyState.Chasing)
        {
            animator.SetBool("isChasing", false);
        }
        else if (enemyState == EnemyState.Attacking)
        {
            animator.SetBool("isAttacking", false);
        }

        enemyState = newState;
        //Debug.Log("Enemy state changed to: " + enemyState.ToString());
        if (enemyState == EnemyState.Idle)
        {
            animator.SetBool("isIdle", true);
        }
        else if (enemyState == EnemyState.Chasing)
        {
            animator.SetBool("isChasing", true);
        }
        else if (enemyState == EnemyState.Attacking)
        {
            animator.SetBool("isAttacking", true);
        }
    }
    private void OnDrawGizmosSelected()
    {
        if (DetectionPoint == null)
            return;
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