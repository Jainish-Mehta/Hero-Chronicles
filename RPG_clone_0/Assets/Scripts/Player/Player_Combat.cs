using UnityEngine;
using System.Collections.Generic;
using Unity.Netcode;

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

    // Stats Retrieval
    private float GetDamage() => StatsManager.instance != null ? StatsManager.instance.damage : 1;
    private float GetRange() => StatsManager.instance != null ? StatsManager.instance.weaponRange : 0.5f;
    private float GetKnockbackForce() => StatsManager.instance != null ? StatsManager.instance.knockbackForce : 5f;
    private float GetStunTime() => StatsManager.instance != null ? StatsManager.instance.stunTime : 0.2f;

    private void Update()
    {
        if (!IsOwner) return;

        if (attackCooldownTimer > 0)
        {
            attackCooldownTimer -= Time.deltaTime;
        }
    }

    public void Attack()
    {
        if (!IsOwner) return;

        if (attackCooldownTimer <= 0)
        {
            animator.SetBool("isAttacking", true);
            attackCooldownTimer = attackCooldown;
        }
    }

    // Called by Animation Event on the 'Visuals' child via a Bridge script
    public void DealDamage()
    {
        if (!IsOwner) return;

        if (statsUI != null) statsUI.UpdateDamage();
        if (Player == null || attackPoint == null) return;

        // Detect targets locally for instant feedback
        Collider2D[] hitTargets = Physics2D.OverlapCircleAll(
            attackPoint.position,
            GetRange(),
            targetLayers
        );

        HashSet<ulong> damagedTargetIds = new HashSet<ulong>();

        foreach (Collider2D targetCollider in hitTargets)
        {
            // Get the NetworkObject to identify the target uniquely across the network
            if (targetCollider.TryGetComponent<NetworkObject>(out NetworkObject targetNetObj))
            {
                ulong targetId = targetNetObj.NetworkObjectId;

                // Prevent hitting yourself or double-hitting the same frame
                if (targetId == NetworkObjectId) continue;
                if (damagedTargetIds.Contains(targetId)) continue;
                damagedTargetIds.Add(targetId);

                // IMPORTANT: Tell the Server that we hit someone
                RequestHitServerRpc(targetId, (int)GetDamage(), GetKnockbackForce(), GetStunTime());
            }
        }
    }

    [ServerRpc]
    private void RequestHitServerRpc(ulong targetId, int damage, float kbForce, float stun)
    {
        // The Server finds the real object using the ID
        if (NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(targetId, out NetworkObject targetNetObj))
        {
            GameObject target = targetNetObj.gameObject;

            // A. PLAYER TARGET
            if (target.TryGetComponent<PlayerHealth>(out PlayerHealth pHealth))
            {
                // Server has authority to change health
                pHealth.ChangeHealth(-damage);

                if (target.TryGetComponent<Player_Movement>(out Player_Movement targetMovement))
                {
                    // Apply knockback from the Server
                    targetMovement.Knockback(this.transform, kbForce, stun);
                }
            }
            // B. ENEMY TARGET
            else if (target.TryGetComponent<EnemyHealth>(out EnemyHealth eHealth))
            {
                eHealth.changeHealth(-damage);

                if (target.TryGetComponent<Enemy_Knockback>(out Enemy_Knockback eKnock))
                {
                    eKnock.Knockback(this.transform, kbForce, 0.2f, stun);
                }
            }
        }
    }

    public void FinishAttack()
    {
        animator.SetBool("isAttacking", false);
    }

    private void OnDrawGizmosSelected()
    {
        if (attackPoint == null) return;
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(attackPoint.position, GetRange());
    }
}