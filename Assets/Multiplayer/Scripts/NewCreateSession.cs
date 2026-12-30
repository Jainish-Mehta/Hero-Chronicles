using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Unity.Services.Multiplayer;
using UnityEngine.InputSystem;
using Unity.Netcode; // Required to start the host

public class MobileCreateSession : MonoBehaviour
{
    [Header("Main UI (To Hide)")]
    public GameObject createSessionPanel; // The hosting sub-panel
    public TMP_InputField sessionNameInput;
    public Button createButton;

    [Header("HUD (To Show)")]
    public GameObject roomHUDPanel;
    public TMP_Text roomNameLabel;

    void Start()
    {
        // Setup Listeners
        if (sessionNameInput != null)
        {
            sessionNameInput.onEndEdit.AddListener(OnInputSubmit);
            sessionNameInput.onValueChanged.AddListener(OnInputValueChanged);
        }

        if (createButton != null)
        {
            createButton.onClick.AddListener(CreateSession);
            createButton.interactable = false;
        }

        // Initialize state
        if (roomHUDPanel != null) roomHUDPanel.SetActive(false);
        if (createSessionPanel != null) createSessionPanel.SetActive(true);
    }

    private void OnInputSubmit(string value)
    {
        bool shouldSubmit = false;

        // Handle PC Enter Key
        if (Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame))
            shouldSubmit = true;

        // Handle Mobile Submission
        if (Application.isMobilePlatform || TouchScreenKeyboard.isSupported)
            shouldSubmit = true;

        if (shouldSubmit && !string.IsNullOrEmpty(value))
            CreateSession();
    }

    private void OnInputValueChanged(string value)
    {
        if (createButton != null)
            createButton.interactable = !string.IsNullOrEmpty(value);
    }

    public async void CreateSession()
    {
        if (sessionNameInput == null) return;
        string roomName = sessionNameInput.text.Trim();
        if (string.IsNullOrEmpty(roomName)) return;

        // Prevent double-clicking
        if (createButton != null) createButton.interactable = false;

        try
        {
            Debug.Log($"Attempting to create session: {roomName}...");

            var options = new SessionOptions
            {
                Name = roomName,
                MaxPlayers = 16,
                IsPrivate = false
            }.WithRelayNetwork();

            // 1. Create the Session via Unity Services
            var session = await MultiplayerService.Instance.CreateSessionAsync(options);

            string joinCode = session.Code;
            Debug.Log($"Session '{roomName}' Created! Join Code: {joinCode}");

            // 2. IMPORTANT: Start the Netcode Host
            // Without this, players can't actually connect to your player object
            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.StartHost();
            }

            // 3. UI SWITCH LOGIC
            // We hide this specific sub-panel. 
            // Note: LobbyUIManager will handle hiding the Background/Selection buttons automatically.
            if (createSessionPanel != null) createSessionPanel.SetActive(false);
            if (roomHUDPanel != null) roomHUDPanel.SetActive(true);

            // 4. DISPLAY Name and Code in HUD
            if (roomNameLabel != null)
            {
                roomNameLabel.text = $"Room: {roomName}\nCode: {joinCode}";
            }

            // 5. Update the Global UI Manager
            if (LobbyUIManager.Instance != null)
            {
                LobbyUIManager.Instance.SetRoomInfo(roomName, joinCode);
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"Session Creation Failed: {ex.Message}");
            // Re-enable button so user can try again or fix the name
            if (createButton != null) createButton.interactable = true;
        }
    }
}