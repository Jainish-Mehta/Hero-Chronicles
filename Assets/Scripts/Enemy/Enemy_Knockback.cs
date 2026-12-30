using UnityEngine;
using System.Collections;

public class Enemy_Knockback : MonoBehaviour
{
    private Rigidbody2D rb;
    private Enemy_Movement enemy_Movement;
    private EnemyTierController tierController;
    private Coroutine knockbackRoutine;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        enemy_Movement = GetComponent<Enemy_Movement>();
        tierController = GetComponent<EnemyTierController>();
    }

    public void Knockback(Transform forceTransform, float knockbackForce, float knockbackTime, float stunTime)
    {
        if (!isActiveAndEnabled) return;

        if (tierController == null) tierController = GetComponent<EnemyTierController>();
        if (tierController != null && tierController.IsKnockbackImmune) return;

        EnemyStatusController status = GetComponent<EnemyStatusController>();
        if (status != null && status.IsFrozen) return;

        if (enemy_Movement != null)
            enemy_Movement.ChangeState(EnemyState.Knockback);

        if (knockbackRoutine != null) StopCoroutine(knockbackRoutine);
        knockbackRoutine = StartCoroutine(KnockbackCounter(knockbackTime, stunTime));

        if (rb != null && forceTransform != null)
        {
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            Vector2 direction = (Vector2)(transform.position - forceTransform.position);
            if (direction.sqrMagnitude < 0.0001f) direction = Vector2.right;
            rb.linearVelocity = direction.normalized * (knockbackForce / 2f);
        }
    }

    private IEnumerator KnockbackCounter(float knockbackTime, float stunTime)
    {
        yield return new WaitForSeconds(knockbackTime);
        if (rb != null) rb.linearVelocity = Vector2.zero;
        yield return new WaitForSeconds(stunTime);
        if (enemy_Movement != null) enemy_Movement.ChangeState(EnemyState.Idle, true);
        knockbackRoutine = null;
    }
}