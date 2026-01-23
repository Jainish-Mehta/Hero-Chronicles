using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

public class SceneChanger : MonoBehaviour
{
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private CanvasGroup homeCanvas;
    private FadeInOut fadeController;

    void Awake()
    {
        DontDestroyOnLoad(gameObject);
    }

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
        fadeController = FindObjectOfType<FadeInOut>(); 
    }

    public void loadSinglePlayerScene()
    {
        StartCoroutine(loadSinglePlayerRoutine());
    }

    private IEnumerator loadSinglePlayerRoutine()
    {
        if (fadeController != null)
            yield return StartCoroutine(fadeController.FadeIn());

        homeCanvas.alpha = 0;
        homeCanvas.interactable = false;
        homeCanvas.blocksRaycasts = false;

        SceneManager.LoadScene("singlePlayerScene");
    }

    public void loadMultiPlayerScene()
    {
        StartCoroutine(showComingSoonRoutine());
    }

    private IEnumerator showComingSoonRoutine()
    {
        if (fadeController != null)
            yield return StartCoroutine(fadeController.FadeIn());

        canvasGroup.alpha = 1;
        canvasGroup.interactable = true;
        canvasGroup.blocksRaycasts = true;

        if (fadeController != null)
            yield return StartCoroutine(fadeController.FadeOut());
    }

    public void GoBackToScene0()
    {
        StartCoroutine(goBackRoutine());
    }

    private IEnumerator goBackRoutine()
    {
        if (fadeController != null)
            yield return StartCoroutine(fadeController.FadeIn());

        SceneManager.LoadScene("Home Scene");

        if (fadeController != null)
            yield return StartCoroutine(fadeController.FadeOut());
    }
}
