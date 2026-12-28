using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum DamagePopupType
{
    Normal,
    Crit,
    Fire,
    Ice,
    Thunder,
    Poison,
    PlayerDamage,
    Heal,
    StatusText
}

public class FloatingDamageManager : MonoBehaviour
{
    public const string PrefShowDamagePopups = "Dungeon_ShowDamagePopups";
    public const string PrefShowPassiveRegen = "Dungeon_ShowPassiveRegen";

    public static FloatingDamageManager Instance { get; private set; }
    public static bool PopupsEnabled { get; private set; } = true;

    [Header("Typography (Auto-Wired)")]
    public TMP_FontAsset popupFont;
    public Material outlineMaterial;

    [Header("Motion & Timing")]
    public float lifetime = 0.85f;
    public float riseDistanceWorld = 0.95f;
    public float horizontalSpreadWorld = 0.28f;
    public int initialPoolSize = 24;

    [Header("Font Sizes (1920x1080 Reference)")]
    public float normalFontSize = 38f;
    public float critFontSize = 52f;
    public float magicFontSize = 42f;
    public float statusFontSize = 34f;

    [Header("Colors")]
    public Color normalColor       = new Color(1.00f, 1.00f, 1.00f, 1f);
    public Color critColor         = new Color(1.00f, 0.84f, 0.24f, 1f);
    public Color fireColor         = new Color(1.00f, 0.45f, 0.16f, 1f);
    public Color iceColor          = new Color(0.45f, 0.91f, 1.00f, 1f);
    public Color thunderColor      = new Color(1.00f, 0.96f, 0.32f, 1f);
    public Color poisonColor       = new Color(0.78f, 0.44f, 1.00f, 1f);
    public Color playerDamageColor = new Color(1.00f, 0.28f, 0.28f, 1f);
    public Color healColor         = new Color(0.32f, 0.96f, 0.48f, 1f);

    private class ActivePopup
    {
        public GameObject go;
        public RectTransform rect;
        public TextMeshProUGUI tmp;
        public Vector3 startWorldPos;
        public Vector3 worldDrift;
        public Color baseColor;
        public float elapsed;
        public float duration;
        public float peakScale;
    }

    private GameObject overlayRootGo;
    private RectTransform overlayRootRect;
    private CanvasGroup overlayGroup;
    private readonly Queue<ActivePopup> pool = new Queue<ActivePopup>();
    private readonly List<ActivePopup> active = new List<ActivePopup>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        PopupsEnabled = true;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        PopupsEnabled = PlayerPrefs.GetInt(PrefShowDamagePopups, 1) == 1;
        ApplyPassiveRegenPref();
        EnsureOverlayAndPool();
    }

    private void OnDestroy()
    {
        if (overlayRootGo != null && overlayRootGo != gameObject)
            Destroy(overlayRootGo);
        if (Instance == this) Instance = null;
    }

    public static bool GetDamagePopupsEnabled()
    {
        return PlayerPrefs.GetInt(PrefShowDamagePopups, 1) == 1;
    }

    public static void SetDamagePopupsEnabled(bool enabled)
    {
        PopupsEnabled = enabled;
        PlayerPrefs.SetInt(PrefShowDamagePopups, enabled ? 1 : 0);
        PlayerPrefs.Save();
    }

    public static bool GetPassiveRegenPopupsEnabled()
    {
        return PlayerPrefs.GetInt(PrefShowPassiveRegen, 0) == 1;
    }

    public static void SetPassiveRegenPopupsEnabled(bool enabled)
    {
        PlayerPrefs.SetInt(PrefShowPassiveRegen, enabled ? 1 : 0);
        PlayerPrefs.Save();
        ApplyPassiveRegenPref();
    }

    private static void ApplyPassiveRegenPref()
    {
        bool show = GetPassiveRegenPopupsEnabled();
        PlayerHealth[] players = FindObjectsByType<PlayerHealth>(FindObjectsInactive.Include);
        for (int i = 0; i < players.Length; i++)
        {
            if (players[i] != null)
                players[i].showPassiveRegenPopups = show;
        }
    }

    private static FloatingDamageManager EnsureInstance()
    {
        if (Instance != null) return Instance;

        FloatingDamageManager existing = FindAnyObjectByType<FloatingDamageManager>(FindObjectsInactive.Include);
        if (existing != null)
        {
            if (!existing.gameObject.activeSelf) existing.gameObject.SetActive(true);
            Instance = existing;
            existing.EnsureOverlayAndPool();
            return existing;
        }

        GameObject go = new GameObject("FloatingDamageManager");
        FloatingDamageManager mgr = go.AddComponent<FloatingDamageManager>();
        mgr.EnsureOverlayAndPool();
        return mgr;
    }

    public static void SpawnDamage(Vector3 worldPos, int amount, DamagePopupType type = DamagePopupType.Normal)
    {
        if (!PopupsEnabled || amount <= 0) return;
        FloatingDamageManager mgr = EnsureInstance();
        if (mgr == null) return;

        string text = amount.ToString();
        Color col = mgr.GetColorForType(type);
        float size = mgr.GetFontSizeForType(type);
        float peak = type == DamagePopupType.Crit ? 1.45f : (type == DamagePopupType.Normal ? 1.18f : 1.28f);

        mgr.SpawnInternal(worldPos, text, col, size, peak, mgr.lifetime, extraWorldY: 0f);
    }

    public static void SpawnPlayerDamage(Vector3 worldPos, int amount)
    {
        if (!PopupsEnabled || amount <= 0) return;
        FloatingDamageManager mgr = EnsureInstance();
        if (mgr == null) return;

        mgr.SpawnInternal(worldPos, $"-{amount}", mgr.playerDamageColor, mgr.normalFontSize + 2f, 1.24f, mgr.lifetime, extraWorldY: 0f);
    }

    public static void SpawnHeal(Vector3 worldPos, int amount)
    {
        if (!PopupsEnabled || amount <= 0) return;
        FloatingDamageManager mgr = EnsureInstance();
        if (mgr == null) return;

        mgr.SpawnInternal(worldPos, $"+{amount}", mgr.healColor, mgr.normalFontSize, 1.18f, mgr.lifetime * 1.05f, extraWorldY: 0.10f);
    }

    public static void SpawnStatus(Vector3 worldPos, string label, Color color)
    {
        if (!PopupsEnabled || string.IsNullOrWhiteSpace(label)) return;
        FloatingDamageManager mgr = EnsureInstance();
        if (mgr == null) return;

        mgr.SpawnInternal(worldPos, label, color, mgr.statusFontSize, 1.25f, mgr.lifetime * 1.25f, extraWorldY: 0.42f);
    }

    private Color GetColorForType(DamagePopupType type)
    {
        return type switch
        {
            DamagePopupType.Crit         => critColor,
            DamagePopupType.Fire         => fireColor,
            DamagePopupType.Ice          => iceColor,
            DamagePopupType.Thunder      => thunderColor,
            DamagePopupType.Poison       => poisonColor,
            DamagePopupType.PlayerDamage => playerDamageColor,
            DamagePopupType.Heal         => healColor,
            _                            => normalColor
        };
    }

    private float GetFontSizeForType(DamagePopupType type)
    {
        return type switch
        {
            DamagePopupType.Crit       => critFontSize,
            DamagePopupType.Fire       => magicFontSize,
            DamagePopupType.Ice        => magicFontSize,
            DamagePopupType.Thunder    => magicFontSize,
            DamagePopupType.Poison     => normalFontSize - 2f,
            DamagePopupType.StatusText => statusFontSize,
            _                          => normalFontSize
        };
    }

    private void ResolveFontAndMaterial()
    {
        if (popupFont == null && BossHudBarUI.Instance != null && BossHudBarUI.Instance.bossTitleText != null)
            popupFont = BossHudBarUI.Instance.bossTitleText.font;

        if (outlineMaterial == null)
            outlineMaterial = Resources.Load<Material>("Fonts & Materials/StatsBlackOutline");
    }

    private void ApplyTypography(TextMeshProUGUI tmp)
    {
        ResolveFontAndMaterial();

        if (popupFont != null && tmp.font != popupFont)
            tmp.font = popupFont;

        if (outlineMaterial != null && tmp.font != null &&
            outlineMaterial.HasProperty("_MainTex") &&
            outlineMaterial.GetTexture("_MainTex") == tmp.font.atlasTexture)
        {
            if (tmp.fontSharedMaterial != outlineMaterial)
                tmp.fontSharedMaterial = outlineMaterial;
        }
    }

    private void EnsureOverlayAndPool()
    {
        ResolveFontAndMaterial();

        if (overlayRootGo == null)
        {
            overlayRootGo = new GameObject("FloatingDamageOverlay_Root",
                typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            overlayRootGo.transform.SetParent(null, false);

            Canvas canvas = overlayRootGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 120;

            CanvasScaler scaler = overlayRootGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;

            overlayGroup = overlayRootGo.GetComponent<CanvasGroup>();
            overlayGroup.alpha = 1f;
            overlayGroup.interactable = false;
            overlayGroup.blocksRaycasts = false;

            overlayRootRect = overlayRootGo.GetComponent<RectTransform>();
        }

        if (pool.Count == 0 && active.Count == 0)
        {
            for (int i = 0; i < initialPoolSize; i++)
                pool.Enqueue(CreatePooledPopup());
        }
    }

    private ActivePopup CreatePooledPopup()
    {
        GameObject go = new GameObject("DmgPopup", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(overlayRootGo.transform, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(420f, 84f);
        rt.localScale = Vector3.one;

        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        tmp.fontStyle = FontStyles.Bold;
        ApplyTypography(tmp);

        go.SetActive(false);

        return new ActivePopup { go = go, rect = rt, tmp = tmp };
    }

    private void SpawnInternal(Vector3 worldPos, string text, Color color, float fontSize, float peakScale, float duration, float extraWorldY)
    {
        EnsureOverlayAndPool();

        ActivePopup p = pool.Count > 0 ? pool.Dequeue() : CreatePooledPopup();
        ApplyTypography(p.tmp);

        float jitterX = Random.Range(-horizontalSpreadWorld, horizontalSpreadWorld);
        float jitterY = Random.Range(-0.04f, 0.12f) + extraWorldY;

        p.startWorldPos = new Vector3(worldPos.x + jitterX, worldPos.y + jitterY, 0f);
        p.worldDrift = new Vector3(jitterX * 0.45f, riseDistanceWorld, 0f);
        p.baseColor = color;
        p.elapsed = 0f;
        p.duration = Mathf.Max(0.25f, duration);
        p.peakScale = peakScale;

        p.tmp.text = text;
        p.tmp.fontSize = fontSize;
        p.tmp.color = color;
        p.rect.localScale = Vector3.one * 0.72f;

        PositionOnScreen(p, p.startWorldPos);
        p.go.SetActive(true);
        p.rect.SetAsLastSibling();

        active.Add(p);
    }

    private void PositionOnScreen(ActivePopup p, Vector3 worldPos)
    {
        Camera cam = Camera.main;
        if (cam == null || overlayRootRect == null) return;

        Vector3 screenPt = cam.WorldToScreenPoint(worldPos);
        if (screenPt.z < 0f)
        {
            p.rect.anchoredPosition = new Vector2(-9999f, -9999f);
            return;
        }

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(overlayRootRect, screenPt, null, out Vector2 localPt))
            p.rect.anchoredPosition = localPt;
    }

    private void LateUpdate()
    {
        if (overlayGroup != null)
        {
            bool modalOpen = UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen;
            overlayGroup.alpha = modalOpen ? 0f : 1f;
        }

        if (active.Count == 0) return;

        float dt = Time.deltaTime;
        for (int i = active.Count - 1; i >= 0; i--)
        {
            ActivePopup p = active[i];
            p.elapsed += dt;
            float t = Mathf.Clamp01(p.elapsed / p.duration);

            float easeOut = 1f - Mathf.Pow(1f - t, 3f);
            Vector3 curWorld = p.startWorldPos + p.worldDrift * easeOut;
            PositionOnScreen(p, curWorld);

            float scaleMult;
            if (t < 0.16f)
                scaleMult = Mathf.Lerp(0.72f, p.peakScale, t / 0.16f);
            else if (t < 0.40f)
                scaleMult = Mathf.Lerp(p.peakScale, 1.0f, (t - 0.16f) / 0.24f);
            else
                scaleMult = Mathf.Lerp(1.0f, 0.90f, (t - 0.40f) / 0.60f);

            p.rect.localScale = Vector3.one * scaleMult;

            float alpha = t < 0.68f ? 1f : Mathf.Clamp01(1f - ((t - 0.68f) / 0.32f));
            Color c = p.baseColor;
            c.a = alpha;
            p.tmp.color = c;

            if (p.elapsed >= p.duration)
            {
                p.go.SetActive(false);
                active.RemoveAt(i);
                pool.Enqueue(p);
            }
        }
    }
}