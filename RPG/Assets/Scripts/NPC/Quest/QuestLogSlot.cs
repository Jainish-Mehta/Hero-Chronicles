using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class QuestLogSlot : MonoBehaviour
{
    [SerializeField] private TMP_Text questNameText;
    [SerializeField] private TMP_Text questLevelText;

    public QuestSO currentQuest;
    public QuestLogUI questLogUI;

    private Action customClickAction;
    private bool visualBuilt;

    private LayoutElement rowLayout;
    private RectTransform cardFrameRect;
    private Image cardFrameImage;

    // Tree connector visuals (left gutter for child nodes, bottom stub for expanded parent)
    private GameObject treeGutterObj;
    private Image topStemImg;
    private Image bottomStemImg;
    private Image horizArmImg;
    private TMP_Text arrowHeadText;
    private Image parentBottomStubImg;

    private static TMP_FontAsset cachedReadableFont;
    private static readonly Color TreeLineColor = new Color(0.95f, 0.84f, 0.68f, 0.92f);

    private void Awake()
    {
        EnsureTreeVisuals();
    }

    private void OnValidate()
    {
        if (Application.isPlaying) return;
        if (currentQuest != null && questNameText != null)
        {
            questNameText.text = currentQuest.questName;
            if (questLevelText != null) questLevelText.text = "Lv. " + currentQuest.EffectiveRequiredLevel;
            gameObject.SetActive(true);
        }
        else
        {
            gameObject.SetActive(false);
        }
    }

    private static TMP_FontAsset GetReadableFont()
    {
        if (cachedReadableFont != null) return cachedReadableFont;
        cachedReadableFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        return cachedReadableFont;
    }

    private void EnsureTreeVisuals()
    {
        if (visualBuilt) return;
        visualBuilt = true;

        rowLayout = GetComponent<LayoutElement>();
        if (rowLayout == null) rowLayout = gameObject.AddComponent<LayoutElement>();
        rowLayout.preferredHeight = 76f;
        rowLayout.minHeight = 62f;

        // Disable legacy root HorizontalLayoutGroup so CardFrame & TreeGutter position cleanly
        HorizontalLayoutGroup rootHlg = GetComponent<HorizontalLayoutGroup>();
        if (rootHlg != null) rootHlg.enabled = false;

        Image rootImg = GetComponent<Image>();
        Sprite barSprite = rootImg != null ? rootImg.sprite : null;
        Image.Type barType = rootImg != null ? rootImg.type : Image.Type.Sliced;
        float barPpu = rootImg != null ? rootImg.pixelsPerUnitMultiplier : 1.05f;

        // Reuse existing CardFrame if this slot was cloned from a runtime-built template!
        Transform existingCard = transform.Find("CardFrame");
        if (existingCard != null)
        {
            cardFrameRect = existingCard as RectTransform;
            cardFrameImage = existingCard.GetComponent<Image>();
            Transform existingGutter = transform.Find("TreeGutter");
            if (existingGutter != null)
            {
                treeGutterObj = existingGutter.gameObject;
                topStemImg = FindChildImage(existingGutter, "TopStem");
                bottomStemImg = FindChildImage(existingGutter, "BottomStem");
                horizArmImg = FindChildImage(existingGutter, "HorizArm");
                Transform ah = existingGutter.Find("ArrowHead");
                if (ah != null) arrowHeadText = ah.GetComponent<TMP_Text>();
            }
            parentBottomStubImg = FindChildImage(transform, "ParentBottomStub");
            StyleTextLabels();
            return;
        }

        // Convert root image into transparent full-row click hit area; put riveted sprite on CardFrame
        if (rootImg != null)
        {
            rootImg.sprite = null;
            rootImg.color = new Color(0f, 0f, 0f, 0f);
            rootImg.raycastTarget = true;
        }

        GameObject cardGo = new GameObject("CardFrame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        cardGo.transform.SetParent(transform, false);
        cardGo.layer = gameObject.layer;
        cardFrameRect = cardGo.GetComponent<RectTransform>();
        cardFrameRect.anchorMin = Vector2.zero;
        cardFrameRect.anchorMax = Vector2.one;
        cardFrameRect.offsetMin = Vector2.zero;
        cardFrameRect.offsetMax = Vector2.zero;
        cardFrameRect.localScale = Vector3.one;

        cardFrameImage = cardGo.GetComponent<Image>();
        cardFrameImage.sprite = barSprite;
        cardFrameImage.type = barType;
        cardFrameImage.pixelsPerUnitMultiplier = barPpu;
        cardFrameImage.color = Color.white;
        cardFrameImage.raycastTarget = false;

        Button btn = GetComponent<Button>();
        if (btn != null) btn.targetGraphic = cardFrameImage;

        // Reparent QuestSlotText & QuestLevelText cleanly inside CardFrame
        if (questNameText != null)
        {
            questNameText.transform.SetParent(cardFrameRect, false);
            RectTransform rt = questNameText.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0.76f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.offsetMin = new Vector2(28f, 8f);
            rt.offsetMax = new Vector2(-6f, -8f);
            rt.localScale = Vector3.one;
        }

        if (questLevelText != null)
        {
            questLevelText.transform.SetParent(cardFrameRect, false);
            RectTransform rt = questLevelText.rectTransform;
            rt.anchorMin = new Vector2(0.74f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.offsetMin = new Vector2(4f, 8f);
            rt.offsetMax = new Vector2(-26f, -8f);
            rt.localScale = Vector3.one;
        }

        StyleTextLabels();

        // Build left-gutter tree connector visuals (matches parent -> indented children branch diagram)
        treeGutterObj = new GameObject("TreeGutter", typeof(RectTransform));
        treeGutterObj.transform.SetParent(transform, false);
        treeGutterObj.layer = gameObject.layer;
        RectTransform gRt = treeGutterObj.GetComponent<RectTransform>();
        gRt.anchorMin = new Vector2(0f, 0f);
        gRt.anchorMax = new Vector2(0f, 1f);
        gRt.pivot = new Vector2(0f, 0.5f);
        gRt.anchoredPosition = Vector2.zero;
        gRt.sizeDelta = new Vector2(72f, 0f);
        gRt.localScale = Vector3.one;

        // Top half of vertical trunk (overshoots +12px above row to bridge VLG spacing cleanly)
        topStemImg = CreateLineRect(treeGutterObj.transform, "TopStem",
            new Vector2(0f, 0.5f), new Vector2(0f, 1f), new Vector2(24f, -2f), new Vector2(28f, 12f));

        // Bottom half of vertical trunk (overshoots -12px below row when another sibling follows)
        bottomStemImg = CreateLineRect(treeGutterObj.transform, "BottomStem",
            new Vector2(0f, 0f), new Vector2(0f, 0.5f), new Vector2(24f, -12f), new Vector2(28f, 2f));

        // Horizontal branch arm pointing right toward CardFrame
        horizArmImg = CreateLineRect(treeGutterObj.transform, "HorizArm",
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, -2f), new Vector2(56f, 2f));

        // Crisp arrow tip '>' pointing into indented child bar
        GameObject arrowGo = new GameObject("ArrowHead", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        arrowGo.transform.SetParent(treeGutterObj.transform, false);
        arrowGo.layer = gameObject.layer;
        RectTransform ahRt = arrowGo.GetComponent<RectTransform>();
        ahRt.anchorMin = new Vector2(0f, 0.5f);
        ahRt.anchorMax = new Vector2(0f, 0.5f);
        ahRt.pivot = new Vector2(0.5f, 0.5f);
        ahRt.anchoredPosition = new Vector2(58f, 0f);
        ahRt.sizeDelta = new Vector2(24f, 30f);
        ahRt.localScale = Vector3.one;

        TextMeshProUGUI ahTmp = arrowGo.GetComponent<TextMeshProUGUI>();
        TMP_FontAsset rf = GetReadableFont();
        if (rf != null) ahTmp.font = rf;
        ahTmp.text = ">";
        ahTmp.fontStyle = FontStyles.Bold;
        ahTmp.fontSize = 24f;
        ahTmp.color = TreeLineColor;
        ahTmp.alignment = TextAlignmentOptions.Center;
        ahTmp.raycastTarget = false;
        arrowHeadText = ahTmp;

        // Small stub hanging from bottom-left of an expanded parent bar
        parentBottomStubImg = CreateLineRect(transform, "ParentBottomStub",
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, -12f), new Vector2(28f, 4f));

        treeGutterObj.SetActive(false);
        if (parentBottomStubImg != null) parentBottomStubImg.gameObject.SetActive(false);
    }

    private void StyleTextLabels()
    {
        TMP_FontAsset rf = GetReadableFont();

        if (questNameText != null)
        {
            if (rf != null) questNameText.font = rf;
            questNameText.fontStyle = FontStyles.Bold;
            questNameText.enableAutoSizing = true;
            questNameText.fontSizeMin = 18f;
            questNameText.fontSizeMax = 26f;
            questNameText.characterSpacing = 1.4f;
            questNameText.wordSpacing = 3.5f;
            questNameText.alignment = TextAlignmentOptions.MidlineLeft;
            questNameText.margin = Vector4.zero;
            questNameText.textWrappingMode = TextWrappingModes.NoWrap;
            questNameText.overflowMode = TextOverflowModes.Truncate;
        }

        if (questLevelText != null)
        {
            if (rf != null) questLevelText.font = rf;
            questLevelText.fontStyle = FontStyles.Bold;
            questLevelText.enableAutoSizing = true;
            questLevelText.fontSizeMin = 16f;
            questLevelText.fontSizeMax = 23f;
            questLevelText.characterSpacing = 1.1f;
            questLevelText.alignment = TextAlignmentOptions.MidlineRight;
            questLevelText.margin = Vector4.zero;
            questLevelText.textWrappingMode = TextWrappingModes.NoWrap;
            questLevelText.overflowMode = TextOverflowModes.Overflow;
        }
    }

    private static Image CreateLineRect(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        go.layer = parent.gameObject.layer;
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.offsetMin = oMin;
        rt.offsetMax = oMax;
        rt.localScale = Vector3.one;
        Image img = go.GetComponent<Image>();
        img.color = TreeLineColor;
        img.raycastTarget = false;
        return img;
    }

    private static Image FindChildImage(Transform parent, string name)
    {
        Transform t = parent.Find(name);
        return t != null ? t.GetComponent<Image>() : null;
    }

    public void SetQuest(QuestSO questSO)
    {
        if (questSO == null)
        {
            ClearSlot();
            return;
        }

        Color tierCol = questSO.UsesGoldenMarker()
            ? new Color(1.00f, 0.90f, 0.48f, 1f)
            : Color.white;

        SetTreeEntry(
            questSO,
            questSO.questName,
            "LV. " + questSO.EffectiveRequiredLevel,
            tierCol,
            new Color(0.86f, 0.90f, 0.96f, 1f),
            Color.white,
            isChildNode: false,
            isLastChild: true,
            isExpandedParent: false,
            onClickOverride: null);
    }

    public void SetTreeEntry(
        QuestSO questSO,
        string displayTitle,
        string rightBadge,
        Color titleColor,
        Color badgeColor,
        Color bgTint,
        bool isChildNode,
        bool isLastChild,
        bool isExpandedParent,
        Action onClickOverride)
    {
        EnsureTreeVisuals();
        currentQuest = questSO;
        customClickAction = onClickOverride;

        if (rowLayout != null)
            rowLayout.preferredHeight = isChildNode ? 64f : 74f;

        if (cardFrameRect != null)
        {
            cardFrameRect.offsetMin = new Vector2(isChildNode ? 72f : 0f, 0f);
            cardFrameRect.offsetMax = Vector2.zero;
        }

        if (cardFrameImage != null)
            cardFrameImage.color = bgTint;

        if (treeGutterObj != null)
        {
            treeGutterObj.SetActive(isChildNode);
            if (isChildNode && bottomStemImg != null)
                bottomStemImg.gameObject.SetActive(!isLastChild);
        }

        if (parentBottomStubImg != null)
            parentBottomStubImg.gameObject.SetActive(!isChildNode && isExpandedParent);

        if (questNameText != null)
        {
            questNameText.text = displayTitle;
            questNameText.color = titleColor;
            questNameText.fontSizeMax = isChildNode ? 23f : 26f;
        }

        if (questLevelText != null)
        {
            questLevelText.text = rightBadge;
            questLevelText.color = badgeColor;
            questLevelText.fontSizeMax = isChildNode ? 20f : 23f;
        }

        gameObject.SetActive(true);
    }

    public void ClearSlot()
    {
        currentQuest = null;
        customClickAction = null;
        gameObject.SetActive(false);
    }

    public void OnSlotClicked()
    {
        if (customClickAction != null)
        {
            customClickAction.Invoke();
            return;
        }

        if (questLogUI != null && currentQuest != null)
            questLogUI.HandleQuestClicked(currentQuest);
    }
}