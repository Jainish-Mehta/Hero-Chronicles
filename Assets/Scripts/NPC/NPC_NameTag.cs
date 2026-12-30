using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class NPC_NameTag : MonoBehaviour
{
    [Header("Display Settings")]
    [Tooltip("Leave empty to auto-detect from NPC_Talk active conversation ActorSO or GameObject name.")]
    public string overrideName;
    public float yOffset = 1.35f;
    public float fontSize = 28f;
    public TMP_FontAsset fontAsset;
    public Color textColor = Color.white;
    public Color backgroundColor = new Color(0f, 0f, 0f, 0.55f);
    public int sortingOrder = 50;

    [Header("Mystery Identity")]
    [Tooltip("When enabled, shows '???' on overhead nameplate & [F] prompt until spoken to / quest flag completed.")]
    public bool hideIdentityUntilMet = false;
    public string revealQuestFlagId = "";

    [HideInInspector] public Transform nameplateRoot;
    [HideInInspector] public TMP_Text nameText;

    private float nextDynamicRefreshTime;

    private static readonly string[] PlayerActorNames =
    {
        "player",
        "warrior",
        "bluewarrior",
        "blue warrior",
        "traveller",
        "traveler",
        "hero"
    };

    private void Awake()
    {
        if (nameplateRoot == null || nameText == null)
            BuildOrRefreshNameTag();
        else
            RefreshLabel();
    }

    private void OnEnable()
    {
        QuestEvents.OnQuestAccepted += HandleStateChanged;
        QuestEvents.OnQuestCompleted += HandleStateChanged;
        RefreshLabel();
    }

    private void OnDisable()
    {
        QuestEvents.OnQuestAccepted -= HandleStateChanged;
        QuestEvents.OnQuestCompleted -= HandleStateChanged;
    }

    private void Start()
    {
        RefreshLabel();
    }

    private void LateUpdate()
    {
        if (Application.isPlaying && Time.unscaledTime >= nextDynamicRefreshTime)
        {
            nextDynamicRefreshTime = Time.unscaledTime + 0.55f;
            RefreshLabel();
        }

        if (nameplateRoot == null) return;

        float parentSign = transform.lossyScale.x < 0f ? -1f : 1f;
        Vector3 ls = nameplateRoot.localScale;
        float absX = Mathf.Abs(ls.x);
        if (absX > 0f && !Mathf.Approximately(ls.x, absX * parentSign))
        {
            nameplateRoot.localScale = new Vector3(absX * parentSign, ls.y, ls.z);
        }
    }

    private void HandleStateChanged(QuestSO _)
    {
        RefreshLabel();
    }

    public string ResolveDisplayName()
    {
        if (!string.IsNullOrWhiteSpace(overrideName))
            return overrideName.Trim();

        NPC_Talk talk = GetComponent<NPC_Talk>();
        if (talk != null && talk.Conversations != null && talk.Conversations.Count > 0)
        {
            // At runtime, respect mystery "???" NPCs until the player actually meets & reveals them!
            if (Application.isPlaying)
            {
                DialogueHistoryTracker history = GameManager.Instance != null
                    ? GameManager.Instance.DialogueHistoryTracker
                    : null;

                bool isMysteryNpc = hideIdentityUntilMet ||
                                    HasUnknownMysteryActor(talk.Conversations) ||
                                    string.Equals(gameObject.name, "BlueBob", StringComparison.OrdinalIgnoreCase) ||
                                    string.Equals(gameObject.name, "RedBob", StringComparison.OrdinalIgnoreCase);

                if (isMysteryNpc)
                {
                    bool revealedByFlag = !string.IsNullOrWhiteSpace(revealQuestFlagId) &&
                                          QuestManager.Instance != null &&
                                          QuestManager.Instance.GetQuestState(revealQuestFlagId) == QuestState.Completed;
                    string known = history != null ? FindKnownNamedActor(talk.Conversations, history) : null;

                    if (revealedByFlag || !string.IsNullOrEmpty(known))
                    {
                        if (!string.IsNullOrEmpty(known)) return known;
                        // Fall through to normal named actor lookup
                    }
                    else
                    {
                        return "???";
                    }
                }
                else
                {
                    if (history != null)
                    {
                        string known = FindKnownNamedActor(talk.Conversations, history);
                        if (!string.IsNullOrEmpty(known))
                            return known;
                    }

                    DialogueSO activeConvo = FindHighestPriorityEligibleConversation(talk.Conversations);
                    if (activeConvo != null)
                    {
                        ActorSO speaker = GetFirstNonPlayerActor(activeConvo);
                        if (speaker != null && !string.IsNullOrWhiteSpace(speaker.actorName))
                            return speaker.actorName.Trim();
                    }
                }
            }

            // Edit-mode or normal fallback: first non-player, non-unknown actor
            for (int i = 0; i < talk.Conversations.Count; i++)
            {
                DialogueSO convo = talk.Conversations[i];
                if (convo == null || convo.dialogueLines == null) continue;
                for (int j = 0; j < convo.dialogueLines.Length; j++)
                {
                    DialogueLine line = convo.dialogueLines[j];
                    if (line == null || line.actor == null || string.IsNullOrWhiteSpace(line.actor.actorName))
                        continue;

                    string candidate = line.actor.actorName.Trim();
                    if (!IsPlayerActor(candidate) && !IsPlayerActor(line.actor.name) && !IsMysteryUnknown(line.actor))
                        return candidate;
                }
            }
        }

        return gameObject.name;
    }

    private static string FindKnownNamedActor(List<DialogueSO> conversations, DialogueHistoryTracker history)
    {
        for (int i = 0; i < conversations.Count; i++)
        {
            DialogueSO convo = conversations[i];
            if (convo == null || convo.dialogueLines == null) continue;
            for (int j = 0; j < convo.dialogueLines.Length; j++)
            {
                DialogueLine line = convo.dialogueLines[j];
                if (line == null || line.actor == null) continue;
                if (IsPlayerActor(line.actor.actorName) || IsPlayerActor(line.actor.name) || IsMysteryUnknown(line.actor))
                    continue;
                if (history.HasSpokenWith(line.actor) && !string.IsNullOrWhiteSpace(line.actor.actorName))
                    return line.actor.actorName.Trim();
            }
        }
        return null;
    }

    private static DialogueSO FindHighestPriorityEligibleConversation(List<DialogueSO> conversations)
    {
        DialogueSO best = null;
        int bestPriority = int.MinValue;
        for (int i = 0; i < conversations.Count; i++)
        {
            DialogueSO convo = conversations[i];
            if (convo == null) continue;
            if (convo.priority < bestPriority) continue;
            if (convo.isConditionMet())
            {
                best = convo;
                bestPriority = convo.priority;
            }
        }
        return best;
    }

    private static ActorSO GetFirstNonPlayerActor(DialogueSO convo)
    {
        if (convo == null || convo.dialogueLines == null) return null;
        for (int i = 0; i < convo.dialogueLines.Length; i++)
        {
            DialogueLine line = convo.dialogueLines[i];
            if (line == null || line.actor == null) continue;
            if (!IsPlayerActor(line.actor.actorName) && !IsPlayerActor(line.actor.name))
                return line.actor;
        }
        return null;
    }

    private static bool HasUnknownMysteryActor(List<DialogueSO> conversations)
    {
        for (int i = 0; i < conversations.Count; i++)
        {
            DialogueSO c = conversations[i];
            if (c == null || c.dialogueLines == null) continue;
            for (int j = 0; j < c.dialogueLines.Length; j++)
            {
                if (c.dialogueLines[j] != null && IsMysteryUnknown(c.dialogueLines[j].actor))
                    return true;
            }
        }
        return false;
    }

    private static bool IsMysteryUnknown(ActorSO actor)
    {
        if (actor == null) return false;
        string an = actor.actorName != null ? actor.actorName.Trim() : "";
        string fn = actor.name != null ? actor.name.Trim() : "";
        return an == "???" ||
               string.Equals(an, "unknown", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(fn, "unknown", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsPlayerActor(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return true;
        string trimmed = name.Trim();
        for (int i = 0; i < PlayerActorNames.Length; i++)
        {
            if (string.Equals(trimmed, PlayerActorNames[i], StringComparison.OrdinalIgnoreCase))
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