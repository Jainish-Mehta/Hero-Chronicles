using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class Player_Movement : MonoBehaviour
{
    public Rigidbody2D rb;
    public int facingDirection = 1;
    public Animator animator;

    private bool isKnockback;
    public bool isShooting;

    public Transform AttackPoint;

    public Player_Combat playerCombat;
    public Player_Spear playerSpear;

    private void Awake()
    {
        if (rb == null)
            rb = GetComponent<Rigidbody2D>();
    }

    private void Update()
    {
        if (!gameObject.activeInHierarchy) return;

        if (Keyboard.current.spaceKey.wasPressedThisFrame && playerCombat.enabled)
        {
            playerCombat.Attack();
        }
        if (Keyboard.current.spaceKey.wasPressedThisFrame && playerSpear.enabled)
        {
            playerSpear.Spearing();
        }
    }

    void FixedUpdate()
    {
        if (!gameObject.activeInHierarchy) return;

        if (isShooting)
        {
            rb.linearVelocity = Vector2.zero;
        }
        else if (!isKnockback)
        {
            float horizontal = Input.GetAxis("Horizontal");
            float vertical = Input.GetAxis("Vertical");
            if ((horizontal > 0 && transform.localScale.x < 0) || (horizontal < 0 && transform.localScale.x > 0))
            {
                Flip();
            }
            animator.SetFloat("horizontal", Mathf.Abs(horizontal));
            animator.SetFloat("vertical", Mathf.Abs(vertical));
            rb.linearVelocity = new Vector2(horizontal * StatsManager.instance.speed, vertical * StatsManager.instance.speed);
        }
    }

    void Flip()
    {
        facingDirection *= -1;
        transform.localScale = new Vector3(transform.localScale.x * -1, transform.localScale.y, transform.localScale.z);
    }

    public void Knockback(Transform enemy, float force, float stunTime)
    {
        if (!gameObject.activeInHierarchy) return;

        isKnockback = true;
        Vector2 direction = transform.position - enemy.position;
        rb.linearVelocity = direction.normalized * force;
        StartCoroutine(KnockbackCounter(stunTime));
    }

    IEnumerator KnockbackCounter(float duration)
    {
        if (!gameObject.activeInHierarchy) yield break;

        yield return new WaitForSeconds(duration);
        rb.linearVelocity = Vector2.zero;
        isKnockback = false;
    }
}
