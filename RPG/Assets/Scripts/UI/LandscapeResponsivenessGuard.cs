using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Permanent Landscape Responsiveness & Mobile Sharp-Text Enforcer for DUNGEON CHRONICLES.
///   1. Switches every 1920x1080 ScreenSpaceOverlay CanvasScaler to ScreenMatchMode.Expand
///      (pixel-identical on 16:9; guarantees virtual canvas >= 1920x1080 on 4:3, 16:10, 20:9, 21:9).
///   2. Centers QuestLog & QuestDetails vertically on taller 16:10 / 4:3 screens.
///   3. Sharpens HUD bar numbers (HP / Energy / EXP) and Quest Log / modal text for crisp
///      readability on small mobile landscape displays (bold sizing, extraPadding, clean outlines).
/// </summary>
public class LandscapeResponsivenessGuard : MonoBehaviour
{
    private static LandscapeResponsivenessGuard instance;
    private float nextAuditTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        GameObject go = new GameObject("__LandscapeResponsivenessGuard");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<LandscapeResponsivenessGuard>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        ApplyResponsivePass();
        ApplySharpMobileTextPass();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        if (instance == this) instance = null;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyResponsivePass();
        ApplySharpMobileTextPass();
        nextAuditTime = Time.unscaledTime + 0.6f;
    }

    private void Update()
    {
        if (Time.unscaledTime < nextAuditTime) return;
        nextAuditTime = Time.unscaledTime + 2.0f;
        ApplyResponsivePass();
    }

    public static void ApplyResponsivePass()
    {
        CanvasScaler[] scalers = FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include);
        for (int i = 0; i < scalers.Length; i++)
        {
            CanvasScaler cs = scalers[i];
            if (cs == null) continue;
            if (cs.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize) continue;

            Canvas c = cs.GetComponent<Canvas>();
            if (c == null || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;

            string nm = cs.gameObject.name;
            if (nm.StartsWith("__") || nm.IndexOf("FloatingDamage", System.StringComparison.OrdinalIgnoreCase) >= 0)
                continue;

            if (Mathf.Abs(cs.referenceResolution.x - 1920f) < 1f &&
                Mathf.Abs(cs.referenceResolution.y - 1080f) < 1f)
            {
                if (cs.screenMatchMode != CanvasScaler.ScreenMatchMode.Expand)
                    cs.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            }
        }

        CenterQuestCanvasVertically();
    }

    public static void ApplySharpMobileTextPass()
    {
        TMP_FontAsset crispBody = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        Material outlineMat = Resources.Load<Material>("Fonts & Materials/StatsBlackOutline");

        TextMeshProUGUI[] allTexts = FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include);
        for (int i = 0; i < allTexts.Length; i++)
        {
            TextMeshProUGUI tmp = allTexts[i];
            if (tmp == null) continue;

            Canvas rootCanvas = tmp.GetComponentInParent<Canvas>();
            if (rootCanvas == null || rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;

            // Prevent SDF glyph edge clipping/blur at mobile downscale factors
            tmp.extraPadding = true;

            string n = tmp.gameObject.name;
            string p = tmp.transform.parent != null ? tmp.transform.parent.name : "";

            // 1. Crisp HUD Bar Readouts (HP, Combat Energy, EXP/Level)
            bool isHudBarNumber =
                n == "HealthText" || n == "HP_Text" || n == "EnergyText" || n == "CombatEnergyText" ||
                n == "ExpText" || n == "LevelText" ||
                p.IndexOf("Energy", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                p.IndexOf("ExpSlider", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                p.IndexOf("HpSlider", System.StringComparison.OrdinalIgnoreCase) >= 0;

            if (isHudBarNumber && rootCanvas.name.IndexOf("Settings", System.StringComparison.OrdinalIgnoreCase) < 0)
            {
                if (crispBody != null) tmp.font = crispBody;
                tmp.fontStyle = FontStyles.Bold;
                tmp.color = Color.white;
                if (!tmp.enableAutoSizing && tmp.fontSize < 24f) tmp.fontSize = 24f;
                if (tmp.enableAutoSizing && tmp.fontSizeMin < 18f) tmp.fontSizeMin = 18f;
                ApplyOutlineIfCompatible(tmp, outlineMat);
                continue;
            }

            // 2. Quest Log & Details sharp legibility on mobile screens
            if (rootCanvas.name == "QuestCanvas")
            {
                if (n == "QuestDescription")
                {
                    if (crispBody != null) tmp.font = crispBody;
                    tmp.fontStyle = FontStyles.Bold;
                    if (tmp.fontSize < 26f) tmp.fontSize = 26f;
                    tmp.lineSpacing = Mathf.Max(tmp.lineSpacing, 6f);
                }
                else if (n.IndexOf("Objective", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                         p.IndexOf("Objective", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (crispBody != null) tmp.font = crispBody;
                    tmp.fontStyle = FontStyles.Bold;
                    if (tmp.fontSize < 23f) tmp.fontSize = 23f;
                }
                else if (p.IndexOf("Reward", System.StringComparison.OrdinalIgnoreCase) >= 0 && n != "RewardHeader")
                {
                    if (crispBody != null) tmp.font = crispBody;
                    tmp.fontStyle = FontStyles.Bold;
                    if (tmp.fontSize < 24f) tmp.fontSize = 24f;
                }
            }
        }
    }

    private static void ApplyOutlineIfCompatible(TMP_Text tmp, Material outlineMat)
    {
        if (tmp == null || outlineMat == null || tmp.font == null) return;
        if (outlineMat.HasProperty("_MainTex") && outlineMat.GetTexture("_MainTex") == tmp.font.atlasTexture)
            tmp.fontSharedMaterial = outlineMat;
    }

    private static void CenterQuestCanvasVertically()
    {
        QuestLogUI qLog = FindAnyObjectByType<QuestLogUI>(FindObjectsInactive.Include);
        if (qLog == null || qLog.transform.parent == null) return;

        Transform questCanvasTf = qLog.transform.parent;
        CenterTopAnchoredModal(questCanvasTf.Find("QuestLog") as RectTransform);
        CenterTopAnchoredModal(questCanvasTf.Find("QuestDetails") as RectTransform);
    }

    private static void CenterTopAnchoredModal(RectTransform rt)
    {
        if (rt == null) return;
        if (Mathf.Abs(rt.anchorMin.y - 1f) < 0.01f &&
            Mathf.Abs(rt.anchorMax.y - 1f) < 0.01f &&
            Mathf.Abs(rt.anchoredPosition.y + 540f) < 10f)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, 0f);
        }
    }
}