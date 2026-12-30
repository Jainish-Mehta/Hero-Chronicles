using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Unity.Services.Multiplayer;
using Unity.Netcode; // Needed to start the game client

public class JoinByCode : MonoBehaviour
{
    [Header("UI References")]
    public TMP_InputField codeInputField;
    public Button joinButton;

    void Start()
    {
        // 1. Setup Input Listener (Enable button only when text exists)
        if (codeInputField != null)
        {
            codeInputField.onValueChanged.AddListener(OnCodeChanged);
        }

        // 2. Setup Button Listener
        if (joinButton != null)
        {
            joinButton.onClick.AddListener(OnJoinClicked);
            joinButton.interactable = false; // Start disabled
        }
    }

    private void OnCodeChanged(string code)
    {
        if (joinButton != null)
        {
            // Enable button only if code is long enough (usually 6 chars)
            joinButton.interactable = code.Length >= 1;
        }
    }

    public async void OnJoinClicked()
    {
        if (codeInputField == null) return;
        string code = codeInputField.text.Trim();

        if (string.IsNullOrEmpty(code)) return;
        if (joinButton != null) joinButton.interactable = false;

        try
        {
            Debug.Log($"Attempting to join with code: {code}...");

            // FIX: You must capture the result of the join task into the 'session' variable
            var session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code);

            // Now 'session' exists and we can grab the Name
            string roomName = session.Name;
            Debug.Log($"Joined Room: {roomName}");

            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.StartClient();

                if (LobbyUIManager.Instance != null)
                {
                    // We pass the roomName we just grabbed above
                    LobbyUIManager.Instance.SetRoomInfo(roomName, code);
                }
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"Join Failed: {ex.Message}");
            if (joinButton != null) joinButton.interactable = true;
        }
    }
}