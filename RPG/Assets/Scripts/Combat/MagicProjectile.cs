using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class MagicProjectile : MonoBehaviour
{
    public enum SpellKind { Fire, Ice }

    private SpellKind spellKind;
    private Vector2 direction = Vector2.right;
    private float speed = 9.5f;
    private float maxRange = 7.5f;
    private float hitRadius = 0.35f;
    private float aoeRadius = 1.6f;

    private int directAoeDamage;
    private float freezeDuration;
    private int chillDamagePerTick;

    private LayerMask enemyLayer;
    private Transform casterTransform;
    private SpriteRenderer casterSr;
    private Collider2D casterSolidCollider;
    private GameObject impactVfxPrefab;

    private Vector3 startPos;
    private bool hasImpacted;

    public void InitializeFire(
        Vector2 dir,
        Transform caster,
        LayerMask targetEnemyLayer,
        int damage,
        float radius,
        GameObject explosionPrefab,
        float moveSpeed = 9.5f,
        float range = 7.5f)
    {
        spellKind = SpellKind.Fire;
        directAoeDamage = damage;
        SetupCommon(dir, caster, targetEnemyLayer, radius, explosionPrefab, moveSpeed, range);
    }

    public void InitializeIce(
        Vector2 dir,
        Transform caster,
        LayerMask targetEnemyLayer,
        int impactDmg,
        float freezeSec,
        int chillTickDmg,
        float radius,
        GameObject ringBurstPrefab,
        float moveSpeed = 9f,
        float range = 4.5f)
    {
        spellKind = SpellKind.Ice;
        directAoeDamage = impactDmg;
        freezeDuration = freezeSec;
        chillDamagePerTick = chillTickDmg;
        SetupCommon(dir, caster, targetEnemyLayer, radius, ringBurstPrefab, moveSpeed, range);
    }

    private void SetupCommon(
        Vector2 dir,
        Transform caster,
        LayerMask targetEnemyLayer,
        float radius,
        GameObject impactPrefab,
        float moveSpeed,
        float range)
    {
        direction = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector2.right;
        casterTransform = caster;
        casterSr = caster != null ? (caster.GetComponent<SpriteRenderer>() ?? caster.GetComponentInChildren<SpriteRenderer>()) : null;
        casterSolidCollider = FindPrimarySolidCollider(caster);
        enemyLayer = targetEnemyLayer.value != 0 ? targetEnemyLayer : LayerMask.GetMask("Enemy");
        aoeRadius = radius;
        impactVfxPrefab = impactPrefab;
        speed = moveSpeed;
        maxRange = range;
        startPos = transform.position;

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);

        GetComponent<VfxAutoDestroy>()?.SyncSorting(casterSr, 3);
    }

    private void Update()
    {
        if (hasImpacted || PauseManager.IsPaused) return;

        float step = speed * Time.deltaTime;
        Vector3 prevPos = transform.position;
        Vector3 nextPos = prevPos + (Vector3)(direction * step);

        // Sweep path so fast projectiles never tunnel through enemies or walls
        RaycastHit2D[] pathHits = Physics2D.LinecastAll(prevPos, nextPos);
        foreach (RaycastHit2D hit in pathHits)
        {
            if (hit.collider == null) continue; if (hit.collider.isTrigger && !EnemyHealth.IsHitCollider(hit.collider)) continue;
            if (IsCasterOrIgnored(hit.collider)) continue;

            EnemyHealth eh = hit.collider.GetComponentInParent<EnemyHealth>();
            if (eh != null && !eh.IsDead)
            {
                if (Enemy_Movement.IsSameElevation(casterTransform, eh.transform))
                {
                    Detonate(hit.point);
                    return;
                }
                continue;
            }

            if (!hit.collider.isTrigger && IsSolidObstacle(hit.collider))
            {
                Detonate(hit.point);
                return;
            }
        }

        transform.position = nextPos;

        // Proximity overlap check for enemy hits
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, hitRadius, enemyLayer);
        foreach (Collider2D c in hits)
        {
            if (!EnemyHealth.IsHitCollider(c)) continue;
            EnemyHealth eh = c.GetComponentInParent<EnemyHealth>();
            if (eh != null && !eh.IsDead && Enemy_Movement.IsSameElevation(casterTransform, eh.transform))
            {
                Detonate(transform.position);
                return;
            }
        }

        if (Vector3.Distance(startPos, transform.position) >= maxRange)
        {
            Detonate(transform.position);
        }
    }

    private void Detonate(Vector2 impactPos)
    {
        if (hasImpacted) return;
        hasImpacted = true;

        // Play Fireball explosion boom on the exact frame the Fireball_Explosion VFX spawns!
        if (spellKind == SpellKind.Fire && SFXManager.Instance != null)
            SFXManager.Instance.PlayFireMagic();

        // Spawn AOE burst VFX scaled cleanly to the spell's AOE radius
        if (impactVfxPrefab != null)
        {
            GameObject vfx = Instantiate(impactVfxPrefab, new Vector3(impactPos.x, impactPos.y, 0f), Quaternion.identity);
            float scaleRatio = Mathf.Clamp(aoeRadius / 1.6f, 0.85f, 1.6f);
            vfx.transform.localScale *= scaleRatio;
            vfx.GetComponent<VfxAutoDestroy>()?.SyncSorting(casterSr, 4);
        }

        Collider2D[] aoeHits = Physics2D.OverlapCircleAll(impactPos, aoeRadius, enemyLayer);
        HashSet<EnemyHealth> affected = new HashSet<EnemyHealth>();

        foreach (Collider2D col in aoeHits)
        {
            if (!EnemyHealth.IsHitCollider(col)) continue;
            EnemyHealth eh = col.GetComponentInParent<EnemyHealth>();
            if (eh == null || eh.IsDead) continue;
            if (!Enemy_Movement.IsSameElevation(casterTransform, eh.transform)) continue;
            if (!affected.Add(eh)) continue;

            if (spellKind == SpellKind.Fire)
            {
                eh.changeHealth(-directAoeDamage, DamagePopupType.Fire);
                if (!eh.IsDead)
                {
                    EnemyStatusController.GetOrAdd(eh)?.TriggerImpactFlash(new Color(1f, 0.55f, 0.25f, 1f), 0.10f);
                    eh.GetComponent<Enemy_Movement>()?.AlertToAttacker(casterTransform);
                }
            }
            else
            {
                if (directAoeDamage > 0)
                    eh.changeHealth(-directAoeDamage, DamagePopupType.Ice);

                if (!eh.IsDead)
                {
                    EnemyStatusController status = EnemyStatusController.GetOrAdd(eh);
                    status?.ApplyFreezeAndChill(freezeDuration, chillDamagePerTick);
                    status?.TriggerImpactFlash(new Color(0.75f, 0.97f, 1f, 1f), 0.12f);
                    eh.GetComponent<Enemy_Movement>()?.AlertToAttacker(casterTransform);
                }
            }
        }

        Destroy(gameObject);
    }

    private bool IsCasterOrIgnored(Collider2D col)
    {
        if (casterTransform != null && (col.transform == casterTransform || col.transform.IsChildOf(casterTransform)))
            return true;
        if (col.CompareTag("NPC") || col.GetComponentInParent<NPC>() != null) return true;
        if (col.GetComponentInParent<Loot>() != null) return true;
        if (col.GetComponent<Arrow>() != null) return true;
        return false;
    }

    private bool IsSolidObstacle(Collider2D other)
    {
        if (casterSolidCollider != null && Physics2D.GetIgnoreCollision(casterSolidCollider, other))
            return true;

        string n = other.gameObject.name;
        if (n.IndexOf("Water", System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
        if (n.IndexOf("MountainBoundry", System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
        if (n.IndexOf("NonCollision", System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
        if (n.IndexOf("Exit", System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
        if (n.StartsWith("Island", System.StringComparison.OrdinalIgnoreCase)) return false;

        if (other is TilemapCollider2D || other is CompositeCollider2D) return true;

        return n.IndexOf("Collision", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               n.IndexOf("Tree", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               n.IndexOf("House", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               n.IndexOf("Wall", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
               n.IndexOf("Rock", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static Collider2D FindPrimarySolidCollider(Transform root)
    {
        if (root == null) return null;
        foreach (Collider2D c in root.GetComponentsInChildren<Collider2D>(true))
        {
            if (c != null && c.enabled && !c.isTrigger) return c;
        }
        return null;
    }
}