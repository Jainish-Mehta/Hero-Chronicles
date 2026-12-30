using System.Collections.Generic;
using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public class NPCQuestMarker : MonoBehaviour
{
    public enum MarkerVisualState
    {
        Hidden = 0,
        AvailableGold = 1,       // Gold ! (Long / Mid quest)
        AvailableBlue = 2,       // Blue ! (Quick / Regular quest)
        ReadyTurnInGold = 3,     // Gold ? (Long / Mid quest ready)
        ReadyTurnInBlue = 4,     // Blue ? (Quick / Regular quest ready)
        InProgressGrey = 5,      // Grey ? (In progress)
        LockedGrey = 6           // Dimmed Grey ! (Level/prereq locked)
    }

    [Header("Layout")]
    public float yOffset = 1.92f;
    public float bobAmplitude = 0.08f;
    public float bobSpeed = 3.2f;
    public float fontSize = 54f;
    public int sortingOrder = 55;
    public TMP_FontAsset fontAsset;
    public Material outlineMaterial;

    [Header("Colors")]
    public Color goldColor = new Color(1.00f, 0.86f, 0.24f, 1f);
    public Color blueColor = new Color(0.36f, 0.88f, 1.00f, 1f);
    public Color inProgressGreyColor = new Color(0.76f, 0.80f, 0.86f, 0.92f);

    [HideInInspector] public Transform markerRoot;
    [HideInInspector] public TMP_Text symbolText;

    private NPC_Talk npcTalk;
    private QuestBoard questBoard;
    private NPC npcController;
    private MarkerVisualState currentVisual = MarkerVisualState.Hidden;
    public MarkerVisualState CurrentVisual => currentVisual;

    private float nextRefreshTime;

    private void Awake()
    {
        npcTalk = GetComponent<NPC_Talk>();
        questBoard = GetComponent<QuestBoard>();
        npcController = GetComponent<NPC>();

        if (markerRoot == null || symbolText == null)
            BuildOrRefreshMarker();
    }

    private void OnEnable()
    {
        QuestEvents.OnQuestAccepted += HandleQuestStateChanged;
        QuestEvents.OnQuestCompleted += HandleQuestStateChanged;
        QuestTracker.OnQuestProgressUpdated += HandleQuestStateChanged;
        InventoryManager.OnInventoryChanged += RefreshMarkerState;
        RefreshMarkerState();
    }

    private void OnDisable()
    {
        QuestEvents.OnQuestAccepted -= HandleQuestStateChanged;
        QuestEvents.OnQuestCompleted -= HandleQuestStateChanged;
        QuestTracker.OnQuestProgressUpdated -= HandleQuestStateChanged;
        InventoryManager.OnInventoryChanged -= RefreshMarkerState;
    }

    private void Start()
    {
        RefreshMarkerState();
    }

    private void LateUpdate()
    {
        bool dialogueActiveNow = GameManager.Instance != null &&
                                 GameManager.Instance.DialogueManager != null &&
                                 GameManager.Instance.DialogueManager.isDialogueActive;
        if (dialogueActiveNow)
        {
            if (markerRoot != null && markerRoot.gameObject.activeSelf)
                markerRoot.gameObject.SetActive(false);
            return;
        }
        if (markerRoot != null && !markerRoot.gameObject.activeSelf && currentVisual != MarkerVisualState.Hidden)
        {
            RefreshMarkerState();
        }

        if (Time.unscaledTime >= nextRefreshTime)
        {
            nextRefreshTime = Time.unscaledTime + 0.65f;
            RefreshMarkerState();
        }

        if (markerRoot == null || !markerRoot.gameObject.activeSelf) return;

        float bob = Mathf.Sin(Time.time * bobSpeed) * bobAmplitude;
        markerRoot.localPosition = new Vector3(0f, yOffset + bob, 0f);

        float parentSign = transform.lossyScale.x < 0f ? -1f : 1f;
        Vector3 ls = markerRoot.localScale;
        float absX = Mathf.Abs(ls.x);
        if (absX > 0f && !Mathf.Approximately(ls.x, absX * parentSign))
            markerRoot.localScale = new Vector3(absX * parentSign, ls.y, ls.z);
    }

    private void HandleQuestStateChanged(QuestSO _)
    {
        RefreshMarkerState();
    }

    public void RefreshMarkerState()
    {
        if (markerRoot == null || symbolText == null)
            BuildOrRefreshMarker();

        MarkerVisualState next = EvaluateState();
        currentVisual = next;

        if (markerRoot == null || symbolText == null) return;

        switch (next)
        {
            case MarkerVisualState.ReadyTurnInGold:
                markerRoot.gameObject.SetActive(true);
                symbolText.text = "?";
                symbolText.color = goldColor;
                break;

            case MarkerVisualState.ReadyTurnInBlue:
                markerRoot.gameObject.SetActive(true);
                symbolText.text = "?";
                symbolText.color = blueColor;
                break;

            case MarkerVisualState.AvailableGold:
                markerRoot.gameObject.SetActive(true);
                symbolText.text = "!";
                symbolText.color = goldColor;
                break;

            case MarkerVisualState.AvailableBlue:
                markerRoot.gameObject.SetActive(true);
                symbolText.text = "!";
                symbolText.color = blueColor;
                break;

            case MarkerVisualState.InProgressGrey:
                markerRoot.gameObject.SetActive(true);
                symbolText.text = "?";
                symbolText.color = inProgressGreyColor;
                break;

            case MarkerVisualState.LockedGrey:
                markerRoot.gameObject.SetActive(true);
                symbolText.text = "!";
                symbolText.color = new Color(0.68f, 0.70f, 0.75f, 0.85f);
                break;

            default:
                markerRoot.gameObject.SetActive(false);
                break;
        }
    }

    private MarkerVisualState EvaluateState()
    {
        if (npcController != null && npcController.IsEscorting)
            return MarkerVisualState.Hidden;
        if (GameManager.Instance != null && GameManager.Instance.DialogueManager != null && GameManager.Instance.DialogueManager.isDialogueActive)
            return MarkerVisualState.Hidden;

        QuestManager qm = QuestManager.Instance;
        if (qm == null) return MarkerVisualState.Hidden;

        bool hasAvailableGold = false;
        bool hasAvailableBlue = false;
        bool hasInProgress = false;
        bool hasLocked = false;

        if (questBoard != null)
        {
            QuestSO turnIn = questBoard.QuestToTurnIn;
            if (IsValidQuest(turnIn))
            {
                if (qm.IsQuestAccepted(turnIn) && qm.IsQuestComplete(turnIn))
                    return turnIn.UsesGoldenMarker() ? MarkerVisualState.ReadyTurnInGold : MarkerVisualState.ReadyTurnInBlue;
                if (qm.IsQuestAccepted(turnIn) && !qm.IsQuestHandedIn(turnIn))
                    hasInProgress = true;
            }

            QuestSO offer = questBoard.QuestToOffer;
            if (IsValidQuest(offer) && !qm.IsQuestAccepted(offer) && !qm.IsQuestHandedIn(offer))
            {
                if (offer.UsesGoldenMarker()) hasAvailableGold = true;
                else hasAvailableBlue = true;
            }
        }

        if (npcTalk != null && npcTalk.Conversations != null)
        {
            for (int i = 0; i < npcTalk.Conversations.Count; i++)
            {
                DialogueSO convo = npcTalk.Conversations[i];
                if (convo == null) continue;

                QuestSO req = convo.requiredQuestSO;
                if (IsValidQuest(req))
                {
                    if (qm.IsQuestAccepted(req) && qm.IsQuestComplete(req))
                        return req.UsesGoldenMarker() ? MarkerVisualState.ReadyTurnInGold : MarkerVisualState.ReadyTurnInBlue;

                    if (qm.IsQuestAccepted(req) && !qm.IsQuestHandedIn(req))
                        hasInProgress = true;
                }

                QuestSO offer = convo.questSOToTrigger;
                if (offer == null && convo.dialogueOptions != null)
                {
                    for (int o = 0; o < convo.dialogueOptions.Length; o++)
                    {
                        DialogueOption opt = convo.dialogueOptions[o];
                        if (opt != null && opt.nextDialogue != null && opt.nextDialogue.questSOToTrigger != null)
                        {
                            offer = opt.nextDialogue.questSOToTrigger;
                            break;
                        }
                    }
                }
                if (IsValidQuest(offer) && !qm.IsQuestAccepted(offer) && !qm.IsQuestHandedIn(offer))
                {
                    if (convo.isConditionMet())
                    {
                        if (qm.IsQuestLocked(offer, out _))
                            hasLocked = true;
                        else if (offer.UsesGoldenMarker())
                            hasAvailableGold = true;
                        else
                            hasAvailableBlue = true;
                    }
                }
            }

            // Show ? in quest tier color if an active quest requires talking to this NPC's ActorSO
            List<QuestSO> activeQuests = qm.GetActiveQuests();
            for (int i = 0; i < activeQuests.Count; i++)
            {
                QuestSO aq = activeQuests[i];
                if (aq == null || aq.objectives == null) continue;

                for (int j = 0; j < aq.objectives.Count; j++)
                {
                    OtherObjectives obj = aq.objectives[j];
                    if (obj == null || obj.TargetActor == null) continue;
                    if (qm.GetCurrentAmount(aq, obj) >= obj.requiredAmount) continue;

                    if (NpcSpeaksAsActor(obj.TargetActor))
                        return aq.UsesGoldenMarker() ? MarkerVisualState.ReadyTurnInGold : MarkerVisualState.ReadyTurnInBlue;
                }
            }
        }

        if (hasAvailableGold) return MarkerVisualState.AvailableGold;
        if (hasAvailableBlue) return MarkerVisualState.AvailableBlue;
        if (hasInProgress) return MarkerVisualState.InProgressGrey;
        if (hasLocked) return MarkerVisualState.LockedGrey;
        return MarkerVisualState.Hidden;
    }

    private bool NpcSpeaksAsActor(ActorSO actor)
    {
        if (actor == null || npcTalk == null || npcTalk.Conversations == null) return false;
        for (int i = 0; i < npcTalk.Conversations.Count; i++)
        {
            DialogueSO c = npcTalk.Conversations[i];
            if (c == null || c.dialogueLines == null) continue;
            for (int j = 0; j < c.dialogueLines.Length; j++)
            {
                if (c.dialogueLines[j] != null && c.dialogueLines[j].actor == actor)
                    return true;
            }
        }
        return false;
    }

    private static bool IsValidQuest(QuestSO q)
    {
        return q != null && !string.IsNullOrWhiteSpace(q.questName) && q.questName != "No Quest Available";
    }

    public void BuildOrRefreshMarker()
    {
        Transform existing = transform.Find("QuestMarkerCanvas");
        GameObject canvasObj;
        if (existing != null)
        {
            canvasObj = existing.gameObject;
        }
        else
        {
            canvasObj = new GameObject("QuestMarkerCanvas", typeof(RectTransform), typeof(Canvas));
            canvasObj.transform.SetParent(transform, false);
        }

        markerRoot = canvasObj.transform;
        markerRoot.localPosition = new Vector3(0f, yOffset, 0f);
        markerRoot.localRotation = Quaternion.identity;
        markerRoot.localScale = new Vector3(0.015f, 0.015f, 0.015f);

        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.overrideSorting = true;
        canvas.sortingOrder = sortingOrder;

        SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>();
        if (sr != null)
            canvas.sortingLayerID = sr.sortingLayerID;

        RectTransform cRect = canvasObj.GetComponent<RectTransform>();
        cRect.sizeDelta = new Vector2(80f, 80f);

        Transform txtTf = canvasObj.transform.Find("SymbolText");
        GameObject txtObj;
        if (txtTf != null)
        {
            txtObj = txtTf.gameObject;
        }
        else
        {
            txtObj = new GameObject("SymbolText", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(canvasObj.transform, false);
        }

        RectTransform tRect = txtObj.GetComponent<RectTransform>();
        tRect.anchorMin = Vector2.zero;
        tRect.anchorMax = Vector2.one;
        tRect.offsetMin = Vector2.zero;
        tRect.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = txtObj.GetComponent<TextMeshProUGUI>();
        tmp.text = "!";
        tmp.fontSize = fontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = goldColor;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;

        if (fontAsset == null)
        {
            SceneLoaderConfig cfg = SceneLoaderConfig.Load();
            if (cfg != null) fontAsset = cfg.titleFont;
        }
        if (outlineMaterial == null)
        {
            outlineMaterial = Resources.Load<Material>("Fonts & Materials/StatsBlackOutline");
        }

        if (fontAsset != null) tmp.font = fontAsset;
        if (outlineMaterial != null && fontAsset != null &&
            outlineMaterial.HasProperty("_MainTex") &&
            outlineMaterial.GetTexture("_MainTex") == fontAsset.atlasTexture)
        {
            tmp.fontSharedMaterial = outlineMaterial;
        }

        symbolText = tmp;
        markerRoot.gameObject.SetActive(false);
    }
}