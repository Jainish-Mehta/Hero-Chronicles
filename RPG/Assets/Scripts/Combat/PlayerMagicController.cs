using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class PlayerMagicController : MonoBehaviour
{
    public static PlayerMagicController Instance { get; private set; }
    public static event Action<float, float> OnEnergyChanged;

    [Header("References (Auto-Wired)")]
    public Player_Movement playerMovement;
    public SpriteRenderer playerSpriteRenderer;
    public LayerMask enemyLayer;

    [Header("Circular Mobile Buttons (Auto-Wired)")]
    public MagicSkillButtonUI fireButton;
    public MagicSkillButtonUI iceButton;
    public MagicSkillButtonUI thunderButton;

    [Header("Anti-Spam Combat Energy (Weapon Hits Recharge)")]
    public float maxEnergy = 100f;
    public float currentEnergy = 100f;
    [Tooltip("Slow passive trickle out of combat; weapon hits are the main recharge source.")]
    public float passiveEnergyPerSecond = 2.0f;
    public float fireEnergyCost = 35f;
    public float iceEnergyCost = 40f;
    public float thunderEnergyCost = 45f;

    [Header("Energy Recharge Rewards")]
    public float meleeHitEnergyGain = 14f;
    public float bowHitEnergyGain = 10f;
    public float normalKillEnergyGain = 12f;
    public float eliteKillEnergyGain = 20f;
    public float bossKillEnergyGain = 35f;

    [Header("Targeting & Global Cast Lock")]
    public float globalCastLock = 1.25f;
    public float autoAimRange = 4.5f;
    public float projectileMaxRange = 4.5f;
    public float thunderStrikeRange = 4.2f;
    public float projectileSpawnOffset = 0.55f;

    [Header("Debug")]
    public bool logCasts = true;

    private float fireReadyTime;
    private float fireTotalCd = 6f;
    private float iceReadyTime;
    private float iceTotalCd = 9f;
    private float thunderReadyTime;
    private float thunderTotalCd = 8f;
    private float gcdReadyTime;
    private float lastMagicDenyTime = -10f;

    // Runtime-built slim Energy Bar inside Game UI (auto-hides with HUD)
    private GameObject energyBarRoot;
    private Image energyFillImage;
    private RectTransform energyFillRect;
    private TMP_Text energyLabelText;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        OnEnergyChanged = null;
    }

    private void Awake()
    {
        Instance = this;
        currentEnergy = Mathf.Clamp(currentEnergy, 0f, maxEnergy);

        if (playerMovement == null) playerMovement = GetComponent<Player_Movement>();
        if (playerSpriteRenderer == null)
        {
            playerSpriteRenderer = GetComponent<SpriteRenderer>();
            if (playerSpriteRenderer == null) playerSpriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }
        if (enemyLayer.value == 0) enemyLayer = LayerMask.GetMask("Enemy");
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        if (fireButton != null) fireButton.Bind(this);
        if (iceButton != null) iceButton.Bind(this);
        if (thunderButton != null) thunderButton.Bind(this);

        BuildEnergyHudBarIfPossible();
        RefreshButtonVisibility();
        RefreshEnergyBarUI();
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
        RefreshEnergyBarUI();
    }

    public bool HasAnyMagicUnlocked()
    {
        if (StatsManager.instance == null) return false;
        return StatsManager.instance.fireMagicRank > 0 ||
               StatsManager.instance.iceMagicRank > 0 ||
               StatsManager.instance.thunderMagicRank > 0;
    }

    public void RefreshButtonVisibility()
    {
        if (fireButton != null) fireButton.RefreshVisibility();
        if (iceButton != null) iceButton.RefreshVisibility();
        if (thunderButton != null) thunderButton.RefreshVisibility();
        RefreshEnergyBarUI();
    }

    public void GainEnergy(float amount)
    {
        if (amount <= 0f) return;
        float prev = currentEnergy;
        currentEnergy = Mathf.Clamp(currentEnergy + amount, 0f, maxEnergy);
        if (!Mathf.Approximately(prev, currentEnergy))
        {
            OnEnergyChanged?.Invoke(currentEnergy, maxEnergy);
            RefreshEnergyBarUI();
        }
    }

    public static void NotifyWeaponHitEnemy(bool isRangedArrow)
    {
        if (Instance == null) return;
        Instance.GainEnergy(isRangedArrow ? Instance.bowHitEnergyGain : Instance.meleeHitEnergyGain);
    }

    public static void NotifyEnemyKilled(EnemyTier tier)
    {
        if (Instance == null) return;
        float gain = tier == EnemyTier.Boss
            ? Instance.bossKillEnergyGain
            : (tier == EnemyTier.Elite ? Instance.eliteKillEnergyGain : Instance.normalKillEnergyGain);
        Instance.GainEnergy(gain);
    }

    private void PlayMagicDenyThrottled()
    {
        if (Time.unscaledTime - lastMagicDenyTime < 0.40f) return;
        lastMagicDenyTime = Time.unscaledTime;
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiDeny();
    }

    private bool TrySpendEnergy(float cost)
    {
        if (currentEnergy + 0.01f < cost) return false;
        currentEnergy = Mathf.Clamp(currentEnergy - cost, 0f, maxEnergy);
        OnEnergyChanged?.Invoke(currentEnergy, maxEnergy);
        RefreshEnergyBarUI();
        return true;
    }

    private void Update()
    {
        if (!PauseManager.IsPaused && currentEnergy < maxEnergy && passiveEnergyPerSecond > 0f)
        {
            currentEnergy = Mathf.Min(maxEnergy, currentEnergy + passiveEnergyPerSecond * Time.deltaTime);
            RefreshEnergyBarUI();
        }

        UpdateCooldownUIs();

        if (PauseManager.IsPaused) return;
        if (UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen) return;
        if (Keyboard.current == null) return;

        // Unified magic hotkeys: Q = Fire, E = Ice, R = Thunder (F is always Interact)
        if (Keyboard.current.qKey.wasPressedThisFrame) CastFire();
        if (Keyboard.current.eKey.wasPressedThisFrame) CastIce();
        if (Keyboard.current.rKey.wasPressedThisFrame) CastThunder();
    }

    private void UpdateCooldownUIs()
    {
        float now = Time.time;
        float gcdRem = Mathf.Max(0f, gcdReadyTime - now);

        UpdateSingleButton(fireButton, Mathf.Max(0f, fireReadyTime - now), fireTotalCd, gcdRem, fireEnergyCost);
        UpdateSingleButton(iceButton, Mathf.Max(0f, iceReadyTime - now), iceTotalCd, gcdRem, iceEnergyCost);
        UpdateSingleButton(thunderButton, Mathf.Max(0f, thunderReadyTime - now), thunderTotalCd, gcdRem, thunderEnergyCost);
    }

    private void UpdateSingleButton(MagicSkillButtonUI btn, float spellRem, float spellTotal, float gcdRem, float energyCost)
    {
        if (btn == null || !btn.gameObject.activeSelf) return;

        float activeRem = spellRem >= gcdRem ? spellRem : gcdRem;
        float activeTotal = spellRem >= gcdRem ? spellTotal : globalCastLock;
        btn.UpdateButtonState(activeRem, activeTotal, currentEnergy, energyCost);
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
        if (rank <= 0) return;
        if (Time.time < fireReadyTime || Time.time < gcdReadyTime || !TrySpendEnergy(fireEnergyCost)) { PlayMagicDenyThrottled(); return; }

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
        MagicProjectile proj = projObj.GetComponent<MagicProjectile>();
        if (proj == null) proj = projObj.AddComponent<MagicProjectile>();
        proj.InitializeFire(aimDir, transform, enemyLayer, damage, aoeRadius, SkillManager.Instance.fireballExplosionPrefab, 9.5f, projectileMaxRange);

        // Quick launch whoosh on cast; booming Fire Magic impact fires on exact detonation frame in MagicProjectile.Detonate()
        if (SFXManager.Instance != null) SFXManager.Instance.PlayWeaponSwing();

        if (logCasts)
            Debug.Log($"[Magic] Cast Fireball (Rank {rank}: {damage} Dmg, Cost {fireEnergyCost:0}E, {cd:0.#}s CD).");
    }

    public void CastIce()
    {
        if (PauseManager.IsPaused || StatsManager.instance == null || SkillManager.Instance == null) return;
        int rank = StatsManager.instance.iceMagicRank;
        if (rank <= 0) return;
        if (Time.time < iceReadyTime || Time.time < gcdReadyTime || !TrySpendEnergy(iceEnergyCost)) { PlayMagicDenyThrottled(); return; }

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
        MagicProjectile proj = projObj.GetComponent<MagicProjectile>();
        if (proj == null) proj = projObj.AddComponent<MagicProjectile>();
        proj.InitializeIce(aimDir, transform, enemyLayer, impactDamage, freezeSec, chillTickDmg, aoeRadius, SkillManager.Instance.iceRingBurstPrefab, 9f, projectileMaxRange);

        if (SFXManager.Instance != null) SFXManager.Instance.PlayIceShot();

        if (logCasts)
            Debug.Log($"[Magic] Cast Ice Shard (Rank {rank}: {impactDamage} Hit + {chillTickDmg}x3 Chill, Cost {iceEnergyCost:0}E, {cd:0.#}s CD).");
    }

    public void CastThunder()
    {
        if (PauseManager.IsPaused || StatsManager.instance == null || SkillManager.Instance == null) return;
        int rank = StatsManager.instance.thunderMagicRank;
        if (rank <= 0) return;
        if (Time.time < thunderReadyTime || Time.time < gcdReadyTime || !TrySpendEnergy(thunderEnergyCost)) { PlayMagicDenyThrottled(); return; }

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
            VfxAutoDestroy vfx = bolt.GetComponent<VfxAutoDestroy>();
            if (vfx != null) vfx.SyncSorting(playerSpriteRenderer, 5);
        }

        if (SFXManager.Instance != null) SFXManager.Instance.PlayThunderMagic();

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
                if (status != null)
                {
                    status.ApplyStun(stunSec);
                    status.TriggerImpactFlash(new Color(1f, 0.98f, 0.7f, 1f), 0.14f);
                }
                Enemy_Movement em = eh.GetComponent<Enemy_Movement>();
                if (em != null) em.AlertToAttacker(transform);
            }
        }

        if (logCasts)
            Debug.Log($"[Magic] Cast Thunder Drop (Rank {rank}: {damage} Dmg, Cost {thunderEnergyCost:0}E, {cd:0.#}s CD).");
    }

    private void BuildEnergyHudBarIfPossible()
    {
        if (energyBarRoot != null) return;

        GameObject gameUi = GameObject.Find("Game UI");
        if (gameUi == null) return;

        Transform existing = gameUi.transform.Find("MagicEnergyBar");
        if (existing != null)
        {
            Destroy(existing.gameObject);
        }

        int uiLayer = gameUi.layer;
        energyBarRoot = new GameObject("MagicEnergyBar", typeof(RectTransform));
        energyBarRoot.transform.SetParent(gameUi.transform, false);
        energyBarRoot.layer = uiLayer;

        RectTransform rootRect = energyBarRoot.GetComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0.5f, 0f);
        rootRect.anchorMax = new Vector2(0.5f, 0f);
        rootRect.pivot = new Vector2(0.5f, 0.5f);
        rootRect.anchoredPosition = new Vector2(0f, 178f);
        rootRect.sizeDelta = new Vector2(360f, 38f);

        // Inner FillArea container padded strictly inside the steel border (zero corner bleed!)
        GameObject fillAreaGo = new GameObject("FillArea", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        fillAreaGo.transform.SetParent(energyBarRoot.transform, false);
        fillAreaGo.layer = uiLayer;
        RectTransform faRect = fillAreaGo.GetComponent<RectTransform>();
        faRect.anchorMin = Vector2.zero;
        faRect.anchorMax = Vector2.one;
        faRect.offsetMin = new Vector2(12f, 9f);
        faRect.offsetMax = new Vector2(-12f, -9f);

        // Dark recessed interior trough strictly inside border
        Image troughBg = fillAreaGo.GetComponent<Image>();
        troughBg.color = new Color(0.08f, 0.10f, 0.14f, 0.96f);
        troughBg.raycastTarget = false;

        // Anchor-driven cyan fill bar (drains cleanly right-to-left)
        GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        fillGo.transform.SetParent(fillAreaGo.transform, false);
        fillGo.layer = uiLayer;
        energyFillRect = fillGo.GetComponent<RectTransform>();
        energyFillRect.anchorMin = Vector2.zero;
        energyFillRect.anchorMax = Vector2.one;
        energyFillRect.offsetMin = Vector2.zero;
        energyFillRect.offsetMax = Vector2.zero;

        energyFillImage = fillGo.GetComponent<Image>();
        energyFillImage.color = new Color(0.22f, 0.78f, 1.00f, 0.98f);
        energyFillImage.type = Image.Type.Simple;
        energyFillImage.raycastTarget = false;

        // Clone the exact medieval steel border frame from PlayerHpSlider (or ExpSlider) flush with rootRect
        Image sourceFrame = FindHudBarBorderImage();
        if (sourceFrame != null && sourceFrame.sprite != null)
        {
            GameObject borderGo = new GameObject("BorderFrame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            borderGo.transform.SetParent(energyBarRoot.transform, false);
            borderGo.layer = uiLayer;
            RectTransform bRect = borderGo.GetComponent<RectTransform>();
            bRect.anchorMin = Vector2.zero;
            bRect.anchorMax = Vector2.one;
            bRect.offsetMin = Vector2.zero;
            bRect.offsetMax = Vector2.zero;

            Image bImg = borderGo.GetComponent<Image>();
            bImg.sprite = sourceFrame.sprite;
            bImg.type = sourceFrame.sprite.border != Vector4.zero ? Image.Type.Sliced : sourceFrame.type;
            bImg.pixelsPerUnitMultiplier = sourceFrame.pixelsPerUnitMultiplier > 0.01f ? sourceFrame.pixelsPerUnitMultiplier : 1f;
            bImg.color = sourceFrame.color;
            bImg.raycastTarget = false;
        }
        else
        {
            Outline fallbackBorder = fillAreaGo.AddComponent<Outline>();
            fallbackBorder.effectColor = new Color(0.20f, 0.24f, 0.30f, 1f);
            fallbackBorder.effectDistance = new Vector2(3f, -3f);
        }

        GameObject txtGo = new GameObject("EnergyText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        txtGo.transform.SetParent(energyBarRoot.transform, false);
        txtGo.layer = uiLayer;
        RectTransform txtRect = txtGo.GetComponent<RectTransform>();
        txtRect.anchorMin = Vector2.zero;
        txtRect.anchorMax = Vector2.one;
        txtRect.offsetMin = new Vector2(14f, 2f);
        txtRect.offsetMax = new Vector2(-14f, -2f);

        TextMeshProUGUI tmp = txtGo.GetComponent<TextMeshProUGUI>();
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontSize = 16f;
        tmp.color = new Color(0.96f, 0.99f, 1f, 1f);
        tmp.raycastTarget = false;

        if (StatsManager.instance != null && StatsManager.instance.healthText != null)
        {
            tmp.font = StatsManager.instance.healthText.font;
            tmp.fontSharedMaterial = StatsManager.instance.healthText.fontSharedMaterial;
        }
        energyLabelText = tmp;
    }

    private static Image FindHudBarBorderImage()
    {
        Slider hp = StatsManager.instance != null ? StatsManager.instance.healthSlider : null;
        Image fromHp = PickBorderSpriteFromSlider(hp);
        if (fromHp != null) return fromHp;

        Slider exp = ExpManager.Instance != null ? ExpManager.Instance.expSlider : null;
        return PickBorderSpriteFromSlider(exp);
    }

    private static Image PickBorderSpriteFromSlider(Slider slider)
    {
        if (slider == null) return null;
        Image[] imgs = slider.GetComponentsInChildren<Image>(true);
        Image fallback = null;
        for (int i = 0; i < imgs.Length; i++)
        {
            Image img = imgs[i];
            if (img == null || img.sprite == null) continue;
            if (slider.fillRect != null && img.rectTransform == slider.fillRect) continue;

            string n = img.gameObject.name;
            if (n.IndexOf("Border", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Frame", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Overlay", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return img;
            }
            if (fallback == null) fallback = img;
        }
        return fallback;
    }

    private void RefreshEnergyBarUI()
    {
        if (energyBarRoot == null) return;

        bool visible = HasAnyMagicUnlocked();
        if (energyBarRoot.activeSelf != visible)
            energyBarRoot.SetActive(visible);
        if (!visible) return;

        float ratio = maxEnergy > 0.01f ? Mathf.Clamp01(currentEnergy / maxEnergy) : 0f;
        if (energyFillRect != null)
        {
            energyFillRect.anchorMin = Vector2.zero;
            energyFillRect.anchorMax = new Vector2(ratio, 1f);
            energyFillRect.offsetMin = Vector2.zero;
            energyFillRect.offsetMax = Vector2.zero;
        }
        if (energyFillImage != null)
            energyFillImage.enabled = ratio > 0.002f;
        if (energyLabelText != null)
            energyLabelText.text = $"ENERGY  {Mathf.FloorToInt(currentEnergy)} / {Mathf.RoundToInt(maxEnergy)}";
    }

    private Vector2 ResolveCastDirection(float seekRange)
    {
        if (seekRange > 0.1f)
        {
            EnemyHealth nearest = FindNearestEnemy(seekRange);
            if (nearest != null)
            {
                Vector2 toEnemy = (Vector2)(nearest.transform.position - transform.position);
                if (toEnemy.sqrMagnitude > 0.001f) return toEnemy.normalized;
            }
        }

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