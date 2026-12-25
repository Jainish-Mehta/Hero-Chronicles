using UnityEngine;
using System.Collections;

public class Enemy_Knockback : MonoBehaviour
{
    private Rigidbody2D rb;
    private Enemy_Movement enemy_Movement;
    private Coroutine knockbackRoutine;

    private void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        enemy_Movement = GetComponent<Enemy_Movement>();
    }

    public void Knockback(Transform forceTransform, float knockbackForce, float knockbackTime, float stunTime)
    {
        if (enemy_Movement != null)
            enemy_Movement.ChangeState(EnemyState.Knockback);

        if (knockbackRoutine != null)
            StopCoroutine(knockbackRoutine);

        knockbackRoutine = StartCoroutine(KnockbackCounter(knockbackTime, stunTime));

        if (rb != null && forceTransform != null)
        {
            Vector2 direction = transform.position - forceTransform.position;
            rb.linearVelocity = direction.normalized * (knockbackForce / 2f);
        }
    }

    private IEnumerator KnockbackCounter(float knockbackTime, float stunTime)
    {
        yield return new WaitForSeconds(knockbackTime);
        if (rb != null) rb.linearVelocity = Vector2.zero;
        yield return new WaitForSeconds(stunTime);
        if (enemy_Movement != null) enemy_Movement.ChangeState(EnemyState.Idle);
        knockbackRoutine = null;
    }
}
