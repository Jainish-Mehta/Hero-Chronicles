using System.Collections;
using System.Reflection;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PlayerHealth : NetworkBehaviour
{
    [Header("UI References")]
    [SerializeField] private CanvasGroup respawnCanvas;
    public FadeInOut fadeController;
    public TMP_Text healthText;
    public Slider healthSlider;
    public Animator hpAnim;

    [Header("Settings")]
    public Transform respawnPoint;
    public int removeCanvasDelay = 3;
    public float respawnWhiteHoldDuration = 2.5f;
    public bool showPassiveRegenPopups = false;
    public int maxHealth = 20;

    public NetworkVariable<int> netHealth = new NetworkVariable<int>(
        20,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private int offlineHealth;
    private bool isDead;
    private bool isRespawning;
    private bool hasRequestedDeathPause;
    private float regenAccumulator;

    // Dedicated full-screen medieval Death Screen (sortingOrder 450 - covers 100% of HUD, below FadeInOut 500)
    private GameObject deathOverlayCanvasGo;
    private CanvasGroup deathOverlayGroup;
    private Button deathRespawnButton;
    private Button deathTitleButton;
    private Coroutine deathFadeRoutine;

    private Rigidbody2D rb;
    private Collider2D col;
    private SpriteRenderer sr;
    private Player_Movement moveScript;
    private Player_Combat combatScript;

    private bool IsOffline => NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening;
    private bool HasLocalControl => IsOffline || IsOwner;

    public int CurrentHealth => IsOffline ? offlineHealth : netHealth.Value;
    public bool IsDead => isDead;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        sr = GetComponent<SpriteRenderer>();
        if (sr == null) sr = GetComponentInChildren<SpriteRenderer>();
        moveScript = GetComponent<Player_Movement>();
        combatScript = GetComponent<Player_Combat>();
    }

    private void OnEnable()
    {
        StatsManager.OnMaxHealthChanged += HandleMaxHealthChanged;
        StatsManager.OnHealthChanged += HandleStatsHealthChanged;
    }

    private void OnDisable()
    {
        StatsManager.OnMaxHealthChanged -= HandleMaxHealthChanged;
        StatsManager.OnHealthChanged -= HandleStatsHealthChanged;
        ReleaseDeathPause();
    }

    public override void OnDestroy()
    {
        base.OnDestroy();
        ReleaseDeathPause();
        if (deathOverlayCanvasGo != null)
        {
            Destroy(deathOverlayCanvasGo);
            deathOverlayCanvasGo = null;
        }
    }

    private void Start()
    {
        if (IsOffline)
        {
            if (StatsManager.instance != null && StatsManager.instance.maxHealth > 0)
                maxHealth = StatsManager.instance.maxHealth;

            offlineHealth = maxHealth;
            isDead = false;
            isRespawning = false;
            regenAccumulator = 0f;
            BindLocalReferences();
            SyncStatsManager(offlineHealth);
            UpdateUI(offlineHealth, playAnim: false);
        }
    }

    private void Update()
    {
        if (!HasLocalControl || isDead || Time.deltaTime <= 0f) return;
        if (StatsManager.instance == null) return;

        float regenRate = StatsManager.instance.hpRegen;
        int current = CurrentHealth;

        if (regenRate <= 0f || current <= 0 || current >= maxHealth)
        {
            regenAccumulator = 0f;
            return;
        }

        regenAccumulator += regenRate * Time.deltaTime;
        if (regenAccumulator >= 1f)
        {
            int healAmount = Mathf.FloorToInt(regenAccumulator);
            regenAccumulator -= healAmount;
            ChangeHealth(healAmount, showPassiveRegenPopups);
        }
    }

    // Called by SaveSystem behind the opaque loader without triggering damage/heal popups
    public void ApplySavedHealth(int savedHp, bool wasSavedDead)
    {
        if (!IsOffline) return;
        BindLocalReferences();

        if (StatsManager.instance != null && StatsManager.instance.maxHealth > 0)
            maxHealth = StatsManager.instance.maxHealth;

        isDead = false;
        isRespawning = false;
        regenAccumulator = 0f;
        ReleaseDeathPause();
        HideLegacyRespawnCanvas();
        SetDeathOverlayVisible(false, instant: true);

        if (wasSavedDead || savedHp <= 0)
        {
            offlineHealth = maxHealth;
            if (respawnPoint != null)
                MoveAndSnapCamera(respawnPoint.position);
        }
        else
        {
            offlineHealth = Mathf.Clamp(savedHp, 1, maxHealth);
        }

        SyncStatsManager(offlineHealth);
        ToggleVisuals(true);
        UpdateUI(offlineHealth, playAnim: false);
        if (StatsManager.instance != null)
            StatsManager.instance.RefreshHealthUI();
    }

    public void WarpToSavedPosition(Vector3 targetPos)
    {
        MoveAndSnapCamera(targetPos);
    }

    public override void OnNetworkSpawn()
    {
        netHealth.OnValueChanged += OnHealthChanged;

        if (IsOwner)
        {
            BindLocalReferences();
            UpdateUI(netHealth.Value, playAnim: false);
        }

        if (IsServer)
        {
            netHealth.Value = maxHealth;
        }
    }

    public override void OnNetworkDespawn()
    {
        netHealth.OnValueChanged -= OnHealthChanged;
    }

    private void HandleMaxHealthChanged(int newMaxHealth)
    {
        if (!HasLocalControl) return;

        maxHealth = Mathf.Max(1, newMaxHealth);
        if (IsOffline)
        {
            if (StatsManager.instance != null)
                offlineHealth = Mathf.Clamp(StatsManager.instance.currentHealth, 0, maxHealth);
            else
                offlineHealth = Mathf.Clamp(offlineHealth, 0, maxHealth);

            UpdateUI(offlineHealth, playAnim: false);
        }
    }

    private void HandleStatsHealthChanged(int newCurrentHealth)
    {
        if (!HasLocalControl || !IsOffline) return;

        if (StatsManager.instance != null && StatsManager.instance.maxHealth > 0)
            maxHealth = StatsManager.instance.maxHealth;

        int clamped = Mathf.Clamp(newCurrentHealth, 0, maxHealth);
        int delta = clamped - offlineHealth;
        offlineHealth = clamped;
        if (delta > 0 && !isDead)
            FloatingDamageManager.SpawnHeal(GetPopupAnchor(), delta);
        UpdateUI(offlineHealth, playAnim: false);
    }

    private void BindLocalReferences()
    {
        if (respawnCanvas == null)
        {
            GameObject canvasObj = GameObject.Find("PlayerRespawnCanvas");
            if (canvasObj == null) canvasObj = GameObject.Find("PlayerRespanCanvas");
            if (canvasObj != null) respawnCanvas = canvasObj.GetComponent<CanvasGroup>();
        }

        if (healthText == null)
        {
            if (StatsManager.instance != null && StatsManager.instance.healthText != null)
            {
                healthText = StatsManager.instance.healthText;
            }
            else
            {
                GameObject textObj = GameObject.Find("HealthText");
                if (textObj == null) textObj = GameObject.Find("HP_Text");
                if (textObj != null) healthText = textObj.GetComponent<TMP_Text>();
            }
        }

        if (healthSlider == null)
        {
            if (StatsManager.instance != null && StatsManager.instance.healthSlider != null)
            {
                healthSlider = StatsManager.instance.healthSlider;
            }
            else
            {
                GameObject sliderObj = GameObject.Find("PlayerHpSlider");
                if (sliderObj != null) healthSlider = sliderObj.GetComponent<Slider>();
            }
        }

        if (hpAnim == null && healthText != null)
            hpAnim = healthText.GetComponent<Animator>();

        if (respawnPoint == null)
        {
            GameObject spawnObj = GameObject.Find("PlayerRespawnPoint");
            if (spawnObj == null) spawnObj = GameObject.Find("Player Respawn Point");
            if (spawnObj != null) respawnPoint = spawnObj.transform;
        }

        if (fadeController == null)
            fadeController = FindAnyObjectByType<FadeInOut>(FindObjectsInactive.Include);

        GameObject btnObj = GameObject.Find("RespawnButton");
        if (btnObj == null) btnObj = GameObject.Find("Respawn");
        if (btnObj != null && btnObj.TryGetComponent<Button>(out Button btn))
        {
            btn.onClick.RemoveListener(RespawnPlayer);
            btn.onClick.AddListener(RespawnPlayer);
        }

        PolishRespawnScreenIfNeeded();
    }

    private void PolishRespawnScreenIfNeeded()
    {
        HideLegacyRespawnCanvas();
        EnsureFullScreenDeathOverlayBuilt();
    }

    private void HideLegacyRespawnCanvas()
    {
        if (respawnCanvas == null) return;
        respawnCanvas.alpha = 0f;
        respawnCanvas.blocksRaycasts = false;
        respawnCanvas.interactable = false;
    }

    private void RequestDeathPause()
    {
        if (hasRequestedDeathPause) return;
        hasRequestedDeathPause = true;
        PauseManager.RequestPause();
    }

    private void ReleaseDeathPause()
    {
        if (!hasRequestedDeathPause) return;
        hasRequestedDeathPause = false;
        PauseManager.ReleasePause();
    }

    private void EnsureFullScreenDeathOverlayBuilt()
    {
        if (deathOverlayCanvasGo != null && deathOverlayGroup != null) return;

        // Clean any leftover instance if scene reloaded
        GameObject stale = GameObject.Find("DeathScreenCanvas_Root");
        if (stale != null) Destroy(stale);

        deathOverlayCanvasGo = new GameObject(
            "DeathScreenCanvas_Root",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        deathOverlayCanvasGo.transform.SetParent(null, false);
        int uiLayer = LayerMask.NameToLayer("UI");
        if (uiLayer >= 0) deathOverlayCanvasGo.layer = uiLayer;

        Canvas canvas = deathOverlayCanvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        // Strictly above all gameplay HUD/Minimap/Joystick/Modals, strictly below FadeInOut (500)
        canvas.sortingOrder = 450;

        CanvasScaler scaler = deathOverlayCanvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        deathOverlayGroup = deathOverlayCanvasGo.GetComponent<CanvasGroup>();
        deathOverlayGroup.alpha = 0f;
        deathOverlayGroup.interactable = false;
        deathOverlayGroup.blocksRaycasts = false;

        TMP_FontAsset titleFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/Bangers SDF");
        TMP_FontAsset bodyFont  = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        if (bodyFont == null) bodyFont = titleFont;
        Material outlineMat = Resources.Load<Material>("Fonts & Materials/StatsBlackOutline");

        // Clone authentic medieval panel, riveted steel inset & button sprites live from SettingsPanelUI
        ResolveAuthenticMedievalSprites(out Image panelFrameSrc, out Image insetFrameSrc, out Image buttonBarSrc);

        // 1. Fullscreen dark crimson-obsidian veil (blocks 100% of HUD clicks & dims frozen world)
        GameObject backdropGo = CreateDeathChild(deathOverlayCanvasGo.transform, "FullScreenBackdrop");
        StretchDeathFull(backdropGo.GetComponent<RectTransform>(), 0f, 0f);
        Image bdImg = backdropGo.AddComponent<Image>();
        bdImg.color = new Color(0.03f, 0.015f, 0.035f, 0.90f);
        bdImg.raycastTarget = true;

        // Subtle atmospheric crimson vignette bands along top and bottom of screen
        CreateCrimsonEdgeBar(backdropGo.transform, "TopCrimsonEdge", isTop: true);
        CreateCrimsonEdgeBar(backdropGo.transform, "BottomCrimsonEdge", isTop: false);

        // 2. Centered medieval dialog card (920 x 470)
        GameObject cardGo = CreateDeathChild(deathOverlayCanvasGo.transform, "FallenDialogCard");
        RectTransform cardRt = cardGo.GetComponent<RectTransform>();
        cardRt.anchorMin = new Vector2(0.5f, 0.5f);
        cardRt.anchorMax = new Vector2(0.5f, 0.5f);
        cardRt.pivot = new Vector2(0.5f, 0.5f);
        cardRt.anchoredPosition = Vector2.zero;
        cardRt.sizeDelta = new Vector2(920f, 470f);

        // Layer 0: Solid recessed dark slate core backing (prevents frozen world bleeding through hollow frames)
        GameObject coreBgGo = CreateDeathChild(cardGo.transform, "CardCoreFill");
        StretchDeathFull(coreBgGo.GetComponent<RectTransform>(), 14f, 14f);
        Image coreBg = coreBgGo.AddComponent<Image>();
        coreBg.color = new Color(0.085f, 0.095f, 0.135f, 0.98f);
        coreBg.raycastTarget = true;

        // Layer 1: Authentic medieval sliced frame (with gold-rimmed fallback)
        GameObject frameGo = CreateDeathChild(cardGo.transform, "CardMedievalFrame");
        StretchDeathFull(frameGo.GetComponent<RectTransform>(), 0f, 0f);
        Image frameImg = frameGo.AddComponent<Image>();
        frameImg.raycastTarget = false;
        if (panelFrameSrc != null && panelFrameSrc.sprite != null)
        {
            frameImg.sprite = panelFrameSrc.sprite;
            frameImg.type = panelFrameSrc.sprite.border != Vector4.zero ? Image.Type.Sliced : panelFrameSrc.type;
            frameImg.pixelsPerUnitMultiplier = panelFrameSrc.pixelsPerUnitMultiplier > 0.01f ? panelFrameSrc.pixelsPerUnitMultiplier : 2.2f;
            frameImg.color = new Color(0.92f, 0.88f, 0.90f, 1f);
        }
        else
        {
            frameImg.color = new Color(0.11f, 0.12f, 0.16f, 0.98f);
            Outline o = frameGo.AddComponent<Outline>();
            o.effectColor = new Color(0.84f, 0.64f, 0.26f, 0.95f);
            o.effectDistance = new Vector2(4f, -4f);
        }

        // Layer 2: Riveted iron/steel inner inset plate (matches Confirm Sale & SettingsPanel)
        GameObject insetGo = CreateDeathChild(cardGo.transform, "InnerDarkPlate");
        StretchDeathFull(insetGo.GetComponent<RectTransform>(), 34f, 34f);
        Image insetImg = insetGo.AddComponent<Image>();
        insetImg.raycastTarget = false;
        if (insetFrameSrc != null && insetFrameSrc.sprite != null)
        {
            insetImg.sprite = insetFrameSrc.sprite;
            insetImg.type = insetFrameSrc.sprite.border != Vector4.zero ? Image.Type.Sliced : insetFrameSrc.type;
            insetImg.pixelsPerUnitMultiplier = insetFrameSrc.pixelsPerUnitMultiplier > 0.01f ? insetFrameSrc.pixelsPerUnitMultiplier : 2.2f;
            insetImg.color = new Color(0.86f, 0.90f, 0.96f, 1f);
        }
        else
        {
            insetImg.color = new Color(0.11f, 0.13f, 0.18f, 0.96f);
            Outline insetOut = insetGo.AddComponent<Outline>();
            insetOut.effectColor = new Color(0.55f, 0.62f, 0.72f, 0.85f);
            insetOut.effectDistance = new Vector2(3f, -3f);
        }

        // Layer 3: Crisp crimson banner title "YOU HAVE FALLEN"
        TMP_Text titleTxt = CreateDeathText(
            insetGo.transform, "FallenTitle", "YOU HAVE FALLEN", 78f,
            new Color(1.00f, 0.30f, 0.28f, 1f), TextAlignmentOptions.Center, titleFont, outlineMat);
        titleTxt.enableAutoSizing = true;
        titleTxt.fontSizeMin = 48f;
        titleTxt.fontSizeMax = 78f;
        titleTxt.textWrappingMode = TextWrappingModes.NoWrap;
        RectTransform titleRt = titleTxt.rectTransform;
        titleRt.anchorMin = new Vector2(0f, 1f);
        titleRt.anchorMax = new Vector2(1f, 1f);
        titleRt.pivot = new Vector2(0.5f, 1f);
        titleRt.offsetMin = new Vector2(28f, -138f);
        titleRt.offsetMax = new Vector2(-28f, -26f);

        // Layer 4: Gold ornamental divider
        GameObject divGo = CreateDeathChild(insetGo.transform, "GoldDivider");
        RectTransform divRt = divGo.GetComponent<RectTransform>();
        divRt.anchorMin = new Vector2(0.5f, 1f);
        divRt.anchorMax = new Vector2(0.5f, 1f);
        divRt.pivot = new Vector2(0.5f, 0.5f);
        divRt.anchoredPosition = new Vector2(0f, -154f);
        divRt.sizeDelta = new Vector2(560f, 3f);
        Image divImg = divGo.AddComponent<Image>();
        divImg.color = new Color(0.88f, 0.68f, 0.28f, 0.78f);
        divImg.raycastTarget = false;

        // Layer 5: Clean atmospheric subtitle
        TMP_Text subTxt = CreateDeathText(
            insetGo.transform, "FallenSubtitle",
            "Your strength has faded in battle.\nRise again at Hearthvale Crossing with full health, or return to the Title Screen.",
            23f, new Color(0.88f, 0.90f, 0.95f, 0.96f), TextAlignmentOptions.Center, bodyFont, null);
        subTxt.fontStyle = FontStyles.Bold;
        subTxt.lineSpacing = 8f;
        subTxt.textWrappingMode = TextWrappingModes.Normal;
        RectTransform subRt = subTxt.rectTransform;
        subRt.anchorMin = new Vector2(0f, 1f);
        subRt.anchorMax = new Vector2(1f, 1f);
        subRt.pivot = new Vector2(0.5f, 1f);
        subRt.offsetMin = new Vector2(46f, -254f);
        subRt.offsetMax = new Vector2(-46f, -170f);

        // Layer 6: Side-by-side medieval buttons (TITLE SCREEN left | RESPAWN right)
        deathTitleButton = BuildDeathActionButton(
            insetGo.transform, "DeathTitleScreenBtn", "TITLE SCREEN",
            new Vector2(-194f, 34f), new Vector2(340f, 84f),
            buttonBarSrc,
            new Color(0.86f, 0.56f, 0.58f, 1f),
            new Color(0.36f, 0.20f, 0.24f, 1f),
            titleFont, outlineMat);
        deathTitleButton.onClick.AddListener(OnDeathTitleScreenClicked);

        deathRespawnButton = BuildDeathActionButton(
            insetGo.transform, "DeathRespawnBtn", "RESPAWN",
            new Vector2(194f, 34f), new Vector2(340f, 84f),
            buttonBarSrc,
            new Color(0.64f, 0.94f, 0.70f, 1f),
            new Color(0.22f, 0.48f, 0.30f, 1f),
            titleFont, outlineMat);
        deathRespawnButton.onClick.AddListener(OnDeathRespawnButtonClicked);
    }

    private void OnDeathRespawnButtonClicked()
    {
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        RespawnPlayer();
    }

    private void OnDeathTitleScreenClicked()
    {
        if (isRespawning) return;
        isRespawning = true;
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();

        if (deathOverlayGroup != null)
        {
            deathOverlayGroup.interactable = false;
            deathOverlayGroup.blocksRaycasts = false;
        }

        ReleaseDeathPause();
        Time.timeScale = 1f;

        if (SceneLoaderOverlay.Instance != null || SaveSystem.Instance != null)
        {
            SceneLoaderOverlay.EnsureInstance().LoadScene(
                SaveSystem.HomeSceneName,
                "RETURNING TO TITLE...",
                teardownGameplayBeforeLoad: true,
                waitForSaveRestore: false);
            return;
        }

        SceneManager.LoadScene("Home Scene");
    }

    private void SetDeathOverlayVisible(bool visible, bool instant = false)
    {
        if (visible) EnsureFullScreenDeathOverlayBuilt();
        if (deathOverlayGroup == null) return;

        if (deathFadeRoutine != null)
        {
            StopCoroutine(deathFadeRoutine);
            deathFadeRoutine = null;
        }

        if (instant || !gameObject.activeInHierarchy)
        {
            deathOverlayGroup.alpha = visible ? 1f : 0f;
            deathOverlayGroup.interactable = visible;
            deathOverlayGroup.blocksRaycasts = visible;
            return;
        }

        deathFadeRoutine = StartCoroutine(FadeDeathOverlayRoutine(visible));
    }

    private IEnumerator FadeDeathOverlayRoutine(bool visible)
    {
        float startAlpha = deathOverlayGroup.alpha;
        float targetAlpha = visible ? 1f : 0f;
        float dur = visible ? 0.32f : 0.20f;
        float t = 0f;

        // Block HUD clicks immediately on death even while fading in
        deathOverlayGroup.blocksRaycasts = visible;
        deathOverlayGroup.interactable = visible;

        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur));
            deathOverlayGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, k);
            yield return null;
        }

        deathOverlayGroup.alpha = targetAlpha;
        deathOverlayGroup.blocksRaycasts = visible;
        deathOverlayGroup.interactable = visible;
        deathFadeRoutine = null;
    }

    private static void ResolveAuthenticMedievalSprites(out Image panelFrameSrc, out Image insetFrameSrc, out Image buttonBarSrc)
    {
        panelFrameSrc = null;
        insetFrameSrc = null;
        buttonBarSrc = null;

        SettingsPanelUI sp = FindAnyObjectByType<SettingsPanelUI>(FindObjectsInactive.Include);
        if (sp != null)
        {
            Image spImg = sp.GetComponent<Image>();
            if (spImg != null && spImg.sprite != null)
                panelFrameSrc = spImg;

            Transform bodyInset = sp.transform.Find("BodyInset");
            if (bodyInset != null && bodyInset.TryGetComponent(out Image biImg) && biImg.sprite != null)
                insetFrameSrc = biImg;

            if (sp.resumeButton != null && sp.resumeButton.targetGraphic is Image rImg && rImg.sprite != null)
                buttonBarSrc = rImg;
            else if (sp.masterMuteButton != null && sp.masterMuteButton.targetGraphic is Image mImg && mImg.sprite != null)
                buttonBarSrc = mImg;
        }
    }

    private static GameObject CreateDeathChild(Transform parent, string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        go.transform.SetParent(parent, false);
        go.layer = parent.gameObject.layer;
        go.GetComponent<RectTransform>().localScale = Vector3.one;
        return go;
    }

    private static void StretchDeathFull(RectTransform rt, float padX, float padY)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(padX, padY);
        rt.offsetMax = new Vector2(-padX, -padY);
        rt.localScale = Vector3.one;
    }

    private static void CreateCrimsonEdgeBar(Transform parent, string name, bool isTop)
    {
        GameObject go = CreateDeathChild(parent, name);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = isTop ? new Vector2(0f, 1f) : new Vector2(0f, 0f);
        rt.anchorMax = isTop ? new Vector2(1f, 1f) : new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, isTop ? 1f : 0f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(0f, 14f);
        Image img = go.AddComponent<Image>();
        img.color = new Color(0.68f, 0.12f, 0.14f, 0.42f);
        img.raycastTarget = false;
    }

    private static TMP_Text CreateDeathText(
        Transform parent, string name, string text, float fontSize, Color color,
        TextAlignmentOptions align, TMP_FontAsset font, Material outlineMat)
    {
        GameObject go = CreateDeathChild(parent, name);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.alignment = align;
        tmp.raycastTarget = false;
        if (font != null) tmp.font = font;
        if (outlineMat != null && font != null &&
            outlineMat.HasProperty("_MainTex") &&
            outlineMat.GetTexture("_MainTex") == font.atlasTexture)
        {
            tmp.fontSharedMaterial = outlineMat;
        }
        return tmp;
    }

    private static Button BuildDeathActionButton(
        Transform parent, string name, string label, Vector2 anchoredPos, Vector2 size,
        Image barSpriteSrc, Color spriteTint, Color fallbackBg, TMP_FontAsset font, Material outlineMat)
    {
        GameObject go = CreateDeathChild(parent, name);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        Image img = go.AddComponent<Image>();
        if (barSpriteSrc != null && barSpriteSrc.sprite != null)
        {
            img.sprite = barSpriteSrc.sprite;
            img.type = barSpriteSrc.sprite.border != Vector4.zero ? Image.Type.Sliced : barSpriteSrc.type;
            img.pixelsPerUnitMultiplier = barSpriteSrc.pixelsPerUnitMultiplier > 0.01f ? barSpriteSrc.pixelsPerUnitMultiplier : 3.6f;
            img.color = spriteTint;
        }
        else
        {
            img.color = fallbackBg;
            Outline o = go.AddComponent<Outline>();
            o.effectColor = new Color(0.84f, 0.72f, 0.36f, 0.85f);
            o.effectDistance = new Vector2(2f, -2f);
        }

        Button btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        ColorBlock cb = btn.colors;
        cb.highlightedColor = new Color(1.00f, 0.96f, 0.86f, 1f);
        cb.pressedColor = new Color(0.76f, 0.76f, 0.78f, 1f);
        btn.colors = cb;

        TMP_Text lbl = CreateDeathText(go.transform, "Label", label, 34f, new Color(1f, 0.98f, 0.92f, 1f), TextAlignmentOptions.Center, font, outlineMat);
        lbl.enableAutoSizing = true;
        lbl.fontSizeMin = 22f;
        lbl.fontSizeMax = 34f;
        lbl.textWrappingMode = TextWrappingModes.NoWrap;
        StretchDeathFull(lbl.rectTransform, 18f, 8f);
        return btn;
    }

    private void SyncFromStatsManager()
    {
        if (StatsManager.instance != null && StatsManager.instance.maxHealth > 0)
        {
            maxHealth = StatsManager.instance.maxHealth;
            offlineHealth = Mathf.Clamp(StatsManager.instance.currentHealth, 0, maxHealth);
        }
    }

    private void SyncStatsManager(int currentHp)
    {
        if (StatsManager.instance != null)
            StatsManager.instance.currentHealth = Mathf.Clamp(currentHp, 0, StatsManager.instance.maxHealth);
    }

    private void OnHealthChanged(int previousValue, int newValue)
    {
        if (IsOwner)
        {
            UpdateUI(newValue, playAnim: true);
            SyncStatsManager(newValue);
        }

        if (newValue <= 0) HandleDeath();
        else ToggleVisuals(true);
    }

    private void UpdateUI(int currentHealth, bool playAnim = true)
    {
        if (healthSlider != null)
        {
            healthSlider.minValue = 0f;
            healthSlider.maxValue = Mathf.Max(1, maxHealth);
            healthSlider.value = Mathf.Clamp(currentHealth, 0, maxHealth);
        }

        if (healthText != null)
        {
            healthText.text = healthSlider != null
                ? $"{currentHealth} / {maxHealth}"
                : $"HP: {currentHealth}/{maxHealth}";
        }

        if (playAnim && hpAnim != null) hpAnim.Play("HP UI");
    }

    private Vector3 GetPopupAnchor()
    {
        if (sr != null)
            return new Vector3(sr.bounds.center.x, sr.bounds.max.y + 0.14f, 0f);
        return transform.position + new Vector3(0f, 0.75f, 0f);
    }

    public void ChangeHealth(int amount) => ChangeHealth(amount, true);

    public void ChangeHealth(int amount, bool showPopup)
    {
        if (amount == 0) return;

        if (IsOffline)
        {
            if (isDead && amount < 0) return;

            SyncFromStatsManager();

            int finalAmount = amount;
            if (amount < 0 && StatsManager.instance != null)
                finalAmount = -StatsManager.instance.ApplyDefence(-amount);

            int prevHp = offlineHealth;
            offlineHealth = Mathf.Clamp(offlineHealth + finalAmount, 0, maxHealth);
            SyncStatsManager(offlineHealth);
            UpdateUI(offlineHealth, playAnim: true);

            if (showPopup)
            {
                if (finalAmount < 0)
                    FloatingDamageManager.SpawnPlayerDamage(GetPopupAnchor(), -finalAmount);
                else if (offlineHealth > prevHp)
                    FloatingDamageManager.SpawnHeal(GetPopupAnchor(), offlineHealth - prevHp);
            }

            if (offlineHealth <= 0) HandleDeath();
            else
            {
                if (finalAmount < 0 && SFXManager.Instance != null) SFXManager.Instance.PlayEnemyHitPlayer();
                ToggleVisuals(true);
            }
            return;
        }

        if (IsServer) ModifyHealth(amount);
        else RequestHealthChangeRpc(amount);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestHealthChangeRpc(int amount) => ModifyHealth(amount);

    private void ModifyHealth(int amount)
    {
        int finalAmount = amount;
        if (amount < 0 && StatsManager.instance != null)
            finalAmount = -StatsManager.instance.ApplyDefence(-amount);

        int newHealth = netHealth.Value + finalAmount;
        netHealth.Value = Mathf.Clamp(newHealth, 0, maxHealth);
    }

    private void HandleDeath()
    {
        if (isDead) return;
        isDead = true;
        regenAccumulator = 0f;
        if (HasLocalControl && SFXManager.Instance != null) SFXManager.Instance.PlayPlayerDeath();
        ToggleVisuals(false);

        if (HasLocalControl)
        {
            if (UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen)
                UIManager.Instance.CloseAllMenus();

            HideLegacyRespawnCanvas();
            RequestDeathPause();
            SetDeathOverlayVisible(true, instant: false);
        }
    }

    private void ToggleVisuals(bool state)
    {
        if (sr != null) sr.enabled = state;
        if (col != null) col.enabled = state;
        if (moveScript != null) moveScript.enabled = state;
        if (combatScript != null) combatScript.enabled = state;

        if (rb != null && !state)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }
    }

    public void RespawnPlayer()
    {
        if (!HasLocalControl || isRespawning) return;

        if (fadeController == null)
            fadeController = FindAnyObjectByType<FadeInOut>(FindObjectsInactive.Include);

        HideLegacyRespawnCanvas();
        if (deathOverlayGroup != null)
        {
            deathOverlayGroup.interactable = false;
            deathOverlayGroup.blocksRaycasts = false;
        }

        if (IsOffline)
        {
            StartCoroutine(OfflineRespawnRoutine());
            return;
        }

        StartCoroutine(RespawnRoutine());
    }

    private IEnumerator OfflineRespawnRoutine()
    {
        isRespawning = true;

        void PerformHiddenRespawn()
        {
            HideLegacyRespawnCanvas();
            SetDeathOverlayVisible(false, instant: true);

            if (respawnPoint != null)
            {
                MoveAndSnapCamera(respawnPoint.position);
                NewElevationEntry.RestorePlayerElevation(gameObject, isElevated: false, sortingOrder: 9);
            }

            if (StatsManager.instance != null && StatsManager.instance.maxHealth > 0)
                maxHealth = StatsManager.instance.maxHealth;

            isDead = false;
            regenAccumulator = 0f;
            offlineHealth = maxHealth;
            SyncStatsManager(offlineHealth);
            ToggleVisuals(true);
            UpdateUI(offlineHealth, playAnim: false);
            ReleaseDeathPause();
        }

        if (fadeController != null)
            yield return StartCoroutine(fadeController.FadeRespawnSequence(PerformHiddenRespawn, respawnWhiteHoldDuration));
        else
            PerformHiddenRespawn();

        isRespawning = false;
    }

    [Rpc(SendTo.Server)]
    private void RequestRespawnRpc()
    {
        netHealth.Value = maxHealth;
        if (respawnPoint != null) transform.position = respawnPoint.position;
    }

    private IEnumerator RespawnRoutine()
    {
        isRespawning = true;

        void PerformHiddenNetworkRespawn()
        {
            HideLegacyRespawnCanvas();
            SetDeathOverlayVisible(false, instant: true);

            RequestRespawnRpc();
            if (respawnPoint != null)
                MoveAndSnapCamera(respawnPoint.position);

            isDead = false;
            ReleaseDeathPause();
        }

        if (fadeController != null)
            yield return StartCoroutine(fadeController.FadeRespawnSequence(PerformHiddenNetworkRespawn, respawnWhiteHoldDuration));
        else
            PerformHiddenNetworkRespawn();

        isRespawning = false;
    }

    private void MoveAndSnapCamera(Vector3 newPos)
    {
        Vector3 oldPos = transform.position;
        Vector3 delta = newPos - oldPos;

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            rb.position = newPos;
        }
        transform.position = newPos;

        bool notifiedCinemachine = false;
        MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude);
        for (int i = 0; i < behaviours.Length; i++)
        {
            MonoBehaviour mb = behaviours[i];
            if (mb == null) continue;
            MethodInfo warpMethod = mb.GetType().GetMethod(
                "OnTargetObjectWarped",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                new[] { typeof(Transform), typeof(Vector3) },
                null);

            if (warpMethod != null)
            {
                warpMethod.Invoke(mb, new object[] { transform, delta });
                notifiedCinemachine = true;
            }
        }

        if (!notifiedCinemachine && Camera.main != null)
        {
            Vector3 camPos = Camera.main.transform.position;
            Camera.main.transform.position = new Vector3(newPos.x, newPos.y, camPos.z);
        }
    }
}