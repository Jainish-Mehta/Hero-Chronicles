using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class EscortCompanion : MonoBehaviour
{
    public event Action<EscortCompanion> OnArrivedAtDestination;
    public event Action<EscortCompanion, int> OnCheckpointReached;
    public event Action<EscortCompanion> OnCompanionDefeated;
    public event Action<EscortCompanion> OnPlayerDiedDuringEscort;

    [Header("Guided Escort Behavior (Player Follows NPC)")]
    public float waitForPlayerDistance = 7.5f;
    public float resumePlayerDistance = 5.4f;
    public float walkSpeed = 3.25f;
    public float checkpointReachRadius = 2.0f;
    public float combatHoldRadius = 3.6f;

    [Header("Escort Combat Health")]
    public int maxHealth = 60;
    public int currentHealth = 60;
    public float damageFlashDuration = 0.14f;

    [Header("Speech & HP Bar Layout")]
    public float speechYOffset = 2.25f;
    public float hpBarYOffset = 1.66f;
    public float waitUpCooldown = 6.0f;

    private Rigidbody2D rb;
    private Animator animator;
    private SpriteRenderer spriteRenderer;
    private Transform player;
    private PlayerHealth playerHealth;

    private readonly List<Vector2> routeCheckpoints = new List<Vector2>(8);
    private int currentRouteIndex;
    private Vector3 destinationWorld;
    private float arrivalRadius = 3.2f;
    private bool isEscortingActive;
    private bool isExternallyPaused;
    private bool isWaitingForPlayer;
    private bool arrived;

    private readonly List<Vector2> path = new List<Vector2>(24);
    private int pathIndex;
    private float nextRepathTime;
    private float nextWaitUpTime;
    private float speechHideTime;
    private float damageFlashTimer;
    private Color baseSpriteColor = Color.white;
    private string currentAnim = string.Empty;

    private Transform bubbleRoot;
    private TMP_Text bubbleText;

    private Transform hpBarRoot;
    private Image hpBarFill;
    private TMP_Text hpBarLabel;

    public bool IsActiveEscort => isEscortingActive && !arrived;
    public bool IsWaitingForPlayer => isWaitingForPlayer;
    // Strictly invulnerable when player is NOT nearby (behaves as normal peaceful NPC)
    public bool IsVulnerableToEnemies => isEscortingActive && !arrived && !isWaitingForPlayer && !isExternallyPaused && currentHealth > 0;
    public Vector3 DestinationWorld => destinationWorld;
    public Vector2 CurrentWaypointTarget =>
        (routeCheckpoints.Count > 0 && currentRouteIndex < routeCheckpoints.Count)
            ? routeCheckpoints[currentRouteIndex]
            : (Vector2)destinationWorld;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponentInChildren<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer != null) baseSpriteColor = spriteRenderer.color;
        if (rb != null) rb.freezeRotation = true;
    }

    private void OnDisable()
    {
        if (rb != null) rb.linearVelocity = Vector2.zero;
        path.Clear();
        HideSpeechBubble();
        HideHpBar();
    }

    public void SetPaused(bool paused)
    {
        isExternallyPaused = paused;
        if (paused && rb != null)
            rb.linearVelocity = Vector2.zero;
    }

    public void StartGuidedEscort(
        Transform targetPlayer,
        List<Vector2> checkpoints,
        int startRouteIndex,
        Vector3 finalDestination,
        float arriveRad,
        int companionMaxHp)
    {
        player = targetPlayer;
        if (player == null)
        {
            GameObject pObj = GameObject.FindGameObjectWithTag("Player");
            if (pObj != null) player = pObj.transform;
        }
        if (player != null)
            playerHealth = player.GetComponent<PlayerHealth>();

        routeCheckpoints.Clear();
        if (checkpoints != null && checkpoints.Count > 0)
        {
            for (int i = 0; i < checkpoints.Count; i++)
                routeCheckpoints.Add(checkpoints[i]);
        }
        else
        {
            routeCheckpoints.Add(new Vector2(finalDestination.x, finalDestination.y));
        }

        currentRouteIndex = Mathf.Clamp(startRouteIndex, 0, Mathf.Max(0, routeCheckpoints.Count - 1));
        destinationWorld = finalDestination;
        arrivalRadius = Mathf.Max(1.6f, arriveRad);
        maxHealth = Mathf.Max(20, companionMaxHp);
        currentHealth = maxHealth;

        isEscortingActive = true;
        arrived = false;
        isWaitingForPlayer = false;
        path.Clear();
        pathIndex = 0;
        nextRepathTime = 0f;
        nextWaitUpTime = Time.time + 2.0f;

        if (rb != null)
        {
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            rb.linearVelocity = Vector2.zero;
        }

        RefreshHpBarVisual();
        ShowSpeechBubble("Stay close! I'll lead the way.", 3.2f);
    }

    public void WarpToSavePointAndWait(Vector2 savePointPos, int resumeRouteIndex, string message)
    {
        currentHealth = maxHealth;
        currentRouteIndex = Mathf.Clamp(resumeRouteIndex, 0, Mathf.Max(0, routeCheckpoints.Count - 1));
        isWaitingForPlayer = true;
        path.Clear();
        pathIndex = 0;

        Grid2DPathfinder pf = Grid2DPathfinder.Instance;
        if (pf != null && pf.TryFindNearestWalkablePoint(savePointPos, false, 6, out Vector2 safe))
            savePointPos = safe;

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.position = savePointPos;
        }
        transform.position = new Vector3(savePointPos.x, savePointPos.y, transform.position.z);
        NewElevationEntry.SyncActorElevation(gameObject, false, 9);
        PlayAnim("NPC_Idle");
        RefreshHpBarVisual();

        if (!string.IsNullOrEmpty(message))
            ShowSpeechBubble(message, 4.0f);
    }

    public void RestoreFullHealth(bool showPopup = true)
    {
        int healed = maxHealth - currentHealth;
        currentHealth = maxHealth;
        RefreshHpBarVisual();
        if (showPopup && healed > 0)
            FloatingDamageManager.SpawnHeal(transform.position + new Vector3(0f, 1.0f, 0f), healed);
    }

    public void TakeDamage(int amount, Transform attacker)
    {
        if (!IsVulnerableToEnemies || amount <= 0) return;

        currentHealth = Mathf.Max(0, currentHealth - amount);
        damageFlashTimer = damageFlashDuration;
        if (spriteRenderer != null)
            spriteRenderer.color = new Color(1f, 0.45f, 0.45f, 1f);

        FloatingDamageManager.SpawnDamage(transform.position + new Vector3(0f, 1.0f, 0f), amount, DamagePopupType.Normal);
        RefreshHpBarVisual();

        if (currentHealth <= 0)
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            PlayAnim("NPC_Idle");
            OnCompanionDefeated?.Invoke(this);
        }
        else if (Time.time >= nextWaitUpTime)
        {
            nextWaitUpTime = Time.time + 3.2f;
            ShowSpeechBubble("Watch out! Keep them off me!", 2.2f);
        }
    }

    public void StopEscorting()
    {
        isEscortingActive = false;
        isWaitingForPlayer = false;
        path.Clear();
        if (rb != null) rb.linearVelocity = Vector2.zero;
        if (spriteRenderer != null) spriteRenderer.color = baseSpriteColor;
        HideHpBar();
        PlayAnim("NPC_Idle");
    }

    private void Update()
    {
        UpdateSpeechBubble();
        UpdateDamageFlash();
        UpdateHpBarOrientation();

        if (!isEscortingActive || arrived || isExternallyPaused || PauseManager.IsPaused)
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            return;
        }

        if (player == null)
        {
            GameObject pObj = GameObject.FindGameObjectWithTag("Player");
            if (pObj != null)
            {
                player = pObj.transform;
                playerHealth = player.GetComponent<PlayerHealth>();
            }
            if (player == null) return;
        }

        // If player died during active escort, trigger checkpoint revert / reset
        if (playerHealth != null && playerHealth.IsDead)
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            PlayAnim("NPC_Idle");
            OnPlayerDiedDuringEscort?.Invoke(this);
            return;
        }

        // 1. Check player proximity: if player is too far, stand safely & become invulnerable
        float distToPlayer = Vector2.Distance(transform.position, player.position);
        if (!isWaitingForPlayer && distToPlayer > waitForPlayerDistance)
        {
            isWaitingForPlayer = true;
            path.Clear();
            if (rb != null) rb.linearVelocity = Vector2.zero;
            PlayAnim("NPC_Idle");
            RefreshHpBarVisual();
            if (Time.time >= nextWaitUpTime)
            {
                nextWaitUpTime = Time.time + waitUpCooldown;
                ShowSpeechBubble("I'll wait here until you come back!", 3.2f);
            }
            return;
        }

        if (isWaitingForPlayer)
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            FacePosition(player.position);
            PlayAnim("NPC_Idle");

            if (distToPlayer <= resumePlayerDistance)
            {
                isWaitingForPlayer = false;
                RefreshHpBarVisual();
                ShowSpeechBubble("Good, you're back! Moving out!", 2.4f);
            }
            return;
        }

        // 2. Check final destination arrival
        if (currentRouteIndex >= routeCheckpoints.Count - 1 &&
            Vector2.Distance(transform.position, destinationWorld) <= arrivalRadius)
        {
            HandleArrival();
            return;
        }

        // 3. Check intermediate Quest Save Point arrival
        Vector2 activeGoal = routeCheckpoints[currentRouteIndex];
        float reachDist = (currentRouteIndex == routeCheckpoints.Count - 1) ? arrivalRadius : checkpointReachRadius;
        if (Vector2.Distance(transform.position, activeGoal) <= reachDist)
        {
            if (currentRouteIndex < routeCheckpoints.Count - 1)
            {
                int reachedIdx = currentRouteIndex;
                currentRouteIndex++;
                path.Clear();
                pathIndex = 0;
                RestoreFullHealth(showPopup: true);
                ShowSpeechBubble("Checkpoint reached! Let's press on.", 2.8f);
                OnCheckpointReached?.Invoke(this, reachedIdx);
                return;
            }
            else
            {
                HandleArrival();
                return;
            }
        }

        // 4. Hold position briefly if an enemy is right in melee danger range so player can intercept cleanly
        if (EscortQuestManager.Instance != null && EscortQuestManager.Instance.HasAmbushEnemyNear(transform.position, combatHoldRadius))
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            PlayAnim("NPC_Idle");
            return;
        }

        // 5. Walk smoothly toward current route checkpoint via Grid2DPathfinder
        Vector2 moveDir = ComputeRouteDirection(activeGoal);
        if (rb != null)
            rb.linearVelocity = moveDir * walkSpeed;

        if (moveDir.sqrMagnitude > 0.01f)
        {
            FacePosition((Vector2)transform.position + moveDir);
            PlayAnim("NPC_Walk");
        }
        else
        {
            PlayAnim("NPC_Idle");
        }
    }

    private Vector2 ComputeRouteDirection(Vector2 goalPos)
    {
        Vector2 currentPos = transform.position;
        Vector2 direct = goalPos - currentPos;
        if (direct.sqrMagnitude <= 0.0004f) return Vector2.zero;

        Grid2DPathfinder pf = Grid2DPathfinder.Instance;
        if (pf == null) return direct.normalized;

        bool isElevated = Grid2DPathfinder.IsTransformElevated(transform);
        if (direct.sqrMagnitude <= 4.5f && pf.HasClearLineOfSight(currentPos, goalPos, isElevated, 0.22f))
        {
            path.Clear();
            return direct.normalized;
        }

        if (path.Count == 0 || pathIndex >= path.Count || Time.time >= nextRepathTime)
        {
            nextRepathTime = Time.time + 0.5f;
            pathIndex = 0;
            pf.TryFindPath(currentPos, goalPos, isElevated, path);
        }

        while (pathIndex < path.Count && Vector2.Distance(currentPos, path[pathIndex]) <= 0.36f)
            pathIndex++;

        Vector2 nextTarget = pathIndex < path.Count ? path[pathIndex] : goalPos;
        Vector2 dir = nextTarget - currentPos;
        return dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.zero;
    }

    private void HandleArrival()
    {
        arrived = true;
        isEscortingActive = false;
        isWaitingForPlayer = false;
        path.Clear();
        if (rb != null) rb.linearVelocity = Vector2.zero;
        if (spriteRenderer != null) spriteRenderer.color = baseSpriteColor;
        HideHpBar();
        PlayAnim("NPC_Idle");
        ShowSpeechBubble("We made it safely! Thank you!", 3.8f);

        OnArrivedAtDestination?.Invoke(this);
    }

    private void UpdateDamageFlash()
    {
        if (damageFlashTimer <= 0f) return;
        damageFlashTimer -= Time.deltaTime;
        if (damageFlashTimer <= 0f && spriteRenderer != null)
            spriteRenderer.color = baseSpriteColor;
    }

    private void FacePosition(Vector3 targetPos)
    {
        if ((targetPos.x < transform.position.x - 0.05f && transform.localScale.x > 0f) ||
            (targetPos.x > transform.position.x + 0.05f && transform.localScale.x < 0f))
        {
            transform.localScale = new Vector3(-transform.localScale.x, transform.localScale.y, transform.localScale.z);
        }
    }

    private void PlayAnim(string animName)
    {
        if (animator == null || !animator.isActiveAndEnabled || !gameObject.activeInHierarchy) return;
        if (currentAnim == animName) return;
        currentAnim = animName;
        animator.Play(animName);
    }

    // --- World-Space Escort HP Bar ---

    private void RefreshHpBarVisual()
    {
        if (!isEscortingActive || arrived)
        {
            HideHpBar();
            return;
        }

        EnsureHpBar();
        if (hpBarRoot == null) return;
        hpBarRoot.gameObject.SetActive(true);

        float ratio = maxHealth > 0 ? Mathf.Clamp01((float)currentHealth / maxHealth) : 1f;
        if (hpBarFill != null)
        {
            hpBarFill.fillAmount = ratio;
            if (isWaitingForPlayer)
                hpBarFill.color = new Color(0.50f, 0.84f, 1.00f, 1f); // Safe blue shield tint when waiting
            else if (ratio > 0.45f)
                hpBarFill.color = new Color(0.32f, 0.90f, 0.48f, 1f);
            else if (ratio > 0.22f)
                hpBarFill.color = new Color(1.00f, 0.78f, 0.24f, 1f);
            else
                hpBarFill.color = new Color(1.00f, 0.32f, 0.30f, 1f);
        }

        if (hpBarLabel != null)
        {
            hpBarLabel.text = isWaitingForPlayer ? "SAFE" : (currentHealth + "/" + maxHealth);
        }
    }

    private void HideHpBar()
    {
        if (hpBarRoot != null) hpBarRoot.gameObject.SetActive(false);
    }

    private void UpdateHpBarOrientation()
    {
        if (hpBarRoot == null || !hpBarRoot.gameObject.activeSelf) return;
        hpBarRoot.localPosition = new Vector3(0f, hpBarYOffset, 0f);
        float parentSign = transform.lossyScale.x < 0f ? -1f : 1f;
        Vector3 ls = hpBarRoot.localScale;
        float absX = Mathf.Abs(ls.x);
        if (absX > 0f && !Mathf.Approximately(ls.x, absX * parentSign))
            hpBarRoot.localScale = new Vector3(absX * parentSign, ls.y, ls.z);
    }

    private void EnsureHpBar()
    {
        if (hpBarRoot != null && hpBarFill != null) return;

        Transform existing = transform.Find("EscortHpCanvas");
        GameObject canvasObj = existing != null
            ? existing.gameObject
            : new GameObject("EscortHpCanvas", typeof(RectTransform), typeof(Canvas));
        if (existing == null) canvasObj.transform.SetParent(transform, false);
        canvasObj.layer = gameObject.layer;

        hpBarRoot = canvasObj.transform;
        hpBarRoot.localPosition = new Vector3(0f, hpBarYOffset, 0f);
        hpBarRoot.localScale = new Vector3(0.011f, 0.011f, 0.011f);

        Canvas c = canvasObj.GetComponent<Canvas>();
        c.renderMode = RenderMode.WorldSpace;
        c.overrideSorting = true;
        c.sortingOrder = 58;
        if (spriteRenderer != null) c.sortingLayerID = spriteRenderer.sortingLayerID;

        RectTransform cRect = canvasObj.GetComponent<RectTransform>();
        cRect.sizeDelta = new Vector2(140f, 24f);

        GameObject bgObj = new GameObject("Bg", typeof(RectTransform), typeof(Image));
        bgObj.transform.SetParent(canvasObj.transform, false);
        bgObj.layer = canvasObj.layer;
        RectTransform bgRt = bgObj.GetComponent<RectTransform>();
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = Vector2.zero;
        bgRt.offsetMax = Vector2.zero;
        Image bgImg = bgObj.GetComponent<Image>();
        bgImg.color = new Color(0.08f, 0.10f, 0.14f, 0.88f);
        bgImg.raycastTarget = false;

        GameObject fillObj = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillObj.transform.SetParent(bgObj.transform, false);
        fillObj.layer = canvasObj.layer;
        RectTransform fRt = fillObj.GetComponent<RectTransform>();
        fRt.anchorMin = Vector2.zero;
        fRt.anchorMax = Vector2.one;
        fRt.offsetMin = new Vector2(3f, 3f);
        fRt.offsetMax = new Vector2(-3f, -3f);
        hpBarFill = fillObj.GetComponent<Image>();
        hpBarFill.type = Image.Type.Filled;
        hpBarFill.fillMethod = Image.FillMethod.Horizontal;
        hpBarFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        hpBarFill.fillAmount = 1f;
        hpBarFill.raycastTarget = false;

        GameObject txtObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtObj.transform.SetParent(bgObj.transform, false);
        txtObj.layer = canvasObj.layer;
        RectTransform tRt = txtObj.GetComponent<RectTransform>();
        tRt.anchorMin = Vector2.zero;
        tRt.anchorMax = Vector2.one;
        tRt.offsetMin = Vector2.zero;
        tRt.offsetMax = Vector2.zero;
        TextMeshProUGUI tmp = txtObj.GetComponent<TextMeshProUGUI>();
        tmp.fontSize = 16f;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        SceneLoaderConfig cfg = SceneLoaderConfig.Load();
        if (cfg != null && cfg.titleFont != null) tmp.font = cfg.titleFont;
        hpBarLabel = tmp;
    }

    // --- Floating Speech Bubble ---

    public void ShowSpeechBubble(string message, float duration = 2.6f)
    {
        EnsureSpeechBubble();
        if (bubbleRoot == null || bubbleText == null) return;
        bubbleText.text = message;
        bubbleRoot.gameObject.SetActive(true);
        speechHideTime = Time.unscaledTime + Mathf.Max(0.8f, duration);
    }

    private void HideSpeechBubble()
    {
        if (bubbleRoot != null) bubbleRoot.gameObject.SetActive(false);
    }

    private void UpdateSpeechBubble()
    {
        if (bubbleRoot == null || !bubbleRoot.gameObject.activeSelf) return;

        if (Time.unscaledTime >= speechHideTime)
        {
            bubbleRoot.gameObject.SetActive(false);
            return;
        }

        bubbleRoot.localPosition = new Vector3(0f, speechYOffset, 0f);
        float parentSign = transform.lossyScale.x < 0f ? -1f : 1f;
        Vector3 ls = bubbleRoot.localScale;
        float absX = Mathf.Abs(ls.x);
        if (absX > 0f && !Mathf.Approximately(ls.x, absX * parentSign))
            bubbleRoot.localScale = new Vector3(absX * parentSign, ls.y, ls.z);
    }

    private void EnsureSpeechBubble()
    {
        if (bubbleRoot != null && bubbleText != null) return;

        Transform existing = transform.Find("EscortSpeechCanvas");
        GameObject canvasObj = existing != null
            ? existing.gameObject
            : new GameObject("EscortSpeechCanvas", typeof(RectTransform), typeof(Canvas));

        if (existing == null) canvasObj.transform.SetParent(transform, false);
        canvasObj.layer = gameObject.layer;

        bubbleRoot = canvasObj.transform;
        bubbleRoot.localPosition = new Vector3(0f, speechYOffset, 0f);
        bubbleRoot.localScale = new Vector3(0.011f, 0.011f, 0.011f);

        Canvas c = canvasObj.GetComponent<Canvas>();
        c.renderMode = RenderMode.WorldSpace;
        c.overrideSorting = true;
        c.sortingOrder = 60;

        if (spriteRenderer != null) c.sortingLayerID = spriteRenderer.sortingLayerID;

        RectTransform cRect = canvasObj.GetComponent<RectTransform>();
        cRect.sizeDelta = new Vector2(360f, 70f);

        Transform bgTf = canvasObj.transform.Find("BubbleBG");
        GameObject bgObj = bgTf != null
            ? bgTf.gameObject
            : new GameObject("BubbleBG", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
        if (bgTf == null) bgObj.transform.SetParent(canvasObj.transform, false);
        bgObj.layer = canvasObj.layer;

        Image bgImg = bgObj.GetComponent<Image>();
        bgImg.color = new Color(0.08f, 0.11f, 0.16f, 0.88f);
        bgImg.raycastTarget = false;

        HorizontalLayoutGroup hlg = bgObj.GetComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(18, 18, 8, 8);
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        ContentSizeFitter csf = bgObj.GetComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        Transform txtTf = bgObj.transform.Find("SpeechText");
        GameObject txtObj = txtTf != null
            ? txtTf.gameObject
            : new GameObject("SpeechText", typeof(RectTransform), typeof(TextMeshProUGUI));
        if (txtTf == null) txtObj.transform.SetParent(bgObj.transform, false);
        txtObj.layer = canvasObj.layer;

        TextMeshProUGUI tmp = txtObj.GetComponent<TextMeshProUGUI>();
        tmp.fontSize = 26f;
        tmp.color = new Color(1.00f, 0.96f, 0.78f, 1f);
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;

        SceneLoaderConfig cfg = SceneLoaderConfig.Load();
        if (cfg != null && cfg.titleFont != null) tmp.font = cfg.titleFont;

        bubbleText = tmp;
        bubbleRoot.gameObject.SetActive(false);
    }
}