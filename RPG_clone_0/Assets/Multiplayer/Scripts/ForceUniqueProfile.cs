using UnityEngine;
using Unity.Services.Core;
using Unity.Services.Authentication;
using System.Threading.Tasks;

public static class ForceUniqueProfile
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static async void ForceUniqueInit()
    {
        try
        {
            // 1. Create the Unique ID String
            string profileName = "Player_Main";

#if UNITY_EDITOR
                if (Application.dataPath.Contains("Clone")) 
                {
                    profileName = "Player_Clone"; 
                }
#endif

            profileName += "_" + UnityEngine.Random.Range(1000, 9999);

            // 2. Initialize Services with this Profile
            // (This locks the ID before the Widgets wake up)
            var options = new InitializationOptions();
            options.SetProfile(profileName);

            await UnityServices.InitializeAsync(options);

            // 3. Clear the Old Token (The "Amnesia" Fix)
            if (AuthenticationService.Instance.IsSignedIn)
            {
                AuthenticationService.Instance.SignOut();
            }
            AuthenticationService.Instance.ClearSessionToken();

            Debug.Log($"[GOD MODE] ID Set to: {profileName}. Waiting for Widgets to Login...");

            // --- STOP HERE ---
            // We do NOT call SignInAnonymouslyAsync().
            // The Default Widgets will wake up, see the services are ready, 
            // and perform the login using the profile we just set.
        }
        catch (System.Exception ex)
        {
            // If it says "Already Initialized", that is fine, it means we were too slow 
            // but the widgets likely picked up the right profile anyway.
            Debug.LogWarning($"[GOD MODE] Status: {ex.Message}");
        }
    }
}