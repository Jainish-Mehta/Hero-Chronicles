using System;
using UnityEngine;
using UnityEngine.Tilemaps;

public class Arrow : MonoBehaviour
{
    public Rigidbody2D rb;
    public Vector2 direction = Vector2.right;
    public float lifespan = 3f;
    public float speed = 12f;

    public LayerMask enemyLayer;
    public LayerMask obstacleLayer;

    [Header("Terrain Obstacles")]
    [Tooltip("Allows arrows to stick in solid Default-layer Terrain tilemaps (CollisionLow/High, Tree) and buildings.")]
    public bool collideWithDefaultTerrainObstacles = true;

    public SpriteRenderer sr;
    public Sprite buriedSprite;

    public float knockbackForce = 5f;
    public float knockbackDuration = 0.2f;
    public float stunTime = 0.3f;

    [Header("Debug")]
    public bool logObstacleHits = true;

    private bool hasHit;
    private bool isInitialized;
    private Collider2D col;
    private GameObject shooter;
    private Collider2D shooterSolidCollider;

    private void Awake()
    {
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        col = GetComponent<Collider2D>();

        // Trigger collider prevents Unity physics from jamming arrows on ignored Default-layer colliders
        if (col != null) col.isTrigger = true;
    }

    public void Initialize(Vector2 shootDirection, GameObject shooterObj)
    {
        shooter = shooterObj;
        shooterSolidCollider = FindPrimarySolidCollider(shooterObj);
        direction = shootDirection.sqrMagnitude > 0.001f ? shootDirection.normalized : Vector2.right;
        isInitialized = true;

        IgnoreShooterCollisions(shooterObj);
        RotateArrow(direction);

        // Guard against point-blank tunneling if player is standing pressed against a cliff or tree
        if (shooterObj != null)
            CheckImmediateLaunchPath(shooterObj.transform.position, transform.position);

        if (!hasHit)
            Launch(direction);
    }

    private void Start()
    {
        if (!isInitialized)
        {
            Vector2 dir = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector2.right;
            RotateArrow(dir);
            Launch(dir);
        }

        Destroy(gameObject, lifespan);
    }

    private void Launch(Vector2 dir)
    {
        if (rb != null)
        {
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.linearVelocity = dir * speed;
        }
    }

    private void CheckImmediateLaunchPath(Vector2 from, Vector2 to)
    {
        if (Vector2.SqrMagnitude(to - from) < 0.0001f) return;

        RaycastHit2D[] hits = Physics2D.LinecastAll(from, to);
        foreach (RaycastHit2D hit in hits)
        {
            if (hit.collider == null || hit.collider == col) continue;
            if (HandleHit(hit.collider, hit.point))
                return;
        }
    }

    private static Collider2D FindPrimarySolidCollider(GameObject obj)
    {
        if (obj == null) return null;
        foreach (Collider2D c in obj.GetComponentsInChildren<Collider2D>(true))
        {
            if (c != null && c.enabled && !c.isTrigger) return c;
        }
        return null;
    }

    private void IgnoreShooterCollisions(GameObject shooterObj)
    {
        if (col == null || shooterObj == null) return;

        foreach (Collider2D shooterCol in shooterObj.GetComponentsInChildren<Collider2D>(true))
        {
            if (shooterCol != null)
            {
                Physics2D.IgnoreCollision(col, shooterCol, true);
            }
        }
    }

    private void RotateArrow(Vector2 dir)
    {
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        HandleHit(other, null);
    }

    public void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision != null) HandleHit(collision.collider, null);
    }

    private bool HandleHit(Collider2D other, Vector2? impactPoint)
    {
        if (hasHit || other == null) return false; if (other.isTrigger && !EnemyHealth.IsHitCollider(other)) return false;

        // Never hit shooter, other arrows, NPCs, or ground loot
        if (shooter != null && (other.gameObject == shooter || other.transform.IsChildOf(shooter.transform)))
            return false;

        if (other.GetComponent<Arrow>() != null) return false;
        if (other.CompareTag("NPC") || other.GetComponentInParent<NPC>() != null) return false;
        if (other.GetComponentInParent<Loot>() != null) return false;

        // 1. Enemy hit (solid body collider only)
        if ((enemyLayer.value & (1 << other.gameObject.layer)) > 0)
        {
            hasHit = true;
            if (impactPoint.HasValue)
                transform.position = new Vector3(impactPoint.Value.x, impactPoint.Value.y, transform.position.z);

            bool isCrit = false;
            int dmg = StatsManager.instance != null
                ? StatsManager.instance.CalculateHitDamage(out isCrit)
                : 4;
            float appliedStun = StatsManager.instance != null ? StatsManager.instance.stunTime : stunTime;

            if (isCrit) Debug.Log($"[Combat] Arrow CRIT for {dmg} damage!");

            EnemyHealth eHealth = other.GetComponentInParent<EnemyHealth>();
            if (eHealth != null)
            {
                eHealth.changeHealth(-dmg, isCrit ? DamagePopupType.Crit : DamagePopupType.Normal);
                EnemyStatusController.TryTriggerPlayerPoison(eHealth);
                PlayerMagicController.NotifyWeaponHitEnemy(isRangedArrow: true);
            }
            if (SFXManager.Instance != null) SFXManager.Instance.PlayArrowHit();
            other.GetComponentInParent<Enemy_Knockback>()?.Knockback(transform, knockbackForce, knockbackDuration, appliedStun);
            AttachToTarget(other.transform);
            return true;
        }   

        // 2. Solid world / mountain / tree / building obstacle hit
        if (!other.isTrigger && IsObstacleCollider(other))
        {
            hasHit = true;
            if (impactPoint.HasValue)
                transform.position = new Vector3(impactPoint.Value.x, impactPoint.Value.y, transform.position.z);

            if (logObstacleHits)
            {
                Debug.Log($"[Arrow] Stuck on '{other.gameObject.name}' (Layer={LayerMask.LayerToName(other.gameObject.layer)}) at {transform.position}");
            }
            if (SFXManager.Instance != null) SFXManager.Instance.PlayArrowThunk();
            AttachToTarget(other.transform);
            return true;
        }

        return false;
    }

    private bool IsObstacleCollider(Collider2D other)
    {
        if (ShouldIgnoreDefaultCollider(other)) return false;

        if ((obstacleLayer.value & (1 << other.gameObject.layer)) > 0)
            return true;

        if (!collideWithDefaultTerrainObstacles || other.gameObject.layer != 0)
            return false;

        if (other is TilemapCollider2D || other is CompositeCollider2D)
            return true;

        string n = other.gameObject.name;
        return n.IndexOf("Collision", StringComparison.OrdinalIgnoreCase) >= 0 ||
               n.IndexOf("Tree", StringComparison.OrdinalIgnoreCase) >= 0 ||
               n.IndexOf("House", StringComparison.OrdinalIgnoreCase) >= 0 ||
               n.IndexOf("Wall", StringComparison.OrdinalIgnoreCase) >= 0 ||
               n.IndexOf("Rock", StringComparison.OrdinalIgnoreCase) >= 0 ||
               n.IndexOf("QuestBoard", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private bool ShouldIgnoreDefaultCollider(Collider2D other)
    {
        // Respect player's current elevation state (e.g., lets elevated players shoot down off cliffs)
        if (shooterSolidCollider != null && Physics2D.GetIgnoreCollision(shooterSolidCollider, other))
            return true;

        string n = other.gameObject.name;
        if (n.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        if (n.IndexOf("MountainBoundry", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        if (n.IndexOf("NonCollision", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        if (n.IndexOf("Exit", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        if (n.StartsWith("Island", StringComparison.OrdinalIgnoreCase)) return true;

        return false;
    }

    private void AttachToTarget(Transform target)
    {
        if (col != null) col.enabled = false;
        if (sr != null && buriedSprite != null) sr.sprite = buriedSprite;
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            rb.simulated = false;
        }
        transform.SetParent(target);
    }
}