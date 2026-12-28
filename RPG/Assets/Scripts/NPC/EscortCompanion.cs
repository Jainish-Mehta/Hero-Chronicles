using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class EscortCompanion : MonoBehaviour
{
    public event Action<EscortCompanion> OnArrivedAtDestination;

    [Header("Follow Behavior")]
    public float followDistance = 1.85f;
    public float resumeFollowDistance = 2.45f;
    public float waitUpDistance = 7.5f;
    public float emergencyWarpDistance = 22f;
    public float baseFollowSpeed = 4.2f;
    public float catchUpSpeedMultiplier = 1.25f;

    [Header("Speech Bubble")]
    public float speechYOffset = 2.05f;
    public float waitUpCooldown = 5.5f;

    private Rigidbody2D rb;
    private Animator animator;
    private Transform player;
    private PlayerHealth playerHealth;
    private Vector3 destinationWorld;
    private float arrivalRadius = 3.2f;
    private bool isEscortingActive;
    private bool isExternallyPaused;
    private bool isMoving;
    private bool arrived;

    private readonly List<Vector2> path = new List<Vector2>(24);
    private int pathIndex;
    private float nextRepathTime;
    private float nextWaitUpTime;
    private float speechHideTime;
    private string currentAnim = string.Empty;

    private Transform bubbleRoot;
    private TMP_Text bubbleText;

    public bool IsActiveEscort => isEscortingActive && !arrived;
    public Vector3 DestinationWorld => destinationWorld;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponentInChildren<Animator>();
        if (rb != null) rb.freezeRotation = true;
    }

    private void OnDisable()
    {
        if (rb != null) rb.linearVelocity = Vector2.zero;
        path.Clear();
        HideSpeechBubble();
    }

    public void SetPaused(bool paused)
    {
        isExternallyPaused = paused;
        if (paused && rb != null)
            rb.linearVelocity = Vector2.zero;
    }

    public void StartEscorting(Transform targetPlayer, Vector3 destination, float arriveRad)
    {
        player = targetPlayer;
        if (player == null)
        {
            GameObject pObj = GameObject.FindGameObjectWithTag("Player");
            if (pObj != null) player = pObj.transform;
        }
        if (player != null)
            playerHealth = player.GetComponent<PlayerHealth>();

        destinationWorld = destination;
        arrivalRadius = Mathf.Max(1.5f, arriveRad);
        isEscortingActive = true;
        arrived = false;
        isMoving = false;
        path.Clear();
        pathIndex = 0;
        nextRepathTime = 0f;
        nextWaitUpTime = Time.time + 2.5f;

        if (rb != null)
        {
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            rb.linearVelocity = Vector2.zero;
        }

        // Sync initial elevation to match player cleanly
        if (player != null)
        {
            bool playerElevated = Grid2DPathfinder.IsTransformElevated(player);
            NewElevationEntry.SyncActorElevation(gameObject, playerElevated, playerElevated ? 20 : 9);
        }

        ShowSpeechBubble("Lead the way! I'll stay right behind you.", 3.0f);
    }

    public void StopEscorting()
    {
        isEscortingActive = false;
        isMoving = false;
        path.Clear();
        if (rb != null) rb.linearVelocity = Vector2.zero;
        PlayAnim("NPC_Idle");
    }

    private void Update()
    {
        UpdateSpeechBubble();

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

        // Pause cleanly while player is dead/respawning
        if (playerHealth != null && playerHealth.IsDead)
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            PlayAnim("NPC_Idle");
            return;
        }

        // 1. Check destination arrival
        if (Vector2.Distance(transform.position, destinationWorld) <= arrivalRadius)
        {
            HandleArrival();
            return;
        }

        // 2. Sync elevation with player smoothly (stairs/plateaus)
        SyncElevationWithPlayer();

        float distToPlayer = Vector2.Distance(transform.position, player.position);

        // 3. Emergency teleport catch-up if player fast-traveled or ran across an island
        if (distToPlayer >= emergencyWarpDistance)
        {
            WarpNearPlayer();
            ShowSpeechBubble("Wait up! Let me catch my breath!", 2.8f);
            return;
        }

        // 4. "Wait up!" cue when player pulls far ahead
        if (distToPlayer >= waitUpDistance && Time.time >= nextWaitUpTime)
        {
            nextWaitUpTime = Time.time + waitUpCooldown;
            ShowSpeechBubble("Wait up! Don't leave me behind!", 2.6f);
        }

        // 5. Hysteresis follow threshold so companion doesn't jitter next to player
        if (!isMoving && distToPlayer > resumeFollowDistance)
            isMoving = true;
        else if (isMoving && distToPlayer <= followDistance)
            isMoving = false;

        if (!isMoving)
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            FacePosition(player.position);
            PlayAnim("NPC_Idle");
            return;
        }

        // 6. Steer toward player via Dual-Elevation A*
        Vector2 moveDir = ComputeFollowDirection(player.position);
        float playerSpd = StatsManager.instance != null ? StatsManager.instance.speed : 5f;
        float speed = Mathf.Max(baseFollowSpeed, playerSpd * 0.92f);
        if (distToPlayer > waitUpDistance * 0.8f)
            speed *= catchUpSpeedMultiplier;

        if (rb != null)
            rb.linearVelocity = moveDir * speed;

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

    private void SyncElevationWithPlayer()
    {
        if (player == null) return;
        bool playerElev = Grid2DPathfinder.IsTransformElevated(player);
        bool myElev = Grid2DPathfinder.IsTransformElevated(transform);
        if (playerElev == myElev) return;

        float dist = Vector2.Distance(transform.position, player.position);
        if (dist <= 4.5f)
        {
            NewElevationEntry.SyncActorElevation(gameObject, playerElev, playerElev ? 20 : 9);
            path.Clear();
            pathIndex = 0;
        }
    }

    private void WarpNearPlayer()
    {
        if (player == null) return;
        bool playerElev = Grid2DPathfinder.IsTransformElevated(player);
        Vector2 desired = (Vector2)player.position + new Vector2(-1.4f, -0.4f);

        Grid2DPathfinder pf = Grid2DPathfinder.Instance;
        if (pf != null && pf.TryFindNearestWalkablePoint(desired, playerElev, 6, out Vector2 safe))
            desired = safe;

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.position = desired;
        }
        transform.position = new Vector3(desired.x, desired.y, transform.position.z);
        NewElevationEntry.SyncActorElevation(gameObject, playerElev, playerElev ? 20 : 9);
        path.Clear();
        pathIndex = 0;
    }

    private Vector2 ComputeFollowDirection(Vector2 goalPos)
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
            nextRepathTime = Time.time + 0.35f;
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
        isMoving = false;
        path.Clear();
        if (rb != null) rb.linearVelocity = Vector2.zero;
        PlayAnim("NPC_Idle");
        ShowSpeechBubble("We made it safely! Thank you!", 3.8f);

        OnArrivedAtDestination?.Invoke(this);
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

    // --- Floating Speech Bubble ("Wait up!") ---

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

        bubbleRoot = canvasObj.transform;
        bubbleRoot.localPosition = new Vector3(0f, speechYOffset, 0f);
        bubbleRoot.localScale = new Vector3(0.011f, 0.011f, 0.011f);

        Canvas c = canvasObj.GetComponent<Canvas>();
        c.renderMode = RenderMode.WorldSpace;
        c.overrideSorting = true;
        c.sortingOrder = 60;

        SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>();
        if (sr != null) c.sortingLayerID = sr.sortingLayerID;

        RectTransform cRect = canvasObj.GetComponent<RectTransform>();
        cRect.sizeDelta = new Vector2(360f, 70f);

        Transform bgTf = canvasObj.transform.Find("BubbleBG");
        GameObject bgObj = bgTf != null
            ? bgTf.gameObject
            : new GameObject("BubbleBG", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
        if (bgTf == null) bgObj.transform.SetParent(canvasObj.transform, false);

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