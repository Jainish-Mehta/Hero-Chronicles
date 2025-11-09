using UnityEngine;
using System.Collections.Generic;

public class Player_Combat : MonoBehaviour
{
    public Transform attackPoint;
    public StatsUI statsUI;
    public LayerMask enemyLayer;

    public Animator animator;
    public float attackCooldown = 1f;
    private float attackCooldownTimer;

    public GameObject Player;

    private void Update()
    {
        if (attackCooldownTimer > 0)
        {
            attackCooldownTimer -= Time.deltaTime;
        }
    }

    public void Attack()
    {
        if (attackCooldownTimer <= 0)
        {
            animator.SetBool("isAttacking", true);
            attackCooldownTimer = attackCooldown;
        }
    }

    public void DealDamage()
    {
        statsUI.UpdateDamage();

        if (Player == null || attackPoint == null || StatsManager.instance == null)
            return;

        Collider2D[] hitEnemies = Physics2D.OverlapCircleAll(
            attackPoint.position,
            StatsManager.instance.weaponRange,
            enemyLayer
        );

        HashSet<GameObject> damagedEnemies = new HashSet<GameObject>();

        foreach (Collider2D enemyCollider in hitEnemies)
        {
            GameObject enemy = enemyCollider.gameObject;

            if (damagedEnemies.Contains(enemy)) continue;
            damagedEnemies.Add(enemy);

            float distance = Vector2.Distance(Player.transform.position, enemy.transform.position);
            bool facingEachOther = Player.transform.localScale.x == -enemy.transform.localScale.x;

            if (distance <= StatsManager.instance.weaponRange + 0.5f && facingEachOther)
            {
                enemy.GetComponent<EnemyHealth>()?.changeHealth(-StatsManager.instance.damage);
                enemy.GetComponent<Enemy_Knockback>()?.Knockback(
                    Player.transform,
                    StatsManager.instance.knockbackForce,
                    StatsManager.instance.knockbackTime,
                    StatsManager.instance.stunTime
                );
            }
        }
    }


    public void FinishAttack()
    {
        animator.SetBool("isAttacking", false);
    }

    private void OnDrawGizmosSelected()
    {
        if (attackPoint == null || StatsManager.instance == null)
            return;

        Gizmos.color = Color.blue;
        Gizmos.DrawWireSphere(attackPoint.position, StatsManager.instance.weaponRange);
    }
}
