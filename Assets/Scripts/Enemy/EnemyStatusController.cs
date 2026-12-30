using System.Collections;
using UnityEngine;

public class EnemyStatusController : MonoBehaviour
{
    [Header("Visual Tints")]
    public Color frozenTint = new Color(0.55f, 0.90f, 1f, 1f);
    public Color chilledTint = new Color(0.75f, 0.93f, 1f, 1f);
    public Color stunnedTint = new Color(1f, 0.95f, 0.45f, 1f);
    public Color poisonedTint = new Color(0.80f, 0.45f, 1f, 1f);

    [Header("Debug")]
    public bool logStatusEvents = true;

    private static float nextGlobalPoisonTime;
    public static float PoisonCooldownTotal { get; private set; }
    public static float PoisonCooldownRemaining => Mathf.Max(0f, nextGlobalPoisonTime - Time.time);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticTimers()
    {
        nextGlobalPoisonTime = 0f;
        PoisonCooldownTotal = 0f;
    }

    private EnemyHealth enemyHealth;
    private Enemy_Movement enemyMovement;
    private EnemyTierController tierController;
    private Rigidbody2D rb;
    private Animator animator;
    private SpriteRenderer spriteRenderer;
    private Color originalColor = Color.white;

    private float freezeTimer;
    private float chillSlowTimer;
    private float chillSlowMultiplier = 1f;
    private float stunTimer;

    private float poisonTimer;
    private float poisonTickAccum;
    private int poisonDps;
    private float poisonLifestealRatio;
    private float lifestealCarry;

    private Coroutine chillDotRoutine;
    private Coroutine poisonLoopDelayRoutine;
    private GameObject activePoisonLoopVfx;
    private GameObject activeFreezeCrystalVfx;

    public bool IsFrozen => freezeTimer > 0f;
    public bool IsStunned => stunTimer > 0f;
    public bool IsPoisoned => poisonTimer > 0f;
    public bool IsChilled => chillSlowTimer > 0f;
    public bool IsIncapacitated => IsFrozen || IsStunned;
    public float MoveSpeedMultiplier => IsChilled ? chillSlowMultiplier : 1f;

    private void Awake()
    {
        enemyHealth = GetComponent<EnemyHealth>();
        enemyMovement = GetComponent<Enemy_Movement>();
        tierController = GetComponent<EnemyTierController>();
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>() ?? GetComponentInChildren<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>() ?? GetComponentInChildren<SpriteRenderer>();

        if (spriteRenderer != null)
            originalColor = spriteRenderer.color;
    }

    private void Update()
    {
        if (enemyHealth != null && enemyHealth.IsDead)
        {
            ClearAllEffects();
            return;
        }

        float dt = Time.deltaTime;
        bool visualsDirty = false;

        if (freezeTimer > 0f)
        {
            freezeTimer -= dt;
            if (rb != null) rb.linearVelocity = Vector2.zero;

            if (freezeTimer <= 0f)
            {
                freezeTimer = 0f;
                EndFreeze();
                visualsDirty = true;
            }
        }

        if (stunTimer > 0f)
        {
            stunTimer -= dt;
            if (rb != null) rb.linearVelocity = Vector2.zero;

            if (stunTimer <= 0f)
            {
                stunTimer = 0f;
                visualsDirty = true;
            }
        }

        if (chillSlowTimer > 0f)
        {
            chillSlowTimer -= dt;
            if (chillSlowTimer <= 0f)
            {
                chillSlowTimer = 0f;
                chillSlowMultiplier = 1f;
                visualsDirty = true;
            }
        }

        if (poisonTimer > 0f)
        {
            poisonTimer -= dt;
            poisonTickAccum += dt;

            if (poisonTickAccum >= 1f)
            {
                poisonTickAccum -= 1f;
                DealPoisonTick();
            }

            if (poisonTimer <= 0f)
            {
                poisonTimer = 0f;
                EndPoison();
                visualsDirty = true;
            }
        }

        if (visualsDirty)
            RefreshTint();
    }

    private void LateUpdate()
    {
        float parentSign = transform.lossyScale.x < 0f ? -1f : 1f;
        KeepPositiveScaleX(activePoisonLoopVfx, parentSign);
        KeepPositiveScaleX(activeFreezeCrystalVfx, parentSign);
    }

    private void OnDestroy()
    {
        ClearAllEffects();
    }

    public static EnemyStatusController GetOrAdd(EnemyHealth target)
    {
        if (target == null) return null;
        EnemyStatusController ctrl = target.GetComponent<EnemyStatusController>();
        if (ctrl == null) ctrl = target.gameObject.AddComponent<EnemyStatusController>();
        return ctrl;
    }

    public static bool TryTriggerPlayerPoison(EnemyHealth target)
    {
        if (target == null || target.IsDead) return false;
        if (StatsManager.instance == null || StatsManager.instance.poisonSkillRank <= 0) return false;
        if (Time.time < nextGlobalPoisonTime) return false;

        SkillManager.GetPoisonStats(
            StatsManager.instance.poisonSkillRank,
            out int dps,
            out float duration,
            out float lifestealRatio,
            out float icd
        );

        PoisonCooldownTotal = icd;
        nextGlobalPoisonTime = Time.time + icd;

        EnemyStatusController ctrl = GetOrAdd(target);
        if (ctrl != null)
            ctrl.ApplyPoison(dps, duration, lifestealRatio);

        return true;
    }

    public void ApplyPoison(int dps, float duration, float lifestealRatio)
    {
        if (enemyHealth == null || enemyHealth.IsDead) return;

        bool wasPoisoned = IsPoisoned;
        poisonDps = Mathf.Max(1, dps);
        poisonLifestealRatio = Mathf.Clamp01(lifestealRatio);
        poisonTimer = Mathf.Max(poisonTimer, duration);

        if (!wasPoisoned)
        {
            poisonTickAccum = 0f;
            lifestealCarry = 0f;
        }

        if (SFXManager.Instance != null) SFXManager.Instance.PlayPoisonProc();

        SkillManager sm = SkillManager.Instance;
        if (sm != null && sm.poisonSplashPrefab != null)
        {
            Vector3 center = GetSpriteCenter();
            GameObject splash = Instantiate(sm.poisonSplashPrefab, center, Quaternion.identity);
            splash.GetComponent<VfxAutoDestroy>()?.SyncSorting(spriteRenderer, 3);
        }

        if (activePoisonLoopVfx == null && poisonLoopDelayRoutine == null && sm != null && sm.poisonLoopPrefab != null)
        {
            poisonLoopDelayRoutine = StartCoroutine(SpawnPoisonLoopDelayed(sm.poisonLoopPrefab, 0.26f));
        }

        RefreshTint();

        if (logStatusEvents)
            Debug.Log($"[Status] '{name}' POISONED: {poisonDps} DPS for {duration:0.#}s ({poisonLifestealRatio * 100f:0}% lifesteal, ICD {PoisonCooldownTotal:0.#}s).");
    }

    public void ApplyFreezeAndChill(
        float freezeDuration,
        int chillDamagePerTick,
        int chillTicks = 3,
        float chillTickInterval = 0.5f,
        float postFreezeSlowMultiplier = 0.65f,
        float postFreezeSlowDuration = 2.5f)
    {
        if (enemyHealth == null || enemyHealth.IsDead) return;

        if (tierController == null) tierController = GetComponent<EnemyTierController>();
        if (tierController != null && tierController.IsFreezeAndStunImmune)
        {
            // Boss is immune to all Freeze/Stun locks & slow, but still takes Ice Chill DoT damage
            if (chillDotRoutine != null) StopCoroutine(chillDotRoutine);
            if (chillDamagePerTick > 0 && chillTicks > 0)
                chillDotRoutine = StartCoroutine(RunChillTicks(chillDamagePerTick, chillTicks, chillTickInterval));

            FloatingDamageManager.SpawnStatus(enemyHealth.GetPopupAnchor(), "FREEZE IMMUNE", new Color(0.75f, 0.93f, 1f, 1f));
            if (logStatusEvents)
                Debug.Log($"[Status] '{name}' (Boss) BLOCKED Freeze/Slow (still takes Chill DoT {chillDamagePerTick}x{chillTicks}).");
            return;
        }

        bool wasFrozen = IsFrozen;
        freezeTimer = Mathf.Max(freezeTimer, freezeDuration);
        chillSlowMultiplier = Mathf.Clamp(postFreezeSlowMultiplier, 0.25f, 1f);
        chillSlowTimer = Mathf.Max(chillSlowTimer, freezeTimer + postFreezeSlowDuration);
        if (!wasFrozen && SFXManager.Instance != null) SFXManager.Instance.PlayIceFreeze();

        enemyMovement?.InterruptForStatus();
        if (rb != null) rb.linearVelocity = Vector2.zero;
        if (animator != null) animator.speed = 0f;

        SkillManager sm = SkillManager.Instance;
        if (activeFreezeCrystalVfx == null && sm != null && sm.iceCrystalFreezePrefab != null)
        {
            Vector3 feetPos = GetSpriteFeet();
            activeFreezeCrystalVfx = Instantiate(sm.iceCrystalFreezePrefab, feetPos, Quaternion.identity, transform);
            activeFreezeCrystalVfx.GetComponent<VfxAutoDestroy>()?.SyncSorting(spriteRenderer, 2);
        }

        if (chillDotRoutine != null) StopCoroutine(chillDotRoutine);
        if (chillDamagePerTick > 0 && chillTicks > 0)
            chillDotRoutine = StartCoroutine(RunChillTicks(chillDamagePerTick, chillTicks, chillTickInterval));

        RefreshTint();

        if (logStatusEvents)
            Debug.Log($"[Status] '{name}' FROZEN for {freezeDuration:0.##}s + Chill ({chillDamagePerTick}x{chillTicks}).");
    }

    public void ApplyStun(float duration)
    {
        if (enemyHealth == null || enemyHealth.IsDead || duration <= 0f) return;

        if (tierController == null) tierController = GetComponent<EnemyTierController>();
        if (tierController != null && tierController.IsFreezeAndStunImmune)
        {
            FloatingDamageManager.SpawnStatus(enemyHealth.GetPopupAnchor(), "STUN IMMUNE", new Color(1f, 0.94f, 0.55f, 1f));
            if (logStatusEvents)
                Debug.Log($"[Status] '{name}' (Boss) BLOCKED Stun.");
            return;
        }

        stunTimer = Mathf.Max(stunTimer, duration);
        enemyMovement?.InterruptForStatus();
        if (rb != null) rb.linearVelocity = Vector2.zero;

        RefreshTint();

        if (logStatusEvents)
            Debug.Log($"[Status] '{name}' STUNNED for {duration:0.##}s.");
    }

    public void ClearAllStatusEffects()
    {
        ClearAllEffects();
        RefreshTint();
    }

    private void DealPoisonTick()
    {
        if (enemyHealth == null || enemyHealth.IsDead) return;

        enemyHealth.changeHealth(-poisonDps, DamagePopupType.Poison);

        if (StatsManager.instance != null && poisonLifestealRatio > 0f)
        {
            lifestealCarry += poisonDps * poisonLifestealRatio;
            int healInt = Mathf.FloorToInt(lifestealCarry);
            if (healInt > 0)
            {
                lifestealCarry -= healInt;
                StatsManager.instance.UpdateHealth(healInt);
                if (logStatusEvents)
                    Debug.Log($"[Status] Poison Lifesteal healed Player +{healInt} HP.");
            }
        }
    }

    private IEnumerator RunChillTicks(int dmgPerTick, int ticks, float interval)
    {
        for (int i = 0; i < ticks; i++)
        {
            yield return new WaitForSeconds(interval);
            if (enemyHealth == null || enemyHealth.IsDead) yield break;
            enemyHealth.changeHealth(-dmgPerTick, DamagePopupType.Ice);
        }
        chillDotRoutine = null;
    }

    private void EndFreeze()
    {
        if (animator != null) animator.speed = 1f;

        if (activeFreezeCrystalVfx != null)
        {
            Destroy(activeFreezeCrystalVfx);
            activeFreezeCrystalVfx = null;
        }

        if (SFXManager.Instance != null) SFXManager.Instance.PlayIceShatter();

        SkillManager sm = SkillManager.Instance;
        if (sm != null && sm.iceCrystalShatterPrefab != null)
        {
            GameObject shatter = Instantiate(sm.iceCrystalShatterPrefab, GetSpriteFeet(), Quaternion.identity);
            shatter.GetComponent<VfxAutoDestroy>()?.SyncSorting(spriteRenderer, 2);
        }
    }

    private void EndPoison()
    {
        if (poisonLoopDelayRoutine != null) { StopCoroutine(poisonLoopDelayRoutine); poisonLoopDelayRoutine = null; }
        if (activePoisonLoopVfx != null)
        {
            Destroy(activePoisonLoopVfx);
            activePoisonLoopVfx = null;
        }
    }

    private IEnumerator SpawnPoisonLoopDelayed(GameObject loopPrefab, float delay)
    {
        yield return new WaitForSeconds(delay);
        poisonLoopDelayRoutine = null;

        if (enemyHealth == null || enemyHealth.IsDead || !IsPoisoned || activePoisonLoopVfx != null)
            yield break;

        Vector3 loopPos = GetSpriteCenter() + new Vector3(0f, 0.05f, 0f);
        activePoisonLoopVfx = Instantiate(loopPrefab, loopPos, Quaternion.identity, transform);
        activePoisonLoopVfx.GetComponent<VfxAutoDestroy>()?.SyncSorting(spriteRenderer, 2);
    }

    private void ClearAllEffects()
    {
        if (poisonLoopDelayRoutine != null) { StopCoroutine(poisonLoopDelayRoutine); poisonLoopDelayRoutine = null; }
        if (chillDotRoutine != null)
        {
            StopCoroutine(chillDotRoutine);
            chillDotRoutine = null;
        }

        if (animator != null) animator.speed = 1f;

        if (activePoisonLoopVfx != null)
        {
            Destroy(activePoisonLoopVfx);
            activePoisonLoopVfx = null;
        }

        if (activeFreezeCrystalVfx != null)
        {
            Destroy(activeFreezeCrystalVfx);
            activeFreezeCrystalVfx = null;
        }

        freezeTimer = 0f;
        stunTimer = 0f;
        chillSlowTimer = 0f;
        poisonTimer = 0f;
    }

    private void RefreshTint()
    {
        if (spriteRenderer == null) return;

        if (IsFrozen) spriteRenderer.color = frozenTint;
        else if (IsStunned) spriteRenderer.color = stunnedTint;
        else if (IsPoisoned) spriteRenderer.color = poisonedTint;
        else if (IsChilled) spriteRenderer.color = chilledTint;
        else spriteRenderer.color = originalColor;
    }

    private Vector3 GetSpriteCenter()
    {
        return spriteRenderer != null ? spriteRenderer.bounds.center : transform.position;
    }

    private Coroutine flashRoutine;

    public void TriggerImpactFlash(Color flashColor, float duration = 0.12f)
    {
        if (spriteRenderer == null || !gameObject.activeInHierarchy) return;
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(FlashRoutine(flashColor, duration));
    }

    private IEnumerator FlashRoutine(Color flashColor, float duration)
    {
        spriteRenderer.color = flashColor;
        yield return new WaitForSeconds(duration);
        flashRoutine = null;
        RefreshTint();
    }

    public Vector3 GetActualFeetPosition()
    {
        Collider2D[] cols = GetComponentsInChildren<Collider2D>(true);
        foreach (Collider2D c in cols)
        {
            if (c != null && c.enabled && !c.isTrigger)
                return new Vector3(c.bounds.center.x, c.bounds.min.y + 0.04f, transform.position.z);
        }
        return transform.position + new Vector3(0f, -0.35f, 0f);
    }

    private Vector3 GetSpriteFeet() => GetActualFeetPosition();

    private static void KeepPositiveScaleX(GameObject vfx, float parentSign)
    {
        if (vfx == null) return;
        Vector3 ls = vfx.transform.localScale;
        float absX = Mathf.Abs(ls.x);
        if (absX > 0f && !Mathf.Approximately(ls.x, absX * parentSign))
            vfx.transform.localScale = new Vector3(absX * parentSign, ls.y, ls.z);
    }
}