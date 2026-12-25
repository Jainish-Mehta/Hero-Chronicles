using UnityEngine;

public class PersistentItem : MonoBehaviour
{
    private static PersistentItem instance;

    void Awake()
    {
        if (instance == null)
        {
            instance = this;
            if (transform.parent == null)
                DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }
}