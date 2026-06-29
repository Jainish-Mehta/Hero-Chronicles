using UnityEngine;
using TMPro;
using Unity.Netcode;
using System.Collections;
using Unity.Collections;

public class LobbyUIManager : NetworkBehaviour
{
    public static LobbyUIManager Instance;

    [Header("Main Containers")]
    public GameObject wholeLobbyMenu; // Parent of all buttons, BG, and panels
    public GameObject roomHUDPanel;   // The In-Game HUD

    [Header("UI Elements")]
    public TMP_Text roomNameLabel;

    [Header("Host Only UI")]
    [Tooltip("Drag buttons like 'Start Game' here so Clients can't see them.")]
    public GameObject[] hostOnlyElements;

    [Header("References")]
    public ModeSelector modeSelector;

    private bool _isGameActive = false;

    // Distributive Variable: Everyone reads, only Host writes.
    private NetworkVariable<FixedString64Bytes> networkDisplayInfo = new NetworkVariable<FixedString64Bytes>(
        "",
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private void Awake()
    {
        if (Instance == null) Instance = this;
    }

    void Start()
    {
        // Initial local reset before any networking starts
        ResetToMenu();
        StartCoroutine(WatchNetworkState());
    }

    public override void OnNetworkSpawn()
    {
        Debug.Log($"[LobbySync] {gameObject.name} Spawned. IsServer: {IsServer}, IsOwner: {IsOwner}");

        // --- DISABLE HOST-ONLY UI FOR CLIENTS ---
        if (!IsServer)
        {
            foreach (GameObject element in hostOnlyElements)
            {
                if (element != null) element.SetActive(false);
            }
        }

        // --- SUBSCRIBE TO DISTRIBUTIVE UPDATES ---
        networkDisplayInfo.OnValueChanged += OnInfoChanged;

        // Force an immediate update if the Host already set the code
        if (!string.IsNullOrEmpty(networkDisplayInfo.Value.ToString()))
        {
            UpdateLabel(networkDisplayInfo.Value.ToString());
        }
    }

    public override void OnNetworkDespawn()
    {
        if (networkDisplayInfo != null)
            networkDisplayInfo.OnValueChanged -= OnInfoChanged;
    }

    private void OnInfoChanged(FixedString64Bytes previous, FixedString64Bytes current)
    {
        UpdateLabel(current.ToString());
    }

    private void UpdateLabel(string text)
    {
        if (roomNameLabel != null && !string.IsNullOrEmpty(text))
        {
            roomNameLabel.text = text;
            Debug.Log($"[UI Sync] UI Text updated to: {text}");
        }
    }

    IEnumerator WatchNetworkState()
    {
        while (true)
        {
            // Check if we are live on the network
            bool connected = NetworkManager.Singleton != null &&
                            (NetworkManager.Singleton.IsClient || NetworkManager.Singleton.IsServer);

            if (connected && !_isGameActive)
            {
                _isGameActive = true;
                EnterGameUI();
            }
            else if (!connected && _isGameActive)
            {
                _isGameActive = false;
                ResetToMenu();
            }
            yield return new WaitForSeconds(0.5f);
        }
    }

    private void EnterGameUI()
    {
        if (wholeLobbyMenu != null) wholeLobbyMenu.SetActive(false);
        if (roomHUDPanel != null) roomHUDPanel.SetActive(true);
    }

    private void ResetToMenu()
    {
        if (wholeLobbyMenu != null) wholeLobbyMenu.SetActive(true);
        if (roomHUDPanel != null) roomHUDPanel.SetActive(false);
        if (modeSelector != null) modeSelector.OnBackClicked();
    }

    // Call this from your Session Creation script
    public void SetRoomInfo(string roomName, string joinCode)
    {
        string combined = $"Room: {roomName}\nCode: {joinCode}";

        if (IsServer)
        {
            // Update the variable for anyone joining later
            networkDisplayInfo.Value = combined;
            // Force an immediate update for anyone already in
            SetRoomInfoClientRpc(combined);
        }
        else
        {
            UpdateLabel(combined);
        }
    }

    [ClientRpc]
    private void SetRoomInfoClientRpc(string info)
    {
        // Mirror the Host's room info on all client screens
        if (!IsServer)
        {
            UpdateLabel(info);
        }
    }
}