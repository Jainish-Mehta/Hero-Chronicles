using System.Collections.Generic;
using UnityEngine;

public class Player_Spear : MonoBehaviour
{
    public Transform attackPoint;
    public StatsUI statsUI;
    public LayerMask enemyLayer;

    public Animator animator;
    public float attackCooldown = 1f;
    private float attackCooldownTimer;

    public GameObject Player;

    private void Awake()
    {
        if (Player == null) Player = gameObject;
        if (animator == null) animator = GetComponent<Animator>();
        if (attackPoint == null) attackPoint = transform.Find("AttackPoint");
        if (enemyLayer.value == 0) enemyLayer = LayerMask.GetMask("Enemy");
    }

    private void Update()
    {
        if (attackCooldownTimer > 0f)
            attackCooldownTimer -= Time.deltaTime;
    }

    // Called from Player_Movement.AttackButton()
    public void Attack()
    {
        Spearing();
    }

    public void Spearing()
    {
        if (attackCooldownTimer <= 0f && animator != null)
        {
            animator.SetBool("isSpearing", true);
            attackCooldownTimer = attackCooldown;
        }
    }

    private void OnEnable()
    {
        if (animator != null && animator.layerCount > 2)
            animator.SetLayerWeight(2, 1f);
    }

    private void OnDisable()
    {
        if (animator != null)
        {
            animator.SetBool("isSpearing", false);
            if (animator.layerCount > 2) animator.SetLayerWeight(2, 0f);
        }
    }

    // Animation Event
    public void DealSpearDamage()
    {
        statsUI?.UpdateDamage();

        if (Player == null || attackPoint == null || StatsManager.instance == null)
            return;

        Collider2D[] hitEnemies = Physics2D.OverlapCircleAll(
            attackPoint.position,
            StatsManager.instance.weaponRange,
            enemyLayer
        );

        HashSet<EnemyHealth> damagedEnemies = new HashSet<EnemyHealth>();

        foreach (Collider2D enemyCollider in hitEnemies)
        {
            if (!EnemyHealth.IsHitCollider(enemyCollider)) continue;
            if (enemyCollider.gameObject == Player) continue;

            EnemyHealth eHealth = enemyCollider.GetComponentInParent<EnemyHealth>();
            if (eHealth != null &&
                Enemy_Movement.IsSameElevation(Player.transform, eHealth.transform) &&
                damagedEnemies.Add(eHealth))
            {
                int dmg = StatsManager.instance.CalculateHitDamage(out bool isCrit);
                if (isCrit) Debug.Log($"[Combat] Spear CRIT for {dmg} damage!");

                eHealth.changeHealth(-dmg, isCrit ? DamagePopupType.Crit : DamagePopupType.Normal);
                EnemyStatusController.TryTriggerPlayerPoison(eHealth);
                PlayerMagicController.NotifyWeaponHitEnemy(isRangedArrow: false);
                eHealth.GetComponent<Enemy_Knockback>()?.Knockback(
                    Player.transform,
                    StatsManager.instance.knockbackForce,
                    StatsManager.instance.knockbackTime,
                    StatsManager.instance.stunTime
                );
            }
        }

        if (SFXManager.Instance != null)
        {
            if (damagedEnemies.Count > 0) SFXManager.Instance.PlaySwordHit();
            else SFXManager.Instance.PlayWeaponSwing();
        }
    }

    // Animation Event
    public void FinishSpearing()
    {
        if (animator != null) animator.SetBool("isSpearing", false);
    }
}