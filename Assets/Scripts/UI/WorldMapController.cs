using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class WorldMapController : MonoBehaviour, IBeginDragHandler, IDragHandler, IScrollHandler
{
    [Header("Core References")]
    public Transform player;
    public Camera worldMapCamera;
    public CanvasGroup worldMapCanvasGroup;
    public MinimapController minimapController;

    [Header("Pan & Zoom Viewport")]
    public RectTransform mapViewport;
    public RectTransform mapContent;
    public RectTransform islandLabelsLayer;
    public RectTransform questCircleLayer;
    public RectTransform markersLayer;
    public RectTransform playerArrow;

    [Header("Zoom Controls")]
    public Slider zoomSlider;
    public Button zoomInButton;
    public Button zoomOutButton;
    public Button centerOnPlayerButton;
    public Button closeMapButton;
    public float minZoom = 1.2f;
    public float maxZoom = 4.2f;
    public float defaultOpenZoom = 2.35f;
    public float scrollWheelStep = 0.25f;
    public float buttonZoomStep = 0.45f;

    [Header("Header & Info Panel")]
    public TMP_Text currentRegionText;
    public GameObject waypointInfoPanel;
    public TMP_Text waypointTitleText;
    public TMP_Text waypointRegionText;
    public TMP_Text waypointStatusText;
    public Button teleportActionButton;
    public TMP_Text teleportActionLabel;
    public Button waypointInfoCloseButton;

    [Header("On-Site Teleport Prompt & Toast (HUD)")]
    public GameObject onSiteTeleportButtonRoot;
    public Button onSiteTeleportButton;
    public CanvasGroup discoveryToastGroup;
    public TMP_Text discoveryToastText;

    [Header("Marker Sprites")]
    public Sprite waypointUnlockedSprite;
    public Sprite waypointLockedSprite;
    public Sprite shopPinSprite;
    public Sprite guildPinSprite;
    public Sprite questSearchRingSprite;
    public TMP_FontAsset labelFont;
    public Material labelOutlineMaterial;

    [Header("Marker Sizes (Screen Pixels)")]
    public float waypointMarkerSize = 66f;
    public float landmarkMarkerSize = 54f;
    public float playerArrowSize = 40f;

    private float currentZoom = 2.35f;
    private bool wasOpen;
    private TeleportPoint selectedWaypoint;
    private TeleportPoint standingWaypoint;
    private Coroutine toastRoutine;

    private readonly List<TeleportPoint> waypoints = new List<TeleportPoint>();
    private readonly List<Button> waypointButtons = new List<Button>();
    private readonly List<Image> waypointImages = new List<Image>();

    private readonly List<MapLandmark> landmarks = new List<MapLandmark>();
    private readonly List<RectTransform> landmarkRects = new List<RectTransform>();
    private readonly List<Transform> merchantPins = new List<Transform>();
    private readonly List<RectTransform> merchantPinRects = new List<RectTransform>();

    private readonly List<LocationVisitedTrigger> islands = new List<LocationVisitedTrigger>();
    private readonly List<RectTransform> islandLabelRects = new List<RectTransform>();

    private RectTransform questCircleRect;
    private Image questCircleImage;
    private bool hasQuestCircle;
    private Vector3 questCircleWorldPos;
    private Vector3 questExactTargetWorldPos;
    private float questCircleWorldRadius;

    private Rigidbody2D playerRb;
    private float arrowAngle = -90f;
    private float lastPinchDist = -1f;

    private static FieldInfo cachedLootItemField;
    private static bool searchedLootItemField;

    public bool HasActiveQuestCircle => hasQuestCircle;
    public Vector3 QuestCircleWorldPos => questCircleWorldPos;
    public Vector3 QuestExactTargetWorldPos => questExactTargetWorldPos;
    public float QuestCircleWorldRadius => questCircleWorldRadius;

    private void Awake()
    {
        ResolvePlayer();

        if (minimapController == null)
            minimapController = FindAnyObjectByType<MinimapController>(FindObjectsInactive.Include);

        if (worldMapCamera != null)
        {
            worldMapCamera.enabled = false;
            int mapHiddenLayer = LayerMask.NameToLayer("MapHidden");
            if (mapHiddenLayer >= 0)
                worldMapCamera.cullingMask &= ~(1 << mapHiddenLayer);
        }

        if (zoomInButton != null) zoomInButton.onClick.AddListener(() => { if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick(); SetZoom(currentZoom + buttonZoomStep); });
        if (zoomOutButton != null) zoomOutButton.onClick.AddListener(() => { if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick(); SetZoom(currentZoom - buttonZoomStep); });
        if (centerOnPlayerButton != null) centerOnPlayerButton.onClick.AddListener(() => { if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick(); CenterOnPlayer(); });
        if (closeMapButton != null) closeMapButton.onClick.AddListener(CloseMap);
        if (waypointInfoCloseButton != null) waypointInfoCloseButton.onClick.AddListener(() => { if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick(); HideWaypointInfo(); });
        if (teleportActionButton != null) teleportActionButton.onClick.AddListener(ExecuteSelectedTeleport);
        if (onSiteTeleportButton != null) onSiteTeleportButton.onClick.AddListener(OpenWorldMapFromWaypoint);

        if (zoomSlider != null)
        {
            zoomSlider.minValue = minZoom;
            zoomSlider.maxValue = maxZoom;
            zoomSlider.onValueChanged.AddListener(OnZoomSliderChanged);
        }

        if (waypointInfoPanel != null) waypointInfoPanel.SetActive(false);
        if (onSiteTeleportButtonRoot != null) onSiteTeleportButtonRoot.SetActive(false);
        if (discoveryToastGroup != null)
        {
            discoveryToastGroup.alpha = 0f;
            discoveryToastGroup.blocksRaycasts = false;
            discoveryToastGroup.interactable = false;
        }
    }

    private void OnEnable()
    {
        TeleportPoint.OnWaypointUnlocked += HandleWaypointUnlocked;
        TeleportPoint.OnPlayerStandingOnWaypointChanged += HandleStandingWaypointChanged;
        LocationVisitedTrigger.OnPlayerEnteredLocation += HandleLocationEntered;
        QuestManager.OnTrackedQuestChanged += HandleQuestChanged;
        QuestEvents.OnQuestAccepted += HandleQuestChanged;
        QuestEvents.OnQuestCompleted += HandleQuestChanged;
        QuestTracker.OnQuestProgressUpdated += HandleQuestChanged;
    }

    private void OnDisable()
    {
        TeleportPoint.OnWaypointUnlocked -= HandleWaypointUnlocked;
        TeleportPoint.OnPlayerStandingOnWaypointChanged -= HandleStandingWaypointChanged;
        LocationVisitedTrigger.OnPlayerEnteredLocation -= HandleLocationEntered;
        QuestManager.OnTrackedQuestChanged -= HandleQuestChanged;
        QuestEvents.OnQuestAccepted -= HandleQuestChanged;
        QuestEvents.OnQuestCompleted -= HandleQuestChanged;
        QuestTracker.OnQuestProgressUpdated -= HandleQuestChanged;
        if (standingWaypoint != null)
            InteractPromptUI.UnregisterTarget(standingWaypoint);
    }

    private void Start()
    {
        BuildStaticMapObjects();
        RefreshQuestSearchZone();
        UpdateCurrentRegionHeader();
    }

    private void Update()
    {
        bool isOpen = IsMapOpen();

        if (!isOpen && !PauseManager.IsPaused &&
            (UIManager.Instance == null || !UIManager.Instance.IsAnyModalOpen) &&
            standingWaypoint != null &&
            InteractPromptUI.IsCurrentTarget(standingWaypoint) &&
            Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
        {
            if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
            OpenWorldMapFromWaypoint();
        }

        if (worldMapCamera != null && worldMapCamera.enabled != isOpen)
            worldMapCamera.enabled = isOpen;

        if (isOpen && !wasOpen)
            OnMapOpened();
        else if (!isOpen && wasOpen)
            OnMapClosed();

        wasOpen = isOpen;

        if (isOpen)
        {
            HandlePinchZoom();
            UpdatePlayerMarkerAndArrow();
            UpdateQuestCircleVisual();
        }
    }

    private void OnMapOpened()
    {
        ResolvePlayer();
        HideWaypointInfo();
        RefreshWaypointStates();
        RefreshQuestSearchZone();
        UpdateCurrentRegionHeader();

        if (worldMapCamera != null)
            worldMapCamera.Render();

        float effectiveMin = ComputeMinimumCoverZoom();
        if (zoomSlider != null) zoomSlider.minValue = effectiveMin;

        SetZoom(Mathf.Clamp(defaultOpenZoom, effectiveMin, maxZoom), preserveCenter: false);
        CenterOnPlayer();
        UpdateDynamicPositions();
        UpdatePlayerMarkerAndArrow();
        UpdateQuestCircleVisual();
    }

    private void OnMapClosed()
    {
        HideWaypointInfo();
        lastPinchDist = -1f;
    }

    private void ResolvePlayer()
    {
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }
        if (player != null && playerRb == null)
            playerRb = player.GetComponent<Rigidbody2D>();
    }

    private void BuildStaticMapObjects()
    {
        ClearChildren(islandLabelsLayer);
        ClearChildren(questCircleLayer);

        if (markersLayer != null)
        {
            for (int i = markersLayer.childCount - 1; i >= 0; i--)
            {
                Transform child = markersLayer.GetChild(i);
                if (playerArrow != null && child == playerArrow) continue;
                Destroy(child.gameObject);
            }
        }

        waypoints.Clear();
        waypointButtons.Clear();
        waypointImages.Clear();
        landmarks.Clear();
        landmarkRects.Clear();
        merchantPins.Clear();
        merchantPinRects.Clear();
        islands.Clear();
        islandLabelRects.Clear();

        LocationVisitedTrigger[] foundIslands = FindObjectsByType<LocationVisitedTrigger>(FindObjectsInactive.Include);
        foreach (LocationVisitedTrigger isl in foundIslands)
        {
            if (isl == null || isl.Location == null || !isl.gameObject.activeInHierarchy) continue;
            islands.Add(isl);

            GameObject go = new GameObject($"IslandLabel_{isl.Location.displayName}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(islandLabelsLayer, false);
            go.layer = islandLabelsLayer.gameObject.layer;

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(260f, 36f);

            Image pill = go.GetComponent<Image>();
            pill.color = new Color(0.05f, 0.08f, 0.12f, 0.62f);
            pill.raycastTarget = false;

            GameObject txtGo = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(go.transform, false);
            txtGo.layer = go.layer;
            RectTransform trt = txtGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(8f, 2f);
            trt.offsetMax = new Vector2(-8f, -2f);

            TextMeshProUGUI tmp = txtGo.GetComponent<TextMeshProUGUI>();
            tmp.text = isl.Location.displayName;
            tmp.color = new Color(0.98f, 0.96f, 0.88f, 1f);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 15f;
            tmp.fontSizeMax = 24f;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;
            if (labelFont != null) tmp.font = labelFont;
            if (labelOutlineMaterial != null) tmp.fontSharedMaterial = labelOutlineMaterial;

            islandLabelRects.Add(rt);
        }

        if (questCircleLayer != null)
        {
            GameObject qcGo = new GameObject("QuestSearchCircle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            qcGo.transform.SetParent(questCircleLayer, false);
            qcGo.layer = questCircleLayer.gameObject.layer;

            questCircleRect = qcGo.GetComponent<RectTransform>();
            questCircleRect.anchorMin = new Vector2(0.5f, 0.5f);
            questCircleRect.anchorMax = new Vector2(0.5f, 0.5f);
            questCircleRect.pivot = new Vector2(0.5f, 0.5f);

            questCircleImage = qcGo.GetComponent<Image>();
            questCircleImage.sprite = questSearchRingSprite;
            questCircleImage.color = Color.white;
            questCircleImage.preserveAspect = true;
            questCircleImage.raycastTarget = false;
            qcGo.SetActive(false);
        }

        MapLandmark[] foundLandmarks = FindObjectsByType<MapLandmark>(FindObjectsInactive.Include);
        foreach (MapLandmark lm in foundLandmarks)
        {
            if (lm == null || !lm.gameObject.activeInHierarchy) continue;
            landmarks.Add(lm);

            GameObject go = new GameObject($"Landmark_{lm.landmarkName}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(markersLayer, false);
            go.layer = markersLayer.gameObject.layer;

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(landmarkMarkerSize, landmarkMarkerSize);

            Image img = go.GetComponent<Image>();
            img.sprite = ResolveLandmarkSprite(lm);
            img.preserveAspect = true;
            img.raycastTarget = false;

            landmarkRects.Add(rt);
        }

        // Auto-pin all Material Merchants (Tolan, Corin, etc.) with crisp Gold-Medallion Merchant icons!
        Sprite merchantGoldIcon = ResolveMerchantIconSprite();
        ShopInteraction[] foundShops = FindObjectsByType<ShopInteraction>(FindObjectsInactive.Include);
        for (int i = 0; i < foundShops.Length; i++)
        {
            ShopInteraction s = foundShops[i];
            if (s == null || !s.gameObject.activeInHierarchy || s.shopMode != ShopMode.MaterialMerchant) continue;
            if (s.GetComponent<MapLandmark>() != null) continue;

            merchantPins.Add(s.transform);
            RectTransform mRt = CreateMerchantBadgePin(markersLayer, $"MerchantPin_{s.merchantDisplayName}", landmarkMarkerSize, merchantGoldIcon);
            merchantPinRects.Add(mRt);
        }

        TeleportPoint[] foundWaypoints = FindObjectsByType<TeleportPoint>(FindObjectsInactive.Include);
        foreach (TeleportPoint wp in foundWaypoints)
        {
            if (wp == null || !wp.gameObject.activeInHierarchy) continue;
            waypoints.Add(wp);

            GameObject go = new GameObject($"Waypoint_{wp.waypointName}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(markersLayer, false);
            go.layer = markersLayer.gameObject.layer;

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(waypointMarkerSize, waypointMarkerSize);

            Image img = go.GetComponent<Image>();
            img.sprite = wp.IsUnlocked ? waypointUnlockedSprite : waypointLockedSprite;
            img.preserveAspect = true;
            img.raycastTarget = true;

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            TeleportPoint captured = wp;
            btn.onClick.AddListener(() => SelectWaypoint(captured));

            waypointButtons.Add(btn);
            waypointImages.Add(img);
        }

        if (playerArrow != null)
        {
            playerArrow.sizeDelta = new Vector2(playerArrowSize, playerArrowSize);
            playerArrow.SetAsLastSibling();
        }

        UpdateDynamicPositions();
    }

    private Sprite ResolveLandmarkSprite(MapLandmark lm)
    {
        if (lm.customIcon != null) return lm.customIcon;
        if (lm.kind == MapLandmark.LandmarkKind.Guild && guildPinSprite != null) return guildPinSprite;
        return shopPinSprite;
    }

    private void UpdateDynamicPositions()
    {
        if (worldMapCamera == null || mapContent == null) return;

        float invScale = 1f / Mathf.Max(0.25f, currentZoom);
        Vector3 markerScale = Vector3.one * invScale;
        Vector3 labelScale = Vector3.one * Mathf.Clamp(invScale, 0.35f, 0.95f);

        for (int i = 0; i < islands.Count && i < islandLabelRects.Count; i++)
        {
            if (islands[i] == null || islandLabelRects[i] == null) continue;
            Vector3 centerPos = islands[i].transform.position;
            if (islands[i].TryGetComponent(out Collider2D col))
                centerPos = col.bounds.center;

            islandLabelRects[i].anchoredPosition = WorldToMapLocal(centerPos);
            islandLabelRects[i].localScale = labelScale;
        }

        for (int i = 0; i < landmarks.Count && i < landmarkRects.Count; i++)
        {
            if (landmarks[i] == null || landmarkRects[i] == null) continue;
            landmarkRects[i].anchoredPosition = WorldToMapLocal(landmarks[i].transform.position);
            landmarkRects[i].localScale = markerScale;
        }

        for (int i = 0; i < merchantPins.Count && i < merchantPinRects.Count; i++)
        {
            if (merchantPins[i] == null || merchantPinRects[i] == null) continue;
            merchantPinRects[i].anchoredPosition = WorldToMapLocal(merchantPins[i].position);
            merchantPinRects[i].localScale = markerScale;
        }

        for (int i = 0; i < waypoints.Count && i < waypointButtons.Count; i++)
        {
            if (waypoints[i] == null || waypointButtons[i] == null) continue;
            RectTransform rt = waypointButtons[i].GetComponent<RectTransform>();
            rt.anchoredPosition = WorldToMapLocal(waypoints[i].transform.position);
            rt.localScale = markerScale;
        }

        if (playerArrow != null)
            playerArrow.localScale = markerScale;
    }

    private void UpdatePlayerMarkerAndArrow()
    {
        if (player == null || playerArrow == null || worldMapCamera == null || mapContent == null) return;

        playerArrow.anchoredPosition = WorldToMapLocal(player.position);

        if (minimapController != null && minimapController.minimapPlayerArrow != null)
        {
            playerArrow.localRotation = minimapController.minimapPlayerArrow.localRotation;
            return;
        }

        if (playerRb != null && playerRb.linearVelocity.sqrMagnitude > 0.04f)
        {
            Vector2 v = playerRb.linearVelocity;
            arrowAngle = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg - 90f;
        }
        else
        {
            arrowAngle = player.localScale.x < 0f ? 90f : -90f;
        }

        playerArrow.localRotation = Quaternion.Euler(0f, 0f, arrowAngle);
    }

    public void RefreshWaypointStates()
    {
        for (int i = 0; i < waypoints.Count && i < waypointImages.Count; i++)
        {
            if (waypoints[i] == null || waypointImages[i] == null) continue;
            waypointImages[i].sprite = waypoints[i].IsUnlocked ? waypointUnlockedSprite : waypointLockedSprite;
        }
    }

    private void SelectWaypoint(TeleportPoint wp)
    {
        if (wp == null) return;
        selectedWaypoint = wp;
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();

        if (waypointInfoPanel != null) waypointInfoPanel.SetActive(true);
        if (waypointTitleText != null) waypointTitleText.text = wp.waypointName;
        if (waypointRegionText != null)
            waypointRegionText.text = string.IsNullOrWhiteSpace(wp.regionName) ? "Fast Travel Waypoint" : wp.regionName;

        bool unlocked = wp.IsUnlocked;
        if (waypointStatusText != null)
        {
            waypointStatusText.text = unlocked
                ? "<color=#7CFF9B>Unlocked</color>"
                : "<color=#FF9E8A>Locked - Visit to unlock</color>";
        }

        if (teleportActionButton != null)
            teleportActionButton.interactable = true;

        if (teleportActionLabel != null)
            teleportActionLabel.text = unlocked ? "TELEPORT" : "LOCKED";
    }

    private void HideWaypointInfo()
    {
        selectedWaypoint = null;
        if (waypointInfoPanel != null) waypointInfoPanel.SetActive(false);
    }

    private void ExecuteSelectedTeleport()
    {
        if (selectedWaypoint == null) return;
        if (!selectedWaypoint.IsUnlocked)
        {
            if (SFXManager.Instance != null) SFXManager.Instance.PlayUiDeny();
            GameToastUI.Show("WAYPOINT LOCKED", "Visit " + selectedWaypoint.waypointName + " on foot first to unlock fast travel.");
            return;
        }

        ResolvePlayer();
        if (player == null) return;

        TeleportPoint dest = selectedWaypoint;
        CloseMap();
        dest.TeleportPlayerHere(player);
    }

    private void OpenWorldMapFromWaypoint()
    {
        if (UIManager.Instance != null)
            UIManager.Instance.ToggleWorldMap();
    }

    private void CloseMap()
    {
        if (UIManager.Instance != null)
            UIManager.Instance.CloseAllMenus();
    }

    public void OnBeginDrag(PointerEventData eventData) { }

    public void OnDrag(PointerEventData eventData)
    {
        if (!IsMapOpen() || mapContent == null || mapViewport == null) return;

        Canvas rootCanvas = GetComponentInParent<Canvas>();
        float scaleFactor = rootCanvas != null ? Mathf.Max(0.01f, rootCanvas.scaleFactor) : 1f;
        Vector2 delta = eventData.delta / scaleFactor;

        mapContent.anchoredPosition = ClampPan(mapContent.anchoredPosition + delta);
    }

    public void OnScroll(PointerEventData eventData)
    {
        if (!IsMapOpen()) return;
        float scroll = eventData.scrollDelta.y;
        if (Mathf.Abs(scroll) > 0.01f)
            SetZoom(currentZoom + Mathf.Sign(scroll) * scrollWheelStep);
    }

    private void HandlePinchZoom()
    {
        if (Touchscreen.current == null) return;

        var touches = Touchscreen.current.touches;
        int activeCount = 0;
        Vector2 p0 = Vector2.zero, p1 = Vector2.zero;

        for (int i = 0; i < touches.Count; i++)
        {
            if (touches[i].press.isPressed)
            {
                if (activeCount == 0) p0 = touches[i].position.ReadValue();
                else if (activeCount == 1) p1 = touches[i].position.ReadValue();
                activeCount++;
                if (activeCount >= 2) break;
            }
        }

        if (activeCount == 2)
        {
            float dist = Vector2.Distance(p0, p1);
            if (lastPinchDist > 0f)
            {
                float delta = (dist - lastPinchDist) * 0.005f;
                if (Mathf.Abs(delta) > 0.001f)
                    SetZoom(currentZoom + delta);
            }
            lastPinchDist = dist;
        }
        else
        {
            lastPinchDist = -1f;
        }
    }

    private void OnZoomSliderChanged(float value)
    {
        if (!Mathf.Approximately(value, currentZoom))
            SetZoom(value);
    }

    public void SetZoom(float targetZoom, bool preserveCenter = true)
    {
        if (mapContent == null) return;

        float effectiveMin = ComputeMinimumCoverZoom();
        float clamped = Mathf.Clamp(targetZoom, effectiveMin, maxZoom);
        float oldZoom = Mathf.Max(0.01f, currentZoom);

        Vector2 nextPos = mapContent.anchoredPosition;
        if (preserveCenter)
            nextPos *= (clamped / oldZoom);

        currentZoom = clamped;
        mapContent.localScale = Vector3.one * currentZoom;
        mapContent.anchoredPosition = ClampPan(nextPos);

        if (zoomSlider != null)
            zoomSlider.SetValueWithoutNotify(currentZoom);

        UpdateDynamicPositions();
    }

    public void CenterOnPlayer()
    {
        ResolvePlayer();
        if (player == null || worldMapCamera == null || mapContent == null) return;

        Vector2 localPos = WorldToMapLocal(player.position);
        mapContent.anchoredPosition = ClampPan(-localPos * currentZoom);
    }

    private float ComputeMinimumCoverZoom()
    {
        if (mapViewport == null || mapContent == null) return minZoom;
        float wRatio = mapViewport.rect.width / Mathf.Max(1f, mapContent.rect.width);
        float hRatio = mapViewport.rect.height / Mathf.Max(1f, mapContent.rect.height);
        return Mathf.Max(minZoom, Mathf.Max(wRatio, hRatio));
    }

    private Vector2 ClampPan(Vector2 pos)
    {
        if (mapViewport == null || mapContent == null) return pos;

        float scaledW = mapContent.rect.width * currentZoom;
        float scaledH = mapContent.rect.height * currentZoom;
        float viewW = mapViewport.rect.width;
        float viewH = mapViewport.rect.height;

        float maxX = Mathf.Max(0f, (scaledW - viewW) * 0.5f);
        float maxY = Mathf.Max(0f, (scaledH - viewH) * 0.5f);

        return new Vector2(Mathf.Clamp(pos.x, -maxX, maxX), Mathf.Clamp(pos.y, -maxY, maxY));
    }

    private Vector2 WorldToMapLocal(Vector3 worldPos)
    {
        Vector3 vp = worldMapCamera.WorldToViewportPoint(worldPos);
        return new Vector2(
            (vp.x - 0.5f) * mapContent.rect.width,
            (vp.y - 0.5f) * mapContent.rect.height);
    }

    public void RefreshQuestSearchZone()
    {
        hasQuestCircle = false;

        QuestManager qm = QuestManager.Instance;
        if (qm == null)
        {
            UpdateQuestCircleVisual();
            return;
        }

        QuestSO tracked = qm.TrackedQuest;
        if (tracked == null)
        {
            List<QuestSO> active = qm.GetActiveQuests();
            if (active.Count > 0) tracked = active[0];
        }

        if (tracked == null)
        {
            UpdateQuestCircleVisual();
            return;
        }

        // Resolve parent multi-chapter quest to its active sub-quest chapter
        if (tracked.HasSubQuests)
        {
            QuestSO activeSub = qm.GetActiveSubQuest(tracked);
            if (activeSub != null) tracked = activeSub;
        }

        // 1. Ready to turn in -> circle the EXACT turn-in NPC!
        if (qm.IsQuestComplete(tracked))
        {
            if (TryFindQuestNpcPosition(tracked, forTurnIn: true, out Vector3 npcPos))
            {
                SetQuestSearchCircle(npcPos, 5.5f, tracked.questId + "_turnin");
                UpdateQuestCircleVisual();
                return;
            }
        }

        // 2. Active Escort -> circle escort destination (or waiting companion)
        if (tracked.isEscortQuest && !qm.IsEscortArrived(tracked))
        {
            if (EscortQuestManager.Instance != null &&
                EscortQuestManager.Instance.HasActiveEscort &&
                EscortQuestManager.Instance.ActiveEscortQuest == tracked &&
                EscortQuestManager.Instance.ActiveCompanion.IsWaitingForPlayer)
            {
                SetQuestSearchCircle(EscortQuestManager.Instance.ActiveCompanion.transform.position, 6.0f, tracked.questId + "_wait", applyOffset: false);
                UpdateQuestCircleVisual();
                return;
            }

            if (EscortQuestManager.TryResolveDestination(tracked, out Vector3 escortDest))
            {
                SetQuestSearchCircle(escortDest, Mathf.Clamp(tracked.escortArrivalRadius * 2f, 6f, 12f), tracked.questId + "_escort", applyOffset: false);
                UpdateQuestCircleVisual();
                return;
            }
        }

        // 3. Prioritize unvisited TargetLocation & TargetActor objectives FIRST
        //    (so quests like "Charts of Sunwashed Sands" lead you to Sunwashed Sands, NOT Hearthvale's bridge goblins!)
        Vector3? questRegionAnchor = null;
        if (tracked.objectives != null)
        {
            foreach (OtherObjectives obj in tracked.objectives)
            {
                if (obj == null) continue;
                qm.UpdateObjectiveProgress(tracked, obj);

                if (obj.TargetLocation != null && TryFindLocationBounds(obj.TargetLocation, out Vector3 locPos, out float locRad))
                {
                    if (!questRegionAnchor.HasValue) questRegionAnchor = locPos;
                    if (qm.GetCurrentAmount(tracked, obj) < obj.requiredAmount)
                    {
                        SetQuestSearchCircle(locPos, Mathf.Clamp(locRad, 7f, 16f), tracked.questId + "_loc", applyOffset: false);
                        UpdateQuestCircleVisual();
                        return;
                    }
                }

                if (obj.TargetActor != null && qm.GetCurrentAmount(tracked, obj) < obj.requiredAmount)
                {
                    if (TryFindActorNpcPosition(obj.TargetActor, out Vector3 actorPos))
                    {
                        SetQuestSearchCircle(actorPos, 6.5f, tracked.questId + "_actor");
                        UpdateQuestCircleVisual();
                        return;
                    }
                }
            }
        }

        // 4. Monster Kill Objective (anchored to quest's TargetLocation if one exists, otherwise nearest to player)
        if (!string.IsNullOrEmpty(tracked.targetMonsterId) && tracked.requiredAmount > 0)
        {
            QuestTracker tracker = qm.GetActiveTracker(tracked.questId);
            if (tracker == null || !tracker.IsGoalReached())
            {
                if (TryFindNearestEnemyPosition(tracked.targetMonsterId, out Vector3 enemyPos, questRegionAnchor))
                {
                    SetQuestSearchCircle(enemyPos, 8.5f, tracked.questId + "_kill");
                    UpdateQuestCircleVisual();
                    return;
                }
            }
        }

        // 5. Remaining TargetItem objectives
        if (tracked.objectives != null)
        {
            foreach (OtherObjectives obj in tracked.objectives)
            {
                if (obj == null) continue;
                qm.UpdateObjectiveProgress(tracked, obj);
                if (qm.GetCurrentAmount(tracked, obj) >= obj.requiredAmount) continue;

                if (obj.TargetItem != null && TryFindItemSearchPosition(obj.TargetItem, out Vector3 itemPos))
                {
                    SetQuestSearchCircle(itemPos, 8.0f, tracked.questId + "_item");
                    UpdateQuestCircleVisual();
                    return;
                }
            }
        }

        UpdateQuestCircleVisual();
    }

    private void SetQuestSearchCircle(Vector3 exactTarget, float radius, string seedKey, bool applyOffset = true)
    {
        Vector3 center = exactTarget;
        if (applyOffset)
        {
            // Deterministic FNV-1a hash from quest key + quantized target position
            // Places target 55%..74% away from circle center so it is never at the bullseye
            // while remaining strictly inside the golden search ring.
            uint h = 2166136261u;
            string key = string.IsNullOrEmpty(seedKey) ? "quest" : seedKey;
            for (int i = 0; i < key.Length; i++)
            {
                h ^= key[i];
                h *= 16777619u;
            }
            int qx = Mathf.RoundToInt(exactTarget.x * 10f);
            int qy = Mathf.RoundToInt(exactTarget.y * 10f);
            h ^= (uint)(qx * 73856093);
            h *= 16777619u;
            h ^= (uint)(qy * 19349663);
            h *= 16777619u;

            float angle = ((h & 0xFFFFu) / 65535f) * Mathf.PI * 2f;
            float distFrac = Mathf.Lerp(0.55f, 0.74f, (((h >> 16) & 0xFFFFu) / 65535f));
            float offsetDist = radius * distFrac;
            center += new Vector3(Mathf.Cos(angle) * offsetDist, Mathf.Sin(angle) * offsetDist, 0f);
        }

        hasQuestCircle = true;
        questExactTargetWorldPos = exactTarget;
        questCircleWorldPos = center;
        questCircleWorldRadius = radius;
    }

    private void UpdateQuestCircleVisual()
    {
        if (questCircleRect == null) return;

        if (!hasQuestCircle || worldMapCamera == null || mapContent == null)
        {
            questCircleRect.gameObject.SetActive(false);
            return;
        }

        questCircleRect.gameObject.SetActive(true);
        questCircleRect.anchoredPosition = WorldToMapLocal(questCircleWorldPos);

        float worldHeightVisible = worldMapCamera.orthographicSize * 2f;
        float diameterPx = (questCircleWorldRadius * 2f / Mathf.Max(1f, worldHeightVisible)) * mapContent.rect.height;
        diameterPx = Mathf.Clamp(diameterPx, 48f, 340f);
        questCircleRect.sizeDelta = new Vector2(diameterPx, diameterPx);
        questCircleRect.localScale = Vector3.one;
    }

    private bool TryFindNearestEnemyPosition(string monsterId, out Vector3 result, Vector3? anchorOverride = null)
    {
        result = Vector3.zero;
        Vector3 playerPos = player != null ? player.position : Vector3.zero;

        EnemyHealth[] enemies = FindObjectsByType<EnemyHealth>(FindObjectsInactive.Include);

        // 1. If the quest has a regional island anchor, ONLY prefer enemies actually on that island (<= 22u).
        if (anchorOverride.HasValue)
        {
            float bestAnchorDistSq = 22f * 22f;
            bool foundOnIsland = false;
            for (int i = 0; i < enemies.Length; i++)
            {
                EnemyHealth e = enemies[i];
                if (e == null || e.IsDead || !e.gameObject.activeInHierarchy) continue;
                if (!string.Equals(e.monsterId, monsterId, StringComparison.OrdinalIgnoreCase)) continue;

                float dSq = (e.transform.position - anchorOverride.Value).sqrMagnitude;
                if (dSq < bestAnchorDistSq)
                {
                    bestAnchorDistSq = dSq;
                    result = e.transform.position;
                    foundOnIsland = true;
                }
            }
            if (foundOnIsland) return true;
        }

        // 2. Otherwise pick the closest live matching enemy to the Player so we NEVER point to an empty beach!
        float bestPlayerDistSq = float.MaxValue;
        bool found = false;
        for (int i = 0; i < enemies.Length; i++)
        {
            EnemyHealth e = enemies[i];
            if (e == null || e.IsDead || !e.gameObject.activeInHierarchy) continue;
            if (!string.Equals(e.monsterId, monsterId, StringComparison.OrdinalIgnoreCase)) continue;

            float dSq = (e.transform.position - playerPos).sqrMagnitude;
            if (dSq < bestPlayerDistSq)
            {
                bestPlayerDistSq = dSq;
                result = e.transform.position;
                found = true;
            }
        }
        return found;
    }

    private bool TryFindLocationBounds(LocationSO loc, out Vector3 center, out float radius)
    {
        center = Vector3.zero;
        radius = 10f;
        LocationVisitedTrigger[] triggers = FindObjectsByType<LocationVisitedTrigger>(FindObjectsInactive.Include);
        foreach (var t in triggers)
        {
            if (t == null || t.Location != loc) continue;
            if (t.TryGetComponent(out Collider2D col))
            {
                center = col.bounds.center;
                radius = Mathf.Max(col.bounds.extents.x, col.bounds.extents.y) * 0.7f;
            }
            else
            {
                center = t.transform.position;
            }
            return true;
        }
        return false;
    }

    private bool TryFindActorNpcPosition(ActorSO actor, out Vector3 pos)
    {
        pos = Vector3.zero;
        if (actor == null) return false;
        string actorName = !string.IsNullOrWhiteSpace(actor.actorName) ? actor.actorName.Trim() : actor.name.Trim();
        string compactActor = actorName.Replace(" ", "");

        NPC_Talk[] talks = FindObjectsByType<NPC_Talk>(FindObjectsInactive.Include);

        // Pass 1: exact NPC GameObject name or NPC_NameTag match (guarantees BlueBob/RedBob/Shin/Rio accuracy)
        for (int i = 0; i < talks.Length; i++)
        {
            NPC_Talk talk = talks[i];
            if (talk == null || !talk.gameObject.activeInHierarchy) continue;
            string goCompact = talk.gameObject.name.Replace(" ", "");
            if (string.Equals(goCompact, compactActor, StringComparison.OrdinalIgnoreCase))
            {
                pos = talk.transform.position;
                return true;
            }
            NPC_NameTag nt = talk.GetComponent<NPC_NameTag>();
            if (nt != null && string.Equals(nt.ResolveDisplayName().Replace(" ", ""), compactActor, StringComparison.OrdinalIgnoreCase))
            {
                pos = talk.transform.position;
                return true;
            }
        }

        // Pass 2: conversation dialogue line actor match
        for (int i = 0; i < talks.Length; i++)
        {
            NPC_Talk talk = talks[i];
            if (talk == null || !talk.gameObject.activeInHierarchy || talk.Conversations == null) continue;
            foreach (DialogueSO convo in talk.Conversations)
            {
                if (convo == null || convo.dialogueLines == null) continue;
                foreach (var line in convo.dialogueLines)
                {
                    if (line != null && line.actor == actor)
                    {
                        pos = talk.transform.position;
                        return true;
                    }
                }
            }
        }
        return false;
    }

    private bool TryFindQuestNpcPosition(QuestSO quest, bool forTurnIn, out Vector3 pos)
    {
        pos = Vector3.zero;
        NPC_Talk[] talks = FindObjectsByType<NPC_Talk>(FindObjectsInactive.Include);

        // Pass 1: exact turn-in dialogue (soQuestRequirementState == Completed) or direct offer
        foreach (NPC_Talk talk in talks)
        {
            if (talk == null || !talk.gameObject.activeInHierarchy || talk.Conversations == null) continue;
            foreach (DialogueSO convo in talk.Conversations)
            {
                if (convo == null) continue;
                if (forTurnIn && convo.requiredQuestSO == quest && convo.soQuestRequirementState == QuestState.Completed)
                {
                    pos = talk.transform.position;
                    return true;
                }
                if (!forTurnIn && convo.questSOToTrigger == quest)
                {
                    pos = talk.transform.position;
                    return true;
                }
            }
        }

        // Pass 2: fallback to involvedActors or any matching requiredQuestSO
        if (forTurnIn && quest.involvedActors != null && quest.involvedActors.Count > 0)
        {
            if (TryFindActorNpcPosition(quest.involvedActors[0], out pos))
                return true;
        }

        foreach (NPC_Talk talk in talks)
        {
            if (talk == null || !talk.gameObject.activeInHierarchy || talk.Conversations == null) continue;
            foreach (DialogueSO convo in talk.Conversations)
            {
                if (convo != null && forTurnIn && convo.requiredQuestSO == quest)
                {
                    pos = talk.transform.position;
                    return true;
                }
            }
        }
        return false;
    }

    private bool TryFindItemSearchPosition(ItemSO targetItem, out Vector3 pos)
    {
        pos = Vector3.zero;
        Vector3 refPos = player != null ? player.position : Vector3.zero;
        float bestDistSq = float.MaxValue;
        bool found = false;

        Loot[] allLoot = FindObjectsByType<Loot>(FindObjectsInactive.Include);
        for (int i = 0; i < allLoot.Length; i++)
        {
            Loot l = allLoot[i];
            if (l == null || !l.gameObject.activeInHierarchy) continue;

            ItemSO lootItem = ExtractLootItemSO(l);
            bool matches = (lootItem == targetItem) ||
                           (lootItem == null && l.gameObject.name.IndexOf(targetItem.itemName, StringComparison.OrdinalIgnoreCase) >= 0);

            if (!matches) continue;

            float dSq = (l.transform.position - refPos).sqrMagnitude;
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                pos = l.transform.position;
                found = true;
            }
        }

        if (!found)
        {
            EnemyHealth[] enemies = FindObjectsByType<EnemyHealth>(FindObjectsInactive.Include);
            for (int i = 0; i < enemies.Length; i++)
            {
                EnemyHealth e = enemies[i];
                if (e == null || e.IsDead || !e.gameObject.activeInHierarchy) continue;
                float dSq = (e.transform.position - refPos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    pos = e.transform.position;
                    found = true;
                }
            }
        }

        return found;
    }

    private static ItemSO ExtractLootItemSO(Loot loot)
    {
        if (!searchedLootItemField)
        {
            searchedLootItemField = true;
            FieldInfo[] fields = typeof(Loot).GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++)
            {
                if (fields[i].FieldType == typeof(ItemSO))
                {
                    cachedLootItemField = fields[i];
                    break;
                }
            }
        }

        return cachedLootItemField != null ? cachedLootItemField.GetValue(loot) as ItemSO : null;
    }

    private void HandleStandingWaypointChanged(TeleportPoint activePoint)
    {
        if (standingWaypoint != null && standingWaypoint != activePoint)
            InteractPromptUI.UnregisterTarget(standingWaypoint);

        standingWaypoint = activePoint;

        if (standingWaypoint != null)
        {
            TeleportPoint captured = standingWaypoint;
            InteractPromptUI.RegisterTarget(
                captured,
                InteractPromptUI.PromptKind.Waypoint,
                () => "TELEPORT",
                OpenWorldMapFromWaypoint,
                () => standingWaypoint == captured && !IsMapOpen());
        }

        // Hide the legacy bottom-center TELEPORT [F] button whenever the unified InteractPromptUI pill is active
        if (onSiteTeleportButtonRoot != null)
        {
            bool showLegacy = activePoint != null && !IsMapOpen() && InteractPromptUI.Instance == null;
            onSiteTeleportButtonRoot.SetActive(showLegacy);
        }
    }

    private void HandleWaypointUnlocked(TeleportPoint wp)
    {
        RefreshWaypointStates();
        if (wp != null)
            ShowDiscoveryToast($"WAYPOINT DISCOVERED: {wp.waypointName.ToUpperInvariant()}");
    }

    private void HandleLocationEntered(LocationSO loc)
    {
        UpdateCurrentRegionHeader();
    }

    private void HandleQuestChanged(QuestSO _)
    {
        RefreshQuestSearchZone();
    }

    private void UpdateCurrentRegionHeader()
    {
        if (currentRegionText == null) return;
        currentRegionText.text = LocationVisitedTrigger.CurrentLocation != null
            ? LocationVisitedTrigger.CurrentLocation.displayName
            : "Hearthvale Crossing";
    }

    private void ShowDiscoveryToast(string message)
    {
        if (GameToastUI.Instance != null)
        {
            GameToastUI.Show("WAYPOINT UNLOCKED", message);
            return;
        }

        if (discoveryToastGroup == null || discoveryToastText == null) return;
        discoveryToastText.text = message;
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastRoutine = StartCoroutine(ToastRoutine());
    }

    private IEnumerator ToastRoutine()
    {
        discoveryToastGroup.alpha = 1f;
        yield return new WaitForSecondsRealtime(2.4f);

        float t = 0f;
        while (t < 0.6f)
        {
            t += Time.unscaledDeltaTime;
            discoveryToastGroup.alpha = Mathf.Lerp(1f, 0f, t / 0.6f);
            yield return null;
        }
        discoveryToastGroup.alpha = 0f;
        toastRoutine = null;
    }

    private bool IsMapOpen()
    {
        return worldMapCanvasGroup != null &&
               worldMapCanvasGroup.alpha > 0.5f &&
               worldMapCanvasGroup.interactable;
    }

    private static void ClearChildren(Transform parent)
    {
        if (parent == null) return;
        for (int i = parent.childCount - 1; i >= 0; i--)
            Destroy(parent.GetChild(i).gameObject);
    }

    public static Sprite ResolveMerchantIconSprite()
    {
        SaveAssetRegistry reg = SaveAssetRegistry.Load();
        if (reg != null && reg.items != null)
        {
            for (int i = 0; i < reg.items.Count; i++)
                if (reg.items[i] != null && reg.items[i].isGold && reg.items[i].icon != null)
                    return reg.items[i].icon;
        }
        ItemSO[] loaded = Resources.FindObjectsOfTypeAll<ItemSO>();
        for (int i = 0; i < loaded.Length; i++)
            if (loaded[i] != null && loaded[i].isGold && loaded[i].icon != null)
                return loaded[i].icon;
        return null;
    }

    public static RectTransform CreateMerchantBadgePin(Transform parent, string name, float size, Sprite goldSprite)
    {
        GameObject root = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Outline));
        root.transform.SetParent(parent, false);
        root.layer = parent.gameObject.layer;

        RectTransform rt = root.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(size * 0.84f, size * 0.84f);

        Image bg = root.GetComponent<Image>();
        bg.color = new Color(0.11f, 0.14f, 0.22f, 0.96f);
        bg.raycastTarget = false;

        Outline ring = root.GetComponent<Outline>();
        ring.effectColor = new Color(1.00f, 0.84f, 0.28f, 1f);
        ring.effectDistance = new Vector2(2.5f, -2.5f);

        if (goldSprite != null)
        {
            GameObject icGo = new GameObject("GoldIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            icGo.transform.SetParent(root.transform, false);
            icGo.layer = root.layer;
            RectTransform icRt = icGo.GetComponent<RectTransform>();
            icRt.anchorMin = Vector2.zero;
            icRt.anchorMax = Vector2.one;
            icRt.offsetMin = new Vector2(4f, 4f);
            icRt.offsetMax = new Vector2(-4f, -4f);
            Image icImg = icGo.GetComponent<Image>();
            icImg.sprite = goldSprite;
            icImg.color = Color.white;
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;
        }
        return rt;
    }
}