using UnityEngine;
using Unity.Services.Multiplayer;
using System.Collections;

public class LobbyProbe : MonoBehaviour
{
    // This script checks for rooms every 3 seconds automatically.

    IEnumerator Start()
    {
        // Wait for login to finish
        yield return new WaitForSeconds(2f);

        while (true)
        {
            if (Unity.Services.Authentication.AuthenticationService.Instance.IsSignedIn)
            {
                CheckForRooms();
            }
            yield return new WaitForSeconds(3f); // Check every 3 seconds
        }
    }

    async void CheckForRooms()
    {
        try
        {
            var options = new QuerySessionsOptions();
            var results = await MultiplayerService.Instance.QuerySessionsAsync(options);

            Debug.Log($"[PROBE] Cloud contains {results.Sessions.Count} rooms.");

            foreach (var session in results.Sessions)
            {
                Debug.Log($"   -> Room: '{session.Name}' | Slots: {session.AvailableSlots} | ID: {session.Id}");
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[PROBE] Search Error: {e.Message}");
        }
    }
}