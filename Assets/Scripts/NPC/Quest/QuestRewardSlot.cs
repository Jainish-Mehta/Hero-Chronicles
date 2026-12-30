using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class QuestRewardSlot : MonoBehaviour
{
    public Image rewardImage;
    public TMP_Text rewardText;

    private bool defaultsCaptured;
    private Vector2 defaultTextAnchorMin;
    private Vector2 defaultTextAnchorMax;
    private Vector2 defaultTextPivot;
    private Vector2 defaultTextAnchoredPos;
    private Vector2 defaultTextSizeDelta;
    private TextAlignmentOptions defaultTextAlignment;
    private Vector4 defaultTextMargin;
    private bool defaultAutoSize;
    private float defaultFontSize;
    private float defaultFontSizeMin;
    private float defaultFontSizeMax;

    private void Awake()
    {
        CaptureDefaults();
    }

    private void CaptureDefaults()
    {
        if (defaultsCaptured || rewardText == null) return;
        defaultsCaptured = true;

        RectTransform rt = rewardText.rectTransform;
        defaultTextAnchorMin = rt.anchorMin;
        defaultTextAnchorMax = rt.anchorMax;
        defaultTextPivot = rt.pivot;
        defaultTextAnchoredPos = rt.anchoredPosition;
        defaultTextSizeDelta = rt.sizeDelta;
        defaultTextAlignment = rewardText.alignment;
        defaultTextMargin = rewardText.margin;
        defaultAutoSize = rewardText.enableAutoSizing;
        defaultFontSize = rewardText.fontSize;
        defaultFontSizeMin = rewardText.fontSizeMin;
        defaultFontSizeMax = rewardText.fontSizeMax;
    }

    public void DisplayReward(Sprite sprite, int quantity)
    {
        CaptureDefaults();

        if (rewardImage != null)
        {
            rewardImage.enabled = sprite != null;
            rewardImage.sprite = sprite;
            rewardImage.type = Image.Type.Simple;
            rewardImage.preserveAspect = true;
            rewardImage.color = Color.white;
        }

        if (rewardText != null)
        {
            RectTransform rt = rewardText.rectTransform;
            rt.anchorMin = defaultTextAnchorMin;
            rt.anchorMax = defaultTextAnchorMax;
            rt.pivot = defaultTextPivot;
            rt.anchoredPosition = defaultTextAnchoredPos;
            rt.sizeDelta = defaultTextSizeDelta;

            rewardText.alignment = defaultTextAlignment;
            rewardText.margin = defaultTextMargin;
            rewardText.enableAutoSizing = defaultAutoSize;
            rewardText.fontSize = defaultFontSize;
            rewardText.fontSizeMin = defaultFontSizeMin;
            rewardText.fontSizeMax = defaultFontSizeMax;
            rewardText.textWrappingMode = TextWrappingModes.NoWrap;
            rewardText.text = quantity.ToString();
            rewardText.color = Color.white;
        }
    }

    public void DisplayExpReward(Sprite expSprite, int expAmount)
    {
        CaptureDefaults();

        if (rewardImage != null)
        {
            rewardImage.enabled = expSprite != null;
            rewardImage.sprite = expSprite;
            rewardImage.type = Image.Type.Simple;
            rewardImage.preserveAspect = true;
            rewardImage.color = Color.white;
        }

        if (rewardText != null)
        {
            if (rewardImage != null)
            {
                RectTransform imgRt = rewardImage.rectTransform;
                RectTransform txtRt = rewardText.rectTransform;
                txtRt.anchorMin = imgRt.anchorMin;
                txtRt.anchorMax = imgRt.anchorMax;
                txtRt.pivot = imgRt.pivot;
                txtRt.anchoredPosition = imgRt.anchoredPosition;
                txtRt.sizeDelta = imgRt.sizeDelta;
                txtRt.SetAsLastSibling();
            }

            rewardText.margin = Vector4.zero;
            rewardText.alignment = TextAlignmentOptions.Center;
            rewardText.textWrappingMode = TextWrappingModes.NoWrap;
            rewardText.overflowMode = TextOverflowModes.Overflow;
            rewardText.enableAutoSizing = true;
            rewardText.fontSizeMin = 20f;
            rewardText.fontSizeMax = 30f;
            rewardText.text = $"EXP {expAmount}";
            rewardText.color = Color.white;
        }
    }
}