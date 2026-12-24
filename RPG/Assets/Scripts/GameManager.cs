using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    public DialogueManager DialogueManager;
    public DialogueHistoryTracker DialogueHistoryTracker;
    public LocationHistoryTracker LocationHistoryTracker;
    public ExpManager expManager;
    public InventoryManager inventoryManager;

    [Header("Persistent Objects")]
    public GameObject[] persistentObjects;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            CleanUpAndDestroy();
            return;
        }

        Instance = this;

        if (transform.parent == null)
            DontDestroyOnLoad(gameObject);

        MarkPersistentObjects();
    }

    private void MarkPersistentObjects()
    {
        if (persistentObjects == null) return;

        foreach (GameObject obj in persistentObjects)
        {
            if (obj != null && obj.transform.parent == null)
            {
                DontDestroyOnLoad(obj);
            }
        }
    }

    private void CleanUpAndDestroy()
    {
        if (persistentObjects != null)
        {
            foreach (GameObject obj in persistentObjects)
            {
                if (obj != null && obj != gameObject && obj.transform.parent == null)
                {
                    Destroy(obj);
                }
            }
        }

        Destroy(gameObject);
    }
}
