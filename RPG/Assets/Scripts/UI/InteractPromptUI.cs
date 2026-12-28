using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class InteractPromptUI : MonoBehaviour
{
    public enum PromptKind
    {
        Talk = 0,
        QuestBoard = 1,
        Shop = 2,
        Waypoint = 3
    }

    private class TargetEntry
    {
        public Component owner;
        public Transform targetTransform;
        public PromptKind kind;
        public Func<string> labelProvider;
        public Action onInteract;
        public Func<bool> canInteractProvider;
    }

    public static InteractPromptUI Instance { get; private set; }

    [Header("Wired UI References")]
    public CanvasGroup promptGroup;
    public Button promptButton;
    public Image iconImage;
    public TMP_Text keyBadgeText;
    public TMP_Text actionLabelText;

    [Header("Authentic Existing Sprites")]
    public Sprite talkIconSprite;
    public Sprite questBoardIconSprite;
    public Sprite shopIconSprite;
    public Sprite waypointIconSprite;

    private readonly List<TargetEntry> activeTargets = new List<TargetEntry>(8);
    private TargetEntry currentTarget;
    private Transform cachedPlayer;

    public Component CurrentOwner => currentTarget != null ? currentTarget.owner : null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (promptButton != null)
        {
            promptButton.onClick.RemoveAllListeners();
            promptButton.onClick.AddListener(TriggerCurrentInteract);
        }

        SetVisible(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public static void RegisterTarget(
        Component owner,
        PromptKind kind,
        Func<string> labelProvider,
        Action onInteract,
        Func<bool> canInteractProvider = null)
    {
        if (owner == null || Instance == null) return;
        Instance.AddOrUpdateTarget(owner, kind, labelProvider, onInteract, canInteractProvider);
    }

    public static void UnregisterTarget(Component owner)
    {
        if (owner == null || Instance == null) return;
        Instance.RemoveTarget(owner);
    }

    public static bool IsCurrentTarget(Component owner)
    {
        if (Instance == null || owner == null) return true;
        return Instance.CurrentOwner == owner;
    }

    private void AddOrUpdateTarget(
        Component owner,
        PromptKind kind,
        Func<string> labelProvider,
        Action onInteract,
        Func<bool> canInteractProvider)
    {
        for (int i = 0; i < activeTargets.Count; i++)
        {
            if (activeTargets[i].owner == owner)
            {
                activeTargets[i].kind = kind;
                activeTargets[i].labelProvider = labelProvider;
                activeTargets[i].onInteract = onInteract;
                activeTargets[i].canInteractProvider = canInteractProvider;
                return;
            }
        }

        activeTargets.Add(new TargetEntry
        {
            owner = owner,
            targetTransform = owner.transform,
            kind = kind,
            labelProvider = labelProvider,
            onInteract = onInteract,
            canInteractProvider = canInteractProvider
        });
    }

    private void RemoveTarget(Component owner)
    {
        for (int i = activeTargets.Count - 1; i >= 0; i--)
        {
            if (activeTargets[i].owner == owner || activeTargets[i].owner == null)
                activeTargets.RemoveAt(i);
        }
        if (currentTarget != null && (currentTarget.owner == owner || currentTarget.owner == null))
            currentTarget = null;
    }

    private void Update()
    {
        // Fallback [F] handler if an eligible NPC unlocked while player was already in trigger
        if (currentTarget != null &&
            currentTarget.owner is Behaviour beh &&
            !beh.enabled &&
            !PauseManager.IsPaused &&
            Keyboard.current != null &&
            Keyboard.current.fKey.wasPressedThisFrame)
        {
            TriggerCurrentInteract();
        }
    }

    private void LateUpdate()
    {
        for (int i = activeTargets.Count - 1; i >= 0; i--)
        {
            if (activeTargets[i].owner == null || !activeTargets[i].owner.gameObject.activeInHierarchy)
                activeTargets.RemoveAt(i);
        }

        bool dialogueOpen = GameManager.Instance != null &&
                            GameManager.Instance.DialogueManager != null &&
                            GameManager.Instance.DialogueManager.isDialogueActive;

        bool blockedByMenu = PauseManager.IsPaused || dialogueOpen ||
                             (UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen);

        if (blockedByMenu || activeTargets.Count == 0)
        {
            currentTarget = null;
            SetVisible(false);
            return;
        }

        if (cachedPlayer == null)
        {
            GameObject pObj = GameObject.FindGameObjectWithTag("Player");
            if (pObj != null) cachedPlayer = pObj.transform;
        }

        Vector3 refPos = cachedPlayer != null ? cachedPlayer.position : Vector3.zero;
        TargetEntry closest = null;
        float bestDistSq = float.MaxValue;

        for (int i = 0; i < activeTargets.Count; i++)
        {
            TargetEntry e = activeTargets[i];
            if (e.targetTransform == null) continue;
            if (e.canInteractProvider != null && !e.canInteractProvider()) continue;

            float dSq = (e.targetTransform.position - refPos).sqrMagnitude;
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                closest = e;
            }
        }

        currentTarget = closest;
        if (currentTarget == null)
        {
            SetVisible(false);
            return;
        }

        if (keyBadgeText != null) keyBadgeText.text = "F";

        if (actionLabelText != null)
        {
            string lbl = currentTarget.labelProvider != null ? currentTarget.labelProvider() : "INTERACT";
            actionLabelText.text = lbl;
        }

        if (iconImage != null)
        {
            Sprite sp = ResolveIcon(currentTarget.kind);
            iconImage.enabled = sp != null;
            iconImage.sprite = sp;
        }

        SetVisible(true);
    }

    public void TriggerCurrentInteract()
    {
        if (currentTarget == null || currentTarget.onInteract == null) return;
        if (currentTarget.canInteractProvider != null && !currentTarget.canInteractProvider()) return;
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        currentTarget.onInteract.Invoke();
    }

    private Sprite ResolveIcon(PromptKind kind)
    {
        switch (kind)
        {
            case PromptKind.QuestBoard: return questBoardIconSprite != null ? questBoardIconSprite : talkIconSprite;
            case PromptKind.Shop:       return shopIconSprite != null ? shopIconSprite : talkIconSprite;
            case PromptKind.Waypoint:
                if (waypointIconSprite == null)
                {
                    WorldMapController wmc = FindAnyObjectByType<WorldMapController>(FindObjectsInactive.Include);
                    if (wmc != null) waypointIconSprite = wmc.waypointUnlockedSprite;
                }
                return waypointIconSprite != null ? waypointIconSprite : talkIconSprite;
            default:                    return talkIconSprite;
        }
    }

    private void SetVisible(bool visible)
    {
        if (promptGroup == null) return;
        promptGroup.alpha = visible ? 1f : 0f;
        promptGroup.interactable = visible;
        promptGroup.blocksRaycasts = visible;
    }
}