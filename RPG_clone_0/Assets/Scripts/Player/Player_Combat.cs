using UnityEngine;
using System.Collections.Generic;
using Unity.Netcode; // Required

public class Player_Combat : NetworkBehaviour
{
    [Header("References")]
    public Transform attackPoint;
    public StatsUI statsUI;
    public LayerMask targetLayers; // Rename this to include "Player" and "Enemy" layers!
    public Animator animator;
    public GameObject Player; // Assign the root Player object here

    [Header("Settings")]
    public float attackCooldown = 1f;
    private float attackCooldownTimer;

    // Grab stats safely (fallback if StatsManager is missing)
    private float GetDamage() => StatsManager.instance != null ? StatsManager.instance.damage : 10;
    private float GetRange() => StatsManager.instance != null ? StatsManager.instance.weaponRange : 1.5f;
    private float GetKnockbackForce() => StatsManager.instance != null ? StatsManager.instance.knockbackForce : 5f;
    private float GetStunTime() => StatsManager.instance != null ? StatsManager.instance.stunTime : 0.2f;


    private void Update()
    {
        // Only the Owner (You) controls the cooldown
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
            // 1. Play animation locally immediately (Responsive)
            animator.SetBool("isAttacking", true);

            // 2. Optional: If you use NetworkAnimator, it syncs automatically.
            // If not, you might need a ServerRpc here to show others the animation.

            attackCooldownTimer = attackCooldown;
        }
    }

    // Called by Animation Event
    public void DealDamage()
    {
        // Only the Owner calculates hits.
        // We don't want the Server calculating hits because of lag/delay.
        if (!IsOwner) return;

        if (statsUI != null) statsUI.UpdateDamage();
        if (Player == null || attackPoint == null) return;

        // 1. Detect everything in range (Players AND Enemies)
        Collider2D[] hitTargets = Physics2D.OverlapCircleAll(
            attackPoint.position,
            GetRange(),
            targetLayers
        );

        HashSet<GameObject> damagedTargets = new HashSet<GameObject>();

        foreach (Collider2D targetCollider in hitTargets)
        {
            GameObject target = targetCollider.gameObject;

            // A. PREVENT FRIENDLY FIRE (Don't hit yourself)
            if (target == Player || target == gameObject) continue;

            if (damagedTargets.Contains(target)) continue;
            damagedTargets.Add(target);

            // B. CHECK FACING DIRECTION (Optional - Simplified for Network)
            // Ideally, remove this check for Multiplayer as lag can make "facing" messy.
            // If you really want it, ensure both players are synced perfectly.

            // C. HANDLE PLAYER VS PLAYER
            if (target.TryGetComponent<PlayerHealth>(out PlayerHealth pHealth))
            {
                // 1. Deal Damage (The script handles the RPC automatically)
                pHealth.ChangeHealth(-(int)GetDamage());

                // 2. Deal Knockback (Need to tell the specific client to move)
                if (target.TryGetComponent<NetworkObject>(out NetworkObject netObj))
                {
                    RequestKnockbackRpc(netObj.NetworkObjectId, Player.transform.position, GetKnockbackForce(), GetStunTime());
                }
            }

            // D. HANDLE PLAYER VS ENEMY (AI)
            else if (target.TryGetComponent<Enemy>(out Enemy enemyScript))
            {
                // Assume EnemyHealth is simple/local for now
                target.GetComponent<EnemyHealth>()?.changeHealth(-(int)GetDamage());

                target.GetComponent<Enemy_Knockback>()?.Knockback(
                    Player.transform,
                    GetKnockbackForce(),
                    0.2f, // Knockback time
                    GetStunTime()
                );
            }
        }
    }

    // --- NETWORKED KNOCKBACK LOGIC ---

    // 1. Owner tells Server: "I hit this guy, knock him back!"
    [Rpc(SendTo.Server)]
    private void RequestKnockbackRpc(ulong targetID, Vector3 sourcePos, float force, float duration)
    {
        // 2. Server tells Everyone: "If you are this guy, fly backwards!"
        ApplyKnockbackRpc(targetID, sourcePos, force, duration);
    }

    [Rpc(SendTo.Everyone)]
    private void ApplyKnockbackRpc(ulong targetID, Vector3 sourcePos, float force, float duration)
    {
        // Check if I am the target
        if (NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(targetID, out NetworkObject targetObj))
        {
            // Only the owner of the victim runs the physics (Client Authority)
            if (targetObj.IsOwner)
            {
                if (targetObj.TryGetComponent<Player_Movement>(out Player_Movement pc))
                {
                    // Calculate direction away from the attacker
                    // We reconstruct the transform logic here since we passed the position
                    pc.KnockbackFromNetwork(sourcePos, force, duration);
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
        Gizmos.color = Color.blue;
        Gizmos.DrawWireSphere(attackPoint.position, GetRange());
    }
}