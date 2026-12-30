using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    public DialogueManager DialogueManager;
    public DialogueHistoryTracker DialogueHistoryTracker;
    public LocationHistoryTracker LocationHistoryTracker;
    public ExpManager expManager;
    public InventoryManager inventoryManager;
    public GameCycleManager gameCycleManager;

    [Header("Persistent Objects")]
    public GameObject[] persistentObjects;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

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

        if (gameCycleManager == null)
            gameCycleManager = GetComponent<GameCycleManager>();
        if (gameCycleManager == null)
            gameCycleManager = gameObject.AddComponent<GameCycleManager>();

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

    // Tears down all DontDestroyOnLoad gameplay roots (HUD, Camera/AudioListener, QuestManager, PersistentItem)
    // when returning to Home Scene or resetting save so nothing bleeds onto the Title Screen.
    public static void DestroyAllPersistentGameplayObjects()
    {
        if (Instance != null)
        {
            GameManager gm = Instance;
            Instance = null;

            if (gm.persistentObjects != null)
            {
                for (int i = 0; i < gm.persistentObjects.Length; i++)
                {
                    if (gm.persistentObjects[i] != null && gm.persistentObjects[i] != gm.gameObject)
                        Destroy(gm.persistentObjects[i]);
                }
            }
            Destroy(gm.gameObject);
        }

        if (QuestManager.Instance != null)
        {
            GameObject qmGo = QuestManager.Instance.gameObject;
            QuestManager.Instance = null;
            Destroy(qmGo);
        }

        PersistentItem.DestroyInstance();

        if (UIManager.Instance != null)
        {
            GameObject uiRoot = UIManager.Instance.transform.root.gameObject;
            UIManager.Instance = null;
            if (uiRoot != null && uiRoot.scene.name == "DontDestroyOnLoad")
                Destroy(uiRoot);
        }

        if (StatsManager.instance != null)
        {
            GameObject smRoot = StatsManager.instance.transform.root.gameObject;
            StatsManager.instance = null;
            if (smRoot != null && smRoot.scene.name == "DontDestroyOnLoad")
                Destroy(smRoot);
        }
    }
}