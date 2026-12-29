using System;
using UnityEngine;

public class Enemy_Combat : MonoBehaviour
{
    public float damage = 3f;
    public float knockbackForce = 5f;
    public float stunTime = 0.3f;

    [Header("Melee Swing Hitbox")]
    public Transform attackPoint;
    public float attackRange = 0.75f;
    public bool useBoxHitbox = true;
    public Vector2 attackBoxSize = new Vector2(0.85f, 0.50f);
    public float maxVerticalOffset = 0.45f;
    public float hitCooldown = 0.6f;

    [Header("Hit Guards")]
    [Tooltip("Blocks damage unless the Animator is actively playing a clip whose name contains 'Attack'.")]
    public bool requireAttackClip = true;

    [Tooltip("Prevents hitting a player who dodged behind or above/below the flame arc.")]
    public bool requireTargetInFront = true;

    [Tooltip("Prevents hitting a player standing on a different elevation floor.")]
    public bool requireSameElevation = true;
    public int elevationSortingThreshold = 15;

    [Tooltip("Keep ON to sync hits directly to the Attack Animation Event baked at 0.80s on Enemy_Torch_Attack.")]
    public bool useAnimationEvent = true;

    [Header("Debug")]
    public bool logAttackChecks = false;

    private float nextHitTime;
    private bool hasHitThisSwing;
    private Enemy_Movement enemyMovement;
    private EnemyHealth enemyHealth;
    private Animator animator;

    private void Awake()
    {
        enemyMovement = GetComponent<Enemy_Movement>();
        enemyHealth = GetComponent<EnemyHealth>();
        animator = GetComponent<Animator>() ?? GetComponentInChildren<Animator>();

        if (attackPoint == null)
        {
            attackPoint = transform.Find("AttackPoint");
        }
    }

    public void BeginAttackSwing()
    {
        hasHitThisSwing = false;
    }

    public void PerformSwingHit()
    {
        TrySwingHit("Coroutine");
    }

    // Fired by Animation Event 'Attack' at t=0.80s on Enemy_Torch_Attack
    public void Attack()
    {
        if (!useAnimationEvent) return;
        TrySwingHit("AnimEvent");
    }

    private void TrySwingHit(string source)
    {
        if (hasHitThisSwing) return;
        if (enemyHealth != null && enemyHealth.IsDead) return;

        EnemyStatusController status = GetComponent<EnemyStatusController>();
        if (status != null && status.IsIncapacitated) return;

        if (enemyMovement != null && enemyMovement.CurrentState != EnemyState.Attacking)
        {
            if (logAttackChecks)
                Debug.Log($"[Enemy_Combat] Blocked {source} on {name}: EnemyState is {enemyMovement.CurrentState}");
            return;
        }

        bool isAttackClip = IsPlayingAttackClip(out string activeClip, out float normTime);
        if (requireAttackClip && !isAttackClip)
        {
            if (logAttackChecks)
                Debug.LogWarning($"[Enemy_Combat] Blocked {source} on {name}: Animator is playing '{activeClip}', NOT an Attack clip!");
            return;
        }

        Vector2 origin = attackPoint != null ? (Vector2)attackPoint.position : (Vector2)transform.position;
        float moveRange = enemyMovement != null ? enemyMovement.attackRange : 1.0f;
        float effectiveReach = Mathf.Max(attackRange, moveRange + 0.30f);
        Vector2 effectiveBox = new Vector2(
            Mathf.Max(attackBoxSize.x, moveRange * 1.35f),
            Mathf.Max(attackBoxSize.y, 1.15f));

        Collider2D[] hits = useBoxHitbox
            ? Physics2D.OverlapBoxAll(origin, effectiveBox, 0f)
            : Physics2D.OverlapCircleAll(origin, effectiveReach);

        foreach (Collider2D hit in hits)
        {
            if (hit == null || hit.isTrigger) continue;

            GameObject playerObj = ResolvePlayerObject(hit);
            if (playerObj != null)
            {
                if (requireSameElevation && !Enemy_Movement.IsSameElevation(transform, playerObj.transform, elevationSortingThreshold))
                    continue;

                if (requireTargetInFront && !IsTargetInsideFlameArc(playerObj.transform, origin))
                    continue;

                if (DealHitToPlayer(playerObj))
                {
                    hasHitThisSwing = true;
                    if (logAttackChecks)
                        Debug.Log("[Enemy_Combat] " + name + " HIT " + playerObj.name + " via " + source + " for " + damage + " dmg.");
                }
                return;
            }

            EscortCompanion escortComp = hit.GetComponentInParent<EscortCompanion>();
            if (escortComp != null && escortComp.IsVulnerableToEnemies)
            {
                if (requireSameElevation && !Enemy_Movement.IsSameElevation(transform, escortComp.transform, elevationSortingThreshold))
                    continue;

                if (requireTargetInFront && !IsTargetInsideFlameArc(escortComp.transform, origin))
                    continue;

                if (Time.time >= nextHitTime)
                {
                    nextHitTime = Time.time + hitCooldown;
                    escortComp.TakeDamage(Mathf.Max(1, Mathf.RoundToInt(damage)), transform);
                    hasHitThisSwing = true;
                }
                return;
            }
        }

        // Foot-capsule fallback: if player is within melee reach & facing arc, land the hit reliably
        GameObject taggedP = GameObject.FindGameObjectWithTag("Player");
        if (taggedP != null && taggedP.activeInHierarchy)
        {
            if (!requireSameElevation || Enemy_Movement.IsSameElevation(transform, taggedP.transform, elevationSortingThreshold))
            {
                float distToPlayer = Vector2.Distance(transform.position, taggedP.transform.position);
                if (distToPlayer <= effectiveReach && (!requireTargetInFront || IsTargetInsideFlameArc(taggedP.transform, origin)))
                {
                    if (DealHitToPlayer(taggedP))
                    {
                        hasHitThisSwing = true;
                        return;
                    }
                }
            }
        }

        if (logAttackChecks)
            Debug.Log($"[Enemy_Combat] {name} swing ({source}, t={normTime:F2}) missed at {origin}.");
    }

    private bool IsTargetInsideFlameArc(Transform target, Vector2 origin)
    {
        float facingDir = transform.localScale.x >= 0f ? 1f : -1f;
        float dx = target.position.x - transform.position.x;
        float dy = Mathf.Abs(target.position.y - origin.y);
        float allowedDy = Mathf.Max(maxVerticalOffset, 0.72f);

        return (dx * facingDir) >= -0.35f && dy <= allowedDy;
    }

    private bool IsPlayingAttackClip(out string activeClipName, out float normalizedTime)
    {
        activeClipName = "None";
        normalizedTime = 0f;

        if (animator == null) return false;

        AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(0);
        normalizedTime = stateInfo.normalizedTime;

        AnimatorClipInfo[] clips = animator.GetCurrentAnimatorClipInfo(0);
        if (clips == null || clips.Length == 0 || clips[0].clip == null) return false;

        activeClipName = clips[0].clip.name;
        return activeClipName.IndexOf("Attack", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static GameObject ResolvePlayerObject(Collider2D col)
    {
        if (col == null) return null;
        if (col.CompareTag("Player")) return col.gameObject;
        if (col.attachedRigidbody != null && col.attachedRigidbody.CompareTag("Player"))
            return col.attachedRigidbody.gameObject;
        return null;
    }

    private bool DealHitToPlayer(GameObject playerObj)
    {
        if (Time.time < nextHitTime) return false;
        nextHitTime = Time.time + hitCooldown;

        PlayerHealth health = playerObj.GetComponent<PlayerHealth>() ?? playerObj.GetComponentInParent<PlayerHealth>();
        if (health != null)
        {
            health.ChangeHealth(-(int)damage);
        }

        Player_Movement playerMove = playerObj.GetComponent<Player_Movement>() ?? playerObj.GetComponentInParent<Player_Movement>();
        if (playerMove != null)
        {
            playerMove.Knockback(transform, knockbackForce, stunTime);
        }

        return true;
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 origin = attackPoint != null ? attackPoint.position : transform.position;
        Gizmos.color = Color.yellow;
        if (useBoxHitbox)
            Gizmos.DrawWireCube(origin, new Vector3(attackBoxSize.x, attackBoxSize.y, 0f));
        else
            Gizmos.DrawWireSphere(origin, attackRange);
    }
}