using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using Unity.Netcode; // Required for Network Loading

public class SceneChanger : MonoBehaviour
{
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private CanvasGroup homeCanvas;
    [SerializeField] private CanvasGroup respawnCanvas;
    public FadeInOut fadeController;

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (fadeController == null)
        {
            // FindFirstObjectByType is Unity 6 / 2023+. 
            // If on older Unity, use FindObjectOfType<FadeInOut>()
            fadeController = FindFirstObjectByType<FadeInOut>();
        }
    }

    // --- SINGLE PLAYER (Offline) ---
    public void loadSinglePlayerScene()
    {
        StartCoroutine(loadSinglePlayerRoutine());
    }

    private IEnumerator loadSinglePlayerRoutine()
    {
        // REMOVED: PlayerHealth.Instance calls. 
        // The new PlayerHealth script handles its own initialization OnNetworkSpawn.

        if (fadeController != null)
            yield return StartCoroutine(fadeController.FadeIn());

        if (homeCanvas != null)
        {
            homeCanvas.alpha = 0;
            homeCanvas.interactable = false;
            homeCanvas.blocksRaycasts = false;
        }

        // Standard Load for Single Player is fine
        SceneManager.LoadScene("SinglePlayerScene");

        if (fadeController != null)
            yield return StartCoroutine(fadeController.FadeOut());
    }

    // --- MULTIPLAYER (Online) ---
    public void loadMultiPlayerScene()
    {
        // If we are already connected (Host), we load the scene for everyone
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
        {
            StartCoroutine(loadMultiPlayerRoutine());
        }
        else
        {
            Debug.LogWarning("You must Start Host before loading the multiplayer scene!");
            // Optional: You could call NetworkManager.Singleton.StartHost() here automatically
        }
    }

    private IEnumerator loadMultiPlayerRoutine()
    {
        if (fadeController != null)
            yield return StartCoroutine(fadeController.FadeIn());

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
        }

        // CRITICAL CHANGE: Use Network Scene Manager
        // This tells all connected Clients to load the scene too.
        var status = NetworkManager.Singleton.SceneManager.LoadScene("MultiPlayerScene", LoadSceneMode.Single);

        if (status != SceneEventProgressStatus.Started)
        {
            Debug.LogWarning($"Failed to load scene with status: {status}");
        }

        if (fadeController != null)
            yield return StartCoroutine(fadeController.FadeOut());
    }

    // --- GO BACK / DISCONNECT ---
    public void GoBackToScene0()
    {
        StartCoroutine(goBackRoutine());
    }

    private IEnumerator goBackRoutine()
    {
        if (fadeController != null)
            yield return StartCoroutine(fadeController.FadeIn());

        if (respawnCanvas != null)
        {
            respawnCanvas.alpha = 0;
            respawnCanvas.interactable = false;
            respawnCanvas.blocksRaycasts = false;
        }

        // IMPORTANT: Disconnect cleanly before going to Menu
        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.Shutdown();
        }

        // It is safe to use standard SceneManager for the Main Menu
        SceneManager.LoadScene("Home Scene");

        if (fadeController != null)
            yield return StartCoroutine(fadeController.FadeOut());
    }
}