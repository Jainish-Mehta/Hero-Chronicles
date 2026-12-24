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

    private float GetDamage() => StatsManager.instance != null ? StatsManager.instance.damage : 1f;
    private float GetRange() => StatsManager.instance != null ? StatsManager.instance.weaponRange : 0.5f;
    private float GetKnockbackForce() => StatsManager.instance != null ? StatsManager.instance.knockbackForce : 5f;
    private float GetKnockbackTime() => StatsManager.instance != null ? StatsManager.instance.knockbackTime : 0.2f;
    private float GetStunTime() => StatsManager.instance != null ? StatsManager.instance.stunTime : 0.2f;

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
                if (targetCollider.isTrigger) continue;
                if (targetCollider.gameObject == Player) continue;

                EnemyHealth eHealth = targetCollider.GetComponentInParent<EnemyHealth>();
                if (eHealth != null && damagedEnemies.Add(eHealth))
                {
                    eHealth.changeHealth(-(int)GetDamage());

                    Enemy_Knockback eKnock = eHealth.GetComponent<Enemy_Knockback>();
                    if (eKnock != null)
                    {
                        eKnock.Knockback(transform, GetKnockbackForce(), GetKnockbackTime(), GetStunTime());
                    }
                }
            }
            return;
        }

        HashSet<ulong> damagedTargetIds = new HashSet<ulong>();

        foreach (Collider2D targetCollider in hitTargets)
        {
            if (targetCollider.isTrigger) continue;

            if (targetCollider.TryGetComponent<NetworkObject>(out NetworkObject targetNetObj))
            {
                ulong targetId = targetNetObj.NetworkObjectId;

                if (targetId == NetworkObjectId) continue;
                if (!damagedTargetIds.Add(targetId)) continue;

                RequestHitServerRpc(targetId, (int)GetDamage(), GetKnockbackForce(), GetStunTime());
            }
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
