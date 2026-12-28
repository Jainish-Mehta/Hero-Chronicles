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
    public float fadeInDuration = 0.22f;
    public float holdDuration = 2.15f;
    public float fadeOutDuration = 0.45f;

    private struct ToastMsg
    {
        public string header;
        public string body;
    }

    private readonly Queue<ToastMsg> queue = new Queue<ToastMsg>();
    private Coroutine runner;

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
        if (queue.Count >= 4) queue.Dequeue();
        queue.Enqueue(new ToastMsg { header = header, body = body });

        if (runner == null && gameObject.activeInHierarchy)
            runner = StartCoroutine(ProcessQueue());
    }

    private IEnumerator ProcessQueue()
    {
        while (queue.Count > 0)
        {
            ToastMsg msg = queue.Dequeue();
            if (headerText != null) headerText.text = string.IsNullOrEmpty(msg.header) ? "NOTICE" : msg.header.ToUpperInvariant();
            if (bodyText != null) bodyText.text = msg.body ?? "";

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
            t += Time.unscaledDeltaTime;
            toastGroup.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / safe));
            yield return null;
        }
        toastGroup.alpha = to;
    }

    private void HandleQuestAccepted(QuestSO q)
    {
        if (q != null) EnqueueToast("QUEST ACCEPTED", q.questName);
    }

    private void HandleQuestCompleted(QuestSO q)
    {
        if (q != null)
        {
            if (SFXManager.Instance != null) SFXManager.Instance.PlayQuestFanfare();
            EnqueueToast("QUEST COMPLETED", q.questName);
        }
    }

    private void HandleLevelUp(int _)
    {
        if (SFXManager.Instance != null) SFXManager.Instance.PlayLevelUp();
        EnqueueToast("LEVEL UP!", $"Reached Level {ExpManager.CurrentPlayerLevel} (+1 Skill Point)");
    }

    private void HandleAreaFirstDiscovered(LocationSO loc)
    {
        if (loc == null || SaveSystem.IsRestoring) return;
        EnqueueToast("AREA DISCOVERED", loc.displayName);
    }
}