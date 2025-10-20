using UnityEngine;
using System.Collections;

public class Player_Combat : MonoBehaviour
{
    public Transform attackPoint;
    public StatsUI statsUI;
    public LayerMask enemyLayer;

    

    public Animator animator;
    public float attackCooldown = 1f;
    private float attackCooldownTimer;

    public GameObject Player;
    public GameObject Enemy;

    private void Update()
    {
        if(attackCooldownTimer > 0)
        {
            attackCooldownTimer -= Time.deltaTime;
        }
    }

    public void Attack()
    {
        if(attackCooldownTimer<=0)
        {
            animator.SetBool("isAttacking", true);
            attackCooldownTimer = attackCooldown;
        }
    }

    public void DealDamage()
    {
        StatsManager.instance.damage += 1;
        statsUI.UpdateDamage();
        if (Player == null || Enemy == null)
        {
            return;
        }
        if(Vector2.Distance(Player.transform.position, Enemy.transform.position) > StatsManager.instance.weaponRange)
        {
            return;
        }
        else if(Vector2.Distance(Player.transform.position, Enemy.transform.position) <= StatsManager.instance.weaponRange+0.5 && Player.transform.localScale.x == -Enemy.transform.localScale.x)
        {
            Enemy.GetComponent<EnemyHealth>()?.changeHealth(-StatsManager.instance.damage);
            Enemy.GetComponent<Enemy_Knockback>()?.Knockback(Player.transform, StatsManager.instance.knockbackForce, StatsManager.instance.knockbackTime, StatsManager.instance.stunTime);
        }
    }


    public void FinishAttack()
    {
        animator.SetBool("isAttacking", false);
    }

    private void OnDrawGizmosSelected()
    {
        if (transform == null)
            return;
        Gizmos.color = Color.blue;
        Gizmos.DrawWireSphere(attackPoint.position, StatsManager.instance.weaponRange);
    }
}
