using Unity.Netcode;
using UnityEngine;

public class SceneChanger : MonoBehaviour
{
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private CanvasGroup homeCanvas;
    [SerializeField] private CanvasGroup respawnCanvas;
    public FadeInOut fadeController;

    public void loadSinglePlayerScene()
    {
        bool hasSave = SaveSystem.HasSaveFile();
        SceneLoaderOverlay.EnsureInstance().LoadScene(
            SaveSystem.SinglePlayerSceneName,
            hasSave ? "ENTERING YOUR WORLD..." : "BEGINNING NEW ADVENTURE...",
            teardownGameplayBeforeLoad: true,
            waitForSaveRestore: hasSave);
    }

    public void GoBackToScene0()
    {
        if (SaveSystem.Instance != null)
            SaveSystem.Instance.SaveNow(synchronous: true, showToast: false);

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            NetworkManager.Singleton.Shutdown();

        SceneLoaderOverlay.EnsureInstance().LoadScene(
            SaveSystem.HomeSceneName,
            "RETURNING TO TITLE...",
            teardownGameplayBeforeLoad: true,
            waitForSaveRestore: false);
    }
}