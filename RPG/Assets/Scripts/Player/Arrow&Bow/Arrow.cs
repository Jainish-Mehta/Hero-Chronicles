using UnityEngine;

public class Arrow : MonoBehaviour
{
    public Rigidbody2D rb;
    public Vector2 direction = Vector2.right;
    public float lifespan = 3f;
    public float speed = 12f;

    public LayerMask enemyLayer;
    public LayerMask obstacleLayer;

    public SpriteRenderer sr;
    public Sprite buriedSprite;

    public float knockbackForce = 5f;
    public float knockbackDuration = 0.2f;
    public float stunTime = 0.3f;

    private bool hasHit;
    private Collider2D col;

    private void Awake()
    {
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        col = GetComponent<Collider2D>();
    }

    private void Start()
    {
        Vector2 dir = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector2.right;
        if (rb != null) rb.linearVelocity = dir * speed;
        RotateArrow(dir);
        Destroy(gameObject, lifespan);
    }

    private void RotateArrow(Vector2 dir)
    {
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    public void OnCollisionEnter2D(Collision2D collision)
    {
        if (hasHit) return;

        if ((enemyLayer.value & (1 << collision.gameObject.layer)) > 0)
        {
            hasHit = true;
            int dmg = StatsManager.instance != null ? StatsManager.instance.damage : 4;
            collision.gameObject.GetComponent<EnemyHealth>()?.changeHealth(-dmg);
            collision.gameObject.GetComponent<Enemy_Knockback>()?.Knockback(transform, knockbackForce, knockbackDuration, stunTime);
            AttachToTarget(collision.gameObject.transform);
        }
        else if ((obstacleLayer.value & (1 << collision.gameObject.layer)) > 0)
        {
            hasHit = true;
            AttachToTarget(collision.gameObject.transform);
        }
    }

    private void AttachToTarget(Transform target)
    {
        if (col != null) col.enabled = false;
        if (sr != null && buriedSprite != null) sr.sprite = buriedSprite;
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.bodyType = RigidbodyType2D.Kinematic;
        }
        transform.SetParent(target);
    }
}
