using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMagicController : MonoBehaviour
{
    [Header("References (Auto-Wired)")]
    public Player_Movement playerMovement;
    public SpriteRenderer playerSpriteRenderer;
    public LayerMask enemyLayer;

    [Header("Circular Mobile Buttons (Auto-Wired)")]
    public MagicSkillButtonUI fireButton;
    public MagicSkillButtonUI iceButton;
    public MagicSkillButtonUI thunderButton;

    [Header("Anti-Spam & Targeting")]
    public float globalCastLock = 1.5f;
    public float autoAimRange = 4.5f;
    public float projectileMaxRange = 4.5f;
    public float thunderStrikeRange = 4.2f;
    public float projectileSpawnOffset = 0.55f;

    [Header("Debug")]
    public bool logCasts = true;

    private float fireReadyTime;
    private float fireTotalCd = 7f;
    private float iceReadyTime;
    private float iceTotalCd = 13f;
    private float thunderReadyTime;
    private float thunderTotalCd = 10f;
    private float gcdReadyTime;

    private void Awake()
    {
        if (playerMovement == null) playerMovement = GetComponent<Player_Movement>();
        if (playerSpriteRenderer == null) playerSpriteRenderer = GetComponent<SpriteRenderer>() ?? GetComponentInChildren<SpriteRenderer>();
        if (enemyLayer.value == 0) enemyLayer = LayerMask.GetMask("Enemy");
    }

    private void Start()
    {
        fireButton?.Bind(this);
        iceButton?.Bind(this);
        thunderButton?.Bind(this);
        RefreshButtonVisibility();
    }

    private void OnEnable()
    {
        SkillManager.OnSkillRankChanged += OnSkillRankChanged;
    }

    private void OnDisable()
    {
        SkillManager.OnSkillRankChanged -= OnSkillRankChanged;
    }

    private void OnSkillRankChanged(SkillCategory cat, int rank)
    {
        RefreshButtonVisibility();
    }

    public void RefreshButtonVisibility()
    {
        fireButton?.RefreshVisibility();
        iceButton?.RefreshVisibility();
        thunderButton?.RefreshVisibility();
    }

    private void Update()
    {
        UpdateCooldownUIs();

        if (PauseManager.IsPaused) return;
        if (Keyboard.current == null) return;

        // PC Editor test hotkeys (no conflict with WASD / 1-3 / E / X / Esc)
        if (Keyboard.current.qKey.wasPressedThisFrame) CastFire();
        if (Keyboard.current.fKey.wasPressedThisFrame) CastIce();
        if (Keyboard.current.rKey.wasPressedThisFrame) CastThunder();
    }

    private void UpdateCooldownUIs()
    {
        float now = Time.time;
        float gcdRem = Mathf.Max(0f, gcdReadyTime - now);

        UpdateSingleButton(fireButton, Mathf.Max(0f, fireReadyTime - now), fireTotalCd, gcdRem);
        UpdateSingleButton(iceButton, Mathf.Max(0f, iceReadyTime - now), iceTotalCd, gcdRem);
        UpdateSingleButton(thunderButton, Mathf.Max(0f, thunderReadyTime - now), thunderTotalCd, gcdRem);
    }

    private void UpdateSingleButton(MagicSkillButtonUI btn, float spellRem, float spellTotal, float gcdRem)
    {
        if (btn == null || !btn.gameObject.activeSelf) return;

        if (spellRem >= gcdRem)
            btn.UpdateCooldownVisual(spellRem, spellTotal);
        else
            btn.UpdateCooldownVisual(gcdRem, globalCastLock);
    }

    public void CastSkill(SkillCategory category)
    {
        switch (category)
        {
            case SkillCategory.FireMagic: CastFire(); break;
            case SkillCategory.IceMagic: CastIce(); break;
            case SkillCategory.ThunderMagic: CastThunder(); break;
        }
    }

    public void CastFire()
    {
        if (PauseManager.IsPaused || StatsManager.instance == null || SkillManager.Instance == null) return;
        int rank = StatsManager.instance.fireMagicRank;
        if (rank <= 0 || Time.time < fireReadyTime || Time.time < gcdReadyTime) return;

        SkillManager.GetFireStats(rank, out int damage, out float cd, out float aoeRadius);
        fireTotalCd = cd;
        fireReadyTime = Time.time + cd;
        gcdReadyTime = Time.time + globalCastLock;

        Vector2 aimDir = ResolveCastDirection(autoAimRange);
        Vector3 spawnPos = transform.position + (Vector3)(aimDir * projectileSpawnOffset);

        GameObject prefab = SkillManager.Instance.fireballProjectilePrefab;
        if (prefab == null)
        {
            Debug.LogWarning("[Magic] Fireball_Projectile prefab is missing on SkillManager.");
            return;
        }

        GameObject projObj = Instantiate(prefab, spawnPos, Quaternion.identity);
        MagicProjectile proj = projObj.GetComponent<MagicProjectile>() ?? projObj.AddComponent<MagicProjectile>();
        proj.InitializeFire(aimDir, transform, enemyLayer, damage, aoeRadius, SkillManager.Instance.fireballExplosionPrefab, 9.5f, projectileMaxRange);

        if (logCasts)
            Debug.Log($"[Magic] Cast Fireball (Rank {rank}: {damage} Dmg, {aoeRadius:0.#} AOE, {cd:0.#}s CD).");
    }

    public void CastIce()
    {
        if (PauseManager.IsPaused || StatsManager.instance == null || SkillManager.Instance == null) return;
        int rank = StatsManager.instance.iceMagicRank;
        if (rank <= 0 || Time.time < iceReadyTime || Time.time < gcdReadyTime) return;

        SkillManager.GetIceStats(rank, out int impactDamage, out float freezeSec, out int chillTickDmg, out float cd, out float aoeRadius);
        iceTotalCd = cd;
        iceReadyTime = Time.time + cd;
        gcdReadyTime = Time.time + globalCastLock;

        Vector2 aimDir = ResolveCastDirection(autoAimRange);
        Vector3 spawnPos = transform.position + (Vector3)(aimDir * projectileSpawnOffset);

        GameObject prefab = SkillManager.Instance.iceProjectilePrefab;
        if (prefab == null)
        {
            Debug.LogWarning("[Magic] Ice_Projectile prefab is missing on SkillManager.");
            return;
        }

        GameObject projObj = Instantiate(prefab, spawnPos, Quaternion.identity);
        MagicProjectile proj = projObj.GetComponent<MagicProjectile>() ?? projObj.AddComponent<MagicProjectile>();
        proj.InitializeIce(aimDir, transform, enemyLayer, impactDamage, freezeSec, chillTickDmg, aoeRadius, SkillManager.Instance.iceRingBurstPrefab, 9f, projectileMaxRange);

        if (logCasts)
            Debug.Log($"[Magic] Cast Ice Shard (Rank {rank}: {impactDamage} Hit + {chillTickDmg}Ãƒâ€”3 Chill, {freezeSec:0.##}s Freeze, {cd:0.#}s CD).");
    }

    public void CastThunder()
    {
        if (PauseManager.IsPaused || StatsManager.instance == null || SkillManager.Instance == null) return;
        int rank = StatsManager.instance.thunderMagicRank;
        if (rank <= 0 || Time.time < thunderReadyTime || Time.time < gcdReadyTime) return;

        SkillManager.GetThunderStats(rank, out int damage, out float stunSec, out float cd, out float aoeRadius);
        thunderTotalCd = cd;
        thunderReadyTime = Time.time + cd;
        gcdReadyTime = Time.time + globalCastLock;

        EnemyHealth primaryTarget = FindNearestEnemy(thunderStrikeRange);
        Vector2 strikePos;
        if (primaryTarget != null)
        {
            EnemyStatusController targetStatus = EnemyStatusController.GetOrAdd(primaryTarget);
            strikePos = targetStatus != null
                ? (Vector2)targetStatus.GetActualFeetPosition()
                : (Vector2)primaryTarget.transform.position + new Vector2(0f, -0.35f);
        }
        else
        {
            Vector2 dir = ResolveCastDirection(0f);
            strikePos = (Vector2)transform.position + dir * 2.2f;
        }

        if (SkillManager.Instance.thunderStrikePrefab != null)
        {
            GameObject bolt = Instantiate(SkillManager.Instance.thunderStrikePrefab, new Vector3(strikePos.x, strikePos.y, 0f), Quaternion.identity);
            float scaleRatio = Mathf.Clamp(aoeRadius / 1.8f, 1.0f, 1.45f);
            bolt.transform.localScale *= scaleRatio;
            bolt.GetComponent<VfxAutoDestroy>()?.SyncSorting(playerSpriteRenderer, 5);
        }

        Collider2D[] hits = Physics2D.OverlapCircleAll(strikePos, aoeRadius, enemyLayer);
        HashSet<EnemyHealth> affected = new HashSet<EnemyHealth>();

        foreach (Collider2D col in hits)
        {
            if (!EnemyHealth.IsHitCollider(col)) continue;
            EnemyHealth eh = col.GetComponentInParent<EnemyHealth>();
            if (eh == null || eh.IsDead) continue;
            if (!Enemy_Movement.IsSameElevation(transform, eh.transform)) continue;
            if (!affected.Add(eh)) continue;

            eh.changeHealth(-damage, DamagePopupType.Thunder);
            if (!eh.IsDead)
            {
                EnemyStatusController status = EnemyStatusController.GetOrAdd(eh);
                status?.ApplyStun(stunSec);
                status?.TriggerImpactFlash(new Color(1f, 0.98f, 0.7f, 1f), 0.14f);
                eh.GetComponent<Enemy_Movement>()?.AlertToAttacker(transform);
            }
        }

        if (logCasts)
            Debug.Log($"[Magic] Cast Thunder Drop (Rank {rank}: {damage} Dmg, {stunSec:0.##}s Stun, {aoeRadius:0.#} AOE, {cd:0.#}s CD).");
    }

    private Vector2 ResolveCastDirection(float seekRange)
    {
        // 1. Prefer nearest same-elevation enemy when within seekRange
        if (seekRange > 0.1f)
        {
            EnemyHealth nearest = FindNearestEnemy(seekRange);
            if (nearest != null)
            {
                Vector2 toEnemy = (Vector2)(nearest.transform.position - transform.position);
                if (toEnemy.sqrMagnitude > 0.001f) return toEnemy.normalized;
            }
        }

        // 2. Otherwise use active joystick or WASD aim
        if (playerMovement != null && playerMovement.joystick != null)
        {
            Vector2 joy = new Vector2(playerMovement.joystick.Horizontal, playerMovement.joystick.Vertical);
            if (joy.sqrMagnitude > 0.04f) return joy.normalized;
        }

        if (Keyboard.current != null)
        {
            float x = 0f, y = 0f;
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) x -= 1f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) x += 1f;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) y -= 1f;
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) y += 1f;
            Vector2 kb = new Vector2(x, y);
            if (kb.sqrMagnitude > 0.01f) return kb.normalized;
        }

        // 3. Fallback to facing direction
        int facing = playerMovement != null ? playerMovement.facingDirection : 1;
        return Vector2.right * (facing >= 0 ? 1f : -1f);
    }

    private EnemyHealth FindNearestEnemy(float range)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, range, enemyLayer);
        EnemyHealth best = null;
        float bestDistSq = float.MaxValue;

        foreach (Collider2D col in hits)
        {
            if (!EnemyHealth.IsHitCollider(col)) continue;
            EnemyHealth eh = col.GetComponentInParent<EnemyHealth>();
            if (eh == null || eh.IsDead) continue;
            if (!Enemy_Movement.IsSameElevation(transform, eh.transform)) continue;

            float dSq = ((Vector2)(eh.transform.position - transform.position)).sqrMagnitude;
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = eh;
            }
        }

        return best;
    }
}