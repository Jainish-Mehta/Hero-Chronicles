using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class FadeInOut : MonoBehaviour
{
    [Header("Legacy Reference (Optional)")]
    public Animator animator;
    [HideInInspector] public float fadeDuration = 1.5f;

    [Header("Genshin-Style White Loading Screen")]
    public float fadeInDuration = 0.40f;
    public float whiteHoldDuration = 2.20f;
    public float respawnHoldDuration = 2.50f;
    public float fadeOutDuration = 0.55f;
    public Color screenColor = new Color(0.96f, 0.95f, 0.92f, 1f);
    public TMP_FontAsset tipFont;

    [TextArea(2, 3)]
    public string[] loadingTips = new[]
    {
        "Discover Teleport Waypoints across the islands to unlock instant fast travel from the World Map.",
        "Open the Quest Log and tap TRACK to display a golden search area on your map and minimap.",
        "Switch between Sword, Bow, and Spear to adapt to melee ambushes and ranged foes.",
        "Visit Hearthvale Shop or Stormridge Shop to stock up on healing food, weapons, and gear.",
        "Keep an eye on the golden rim arrow around your minimap when a tracked quest is far away.",
        "Hold your Quick-Use slot to swap equipped consumables mid-adventure without pausing.",
        "Drag to pan and pinch or scroll to zoom the World Map - tap the blue arrow to snap back to your location."
    };

    private GameObject overlayCanvasGo;
    private CanvasGroup overlayGroup;
    private TMP_Text destinationText;
    private TMP_Text tipBodyText;
    private int lastTipIndex = -1;

    private void Awake()
    {
        Transform stale = transform.Find("TeleportLoadingCanvas");
        if (stale != null) Destroy(stale.gameObject);

        EnsureOverlayBuilt();
    }

    private void OnDestroy()
    {
        if (overlayCanvasGo != null)
            Destroy(overlayCanvasGo);
    }

    public IEnumerator FadeTeleportSequence(string destinationTitle, Action onScreenFullyWhite, float holdDurationOverride = -1f)
    {
        EnsureOverlayBuilt();
        ApplyRandomTip(destinationTitle);

        yield return FadeCanvasAlpha(overlayGroup.alpha, 1f, fadeInDuration);
        yield return null;

        onScreenFullyWhite?.Invoke();

        if (Time.timeScale > 0.001f)
            yield return new WaitForFixedUpdate();
        yield return null;

        float holdSec = holdDurationOverride >= 0f ? holdDurationOverride : whiteHoldDuration;
        if (holdSec > 0f)
            yield return new WaitForSecondsRealtime(holdSec);

        yield return FadeCanvasAlpha(1f, 0f, fadeOutDuration);
    }

    public IEnumerator FadeRespawnSequence(Action onScreenFullyWhite, float holdDurationOverride = -1f)
    {
        float hold = holdDurationOverride >= 0f ? holdDurationOverride : respawnHoldDuration;
        yield return FadeTeleportSequence("RESPAWNING...", onScreenFullyWhite, hold);
    }

    public IEnumerator FadeIn()
    {
        EnsureOverlayBuilt();
        ApplyRandomTip(null);
        yield return FadeCanvasAlpha(overlayGroup.alpha, 1f, fadeInDuration);
    }

    public IEnumerator FadeOut()
    {
        EnsureOverlayBuilt();
        yield return FadeCanvasAlpha(overlayGroup.alpha, 0f, fadeOutDuration);
    }

    public void ShowInstantPreviewForCapture(string title)
    {
        EnsureOverlayBuilt();
        ApplyRandomTip(title);
        if (overlayGroup != null)
        {
            overlayGroup.alpha = 1f;
            overlayGroup.blocksRaycasts = true;
        }
    }

    public void HideInstantPreviewForCapture()
    {
        if (overlayGroup != null)
        {
            overlayGroup.alpha = 0f;
            overlayGroup.blocksRaycasts = false;
        }
    }

    private void ApplyRandomTip(string destinationTitle)
    {
        if (destinationText != null)
        {
            destinationText.text = string.IsNullOrWhiteSpace(destinationTitle)
                ? "TRAVELING..."
                : destinationTitle.ToUpperInvariant();
        }

        if (tipBodyText != null && loadingTips != null && loadingTips.Length > 0)
        {
            int idx = UnityEngine.Random.Range(0, loadingTips.Length);
            if (loadingTips.Length > 1 && idx == lastTipIndex)
                idx = (idx + 1) % loadingTips.Length;
            lastTipIndex = idx;
            tipBodyText.text = loadingTips[idx];
        }
    }

    private IEnumerator FadeCanvasAlpha(float from, float to, float duration)
    {
        if (overlayGroup == null) yield break;

        overlayGroup.blocksRaycasts = true;
        float t = 0f;
        float safeDur = Mathf.Max(0.05f, duration);

        while (t < safeDur)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / safeDur));
            overlayGroup.alpha = Mathf.Lerp(from, to, k);
            yield return null;
        }

        overlayGroup.alpha = to;
        overlayGroup.blocksRaycasts = to > 0.01f;
    }

    private void EnsureOverlayBuilt()
    {
        if (overlayGroup != null && overlayCanvasGo != null) return;

        overlayCanvasGo = new GameObject("TeleportLoadingCanvas_Root",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        overlayCanvasGo.transform.SetParent(null, false);

        Canvas canvas = overlayCanvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;

        CanvasScaler scaler = overlayCanvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 1f;

        overlayGroup = overlayCanvasGo.GetComponent<CanvasGroup>();
        overlayGroup.alpha = 0f;
        overlayGroup.interactable = false;
        overlayGroup.blocksRaycasts = false;

        Color solidWhite = new Color(screenColor.r, screenColor.g, screenColor.b, 1f);

        GameObject bgGo = CreateChild(overlayCanvasGo.transform, "WhiteScreen");
        StretchFull(bgGo.GetComponent<RectTransform>());
        Image bgImg = bgGo.AddComponent<Image>();
        bgImg.color = solidWhite;
        bgImg.raycastTarget = true;

        Color inkDark = new Color(0.20f, 0.18f, 0.16f, 1f);
        Color inkMuted = new Color(0.45f, 0.40f, 0.34f, 1f);
        Color goldAccent = new Color(0.72f, 0.56f, 0.24f, 0.90f);

        destinationText = CreateLabel(bgGo.transform, "DestinationTitle", "TRAVELING...", 58f, inkDark);
        RectTransform dtRect = destinationText.rectTransform;
        dtRect.anchorMin = new Vector2(0.5f, 0.55f);
        dtRect.anchorMax = new Vector2(0.5f, 0.55f);
        dtRect.pivot = new Vector2(0.5f, 0.5f);
        dtRect.sizeDelta = new Vector2(1200f, 84f);

        GameObject divGo = CreateChild(bgGo.transform, "GoldDivider");
        RectTransform divRect = divGo.GetComponent<RectTransform>();
        divRect.anchorMin = new Vector2(0.5f, 0.49f);
        divRect.anchorMax = new Vector2(0.5f, 0.49f);
        divRect.pivot = new Vector2(0.5f, 0.5f);
        divRect.sizeDelta = new Vector2(380f, 4f);
        Image divImg = divGo.AddComponent<Image>();
        divImg.color = goldAccent;
        divImg.raycastTarget = false;

        TMP_Text tipHeader = CreateLabel(bgGo.transform, "TipHeader", "ADVENTURER TIP", 28f, inkMuted);
        RectTransform thRect = tipHeader.rectTransform;
        thRect.anchorMin = new Vector2(0.5f, 0f);
        thRect.anchorMax = new Vector2(0.5f, 0f);
        thRect.pivot = new Vector2(0.5f, 0f);
        thRect.anchoredPosition = new Vector2(0f, 152f);
        thRect.sizeDelta = new Vector2(640f, 42f);

        tipBodyText = CreateLabel(bgGo.transform, "TipBody", "", 30f, inkDark);
        TMP_FontAsset cleanBodyFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        if (cleanBodyFont != null) tipBodyText.font = cleanBodyFont;
        tipBodyText.fontStyle = FontStyles.Bold;
        tipBodyText.enableAutoSizing = true;
        tipBodyText.fontSizeMin = 20f;
        tipBodyText.fontSizeMax = 30f;
        tipBodyText.textWrappingMode = TextWrappingModes.Normal;
        RectTransform tbRect = tipBodyText.rectTransform;
        tbRect.anchorMin = new Vector2(0.5f, 0f);
        tbRect.anchorMax = new Vector2(0.5f, 0f);
        tbRect.pivot = new Vector2(0.5f, 0f);
        tbRect.anchoredPosition = new Vector2(0f, 58f);
        tbRect.sizeDelta = new Vector2(1380f, 88f);
    }

    private TMP_Text CreateLabel(Transform parent, string name, string text, float size, Color color)
    {
        GameObject go = CreateChild(parent, name);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        if (tipFont != null) tmp.font = tipFont;
        return tmp;
    }

    private static GameObject CreateChild(Transform parent, string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.GetComponent<RectTransform>().localScale = Vector3.one;
        return go;
    }

    private static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.localScale = Vector3.one;
    }
}