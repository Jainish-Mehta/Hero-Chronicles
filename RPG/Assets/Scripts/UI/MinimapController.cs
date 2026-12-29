using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MinimapController : MonoBehaviour
{
    private enum PinKind { WaypointUnlocked, WaypointLocked, Shop, Guild, Merchant }

    private struct MapPin
    {
        public Transform transform;
        public PinKind kind;
        public Sprite customSprite;
    }

    [Header("Core References")]
    public Transform player;
    public Camera minimapCamera;
    public WorldMapController worldMapController;

    [Header("Minimap UI")]
    public RectTransform minimapBlipContainer;
    public RectTransform minimapPlayerArrow;
    public RectTransform minimapQuestCircle;
    public RectTransform minimapQuestRimArrow;
    public Button minimapOpenButton;
    public float minimapOrthoSize = 18f;
    public float minimapClipPadding = 12f;

    [Header("Quest Shortcut & Mini Tracker")]
    public Button questShortcutButton;
    public GameObject questReadyBadge;
    public GameObject miniQuestTrackerRoot;
    public TMP_Text miniQuestTitleText;
    public TMP_Text miniQuestProgressText;
    public Button miniQuestTrackerButton;

    [Header("Clean Marker Sprites (Map UI Icon)")]
    public Sprite waypointUnlockedSprite;
    public Sprite waypointLockedSprite;
    public Sprite shopPinSprite;
    public Sprite guildPinSprite;
    public float waypointPinSize = 26f;
    public float landmarkPinSize = 24f;

    [Header("Refresh")]
    public float questRefreshInterval = 0.75f;

    [HideInInspector] public Camera worldMapCamera;
    [HideInInspector] public CanvasGroup worldMapCanvasGroup;
    [HideInInspector] public RectTransform worldMapBlipContainer;
    [HideInInspector] public RectTransform worldMapPlayerArrow;
    [HideInInspector] public Button worldMapCloseButton;
    [HideInInspector] public Sprite blipSprite;

    private Rigidbody2D playerRb;
    private float currentArrowAngle = -90f;
    private float nextQuestRefreshTime;

    private readonly List<MapPin> staticPins = new List<MapPin>(32);
    private readonly List<Image> pinPool = new List<Image>(32);
    private Sprite cachedMerchantGoldSprite;

    // Live Cyan Companion Blip during active Escort quests
    private RectTransform escortBlipRect;
    private Image escortBlipImage;

    private void Awake()
    {
        ResolvePlayer();

        if (minimapCamera != null)
        {
            minimapCamera.orthographic = true;
            minimapCamera.orthographicSize = minimapOrthoSize;
            int mapHiddenLayer = LayerMask.NameToLayer("MapHidden");
            if (mapHiddenLayer >= 0)
                minimapCamera.cullingMask &= ~(1 << mapHiddenLayer);
        }

        if (minimapOpenButton != null)
            minimapOpenButton.onClick.AddListener(HandleOpenWorldMap);

        if (questShortcutButton != null)
            questShortcutButton.onClick.AddListener(HandleOpenQuestLog);

        if (miniQuestTrackerButton != null)
            miniQuestTrackerButton.onClick.AddListener(HandleOpenQuestLog);
    }

    private void OnEnable()
    {
        QuestEvents.OnQuestAccepted += HandleQuestChanged;
        QuestEvents.OnQuestCompleted += HandleQuestChanged;
        QuestTracker.OnQuestProgressUpdated += HandleQuestChanged;
        QuestManager.OnTrackedQuestChanged += HandleQuestChanged;
        TeleportPoint.OnWaypointUnlocked += HandleWaypointUnlocked;
        Loot.OnItemLooted += HandleItemLooted;
    }

    private void OnDisable()
    {
        QuestEvents.OnQuestAccepted -= HandleQuestChanged;
        QuestEvents.OnQuestCompleted -= HandleQuestChanged;
        QuestTracker.OnQuestProgressUpdated -= HandleQuestChanged;
        QuestManager.OnTrackedQuestChanged -= HandleQuestChanged;
        TeleportPoint.OnWaypointUnlocked -= HandleWaypointUnlocked;
        Loot.OnItemLooted -= HandleItemLooted;
    }

    private void Start()
    {
        ScanCleanPins();
        RefreshQuestTrackerAndBadge();
    }

    private void Update()
    {
        if (Time.unscaledTime >= nextQuestRefreshTime)
        {
            nextQuestRefreshTime = Time.unscaledTime + questRefreshInterval;
            RefreshQuestTrackerAndBadge();
        }
    }

    private void LateUpdate()
    {
        if (player == null) ResolvePlayer();
        if (player == null) return;

        if (minimapCamera != null)
        {
            Vector3 camPos = minimapCamera.transform.position;
            minimapCamera.transform.position = new Vector3(player.position.x, player.position.y, camPos.z);
        }

        UpdatePlayerArrowRotation();
        UpdateMinimapPins();
        UpdateMinimapEscortBlip();
        UpdateMinimapQuestGuide();
    }

    private void ResolvePlayer()
    {
        if (player == null)
        {
            GameObject pObj = GameObject.FindGameObjectWithTag("Player");
            if (pObj != null) player = pObj.transform;
        }

        if (player != null && playerRb == null)
        {
            playerRb = player.GetComponent<Rigidbody2D>();
            currentArrowAngle = player.localScale.x < 0f ? 90f : -90f;
        }
    }

    private void UpdatePlayerArrowRotation()
    {
        float targetAngle = currentArrowAngle;

        if (playerRb != null && playerRb.linearVelocity.sqrMagnitude > 0.04f)
        {
            Vector2 vel = playerRb.linearVelocity;
            targetAngle = Mathf.Atan2(vel.y, vel.x) * Mathf.Rad2Deg - 90f;
        }
        else if (player != null)
        {
            float facingAngle = player.localScale.x < 0f ? 90f : -90f;
            if (Mathf.Abs(Mathf.DeltaAngle(currentArrowAngle, -facingAngle)) < 25f)
                targetAngle = facingAngle;
        }

        currentArrowAngle = Mathf.LerpAngle(currentArrowAngle, targetAngle, Time.unscaledDeltaTime * 16f);

        if (minimapPlayerArrow != null)
            minimapPlayerArrow.localRotation = Quaternion.Euler(0f, 0f, currentArrowAngle);
    }

    public void ScanCleanPins()
    {
        staticPins.Clear();

        TeleportPoint[] waypoints = FindObjectsByType<TeleportPoint>(FindObjectsInactive.Include);
        for (int i = 0; i < waypoints.Length; i++)
        {
            TeleportPoint wp = waypoints[i];
            if (wp == null || !wp.gameObject.activeInHierarchy) continue;
            staticPins.Add(new MapPin
            {
                transform = wp.transform,
                kind = wp.IsUnlocked ? PinKind.WaypointUnlocked : PinKind.WaypointLocked
            });
        }

        MapLandmark[] landmarks = FindObjectsByType<MapLandmark>(FindObjectsInactive.Include);
        for (int i = 0; i < landmarks.Length; i++)
        {
            MapLandmark lm = landmarks[i];
            if (lm == null || !lm.gameObject.activeInHierarchy) continue;
            PinKind pk = lm.kind == MapLandmark.LandmarkKind.Guild
                ? PinKind.Guild
                : (lm.kind == MapLandmark.LandmarkKind.Merchant ? PinKind.Merchant : PinKind.Shop);
            staticPins.Add(new MapPin
            {
                transform = lm.transform,
                kind = pk,
                customSprite = lm.customIcon
            });
        }

        // Auto-add Material Merchants (Tolan, Corin, etc.) to Minimap
        ShopInteraction[] shops = FindObjectsByType<ShopInteraction>(FindObjectsInactive.Include);
        for (int i = 0; i < shops.Length; i++)
        {
            ShopInteraction s = shops[i];
            if (s == null || !s.gameObject.activeInHierarchy || s.shopMode != ShopMode.MaterialMerchant) continue;
            if (s.GetComponent<MapLandmark>() != null) continue;
            staticPins.Add(new MapPin
            {
                transform = s.transform,
                kind = PinKind.Merchant
            });
        }
    }

    private void UpdateMinimapPins()
    {
        if (minimapCamera == null || minimapBlipContainer == null) return;

        float width = minimapBlipContainer.rect.width;
        float height = minimapBlipContainer.rect.height;
        float maxRadius = Mathf.Min(width, height) * 0.5f - minimapClipPadding;
        float maxRadiusSq = maxRadius * maxRadius;

        int used = 0;
        for (int i = 0; i < staticPins.Count; i++)
        {
            MapPin pin = staticPins[i];
            if (pin.transform == null || !pin.transform.gameObject.activeInHierarchy) continue;

            Vector3 vp = minimapCamera.WorldToViewportPoint(pin.transform.position);
            if (vp.z < 0f) continue;

            float x = (vp.x - 0.5f) * width;
            float y = (vp.y - 0.5f) * height;
            if ((x * x + y * y) > maxRadiusSq) continue;

            Image img = GetOrCreatePinImage(used++);
            img.gameObject.SetActive(true);
            img.sprite = ResolvePinSprite(pin);
            img.color = Color.white;

            float size = (pin.kind == PinKind.WaypointUnlocked || pin.kind == PinKind.WaypointLocked)
                ? waypointPinSize
                : landmarkPinSize;

            RectTransform rt = img.rectTransform;
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(size, size);
        }

        for (int i = used; i < pinPool.Count; i++)
        {
            if (pinPool[i] != null && pinPool[i].gameObject.activeSelf)
                pinPool[i].gameObject.SetActive(false);
        }
    }

    private void UpdateMinimapEscortBlip()
    {
        EscortQuestManager eqm = EscortQuestManager.Instance;
        if (eqm == null || !eqm.HasActiveEscort || minimapCamera == null || minimapBlipContainer == null)
        {
            if (escortBlipRect != null && escortBlipRect.gameObject.activeSelf)
                escortBlipRect.gameObject.SetActive(false);
            return;
        }

        EnsureEscortBlip();
        if (escortBlipRect == null) return;

        float width = minimapBlipContainer.rect.width;
        float height = minimapBlipContainer.rect.height;
        float maxRadius = Mathf.Min(width, height) * 0.5f - minimapClipPadding;

        Vector3 vp = minimapCamera.WorldToViewportPoint(eqm.ActiveCompanion.transform.position);
        Vector2 local = new Vector2((vp.x - 0.5f) * width, (vp.y - 0.5f) * height);
        if (local.magnitude > maxRadius)
            local = local.normalized * maxRadius;

        escortBlipRect.gameObject.SetActive(true);
        escortBlipRect.anchoredPosition = local;

        // Gentle cyan pulse
        float pulse = 1f + Mathf.Sin(Time.unscaledTime * 5f) * 0.14f;
        escortBlipRect.localScale = Vector3.one * pulse;
    }

    private void EnsureEscortBlip()
    {
        if (escortBlipRect != null || minimapBlipContainer == null) return;

        GameObject go = new GameObject("EscortCompanionBlip", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(minimapBlipContainer, false);
        go.layer = minimapBlipContainer.gameObject.layer;

        escortBlipRect = go.GetComponent<RectTransform>();
        escortBlipRect.anchorMin = new Vector2(0.5f, 0.5f);
        escortBlipRect.anchorMax = new Vector2(0.5f, 0.5f);
        escortBlipRect.pivot = new Vector2(0.5f, 0.5f);
        escortBlipRect.sizeDelta = new Vector2(16f, 16f);

        escortBlipImage = go.GetComponent<Image>();
        escortBlipImage.sprite = blipSprite;
        escortBlipImage.color = new Color(0.28f, 0.94f, 1.00f, 1f);
        escortBlipImage.raycastTarget = false;

        if (minimapPlayerArrow != null)
            go.transform.SetSiblingIndex(Mathf.Max(0, minimapPlayerArrow.GetSiblingIndex()));
    }

    private void UpdateMinimapQuestGuide()
    {
        if (worldMapController == null || !worldMapController.HasActiveQuestCircle || minimapCamera == null || minimapBlipContainer == null)
        {
            if (minimapQuestCircle != null) minimapQuestCircle.gameObject.SetActive(false);
            if (minimapQuestRimArrow != null) minimapQuestRimArrow.gameObject.SetActive(false);
            return;
        }

        float width = minimapBlipContainer.rect.width;
        float height = minimapBlipContainer.rect.height;
        float maxRadius = Mathf.Min(width, height) * 0.5f - 10f;

        Vector3 vp = minimapCamera.WorldToViewportPoint(worldMapController.QuestCircleWorldPos);
        Vector2 local = new Vector2((vp.x - 0.5f) * width, (vp.y - 0.5f) * height);
        float dist = local.magnitude;

        if (minimapQuestCircle != null)
        {
            float worldVis = minimapCamera.orthographicSize * 2f;
            float diam = (worldMapController.QuestCircleWorldRadius * 2f / Mathf.Max(1f, worldVis)) * height;
            minimapQuestCircle.gameObject.SetActive(true);
            minimapQuestCircle.anchoredPosition = local;
            minimapQuestCircle.sizeDelta = new Vector2(diam, diam);
        }

        if (minimapQuestRimArrow != null)
        {
            bool offRim = dist > maxRadius * 0.85f;
            minimapQuestRimArrow.gameObject.SetActive(offRim);
            if (offRim && dist > 0.01f)
            {
                Vector2 dir = local / dist;
                minimapQuestRimArrow.anchoredPosition = dir * (maxRadius - 2f);
                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
                minimapQuestRimArrow.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
        }
    }

    private Sprite ResolvePinSprite(MapPin pin)
    {
        if (pin.customSprite != null) return pin.customSprite;
        switch (pin.kind)
        {
            case PinKind.WaypointUnlocked: return waypointUnlockedSprite;
            case PinKind.WaypointLocked: return waypointLockedSprite;
            case PinKind.Guild: return guildPinSprite;
            case PinKind.Merchant:
                if (cachedMerchantGoldSprite == null)
                    cachedMerchantGoldSprite = WorldMapController.ResolveMerchantIconSprite();
                return cachedMerchantGoldSprite != null ? cachedMerchantGoldSprite : shopPinSprite;
            default: return shopPinSprite;
        }
    }

    private Image GetOrCreatePinImage(int index)
    {
        while (pinPool.Count <= index)
        {
            GameObject go = new GameObject($"MapPin_{pinPool.Count}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(minimapBlipContainer, false);
            go.layer = minimapBlipContainer.gameObject.layer;

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.localScale = Vector3.one;

            Image img = go.GetComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;

            if (minimapPlayerArrow != null)
                go.transform.SetSiblingIndex(Mathf.Max(0, minimapPlayerArrow.GetSiblingIndex()));

            pinPool.Add(img);
        }

        return pinPool[index];
    }

    private void HandleWaypointUnlocked(TeleportPoint _)
    {
        ScanCleanPins();
    }

    private void HandleQuestChanged(QuestSO _)
    {
        RefreshQuestTrackerAndBadge();
        if (worldMapController != null)
            worldMapController.RefreshQuestSearchZone();
    }

    private void HandleItemLooted(ItemSO item, int qty, Vector3 pos)
    {
        RefreshQuestTrackerAndBadge();
        if (worldMapController != null)
            worldMapController.RefreshQuestSearchZone();
    }

    public void RefreshQuestTrackerAndBadge()
    {
        QuestManager qm = QuestManager.Instance;
        if (qm == null)
        {
            if (questReadyBadge != null) questReadyBadge.SetActive(false);
            if (miniQuestTrackerRoot != null) miniQuestTrackerRoot.SetActive(false);
            return;
        }

        List<QuestSO> active = qm.GetActiveQuests();
        bool anyReady = false;
        QuestSO featured = qm.TrackedQuest != null && qm.IsQuestAccepted(qm.TrackedQuest)
            ? qm.TrackedQuest
            : null;

        for (int i = 0; i < active.Count; i++)
        {
            QuestSO q = active[i];
            if (q == null) continue;
            if (featured == null) featured = q;
            if (qm.IsQuestComplete(q)) anyReady = true;
        }

        if (questReadyBadge != null)
            questReadyBadge.SetActive(anyReady);

        if (miniQuestTrackerRoot != null)
        {
            bool showTracker = featured != null;
            miniQuestTrackerRoot.SetActive(showTracker);

            if (showTracker)
            {
                if (miniQuestTitleText != null)
                    miniQuestTitleText.text = featured.questName;

                if (miniQuestProgressText != null)
                    miniQuestProgressText.text = BuildQuestSummaryLine(qm, featured);
            }
        }
    }

    private static string BuildQuestSummaryLine(QuestManager qm, QuestSO quest)
    {
        if (quest == null) return "";
        if (quest.HasSubQuests)
        {
            QuestSO activeSub = qm.GetActiveSubQuest(quest);
            if (activeSub != null) quest = activeSub;
        }

        if (qm.IsQuestComplete(quest))
        {
            string turnInWho = (quest.involvedActors != null && quest.involvedActors.Count > 0 && quest.involvedActors[0] != null)
                ? quest.involvedActors[0].actorName
                : "";
            return string.IsNullOrEmpty(turnInWho)
                ? "<color=#FFD95A>Ready to turn in!</color>"
                : "<color=#FFD95A>Report to " + turnInWho + "</color>";
        }

        if (quest.isEscortQuest && !qm.IsEscortArrived(quest))
        {
            string destName = quest.escortDestinationLocation != null
                ? quest.escortDestinationLocation.displayName
                : "Destination";
            return "<color=#6CEEFF>Escort to " + destName + "</color>";
        }

        // Prioritize unvisited Location & Actor objectives before kill count
        if (quest.objectives != null)
        {
            foreach (var obj in quest.objectives)
            {
                if (obj == null) continue;
                qm.UpdateObjectiveProgress(quest, obj);
                if (qm.GetCurrentAmount(quest, obj) >= obj.requiredAmount) continue;

                if (obj.TargetLocation != null)
                    return !string.IsNullOrWhiteSpace(obj.description) ? obj.description : ("Visit " + obj.TargetLocation.displayName);

                if (obj.TargetActor != null)
                    return !string.IsNullOrWhiteSpace(obj.description) ? obj.description : ("Speak to " + obj.TargetActor.actorName);
            }
        }

        if (!string.IsNullOrEmpty(quest.targetMonsterId) && quest.requiredAmount > 0)
        {
            QuestTracker tracker = qm.GetActiveTracker(quest.questId);
            string prog = tracker != null ? tracker.GetProgressText() : ("0/" + quest.requiredAmount);
            return quest.targetMonsterId + ": " + prog;
        }

        if (quest.objectives != null)
        {
            foreach (var obj in quest.objectives)
            {
                if (obj == null) continue;
                qm.UpdateObjectiveProgress(quest, obj);
                string prog = qm.GetProgressText(quest, obj);
                if (prog == "Complete") continue;

                if (obj.TargetItem != null)
                    return obj.TargetItem.itemName + ": " + prog;

                return prog;
            }
        }

        return "In Progress";
    }

    private void HandleOpenWorldMap()
    {
        if (UIManager.Instance != null)
            UIManager.Instance.ToggleWorldMap();
    }

    private void HandleOpenQuestLog()
    {
        if (UIManager.Instance != null)
            UIManager.Instance.OpenQuestMenu();
    }
}