using UnityEngine;
using System.Collections;

public class Enemy_Knockback : MonoBehaviour
{
    private Rigidbody2D rb;
    private Enemy_Movement enemy_Movement;

    private void Start()
    {
        rb= GetComponent<Rigidbody2D>();
        enemy_Movement = GetComponent<Enemy_Movement>();
    }

    public void Knockback(Transform playerTransform,float knockbackForce,float knockbackTime,float stunTime)
    {
        enemy_Movement.ChangeState(EnemyState.Knockback);
        StartCoroutine(KnockbackCounter(knockbackTime,stunTime));
        Vector2 direction = transform.position - playerTransform.position;
        rb.linearVelocity = direction.normalized * knockbackForce/2;
        //Debug.Log("Enemy Knockback applied");
    }

    IEnumerator KnockbackCounter(float knockbackTime,float stunTime)
    {
        yield return new WaitForSeconds(knockbackTime);
        rb.linearVelocity = Vector2.zero;
        yield return new WaitForSeconds(stunTime);
        enemy_Movement.ChangeState(EnemyState.Idle);
    }
}