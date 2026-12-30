using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class GameToastUI : MonoBehaviour
{
    public static GameToastUI Instance { get; private set; }

    [Header("Toast UI References")]
    public CanvasGroup toastGroup;
    public TMP_Text headerText;
    public TMP_Text bodyText;

    [Header("Timing")]
    public float fadeInDuration = 0.18f;
    public float holdDuration = 1.60f;
    public float fadeOutDuration = 0.28f;
    public float duplicateSuppressSeconds = 3.0f;

    private struct ToastMsg
    {
        public string header;
        public string body;
    }

    private readonly List<ToastMsg> queue = new List<ToastMsg>(4);
    private Coroutine runner;
    private string lastShownKey = "";
    private float lastShownTime = -99f;
    private float sceneStartTime;
    private float lastParentQuestToastTime = -99f;

    public static bool SuppressNotifications { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        SuppressNotifications = false;
    }

    public static void ClearActiveImmediately()
    {
        if (Instance == null)
            Instance = FindAnyObjectByType<GameToastUI>(FindObjectsInactive.Include);
        if (Instance == null) return;

        Instance.queue.Clear();
        if (Instance.runner != null)
        {
            Instance.StopCoroutine(Instance.runner);
            Instance.runner = null;
        }
        if (Instance.toastGroup != null)
            Instance.toastGroup.alpha = 0f;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        sceneStartTime = Time.unscaledTime;

        if (toastGroup != null)
        {
            toastGroup.alpha = 0f;
            toastGroup.interactable = false;
            toastGroup.blocksRaycasts = false;
        }
    }

    private void OnEnable()
    {
        QuestEvents.OnQuestAccepted += HandleQuestAccepted;
        QuestEvents.OnQuestCompleted += HandleQuestCompleted;
        ExpManager.OnLevelUp += HandleLevelUp;
        LocationHistoryTracker.OnLocationFirstDiscovered += HandleAreaFirstDiscovered;
    }

    private void OnDisable()
    {
        QuestEvents.OnQuestAccepted -= HandleQuestAccepted;
        QuestEvents.OnQuestCompleted -= HandleQuestCompleted;
        ExpManager.OnLevelUp -= HandleLevelUp;
        LocationHistoryTracker.OnLocationFirstDiscovered -= HandleAreaFirstDiscovered;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public static void Show(string header, string body)
    {
        if (Instance == null)
            Instance = FindAnyObjectByType<GameToastUI>(FindObjectsInactive.Include);

        if (Instance == null) return;
        Instance.EnqueueToast(header, body);
    }

    private void EnqueueToast(string header, string body)
    {
        if (SuppressNotifications) return;

        string cleanHeader = string.IsNullOrWhiteSpace(header) ? "NOTICE" : header.Trim().ToUpperInvariant();
        string cleanBody = body ?? "";
        string key = cleanHeader + "|" + cleanBody;

        // 1. Suppress identical rapid repeats (prevents notification spam)
        if (string.Equals(key, lastShownKey, StringComparison.OrdinalIgnoreCase) &&
            Time.unscaledTime - lastShownTime < duplicateSuppressSeconds)
        {
            return;
        }

        // 2. Coalesce same-header entries already waiting in queue (e.g., Lv 1->4 shows 1 toast, not 3)
        for (int i = 0; i < queue.Count; i++)
        {
            if (string.Equals(queue[i].header, cleanHeader, StringComparison.OrdinalIgnoreCase))
            {
                queue[i] = new ToastMsg { header = cleanHeader, body = cleanBody };
                return;
            }
        }

        // 3. Keep queue compact (max 2 pending) so toasts never lag 15 seconds behind gameplay
        while (queue.Count >= 2)
            queue.RemoveAt(0);

        queue.Add(new ToastMsg { header = cleanHeader, body = cleanBody });

        if (runner == null && gameObject.activeInHierarchy)
            runner = StartCoroutine(ProcessQueue());
    }

    private IEnumerator ProcessQueue()
    {
        while (queue.Count > 0)
        {
            ToastMsg msg = queue[0];
            queue.RemoveAt(0);

            lastShownKey = msg.header + "|" + msg.body;
            lastShownTime = Time.unscaledTime;

            if (headerText != null) headerText.text = msg.header;
            if (bodyText != null) bodyText.text = msg.body;

            yield return Fade(0f, 1f, fadeInDuration);
            yield return new WaitForSecondsRealtime(holdDuration);
            yield return Fade(1f, 0f, fadeOutDuration);
        }
        runner = null;
    }

    private IEnumerator Fade(float from, float to, float duration)
    {
        if (toastGroup == null) yield break;
        float t = 0f;
        float safe = Mathf.Max(0.05f, duration);
        while (t < safe)
        {
            t += Time.unscaledTime > 0f ? Time.unscaledDeltaTime : 0.016f;
            toastGroup.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / safe));
            yield return null;
        }
        toastGroup.alpha = to;
    }

    private void HandleQuestAccepted(QuestSO q)
    {
        if (q == null) return;

        // Don't double-toast when a parent quest auto-starts its Chapter 1 sub-quest on the same frame
        if (q.parentQuest != null && Time.unscaledTime - lastParentQuestToastTime < 1.0f)
            return;

        if (q.HasSubQuests)
            lastParentQuestToastTime = Time.unscaledTime;

        // EscortQuestManager already shows a dedicated "ESCORT STARTED" toast
        if (q.isEscortQuest)
            return;

        EnqueueToast("QUEST ACCEPTED", q.questName);
    }

    private void HandleQuestCompleted(QuestSO q)
    {
        if (q == null) return;
        if (SFXManager.Instance != null) SFXManager.Instance.PlayQuestFanfare();

        // Sub-quests already show "CHAPTER SAVED" from QuestManager
        if (q.parentQuest != null)
            return;

        EnqueueToast("QUEST COMPLETED", q.questName);
    }

    private void HandleLevelUp(int spGain)
    {
        if (SFXManager.Instance != null) SFXManager.Instance.PlayLevelUp();
        EnqueueToast("LEVEL UP!", $"Reached Level {ExpManager.CurrentPlayerLevel} (+{(spGain > 0 ? spGain : 1)} SP)");
    }

    private void HandleAreaFirstDiscovered(LocationSO loc)
    {
        if (loc == null || SaveSystem.IsRestoring) return;

        // Skip initial spawn-frame discovery popup on Hearthvale Crossing
        if (Time.unscaledTime - sceneStartTime < 1.5f)
            return;

        EnqueueToast("AREA DISCOVERED", loc.displayName);
    }
}
