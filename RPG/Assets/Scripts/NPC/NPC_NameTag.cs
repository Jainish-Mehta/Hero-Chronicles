using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class NPC_NameTag : MonoBehaviour
{
    [Header("Display Settings")]
    [Tooltip("Leave empty to auto-detect from NPC_Talk ActorSO or GameObject name.")]
    public string overrideName;
    public float yOffset = 1.35f;
    public float fontSize = 28f;
    public TMP_FontAsset fontAsset;
    public Color textColor = Color.white;
    public Color backgroundColor = new Color(0f, 0f, 0f, 0.55f);
    public int sortingOrder = 50;

    [HideInInspector] public Transform nameplateRoot;
    [HideInInspector] public TMP_Text nameText;

    private static readonly string[] IgnoredActorNames =
    {
        "player",
        "warrior",
        "bluewarrior",
        "blue warrior",
        "traveller",
        "traveler",
        "hero",
        "unknown"
    };

    private void Awake()
    {
        if (nameplateRoot == null || nameText == null)
            BuildOrRefreshNameTag();
        else
            RefreshLabel();
    }

    private void LateUpdate()
    {
        if (nameplateRoot == null) return;

        // Prevent mirrored text when NPC flips localScale.x = -1 while walking
        float parentSign = transform.lossyScale.x < 0f ? -1f : 1f;
        Vector3 ls = nameplateRoot.localScale;
        float absX = Mathf.Abs(ls.x);
        if (absX > 0f && !Mathf.Approximately(ls.x, absX * parentSign))
        {
            nameplateRoot.localScale = new Vector3(absX * parentSign, ls.y, ls.z);
        }
    }

    public string ResolveDisplayName()
    {
        if (!string.IsNullOrWhiteSpace(overrideName))
            return overrideName.Trim();

        NPC_Talk talk = GetComponent<NPC_Talk>();
        if (talk != null && talk.Conversations != null)
        {
            foreach (DialogueSO convo in talk.Conversations)
            {
                if (convo == null || convo.dialogueLines == null) continue;
                foreach (DialogueLine line in convo.dialogueLines)
                {
                    if (line == null || line.actor == null || string.IsNullOrWhiteSpace(line.actor.actorName))
                        continue;

                    string candidate = line.actor.actorName.Trim();
                    if (!IsIgnoredActor(candidate) && !IsIgnoredActor(line.actor.name))
                        return candidate;
                }
            }
        }

        return gameObject.name;
    }

    private static bool IsIgnoredActor(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return true;
        string trimmed = name.Trim();
        foreach (string ignored in IgnoredActorNames)
        {
            if (string.Equals(trimmed, ignored, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public void RefreshLabel()
    {
        if (nameText != null)
            nameText.text = ResolveDisplayName();
    }

    public void BuildOrRefreshNameTag()
    {
        Transform existing = transform.Find("NameTagCanvas");
        GameObject canvasObj;

        if (existing != null)
        {
            canvasObj = existing.gameObject;
        }
        else
        {
            canvasObj = new GameObject("NameTagCanvas", typeof(RectTransform), typeof(Canvas));
            canvasObj.transform.SetParent(transform, false);
        }

        nameplateRoot = canvasObj.transform;
        nameplateRoot.localPosition = new Vector3(0f, yOffset, 0f);
        nameplateRoot.localRotation = Quaternion.identity;
        nameplateRoot.localScale = new Vector3(0.012f, 0.012f, 0.012f);

        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.overrideSorting = true;
        canvas.sortingOrder = sortingOrder;

        SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>();
        if (sr != null)
            canvas.sortingLayerID = sr.sortingLayerID;

        RectTransform canvasRect = canvasObj.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(260f, 60f);

        Transform bgTr = canvasObj.transform.Find("Background");
        GameObject bgObj;
        if (bgTr != null)
        {
            bgObj = bgTr.gameObject;
        }
        else
        {
            bgObj = new GameObject("Background", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            bgObj.transform.SetParent(canvasObj.transform, false);
        }

        Image bgImg = bgObj.GetComponent<Image>();
        bgImg.color = backgroundColor;
        bgImg.raycastTarget = false;

        HorizontalLayoutGroup layout = bgObj.GetComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(14, 14, 4, 4);
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = bgObj.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        Transform textTr = bgObj.transform.Find("NameText");
        GameObject textObj;
        if (textTr != null)
        {
            textObj = textTr.gameObject;
        }
        else
        {
            textObj = new GameObject("NameText", typeof(RectTransform), typeof(TextMeshProUGUI));
            textObj.transform.SetParent(bgObj.transform, false);
        }

        TextMeshProUGUI tmp = textObj.GetComponent<TextMeshProUGUI>();
        if (fontAsset != null) tmp.font = fontAsset;
        tmp.fontSize = fontSize;
        tmp.color = textColor;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;

        nameText = tmp;
        RefreshLabel();
    }
}
