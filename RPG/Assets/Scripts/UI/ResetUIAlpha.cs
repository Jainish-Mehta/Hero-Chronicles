using UnityEngine;
using UnityEngine.SceneManagement;

public class RestUIAlpha : MonoBehaviour
{
    [SerializeField] private CanvasGroup homeCanvas;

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
        if (scene.name == "Home Scene" && homeCanvas != null)
        {
            homeCanvas.alpha = 1f;
            homeCanvas.interactable = true;
            homeCanvas.blocksRaycasts = true;
        }
    }
}
