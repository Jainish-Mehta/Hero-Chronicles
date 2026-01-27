using UnityEngine;
using TMPro;
using System.Collections;
using Unity.Netcode;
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

    public NetworkVariable<int> netHealth = new NetworkVariable<int>(20, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private Rigidbody2D rb;
    private Collider2D col;
    private SpriteRenderer sr;

    // Cache the movement script so we can disable it
    private Player_Movement moveScript;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        sr = GetComponent<SpriteRenderer>();
        moveScript = GetComponent<Player_Movement>(); // Get reference
    }

    public override void OnNetworkSpawn()
    {
        netHealth.OnValueChanged += OnHealthChanged;

        if (IsOwner)
        {
            // 1. Find the Canvas (Make sure name matches Hierarchy)
            GameObject canvasObj = GameObject.Find("PlayerRespawnCanvas"); // OR "RespawnCanvas"
            if (canvasObj != null) respawnCanvas = canvasObj.GetComponent<CanvasGroup>();

            // 2. Find the Text
            GameObject textObj = GameObject.Find("HP_Text");
            if (textObj != null)
            {
                healthText = textObj.GetComponent<TMP_Text>();
                hpAnim = textObj.GetComponent<Animator>();
            }

            // 3. Find the Respawn Point
            GameObject spawnObj = GameObject.Find("PlayerRespawnPoint"); // OR "RespawnPoint"
            if (spawnObj != null) respawnPoint = spawnObj.transform;

            fadeController = FindFirstObjectByType<FadeInOut>();

            // --- THE FIX: AUTO-LINK BUTTON ---
            GameObject btnObj = GameObject.Find("RespawnButton");
            if (btnObj != null)
            {
                Button btn = btnObj.GetComponent<Button>();
                // Remove old clicks to be safe
                btn.onClick.RemoveAllListeners();
                // Add the click event via code
                btn.onClick.AddListener(RespawnPlayer);
            }
            // ---------------------------------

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

    private void OnHealthChanged(int previousValue, int newValue)
    {
        if (IsOwner)
        {
            UpdateUI(newValue);
            if (StatsManager.instance != null) StatsManager.instance.currentHealth = newValue;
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
        ToggleVisuals(false); // Disable movement here
        if (IsOwner && respawnCanvas != null)
        {
            respawnCanvas.alpha = 1;
            respawnCanvas.blocksRaycasts = true;
            respawnCanvas.interactable = true;
        }
    }

    // --- THE FIX IS HERE ---
    private void ToggleVisuals(bool state)
    {
        // 1. Hide/Show Visuals
        if (sr != null) sr.enabled = state;
        if (col != null) col.enabled = state;

        // 2. Disable/Enable the Movement Script
        // If state is FALSE (Dead), script is disabled.
        // If state is TRUE (Alive), script is enabled.
        if (moveScript != null) moveScript.enabled = state;

        // 3. Stop momentum if dying
        if (rb != null && !state)
        {
            rb.linearVelocity = Vector2.zero; // Use 'velocity' for older Unity
            rb.angularVelocity = 0f;
        }
    }

    public void RespawnPlayer()
    {
        if (IsOwner)
        {
            StartCoroutine(RespawnRoutine());
            RequestRespawnRpc();
        }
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