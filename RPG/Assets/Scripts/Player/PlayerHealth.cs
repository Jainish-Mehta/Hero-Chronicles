using UnityEngine;
using TMPro;
using System.Collections;

public class PlayerHealth : MonoBehaviour
{
    public static PlayerHealth Instance;
    [SerializeField] private CanvasGroup respawnCanvas;
    public FadeInOut fadeController;

    public TMP_Text healthText;
    public Animator hpAnim;
    public Transform respawnPoint;
    public int removeCanvasDelay;

    private Rigidbody2D rb;

    private void Awake()
    {
        if (Instance == null) 
        { 
            Instance = this; 
        }
        else
        {
            Destroy(gameObject); 
        }
            rb = GetComponent<Rigidbody2D>();
    }

    void Start()
    {
        StatsManager.instance.currentHealth = StatsManager.instance.maxHealth;
        healthText.text = "HP: " + StatsManager.instance.currentHealth + "/" + StatsManager.instance.maxHealth;
    }

    public void changeHealth(int amount)
    {
        StatsManager.instance.currentHealth += amount;
        hpAnim.Play("HP UI");
        healthText.text = "HP: " + StatsManager.instance.currentHealth + "/" + StatsManager.instance.maxHealth;

        if (StatsManager.instance.currentHealth <= 0)
        {
            gameObject.SetActive(false);
            respawnCanvas.alpha = 1;
            respawnCanvas.blocksRaycasts = true;
            respawnCanvas.interactable = true;
        }
    }

    /*public void RespawnPlayer()
    {
        StatsManager.instance.currentHealth = StatsManager.instance.maxHealth;
        healthText.text = "HP: " + StatsManager.instance.currentHealth + "/" + StatsManager.instance.maxHealth;

        transform.position = respawnPoint.position;
        gameObject.SetActive(true);

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }

        StartCoroutine(RemoveCanvasAfterRespawn());
    }*/

    public void RespawnPlayer()
    {
        StatsManager.instance.currentHealth = StatsManager.instance.maxHealth;
        healthText.text = "HP: " + StatsManager.instance.currentHealth + "/" + StatsManager.instance.maxHealth;

        transform.position = respawnPoint.position;
        gameObject.SetActive(true);
        StartCoroutine(RespawnRoutine());
    }

    private IEnumerator RespawnRoutine()
    {
        if (fadeController != null)
            yield return StartCoroutine(fadeController.FadeIn());

        

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }

        yield return StartCoroutine(RemoveCanvasAfterRespawn());

        if (fadeController != null)
            yield return StartCoroutine(fadeController.FadeOut());
    }


    private IEnumerator RemoveCanvasAfterRespawn()
    {
        yield return new WaitForSeconds(removeCanvasDelay);

        respawnCanvas.alpha = 0;
        respawnCanvas.blocksRaycasts = false;
        respawnCanvas.interactable = false;
    }
}
