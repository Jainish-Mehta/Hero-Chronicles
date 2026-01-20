using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public class Player_Spear : MonoBehaviour
{
    public Transform attackPoint;
    public StatsUI statsUI;
    public LayerMask enemyLayer;

    public Animator animator;
    public float attackCooldown = 1f;
    private float attackCooldownTimer;

    //public Player_Spear playerSpear;
    public GameObject Player;

    private void Update()
    {
        if (attackCooldownTimer > 0)
        {
            attackCooldownTimer -= Time.deltaTime;
        }
    }

    // Called from Player_Movement.AttackButton()
    public void Attack()
    {
        Spearing(); // triggers the animation
    }


    public void Spearing()
    {
        if (attackCooldownTimer <= 0)
        {
            animator.SetBool("isSpearing", true);
            attackCooldownTimer = attackCooldown;
        }
    }

    private void OnEnable()
    {
        animator.SetLayerWeight(0, 0);
        animator.SetLayerWeight(2, 1);
    }

    private void OnDisable()
    {
        animator.SetLayerWeight(0, 1);
        animator.SetLayerWeight(2, 0);
    }

    public void DealSpearDamage()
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


    public void FinishSpearing()
    {
        animator.SetBool("isSpearing", false);
    }
}
