using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SceneLoaderOverlay : MonoBehaviour
{
    public static SceneLoaderOverlay Instance { get; private set; }

    [Header("Warm Off-White Palette (Zero Black Screens)")]
    public Color warmWhiteColor = new Color(0.96f, 0.95f, 0.92f, 1f);
    public Color inkDarkColor = new Color(0.18f, 0.16f, 0.14f, 1f);
    public Color inkMutedColor = new Color(0.42f, 0.38f, 0.32f, 1f);
    public Color goldPathFillColor = new Color(0.84f, 0.65f, 0.24f, 1f);

    [Header("Timings")]
    public float fadeInDuration = 0.35f;
    public float fadeOutDuration = 0.55f;
    [Tooltip("Longer, smoother fade-out used when entering gameplay after world restore.")]
    public float sceneFadeOutDuration = 1.10f;
    [Tooltip("Minimum hold while waiting for camera damping & physics to settle completely before fading out.")]
    public float postLoadSettleMinSeconds = 0.45f;
    [Tooltip("Maximum wait for camera velocity to reach zero before fading out.")]
    public float postLoadSettleMaxSeconds = 1.80f;
    public float bootIntroDuration = 1.85f;
    public float minimumLoadDisplaySeconds = 1.50f;

    private GameObject canvasRoot;
    private Camera fallbackCamera;
    private CanvasGroup overlayGroup;
    private TMP_Text bannerTitleText;
    private TMP_Text bannerSubtitleText;
    private TMP_Text statusLabelText;
    private TMP_Text percentText;
    private TMP_Text tipText;
    private RectTransform pathTrackRect;
    private Image pathFillImage;
    private RectTransform runnerRect;
    private Image runnerImage;

    private SceneLoaderConfig config;
    private float displayedProgress;
    private float animTimer;
    private int animFrameIndex;
    private bool isTransitioning;

    private static readonly string[] LoaderTips = new[]
    {
        "Press [F] to talk to villagers, open Hearthvale or Stormridge Shop, or activate Teleport Waypoints.",
        "Open the Adventurer's Guide [H] anytime for controls, magic, and enemy details.",
        "Hold the Quick-Use slot beside your HP bar (or pin items in Bag [B]) to heal instantly with [V].",
        "Your adventure auto-saves smoothly after quests, level-ups, waypoints, and shop visits.",
        "Switch weapons on the fly with [1] Sword, [2] Bow, and [3] Spear - cast spells with [Q], [E], and [R]."
    };

    public bool IsTransitioning => isTransitioning;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    public static SceneLoaderOverlay EnsureInstance()
    {
        if (Instance != null) return Instance;

        SceneLoaderOverlay existing = FindAnyObjectByType<SceneLoaderOverlay>(FindObjectsInactive.Include);
        if (existing != null)
        {
            Instance = existing;
            existing.EnsureBuilt();
            return existing;
        }

        GameObject go = new GameObject("SceneLoaderOverlay_Root");
        DontDestroyOnLoad(go);
        SceneLoaderOverlay loader = go.AddComponent<SceneLoaderOverlay>();
        loader.EnsureBuilt();
        return loader;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (transform.parent == null)
            DontDestroyOnLoad(gameObject);

        EnsureBuilt();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (overlayGroup == null || overlayGroup.alpha <= 0.01f) return;
        AnimateRunnerSprite();
    }

    private void AnimateRunnerSprite()
    {
        if (runnerImage == null) return;
        if (config == null) config = SceneLoaderConfig.Load();
        if (config == null || config.runnerFrames == null || config.runnerFrames.Length == 0) return;

        float fps = config.runnerFps > 0.5f ? config.runnerFps : 11f;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        animTimer += dt * fps;
        if (animTimer >= 1f)
        {
            animTimer -= 1f;
            animFrameIndex = (animFrameIndex + 1) % config.runnerFrames.Length;
            runnerImage.sprite = config.runnerFrames[animFrameIndex];
        }
    }

    public void PlayBootIntro(Action onComplete = null)
    {
        EnsureBuilt();
        if (isTransitioning) return;
        StartCoroutine(BootIntroRoutine(onComplete));
    }

    private IEnumerator BootIntroRoutine(Action onComplete)
    {
        isTransitioning = true;
        SetFallbackCameraActive(true);
        RefreshConfigText();
        PickRandomTip();
        if (statusLabelText != null) statusLabelText.text = "PREPARING THE REALM...";

        overlayGroup.alpha = 1f;
        overlayGroup.blocksRaycasts = true;
        SetProgressVisual(0f);

        // Skip the very first Unity boot spike frame before advancing progress
        yield return null;

        float duration = Mathf.Max(1.2f, bootIntroDuration);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            // Clamp delta so initial editor/boot hitches never jump straight to 90-100%
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.04f);
            float p = Mathf.Clamp01(elapsed / duration);
            float eased = p * p * (3f - 2f * p);
            SetProgressVisual(eased);
            yield return null;
        }

        SetProgressVisual(1f);
        yield return new WaitForSecondsRealtime(0.18f);

        yield return FadeAlpha(1f, 0f, fadeOutDuration);
        SetFallbackCameraActive(false);
        isTransitioning = false;
        onComplete?.Invoke();
    }

    public void LoadScene(string sceneName, string statusMessage, bool teardownGameplayBeforeLoad, bool waitForSaveRestore)
    {
        EnsureBuilt();
        if (isTransitioning) return;
        StartCoroutine(LoadSceneRoutine(sceneName, statusMessage, teardownGameplayBeforeLoad, waitForSaveRestore));
    }

    private IEnumerator LoadSceneRoutine(string sceneName, string statusMessage, bool teardownGameplayBeforeLoad, bool waitForSaveRestore)
    {
        isTransitioning = true;
        SetFallbackCameraActive(true);
        Time.timeScale = 1f;
        RefreshConfigText();
        PickRandomTip();
        if (statusLabelText != null)
            statusLabelText.text = string.IsNullOrWhiteSpace(statusMessage) ? "LOADING..." : statusMessage.ToUpperInvariant();

        SetProgressVisual(0f);
        yield return FadeAlpha(overlayGroup.alpha, 1f, fadeInDuration);
        yield return null;

        if (teardownGameplayBeforeLoad)
        {
            GameManager.DestroyAllPersistentGameplayObjects();
            yield return null;
        }

        AsyncOperation op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
        if (op == null)
        {
            yield return FadeAlpha(overlayGroup.alpha, 0f, fadeOutDuration);
            SetFallbackCameraActive(false);
            isTransitioning = false;
            yield break;
        }

        op.allowSceneActivation = false;
        float smoothElapsed = 0f;
        float minDur = Mathf.Max(1.1f, minimumLoadDisplaySeconds);

        while (!op.isDone)
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.04f);
            smoothElapsed += dt;

            float realProgress = Mathf.Clamp01(op.progress / 0.9f);
            float timeProgress = Mathf.Clamp01(smoothElapsed / minDur);
            float targetVisual = Mathf.Min(realProgress, timeProgress) * 0.90f;

            float nextVisual = Mathf.MoveTowards(displayedProgress, targetVisual, dt * 0.85f);
            SetProgressVisual(nextVisual);

            if (realProgress >= 0.999f && timeProgress >= 0.999f && displayedProgress >= 0.895f)
            {
                op.allowSceneActivation = true;
            }
            yield return null;
        }

        yield return null;

        if (waitForSaveRestore)
        {
            if (statusLabelText != null) statusLabelText.text = "RESTORING WORLD STATE...";
            float restoreWait = 0f;
            while (SaveSystem.IsRestoring && restoreWait < 4f)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.04f);
                restoreWait += dt;
                SetProgressVisual(Mathf.Lerp(0.90f, 0.95f, Mathf.Clamp01(restoreWait / 0.6f)));
                yield return null;
            }
        }

        // Hold behind the curtain until Cinemachine/camera damping & physics settle completely (zero visible shake)
        if (statusLabelText != null) statusLabelText.text = "ENTERING WORLD...";
        yield return StartCoroutine(WaitForCameraToSettle());

        // Smooth final glide to 100%
        while (displayedProgress < 0.999f)
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.04f);
            SetProgressVisual(Mathf.MoveTowards(displayedProgress, 1f, dt * 1.1f));
            yield return null;
        }

        SetProgressVisual(1f);
        yield return new WaitForSecondsRealtime(0.22f);

        float revealFade = Mathf.Max(fadeOutDuration, sceneFadeOutDuration);
        yield return FadeAlpha(1f, 0f, revealFade);
        SetFallbackCameraActive(false);
        isTransitioning = false;
    }

    private IEnumerator WaitForCameraToSettle()
    {
        float minWait = Mathf.Max(0.20f, postLoadSettleMinSeconds);
        float maxWait = Mathf.Max(minWait + 0.25f, postLoadSettleMaxSeconds);
        float elapsed = 0f;
        int stableFrames = 0;

        // Let at least 2 frames + 1 FixedUpdate pass after scene activation/warp so Cinemachine reads the warped player pos
        yield return new WaitForFixedUpdate();
        yield return null;

        Camera cam = Camera.main;
        Vector3 lastCamPos = cam != null ? cam.transform.position : Vector3.zero;

        while (elapsed < maxWait)
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.04f);
            elapsed += dt;

            // Keep runner smoothly progressing from 95% -> 99% while camera settles
            float settleT = Mathf.Clamp01(elapsed / Mathf.Max(0.25f, minWait + 0.35f));
            float targetP = Mathf.Lerp(0.95f, 0.99f, settleT);
            if (targetP > displayedProgress)
                SetProgressVisual(Mathf.MoveTowards(displayedProgress, targetP, dt * 0.45f));

            if (cam == null) cam = Camera.main;
            if (cam != null)
            {
                Vector3 curPos = cam.transform.position;
                float moveSq = (curPos - lastCamPos).sqrMagnitude;
                lastCamPos = curPos;

                if (moveSq <= 0.000025f) // < 0.005 world units per frame
                    stableFrames++;
                else
                    stableFrames = 0;
            }
            else
            {
                stableFrames++;
            }

            if (elapsed >= minWait && stableFrames >= 6)
                break;

            yield return null;
        }
    }

    private void SetProgressVisual(float progress01)
    {
        displayedProgress = Mathf.Clamp01(progress01);

        if (pathFillImage != null)
            pathFillImage.fillAmount = displayedProgress;

        if (percentText != null)
            percentText.text = $"{Mathf.RoundToInt(displayedProgress * 100f)}%";

        if (runnerRect != null && pathTrackRect != null)
        {
            float halfW = (pathTrackRect.rect.width - 72f) * 0.5f;
            if (halfW < 100f) halfW = 460f;
            float x = Mathf.Lerp(-halfW, halfW, displayedProgress);
            runnerRect.anchoredPosition = new Vector2(x, 82f);
        }
    }

    private IEnumerator FadeAlpha(float from, float to, float duration)
    {
        if (overlayGroup == null) yield break;
        overlayGroup.blocksRaycasts = true;

        float t = 0f;
        float safe = Mathf.Max(0.05f, duration);
        while (t < safe)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / safe));
            overlayGroup.alpha = Mathf.Lerp(from, to, k);
            yield return null;
        }

        overlayGroup.alpha = to;
        overlayGroup.blocksRaycasts = to > 0.01f;
    }

    private void RefreshConfigText()
    {
        config = SceneLoaderConfig.Load();
        if (config == null) return;

        if (bannerTitleText != null)
            bannerTitleText.text = string.IsNullOrWhiteSpace(config.gameTitle) ? "DUNGEON CHRONICLES" : config.gameTitle.ToUpperInvariant();
        if (bannerSubtitleText != null)
            bannerSubtitleText.text = string.IsNullOrWhiteSpace(config.gameSubtitle) ? "" : config.gameSubtitle.ToUpperInvariant();

        if (runnerImage != null && config.runnerFrames != null && config.runnerFrames.Length > 0 && runnerImage.sprite == null)
            runnerImage.sprite = config.runnerFrames[0];
    }

    private void PickRandomTip()
    {
        if (tipText == null || LoaderTips.Length == 0) return;
        tipText.text = LoaderTips[UnityEngine.Random.Range(0, LoaderTips.Length)];
    }

    private void SetFallbackCameraActive(bool active)
    {
        if (active && fallbackCamera == null)
        {
            GameObject camGo = new GameObject("LoaderFallbackCamera", typeof(Camera));
            camGo.transform.SetParent(transform, false);
            fallbackCamera = camGo.GetComponent<Camera>();
            fallbackCamera.depth = -100f;
            fallbackCamera.cullingMask = 0;
            fallbackCamera.clearFlags = CameraClearFlags.SolidColor;
            fallbackCamera.backgroundColor = warmWhiteColor;
            fallbackCamera.orthographic = true;
            fallbackCamera.allowHDR = false;
            fallbackCamera.allowMSAA = false;
            fallbackCamera.useOcclusionCulling = false;
            fallbackCamera.targetDisplay = 0;
        }

        if (fallbackCamera != null)
        {
            fallbackCamera.backgroundColor = warmWhiteColor;
            fallbackCamera.enabled = active;
        }
    }

    private void EnsureBuilt()
    {
        if (canvasRoot != null && overlayGroup != null) return;

        config = SceneLoaderConfig.Load();
        TMP_FontAsset font = config != null ? config.titleFont : null;
        Material outlineMat = config != null ? config.outlineMaterial : null;
        Sprite trackSprite = config != null ? config.trackFrameSprite : null;
        Sprite bannerSprite = config != null ? config.bannerBarSprite : null;

        canvasRoot = new GameObject("SceneLoaderCanvas",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        canvasRoot.transform.SetParent(transform, false);

        Canvas canvas = canvasRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 550;

        CanvasScaler scaler = canvasRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        overlayGroup = canvasRoot.GetComponent<CanvasGroup>();
        overlayGroup.alpha = 0f;
        overlayGroup.interactable = false;
        overlayGroup.blocksRaycasts = false;

        GameObject bg = CreateChild(canvasRoot.transform, "WarmWhiteBackdrop");
        StretchFull(bg.GetComponent<RectTransform>());
        Image bgImg = bg.AddComponent<Image>();
        bgImg.color = warmWhiteColor;
        bgImg.raycastTarget = true;

        GameObject bannerGo = CreateChild(bg.transform, "GameBanner");
        RectTransform bnRect = bannerGo.GetComponent<RectTransform>();
        bnRect.anchorMin = new Vector2(0.5f, 0.72f);
        bnRect.anchorMax = new Vector2(0.5f, 0.72f);
        bnRect.pivot = new Vector2(0.5f, 0.5f);
        bnRect.sizeDelta = new Vector2(960f, 150f);

        Image bnImg = bannerGo.AddComponent<Image>();
        if (bannerSprite != null)
        {
            bnImg.sprite = bannerSprite;
            bnImg.type = bannerSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            bnImg.pixelsPerUnitMultiplier = 2.6f;
            bnImg.color = Color.white;
        }
        else
        {
            bnImg.color = new Color(0.16f, 0.22f, 0.34f, 1f);
        }
        bnImg.raycastTarget = false;

        bannerTitleText = CreateLabel(bannerGo.transform, "GameTitle", "DUNGEON CHRONICLES", 68f, new Color(1f, 0.97f, 0.88f, 1f), font, outlineMat);
        bannerTitleText.enableAutoSizing = true;
        bannerTitleText.fontSizeMin = 38f;
        bannerTitleText.fontSizeMax = 72f;
        StretchFull(bannerTitleText.rectTransform, 36f, 16f);

        bannerSubtitleText = CreateLabel(bg.transform, "GameSubtitle", "ISLANDS OF THE FALLEN KEEP", 28f, inkMutedColor, font, null);
        RectTransform subRect = bannerSubtitleText.rectTransform;
        subRect.anchorMin = new Vector2(0.5f, 0.60f);
        subRect.anchorMax = new Vector2(0.5f, 0.60f);
        subRect.pivot = new Vector2(0.5f, 0.5f);
        subRect.sizeDelta = new Vector2(900f, 44f);

        GameObject trackContainer = CreateChild(bg.transform, "LoadPathTrack");
        pathTrackRect = trackContainer.GetComponent<RectTransform>();
        pathTrackRect.anchorMin = new Vector2(0.5f, 0.34f);
        pathTrackRect.anchorMax = new Vector2(0.5f, 0.34f);
        pathTrackRect.pivot = new Vector2(0.5f, 0.5f);
        pathTrackRect.sizeDelta = new Vector2(1060f, 48f);

        Image trackBg = trackContainer.AddComponent<Image>();
        if (trackSprite != null)
        {
            trackBg.sprite = trackSprite;
            trackBg.type = trackSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            trackBg.pixelsPerUnitMultiplier = 4.6f;
            trackBg.color = Color.white;
        }
        else
        {
            trackBg.color = new Color(0.22f, 0.22f, 0.25f, 1f);
        }
        trackBg.raycastTarget = false;

        GameObject fillGo = CreateChild(trackContainer.transform, "PathFill");
        RectTransform fillRt = fillGo.GetComponent<RectTransform>();
        StretchFull(fillRt, 12f, 10f);
        pathFillImage = fillGo.AddComponent<Image>();
        pathFillImage.color = goldPathFillColor;
        pathFillImage.type = Image.Type.Filled;
        pathFillImage.fillMethod = Image.FillMethod.Horizontal;
        pathFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
        pathFillImage.fillAmount = 0f;
        pathFillImage.raycastTarget = false;

        GameObject runnerGo = CreateChild(trackContainer.transform, "RunningSwordsman");
        runnerRect = runnerGo.GetComponent<RectTransform>();
        runnerRect.anchorMin = new Vector2(0.5f, 0.5f);
        runnerRect.anchorMax = new Vector2(0.5f, 0.5f);
        runnerRect.pivot = new Vector2(0.5f, 0.5f);
        runnerRect.sizeDelta = new Vector2(150f, 150f);
        runnerRect.anchoredPosition = new Vector2(-490f, 82f);

        runnerImage = runnerGo.AddComponent<Image>();
        runnerImage.preserveAspect = true;
        runnerImage.raycastTarget = false;
        if (config != null && config.runnerFrames != null && config.runnerFrames.Length > 0)
            runnerImage.sprite = config.runnerFrames[0];

        statusLabelText = CreateLabel(bg.transform, "StatusText", "LOADING...", 28f, inkDarkColor, font, null);
        statusLabelText.alignment = TextAlignmentOptions.MidlineLeft;
        RectTransform stRect = statusLabelText.rectTransform;
        stRect.anchorMin = new Vector2(0.5f, 0.28f);
        stRect.anchorMax = new Vector2(0.5f, 0.28f);
        stRect.pivot = new Vector2(0.5f, 0.5f);
        stRect.anchoredPosition = new Vector2(-120f, 0f);
        stRect.sizeDelta = new Vector2(820f, 44f);

        percentText = CreateLabel(bg.transform, "PercentText", "0%", 30f, inkDarkColor, font, null);
        percentText.alignment = TextAlignmentOptions.MidlineRight;
        RectTransform pctRect = percentText.rectTransform;
        pctRect.anchorMin = new Vector2(0.5f, 0.28f);
        pctRect.anchorMax = new Vector2(0.5f, 0.28f);
        pctRect.pivot = new Vector2(0.5f, 0.5f);
        pctRect.anchoredPosition = new Vector2(410f, 0f);
        pctRect.sizeDelta = new Vector2(240f, 44f);

        tipText = CreateLabel(bg.transform, "LoaderTip", "", 27f, inkMutedColor, font, null);
        tipText.enableAutoSizing = true;
        tipText.fontSizeMin = 20f;
        tipText.fontSizeMax = 28f;
        tipText.textWrappingMode = TextWrappingModes.Normal;
        RectTransform tipRect = tipText.rectTransform;
        tipRect.anchorMin = new Vector2(0.5f, 0f);
        tipRect.anchorMax = new Vector2(0.5f, 0f);
        tipRect.pivot = new Vector2(0.5f, 0f);
        tipRect.anchoredPosition = new Vector2(0f, 54f);
        tipRect.sizeDelta = new Vector2(1420f, 76f);

        RefreshConfigText();
    }

    private static TMP_Text CreateLabel(Transform parent, string name, string text, float size, Color color, TMP_FontAsset font, Material outlineMat)
    {
        GameObject go = CreateChild(parent, name);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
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

    private static GameObject CreateChild(Transform parent, string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.GetComponent<RectTransform>().localScale = Vector3.one;
        return go;
    }

    private static void StretchFull(RectTransform rt, float padX = 0f, float padY = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(padX, padY);
        rt.offsetMax = new Vector2(-padX, -padY);
        rt.localScale = Vector3.one;
    }
}