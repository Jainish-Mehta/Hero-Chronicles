using UnityEngine;

public class PersistentItem : MonoBehaviour
{
    private static PersistentItem instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
            if (transform.parent == null)
                DontDestroyOnLoad(gameObject);
        }
        else if (instance != this)
        {
            Destroy(gameObject);
        }
    }

    public static void DestroyInstance()
    {
        if (instance != null)
        {
            GameObject go = instance.gameObject;
            instance = null;
            Destroy(go);
        }
    }
}