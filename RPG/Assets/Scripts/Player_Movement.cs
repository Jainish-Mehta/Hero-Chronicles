using UnityEngine;
using UnityEngine.InputSystem; // New Input System namespace

public class Player_Movement : MonoBehaviour
{
    public float speed = 5f;
    public Rigidbody2D rb;
    public int facingDirection = 1; // 1 for right, -1 for left

    public Animator anim;
    void FixedUpdate()
    {
        float horizontal = Input.GetAxis("Horizontal");
        float vertical = Input.GetAxis("Vertical");
        if (horizontal > 0 && transform.localScale.x < 0 || horizontal < 0 && transform.localScale.x > 0)
        {
            Flip();
        }
        anim.SetFloat("horizontal", Mathf.Abs(horizontal));
        anim.SetFloat("vertical", Mathf.Abs(vertical));
        rb.linearVelocity = new Vector2(horizontal * speed, vertical * speed);
    }
    void Flip()
    {
        facingDirection *= -1;
        transform.localScale = new Vector3(transform.localScale.x * -1, transform.localScale.y, transform.localScale.z);
    }
}
