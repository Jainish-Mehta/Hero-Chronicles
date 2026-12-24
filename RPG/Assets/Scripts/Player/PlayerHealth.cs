using System.Collections;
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
    public Animator hpAnim;

    [Header("Settings")]
    public Transform respawnPoint;
    public int removeCanvasDelay = 3;
    public int maxHealth = 20;

    public NetworkVariable<int> netHealth = new NetworkVariable<int>(
        20,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private int offlineHealth;
    private bool isDead;

    private Rigidbody2D rb;
    private Collider2D col;
    private SpriteRenderer sr;
    private Player_Movement moveScript;
    private Player_Combat combatScript;

    private bool IsOffline => NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening;
    private bool HasLocalControl => IsOffline || IsOwner;

    public int CurrentHealth => IsOffline ? offlineHealth : netHealth.Value;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        sr = GetComponent<SpriteRenderer>();
        if (sr == null) sr = GetComponentInChildren<SpriteRenderer>();
        moveScript = GetComponent<Player_Movement>();
        combatScript = GetComponent<Player_Combat>();
    }

    private void Start()
    {
        if (IsOffline)
        {
            if (StatsManager.instance != null && StatsManager.instance.maxHealth > 0)
                maxHealth = StatsManager.instance.maxHealth;

            offlineHealth = maxHealth;
            isDead = false;
            BindLocalReferences();
            SyncStatsManager(offlineHealth);
            UpdateUI(offlineHealth);
        }
    }

    public override void OnNetworkSpawn()
    {
        netHealth.OnValueChanged += OnHealthChanged;

        if (IsOwner)
        {
            BindLocalReferences();
            UpdateUI(netHealth.Value);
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

    private void BindLocalReferences()
    {
        if (respawnCanvas == null)
        {
            GameObject canvasObj = GameObject.Find("PlayerRespawnCanvas") ?? GameObject.Find("PlayerRespanCanvas");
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
                GameObject textObj = GameObject.Find("HP_Text");
                if (textObj != null) healthText = textObj.GetComponent<TMP_Text>();
            }
        }

        if (hpAnim == null && healthText != null)
        {
            hpAnim = healthText.GetComponent<Animator>();
        }

        if (respawnPoint == null)
        {
            GameObject spawnObj = GameObject.Find("PlayerRespawnPoint") ?? GameObject.Find("Player Respawn Point");
            if (spawnObj != null) respawnPoint = spawnObj.transform;
        }

        if (fadeController == null)
        {
            fadeController = FindAnyObjectByType<FadeInOut>();
        }

        GameObject btnObj = GameObject.Find("RespawnButton") ?? GameObject.Find("Respawn");
        if (btnObj != null && btnObj.TryGetComponent<Button>(out Button btn))
        {
            btn.onClick.RemoveListener(RespawnPlayer);
            btn.onClick.AddListener(RespawnPlayer);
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
        {
            StatsManager.instance.maxHealth = maxHealth;
            StatsManager.instance.currentHealth = currentHp;
        }
    }

    private void OnHealthChanged(int previousValue, int newValue)
    {
        if (IsOwner)
        {
            UpdateUI(newValue);
            SyncStatsManager(newValue);
        }

        if (newValue <= 0) HandleDeath();
        else ToggleVisuals(true);
    }

    private void UpdateUI(int currentHealth)
    {
        if (healthText != null) healthText.text = "HP: " + currentHealth + "/" + maxHealth;
        if (hpAnim != null) hpAnim.Play("HP UI");
    }

    public void ChangeHealth(int amount)
    {
        if (IsOffline)
        {
            if (isDead && amount < 0) return;

            SyncFromStatsManager();
            offlineHealth = Mathf.Clamp(offlineHealth + amount, 0, maxHealth);
            SyncStatsManager(offlineHealth);
            UpdateUI(offlineHealth);

            if (offlineHealth <= 0) HandleDeath();
            else ToggleVisuals(true);
            return;
        }

        if (IsServer)
        {
            ModifyHealth(amount);
        }
        else
        {
            RequestHealthChangeRpc(amount);
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestHealthChangeRpc(int amount)
    {
        ModifyHealth(amount);
    }

    private void ModifyHealth(int amount)
    {
        int newHealth = netHealth.Value + amount;
        netHealth.Value = Mathf.Clamp(newHealth, 0, maxHealth);
    }

    private void HandleDeath()
    {
        isDead = true;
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
        if (!HasLocalControl) return;

        if (IsOffline)
        {
            StartCoroutine(OfflineRespawnRoutine());
            return;
        }

        StartCoroutine(RespawnRoutine());
        RequestRespawnRpc();
    }

    private IEnumerator OfflineRespawnRoutine()
    {
        if (fadeController != null) yield return StartCoroutine(fadeController.FadeIn());

        if (respawnPoint != null) transform.position = respawnPoint.position;

        if (StatsManager.instance != null && StatsManager.instance.maxHealth > 0)
            maxHealth = StatsManager.instance.maxHealth;

        isDead = false;
        offlineHealth = maxHealth;
        SyncStatsManager(offlineHealth);
        ToggleVisuals(true);
        UpdateUI(offlineHealth);

        if (respawnCanvas != null)
        {
            respawnCanvas.alpha = 0;
            respawnCanvas.blocksRaycasts = false;
            respawnCanvas.interactable = false;
        }

        if (fadeController != null) yield return StartCoroutine(fadeController.FadeOut());
    }

    [Rpc(SendTo.Server)]
    private void RequestRespawnRpc()
    {
        netHealth.Value = maxHealth;
        if (respawnPoint != null) transform.position = respawnPoint.position;
    }

    private IEnumerator RespawnRoutine()
    {
        if (fadeController != null) yield return StartCoroutine(fadeController.FadeIn());

        if (respawnCanvas != null)
        {
            respawnCanvas.alpha = 0;
            respawnCanvas.blocksRaycasts = false;
            respawnCanvas.interactable = false;
        }

        if (fadeController != null) yield return StartCoroutine(fadeController.FadeOut());
    }
}
