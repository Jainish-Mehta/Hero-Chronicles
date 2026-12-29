using System.Collections;
using System.Reflection;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class PlayerHealth : NetworkBehaviour
{
    [Header("UI References")]
    [SerializeField] private CanvasGroup respawnCanvas;
    public FadeInOut fadeController;
    public TMP_Text healthText;
    public Slider healthSlider;
    public Animator hpAnim;

    [Header("Settings")]
    public Transform respawnPoint;
    public int removeCanvasDelay = 3;
    public float respawnWhiteHoldDuration = 2.5f;
    public bool showPassiveRegenPopups = false;
    public int maxHealth = 20;

    public NetworkVariable<int> netHealth = new NetworkVariable<int>(
        20,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private int offlineHealth;
    private bool isDead;
    private bool isRespawning;
    private bool respawnUiPolished;
    private float regenAccumulator;

    private Rigidbody2D rb;
    private Collider2D col;
    private SpriteRenderer sr;
    private Player_Movement moveScript;
    private Player_Combat combatScript;

    private bool IsOffline => NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening;
    private bool HasLocalControl => IsOffline || IsOwner;

    public int CurrentHealth => IsOffline ? offlineHealth : netHealth.Value;
    public bool IsDead => isDead;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        sr = GetComponent<SpriteRenderer>();
        if (sr == null) sr = GetComponentInChildren<SpriteRenderer>();
        moveScript = GetComponent<Player_Movement>();
        combatScript = GetComponent<Player_Combat>();
    }

    private void OnEnable()
    {
        StatsManager.OnMaxHealthChanged += HandleMaxHealthChanged;
        StatsManager.OnHealthChanged += HandleStatsHealthChanged;
    }

    private void OnDisable()
    {
        StatsManager.OnMaxHealthChanged -= HandleMaxHealthChanged;
        StatsManager.OnHealthChanged -= HandleStatsHealthChanged;
    }

    private void Start()
    {
        if (IsOffline)
        {
            if (StatsManager.instance != null && StatsManager.instance.maxHealth > 0)
                maxHealth = StatsManager.instance.maxHealth;

            offlineHealth = maxHealth;
            isDead = false;
            isRespawning = false;
            regenAccumulator = 0f;
            BindLocalReferences();
            SyncStatsManager(offlineHealth);
            UpdateUI(offlineHealth, playAnim: false);
        }
    }

    private void Update()
    {
        if (!HasLocalControl || isDead || Time.deltaTime <= 0f) return;
        if (StatsManager.instance == null) return;

        float regenRate = StatsManager.instance.hpRegen;
        int current = CurrentHealth;

        if (regenRate <= 0f || current <= 0 || current >= maxHealth)
        {
            regenAccumulator = 0f;
            return;
        }

        regenAccumulator += regenRate * Time.deltaTime;
        if (regenAccumulator >= 1f)
        {
            int healAmount = Mathf.FloorToInt(regenAccumulator);
            regenAccumulator -= healAmount;
            ChangeHealth(healAmount, showPassiveRegenPopups);
        }
    }

    // Called by SaveSystem behind the opaque loader without triggering damage/heal popups
    public void ApplySavedHealth(int savedHp, bool wasSavedDead)
    {
        if (!IsOffline) return;
        BindLocalReferences();

        if (StatsManager.instance != null && StatsManager.instance.maxHealth > 0)
            maxHealth = StatsManager.instance.maxHealth;

        isDead = false;
        isRespawning = false;
        regenAccumulator = 0f;

        if (respawnCanvas != null)
        {
            respawnCanvas.alpha = 0f;
            respawnCanvas.blocksRaycasts = false;
            respawnCanvas.interactable = false;
        }

        if (wasSavedDead || savedHp <= 0)
        {
            offlineHealth = maxHealth;
            if (respawnPoint != null)
                MoveAndSnapCamera(respawnPoint.position);
        }
        else
        {
            offlineHealth = Mathf.Clamp(savedHp, 1, maxHealth);
        }

        SyncStatsManager(offlineHealth);
        ToggleVisuals(true);
        UpdateUI(offlineHealth, playAnim: false);
        if (StatsManager.instance != null)
            StatsManager.instance.RefreshHealthUI();
    }

    public void WarpToSavedPosition(Vector3 targetPos)
    {
        MoveAndSnapCamera(targetPos);
    }

    public override void OnNetworkSpawn()
    {
        netHealth.OnValueChanged += OnHealthChanged;

        if (IsOwner)
        {
            BindLocalReferences();
            UpdateUI(netHealth.Value, playAnim: false);
        }

        if (IsServer)
        {
            netHealth.Value = maxHealth;
        }
    }

    public override void OnNetworkDespawn()
    {
        netHealth.OnValueChanged -= OnHealthChanged;
    }

    private void HandleMaxHealthChanged(int newMaxHealth)
    {
        if (!HasLocalControl) return;

        maxHealth = Mathf.Max(1, newMaxHealth);
        if (IsOffline)
        {
            if (StatsManager.instance != null)
                offlineHealth = Mathf.Clamp(StatsManager.instance.currentHealth, 0, maxHealth);
            else
                offlineHealth = Mathf.Clamp(offlineHealth, 0, maxHealth);

            UpdateUI(offlineHealth, playAnim: false);
        }
    }

    private void HandleStatsHealthChanged(int newCurrentHealth)
    {
        if (!HasLocalControl || !IsOffline) return;

        if (StatsManager.instance != null && StatsManager.instance.maxHealth > 0)
            maxHealth = StatsManager.instance.maxHealth;

        int clamped = Mathf.Clamp(newCurrentHealth, 0, maxHealth);
        int delta = clamped - offlineHealth;
        offlineHealth = clamped;
        if (delta > 0 && !isDead)
            FloatingDamageManager.SpawnHeal(GetPopupAnchor(), delta);
        UpdateUI(offlineHealth, playAnim: false);
    }

    private void BindLocalReferences()
    {
        if (respawnCanvas == null)
        {
            GameObject canvasObj = GameObject.Find("PlayerRespawnCanvas");
            if (canvasObj == null) canvasObj = GameObject.Find("PlayerRespanCanvas");
            if (canvasObj != null) respawnCanvas = canvasObj.GetComponent<CanvasGroup>();
        }

        if (healthText == null)
        {
            if (StatsManager.instance != null && StatsManager.instance.healthText != null)
            {
                healthText = StatsManager.instance.healthText;
            }
            else
            {
                GameObject textObj = GameObject.Find("HealthText");
                if (textObj == null) textObj = GameObject.Find("HP_Text");
                if (textObj != null) healthText = textObj.GetComponent<TMP_Text>();
            }
        }

        if (healthSlider == null)
        {
            if (StatsManager.instance != null && StatsManager.instance.healthSlider != null)
            {
                healthSlider = StatsManager.instance.healthSlider;
            }
            else
            {
                GameObject sliderObj = GameObject.Find("PlayerHpSlider");
                if (sliderObj != null) healthSlider = sliderObj.GetComponent<Slider>();
            }
        }

        if (hpAnim == null && healthText != null)
            hpAnim = healthText.GetComponent<Animator>();

        if (respawnPoint == null)
        {
            GameObject spawnObj = GameObject.Find("PlayerRespawnPoint");
            if (spawnObj == null) spawnObj = GameObject.Find("Player Respawn Point");
            if (spawnObj != null) respawnPoint = spawnObj.transform;
        }

        if (fadeController == null)
            fadeController = FindAnyObjectByType<FadeInOut>(FindObjectsInactive.Include);

        GameObject btnObj = GameObject.Find("RespawnButton");
        if (btnObj == null) btnObj = GameObject.Find("Respawn");
        if (btnObj != null && btnObj.TryGetComponent<Button>(out Button btn))
        {
            btn.onClick.RemoveListener(RespawnPlayer);
            btn.onClick.AddListener(RespawnPlayer);
        }

        PolishRespawnScreenIfNeeded();
    }

    private void PolishRespawnScreenIfNeeded()
    {
        if (respawnUiPolished || respawnCanvas == null) return;
        respawnUiPolished = true;

        // Fullscreen dark crimson-slate vignette backdrop
        Image[] imgs = respawnCanvas.GetComponentsInChildren<Image>(true);
        for (int i = 0; i < imgs.Length; i++)
        {
            Image img = imgs[i];
            if (img == null) continue;
            if (img.GetComponent<Button>() != null) continue;

            RectTransform rt = img.rectTransform;
            bool isLargePanel = rt.rect.width > 500f || rt.rect.height > 300f || img.gameObject == respawnCanvas.gameObject;
            if (isLargePanel)
            {
                img.sprite = null;
                img.color = img.transform == respawnCanvas.transform
                    ? new Color(0.05f, 0.03f, 0.06f, 0.88f)
                    : new Color(0.11f, 0.13f, 0.18f, 0.96f);

                if (img.transform != respawnCanvas.transform)
                {
                    rt.anchorMin = new Vector2(0.5f, 0.5f);
                    rt.anchorMax = new Vector2(0.5f, 0.5f);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.anchoredPosition = Vector2.zero;
                    rt.sizeDelta = new Vector2(820f, 440f);
                    Outline o = img.GetComponent<Outline>();
                    if (o == null) o = img.gameObject.AddComponent<Outline>();
                    o.effectColor = new Color(0.86f, 0.62f, 0.24f, 0.95f);
                    o.effectDistance = new Vector2(4f, -4f);
                }
            }
        }

        TMP_Text[] texts = respawnCanvas.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text t = texts[i];
            if (t == null) continue;
            string upper = (t.text ?? "").Trim().ToUpperInvariant();
            if (upper == "DEAD" || upper.Contains("DIED"))
            {
                t.text = "YOU HAVE FALLEN";
                t.color = new Color(1.00f, 0.36f, 0.34f, 1f);
                t.fontSize = 64f;
                t.alignment = TextAlignmentOptions.Center;
            }
            else if (upper == "BACK")
            {
                t.text = "TITLE SCREEN";
                t.color = new Color(0.96f, 0.94f, 0.88f, 1f);
                t.enableAutoSizing = true;
                t.fontSizeMin = 18f;
                t.fontSizeMax = 30f;
            }
            else if (upper == "RESPAWN")
            {
                t.text = "RESPAWN";
                t.color = new Color(1.00f, 0.96f, 0.82f, 1f);
                t.enableAutoSizing = true;
                t.fontSizeMin = 18f;
                t.fontSizeMax = 32f;
            }
        }

        Button[] btns = respawnCanvas.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < btns.Length; i++)
        {
            if (btns[i] == null) continue;
            Image bImg = btns[i].targetGraphic as Image;
            TMP_Text bLbl = btns[i].GetComponentInChildren<TMP_Text>(true);
            string lbl = bLbl != null ? (bLbl.text ?? "").ToUpperInvariant() : "";
            if (bImg != null)
            {
                bImg.color = lbl.Contains("RESPAWN")
                    ? new Color(0.68f, 0.96f, 0.72f, 1f)
                    : new Color(0.82f, 0.84f, 0.90f, 1f);
            }
        }
    }

    private void SyncFromStatsManager()
    {
        if (StatsManager.instance != null && StatsManager.instance.maxHealth > 0)
        {
            maxHealth = StatsManager.instance.maxHealth;
            offlineHealth = Mathf.Clamp(StatsManager.instance.currentHealth, 0, maxHealth);
        }
    }

    private void SyncStatsManager(int currentHp)
    {
        if (StatsManager.instance != null)
            StatsManager.instance.currentHealth = Mathf.Clamp(currentHp, 0, StatsManager.instance.maxHealth);
    }

    private void OnHealthChanged(int previousValue, int newValue)
    {
        if (IsOwner)
        {
            UpdateUI(newValue, playAnim: true);
            SyncStatsManager(newValue);
        }

        if (newValue <= 0) HandleDeath();
        else ToggleVisuals(true);
    }

    private void UpdateUI(int currentHealth, bool playAnim = true)
    {
        if (healthSlider != null)
        {
            healthSlider.minValue = 0f;
            healthSlider.maxValue = Mathf.Max(1, maxHealth);
            healthSlider.value = Mathf.Clamp(currentHealth, 0, maxHealth);
        }

        if (healthText != null)
        {
            healthText.text = healthSlider != null
                ? $"{currentHealth} / {maxHealth}"
                : $"HP: {currentHealth}/{maxHealth}";
        }

        if (playAnim && hpAnim != null) hpAnim.Play("HP UI");
    }

    private Vector3 GetPopupAnchor()
    {
        if (sr != null)
            return new Vector3(sr.bounds.center.x, sr.bounds.max.y + 0.14f, 0f);
        return transform.position + new Vector3(0f, 0.75f, 0f);
    }

    public void ChangeHealth(int amount) => ChangeHealth(amount, true);

    public void ChangeHealth(int amount, bool showPopup)
    {
        if (amount == 0) return;

        if (IsOffline)
        {
            if (isDead && amount < 0) return;

            SyncFromStatsManager();

            int finalAmount = amount;
            if (amount < 0 && StatsManager.instance != null)
                finalAmount = -StatsManager.instance.ApplyDefence(-amount);

            int prevHp = offlineHealth;
            offlineHealth = Mathf.Clamp(offlineHealth + finalAmount, 0, maxHealth);
            SyncStatsManager(offlineHealth);
            UpdateUI(offlineHealth, playAnim: true);

            if (showPopup)
            {
                if (finalAmount < 0)
                    FloatingDamageManager.SpawnPlayerDamage(GetPopupAnchor(), -finalAmount);
                else if (offlineHealth > prevHp)
                    FloatingDamageManager.SpawnHeal(GetPopupAnchor(), offlineHealth - prevHp);
            }

            if (offlineHealth <= 0) HandleDeath();
            else ToggleVisuals(true);
            return;
        }

        if (IsServer) ModifyHealth(amount);
        else RequestHealthChangeRpc(amount);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestHealthChangeRpc(int amount) => ModifyHealth(amount);

    private void ModifyHealth(int amount)
    {
        int finalAmount = amount;
        if (amount < 0 && StatsManager.instance != null)
            finalAmount = -StatsManager.instance.ApplyDefence(-amount);

        int newHealth = netHealth.Value + finalAmount;
        netHealth.Value = Mathf.Clamp(newHealth, 0, maxHealth);
    }

    private void HandleDeath()
    {
        if (isDead) return;
        isDead = true;
        regenAccumulator = 0f;
        ToggleVisuals(false);

        if (HasLocalControl && respawnCanvas != null)
        {
            respawnCanvas.alpha = 1;
            respawnCanvas.blocksRaycasts = true;
            respawnCanvas.interactable = true;
        }
    }

    private void ToggleVisuals(bool state)
    {
        if (sr != null) sr.enabled = state;
        if (col != null) col.enabled = state;
        if (moveScript != null) moveScript.enabled = state;
        if (combatScript != null) combatScript.enabled = state;

        if (rb != null && !state)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }
    }

    public void RespawnPlayer()
    {
        if (!HasLocalControl || isRespawning) return;

        if (fadeController == null)
            fadeController = FindAnyObjectByType<FadeInOut>(FindObjectsInactive.Include);

        if (respawnCanvas != null)
        {
            respawnCanvas.interactable = false;
            respawnCanvas.blocksRaycasts = false;
        }

        if (IsOffline)
        {
            StartCoroutine(OfflineRespawnRoutine());
            return;
        }

        StartCoroutine(RespawnRoutine());
    }

    private IEnumerator OfflineRespawnRoutine()
    {
        isRespawning = true;

        void PerformHiddenRespawn()
        {
            if (respawnCanvas != null)
            {
                respawnCanvas.alpha = 0f;
                respawnCanvas.blocksRaycasts = false;
                respawnCanvas.interactable = false;
            }

            if (respawnPoint != null)
            {
                MoveAndSnapCamera(respawnPoint.position);
                NewElevationEntry.RestorePlayerElevation(gameObject, isElevated: false, sortingOrder: 9);
            }

            if (StatsManager.instance != null && StatsManager.instance.maxHealth > 0)
                maxHealth = StatsManager.instance.maxHealth;

            isDead = false;
            regenAccumulator = 0f;
            offlineHealth = maxHealth;
            SyncStatsManager(offlineHealth);
            ToggleVisuals(true);
            UpdateUI(offlineHealth, playAnim: false);
        }

        if (fadeController != null)
            yield return StartCoroutine(fadeController.FadeRespawnSequence(PerformHiddenRespawn, respawnWhiteHoldDuration));
        else
            PerformHiddenRespawn();

        isRespawning = false;
    }

    [Rpc(SendTo.Server)]
    private void RequestRespawnRpc()
    {
        netHealth.Value = maxHealth;
        if (respawnPoint != null) transform.position = respawnPoint.position;
    }

    private IEnumerator RespawnRoutine()
    {
        isRespawning = true;

        void PerformHiddenNetworkRespawn()
        {
            if (respawnCanvas != null)
            {
                respawnCanvas.alpha = 0f;
                respawnCanvas.blocksRaycasts = false;
                respawnCanvas.interactable = false;
            }

            RequestRespawnRpc();
            if (respawnPoint != null)
                MoveAndSnapCamera(respawnPoint.position);
        }

        if (fadeController != null)
            yield return StartCoroutine(fadeController.FadeRespawnSequence(PerformHiddenNetworkRespawn, respawnWhiteHoldDuration));
        else
            PerformHiddenNetworkRespawn();

        isRespawning = false;
    }

    private void MoveAndSnapCamera(Vector3 newPos)
    {
        Vector3 oldPos = transform.position;
        Vector3 delta = newPos - oldPos;

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            rb.position = newPos;
        }
        transform.position = newPos;

        bool notifiedCinemachine = false;
        MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude);
        for (int i = 0; i < behaviours.Length; i++)
        {
            MonoBehaviour mb = behaviours[i];
            if (mb == null) continue;
            MethodInfo warpMethod = mb.GetType().GetMethod(
                "OnTargetObjectWarped",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                new[] { typeof(Transform), typeof(Vector3) },
                null);

            if (warpMethod != null)
            {
                warpMethod.Invoke(mb, new object[] { transform, delta });
                notifiedCinemachine = true;
            }
        }

        if (!notifiedCinemachine && Camera.main != null)
        {
            Vector3 camPos = Camera.main.transform.position;
            Camera.main.transform.position = new Vector3(newPos.x, newPos.y, camPos.z);
        }
    }
}