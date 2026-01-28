using UnityEngine;
using System.Collections;

public class Arrow : MonoBehaviour
{
    public Rigidbody2D rb;
    public Vector2 direction = Vector2.right;
    public float lifespan = 3f;
    public float speed;

    public LayerMask enemyLayer;
    public LayerMask obstacleLayer;

    public SpriteRenderer sr;
    public Sprite buriedSprite;

    public float knockbackForce = 5f;
    public float knockbackDuration = 0.2f;
    public float stunTime = 0.3f;
    void Start()
    {
        rb.linearVelocity = direction.normalized * speed;
        RotateArrow();
        Destroy(gameObject, lifespan);
    }

    private void RotateArrow()
    {
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(new Vector3(0, 0, angle));
    }

    public void OnCollisionEnter2D(Collision2D collision)
    {
        if((enemyLayer.value & (1<< collision.gameObject.layer)) > 0)
        {
            collision.gameObject.GetComponent<EnemyHealth>()?.changeHealth(-StatsManager.instance.damage);
            collision.gameObject.GetComponent<Enemy_Knockback>()?.Knockback(transform,knockbackForce, knockbackDuration, stunTime);
            AttachToTarget(collision.gameObject.transform);
        }
        else if((obstacleLayer.value & (1<< collision.gameObject.layer)) > 0)
        {
            AttachToTarget(collision.gameObject.transform);
        }
    }

    private void AttachToTarget(Transform target)
    {
        sr.sprite = buriedSprite;
        rb.linearVelocity = Vector2.zero;
        rb.bodyType = RigidbodyType2D.Kinematic;

        transform.SetParent(target);
    }
}
