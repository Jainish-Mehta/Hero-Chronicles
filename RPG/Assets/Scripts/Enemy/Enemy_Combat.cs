using UnityEngine;

public class Enemy_Combat : MonoBehaviour
{
    public float damage = 10f;
    public float knockbackForce = 5f;
    public float stunTime = 0.2f;

    [Header("Melee Attack Event")]
    public Transform attackPoint;
    public float attackRange = 1.5f;
    public float hitCooldown = 0.6f;

    private float nextHitTime;

    private void Awake()
    {
        if (attackPoint == null)
        {
            attackPoint = transform.Find("AttackPoint");
        }
    }

    // Matches Animation Event 'Attack' on Enemy_Torch_Attack
    public void Attack()
    {
        Vector2 origin = attackPoint != null ? (Vector2)attackPoint.position : (Vector2)transform.position;
        Collider2D[] hits = Physics2D.OverlapCircleAll(origin, attackRange);

        foreach (Collider2D hit in hits)
        {
            if (hit.CompareTag("Player"))
            {
                DealHitToPlayer(hit.gameObject);
                break;
            }
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            DealHitToPlayer(collision.gameObject);
        }
    }

    private void DealHitToPlayer(GameObject playerObj)
    {
        if (Time.time < nextHitTime) return;
        nextHitTime = Time.time + hitCooldown;

        PlayerHealth health = playerObj.GetComponent<PlayerHealth>();
        if (health != null)
        {
            health.ChangeHealth(-(int)damage);
        }

        Player_Movement playerMove = playerObj.GetComponent<Player_Movement>();
        if (playerMove != null)
        {
            playerMove.Knockback(transform, knockbackForce, stunTime);
        }
    }
}