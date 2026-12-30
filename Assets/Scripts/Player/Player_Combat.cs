using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class Player_Combat : NetworkBehaviour
{
    [Header("References")]
    public Transform attackPoint;
    public StatsUI statsUI;
    public LayerMask targetLayers; // Set to "Player" and "Enemy"
    public Animator animator;
    public GameObject Player; // Root Player object

    [Header("Settings")]
    public float attackCooldown = 1f;
    private float attackCooldownTimer;

    private bool IsOffline => NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening;
    private bool HasLocalControl => IsOffline || IsOwner;

    private int RollDamage(out bool isCrit)
    {
        if (StatsManager.instance != null)
            return StatsManager.instance.CalculateHitDamage(out isCrit);

        isCrit = false;
        return 1;
    }

    private float GetRange() => StatsManager.instance != null ? StatsManager.instance.weaponRange : 0.5f;
    private float GetKnockbackForce() => StatsManager.instance != null ? StatsManager.instance.knockbackForce : 5f;
    private float GetKnockbackTime() => StatsManager.instance != null ? StatsManager.instance.knockbackTime : 0.2f;
    private float GetStunTime() => StatsManager.instance != null ? StatsManager.instance.stunTime : 0.25f;

    private void Update()
    {
        if (!HasLocalControl) return;

        if (attackCooldownTimer > 0f)
        {
            attackCooldownTimer -= Time.deltaTime;
        }
    }

    public void Attack()
    {
        if (!HasLocalControl) return;

        if (attackCooldownTimer <= 0f)
        {
            if (animator != null) animator.SetBool("isAttacking", true);
            attackCooldownTimer = attackCooldown;
        }
    }

    // Called by Animation Event
    public void DealDamage()
    {
        if (!HasLocalControl) return;

        if (statsUI != null) statsUI.UpdateDamage();
        if (Player == null || attackPoint == null) return;

        Collider2D[] hitTargets = Physics2D.OverlapCircleAll(
            attackPoint.position,
            GetRange(),
            targetLayers
        );

        if (IsOffline)
        {
            HashSet<EnemyHealth> damagedEnemies = new HashSet<EnemyHealth>();

            foreach (Collider2D targetCollider in hitTargets)
            {
                if (!EnemyHealth.IsHitCollider(targetCollider)) continue;
                if (targetCollider.gameObject == Player) continue;

                EnemyHealth eHealth = targetCollider.GetComponentInParent<EnemyHealth>();
                if (eHealth != null &&
                    Enemy_Movement.IsSameElevation(Player.transform, eHealth.transform) &&
                    damagedEnemies.Add(eHealth))
                {
                    int dmg = RollDamage(out bool isCrit);
                    if (isCrit) Debug.Log($"[Combat] Sword CRIT for {dmg} damage!");

                    eHealth.changeHealth(-dmg, isCrit ? DamagePopupType.Crit : DamagePopupType.Normal);

                    EnemyStatusController.TryTriggerPlayerPoison(eHealth);
                    PlayerMagicController.NotifyWeaponHitEnemy(isRangedArrow: false);

                    Enemy_Knockback eKnock = eHealth.GetComponent<Enemy_Knockback>();
                    if (eKnock != null)
                    {
                        eKnock.Knockback(transform, GetKnockbackForce(), GetKnockbackTime(), GetStunTime());
                    }
                }
            }

            if (SFXManager.Instance != null)
            {
                if (damagedEnemies.Count > 0) SFXManager.Instance.PlaySwordHit();
                else SFXManager.Instance.PlayWeaponSwing();
            }
            return;
        }

        HashSet<ulong> damagedTargetIds = new HashSet<ulong>();

        foreach (Collider2D targetCollider in hitTargets)
        {
            if (!EnemyHealth.IsHitCollider(targetCollider)) continue;

            if (targetCollider.TryGetComponent<NetworkObject>(out NetworkObject targetNetObj))
            {
                ulong targetId = targetNetObj.NetworkObjectId;

                if (targetId == NetworkObjectId) continue;
                if (!Enemy_Movement.IsSameElevation(Player.transform, targetCollider.transform)) continue;
                if (!damagedTargetIds.Add(targetId)) continue;

                int dmg = RollDamage(out _);
                RequestHitServerRpc(targetId, dmg, GetKnockbackForce(), GetStunTime());
            }
        }

        if (SFXManager.Instance != null)
        {
            if (damagedTargetIds.Count > 0) SFXManager.Instance.PlaySwordHit();
            else SFXManager.Instance.PlayWeaponSwing();
        }
    }

    [ServerRpc]
    private void RequestHitServerRpc(ulong targetId, int damage, float kbForce, float stun)
    {
        if (NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(targetId, out NetworkObject targetNetObj))
        {
            GameObject target = targetNetObj.gameObject;

            if (target.TryGetComponent<PlayerHealth>(out PlayerHealth pHealth))
            {
                pHealth.ChangeHealth(-damage);

                if (target.TryGetComponent<Player_Movement>(out Player_Movement targetMovement))
                {
                    targetMovement.Knockback(transform, kbForce, stun);
                }
            }
            else if (target.TryGetComponent<EnemyHealth>(out EnemyHealth eHealth))
            {
                eHealth.changeHealth(-damage);

                if (target.TryGetComponent<Enemy_Knockback>(out Enemy_Knockback eKnock))
                {
                    eKnock.Knockback(transform, kbForce, GetKnockbackTime(), stun);
                }
            }
        }
    }

    public void FinishAttack()
    {
        if (animator != null) animator.SetBool("isAttacking", false);
    }

    private void OnDrawGizmosSelected()
    {
        if (attackPoint == null) return;
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(attackPoint.position, GetRange());
    }
}