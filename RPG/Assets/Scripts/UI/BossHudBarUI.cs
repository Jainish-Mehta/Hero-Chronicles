using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BossHudBarUI : MonoBehaviour
{
    public static BossHudBarUI Instance { get; private set; }
    private static readonly List<EnemyTierController> activeBosses = new List<EnemyTierController>();

    [Header("UI References (Auto-Wired)")]
    public CanvasGroup canvasGroup;
    public Image portraitImage;
    public Image fillImage;
    public Image trailFillImage;
    public TMP_Text bossTitleText;
    public TMP_Text bossHpValueText;

    [Header("Fill Bounds (Handles Slice Transparent Margins)")]
    [Range(0f, 0.45f)] public float fillMinX = 0.06f;
    [Range(0.55f, 1f)] public float fillMaxX = 0.94f;

    [Header("Settings")]
    public float fadeSpeed = 7f;
    public float trailCatchupSpeed = 1.6f;
    public float disengagePadding = 3.5f;

    private Transform playerTransform;
    private EnemyTierController currentBoss;
    private float targetFill = 1f;
    private float displayedTrail = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        activeBosses.Clear();
    }

    public static void RegisterBoss(EnemyTierController boss)
    {
        if (boss != null && !activeBosses.Contains(boss))
            activeBosses.Add(boss);
    }

    public static void UnregisterBoss(EnemyTierController boss)
    {
        activeBosses.Remove(boss);
        if (Instance != null && Instance.currentBoss == boss)
            Instance.BindBoss(null);
    }

    private void Awake()
    {
        Instance = this;
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }
    }

    private void OnDestroy()
    {
        BindBoss(null);
        if (Instance == this) Instance = null;
    }

    private void LateUpdate()
    {
        if (playerTransform == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) playerTransform = p.transform;
        }

        UpdateTrackedBoss();

        bool modalBlocking = UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen;
        bool shouldShow = !modalBlocking && currentBoss != null && currentBoss.Health != null && !currentBoss.Health.IsDead;

        if (canvasGroup != null)
        {
            float targetAlpha = shouldShow ? 1f : 0f;
            canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, targetAlpha, Time.unscaledDeltaTime * fadeSpeed);
        }

        if (shouldShow && trailFillImage != null)
        {
            displayedTrail = Mathf.MoveTowards(displayedTrail, targetFill, Time.deltaTime * trailCatchupSpeed);
            trailFillImage.fillAmount = displayedTrail;
        }
    }

    private void UpdateTrackedBoss()
    {
        if (playerTransform == null) return;

        for (int i = activeBosses.Count - 1; i >= 0; i--)
        {
            if (activeBosses[i] == null || activeBosses[i].Health == null || activeBosses[i].Health.IsDead)
                activeBosses.RemoveAt(i);
        }

        if (currentBoss != null)
        {
            bool alive = currentBoss.Health != null && !currentBoss.Health.IsDead;
            float maxDist = currentBoss.bossBarActivationRange + disengagePadding;
            float dist = alive ? Vector2.Distance(playerTransform.position, currentBoss.transform.position) : float.MaxValue;
            bool sameElev = alive && Enemy_Movement.IsSameElevation(playerTransform, currentBoss.transform);

            if (!alive || dist > maxDist || !sameElev)
                BindBoss(null);
        }

        EnemyTierController best = currentBoss;
        float bestDist = float.MaxValue;
        foreach (EnemyTierController b in activeBosses)
        {
            if (b == null || b.Health == null || b.Health.IsDead) continue;
            if (!Enemy_Movement.IsSameElevation(playerTransform, b.transform)) continue;

            float d = Vector2.Distance(playerTransform.position, b.transform.position);
            bool damaged = b.Health.currentHealth < b.Health.maxHealth;
            if ((d <= b.bossBarActivationRange || (damaged && d <= b.bossBarActivationRange + disengagePadding)) && d < bestDist)
            {
                bestDist = d;
                best = b;
            }
        }

        if (best != currentBoss)
            BindBoss(best);
    }

    private void BindBoss(EnemyTierController boss)
    {
        if (currentBoss != null && currentBoss.Health != null)
        {
            currentBoss.Health.OnHealthChanged -= HandleBossHealthChanged;
            currentBoss.Health.OnDied -= HandleBossDied;
        }

        currentBoss = boss;

        if (currentBoss != null && currentBoss.Health != null)
        {
            currentBoss.Health.OnHealthChanged += HandleBossHealthChanged;
            currentBoss.Health.OnDied += HandleBossDied;

            if (portraitImage != null && currentBoss.bossPortraitSprite != null)
                portraitImage.sprite = currentBoss.bossPortraitSprite;

            if (bossTitleText != null)
                bossTitleText.text = $"{currentBoss.displayName.ToUpper()}  -  LV. {currentBoss.scaledLevel}";

            SyncHpImmediate(currentBoss.Health);
            displayedTrail = targetFill;
            if (trailFillImage != null) trailFillImage.fillAmount = displayedTrail;
        }
    }

    private void HandleBossHealthChanged(EnemyHealth eh)
    {
        SyncHpImmediate(eh);
    }

    private void HandleBossDied(EnemyHealth eh)
    {
        SyncHpImmediate(eh);
        BindBoss(null);
    }

    private void SyncHpImmediate(EnemyHealth eh)
    {
        if (eh == null) return;
        int maxHp = Mathf.Max(1, eh.maxHealth);
        int curHp = Mathf.Clamp(eh.currentHealth, 0, maxHp);
        float ratio = (float)curHp / maxHp;
        targetFill = curHp <= 0 ? 0f : Mathf.Lerp(fillMinX, fillMaxX, ratio);

        if (fillImage != null)
            fillImage.fillAmount = targetFill;

        if (bossHpValueText != null)
            bossHpValueText.text = $"{curHp} / {maxHp}";
    }
}