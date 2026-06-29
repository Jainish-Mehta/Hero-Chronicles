using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Unity.Services.Multiplayer;
using Unity.Services.Core;
using Unity.Services.Authentication;
using System.Collections.Generic;
using Unity.Netcode;

public class SafeLobbyList : MonoBehaviour
{
    [Header("UI References")]
    public Transform contentParent;
    public GameObject roomButtonPrefab;
    public Button refreshButton;

    private async void Start()
    {
        try
        {
            var initOptions = new InitializationOptions();
            // Unique profile for ParrelSync clones
            string profileName = "Player_" + UnityEngine.Random.Range(1, 10000);
            initOptions.SetProfile(profileName);

            if (UnityServices.State == ServicesInitializationState.Uninitialized)
            {
                await UnityServices.InitializeAsync(initOptions);
            }

            if (!AuthenticationService.Instance.IsSignedIn)
            {
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
                Debug.Log($"Client Signed in as: {AuthenticationService.Instance.PlayerId}");
            }

            if (refreshButton != null)
                refreshButton.onClick.AddListener(RefreshList);

            if (AuthenticationService.Instance.IsSignedIn)
            {
                RefreshList();
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning($"Initialization/Login Error: {ex.Message}");
        }
    }

    public async void RefreshList()
    {
        if (!UnityServices.State.Equals(ServicesInitializationState.Initialized) ||
            !AuthenticationService.Instance.IsSignedIn)
        {
            Debug.LogWarning("Cannot refresh list: You are not logged in yet.");
            return;
        }

        // Clear old buttons
        foreach (Transform child in contentParent)
        {
            Destroy(child.gameObject);
        }

        try
        {
            var options = new QuerySessionsOptions();
            var queryResult = await MultiplayerService.Instance.QuerySessionsAsync(options);

            foreach (var session in queryResult.Sessions)
            {
                GameObject newBtn = Instantiate(roomButtonPrefab, contentParent);
                var itemScript = newBtn.GetComponent<RoomListItem>();

                if (itemScript != null)
                {
                    string sessionId = session.Id;
                    string sessionName = session.Name; // Capture the name
                    int currentPlayers = session.MaxPlayers - session.AvailableSlots;

                    itemScript.Setup(
                        sessionName,
                        currentPlayers,
                        session.MaxPlayers,
                        () => JoinGame(sessionId, sessionName) // Pass name to Join
                    );
                }
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning($"Failed to load list: {ex.Message}");
        }
    }

    private async void JoinGame(string sessionId, string sessionName)
    {
        try
        {
            await MultiplayerService.Instance.JoinSessionByIdAsync(sessionId);

            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.StartClient();

                // PUSH INFO TO HUD: This makes the LobbyUIManager hide the menu
                if (LobbyUIManager.Instance != null)
                {
                    LobbyUIManager.Instance.SetRoomInfo(sessionName, "Lobby List");
                }
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"Join Failed: {ex.Message}");
            RefreshList();
        }
    }
}