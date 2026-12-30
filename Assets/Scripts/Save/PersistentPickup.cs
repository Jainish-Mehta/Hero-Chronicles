using System;
using UnityEngine;

public class PersistentPickup : MonoBehaviour
{
    public static event Action<string> OnPickupCollected;

    [Tooltip("Stable unique ID saved in SaveSystem so this one-time pickup stays gone after reload.")]
    public string pickupId;

    private float lastPlayerTouchTime = -10f;
    private bool consumedByLoad;

    private void Awake()
    {
        int mapHidden = LayerMask.NameToLayer("MapHidden");
        if (mapHidden >= 0)
        {
            gameObject.layer = mapHidden;
            Transform[] children = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i] != null)
                    children[i].gameObject.layer = mapHidden;
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other != null && other.CompareTag("Player"))
            lastPlayerTouchTime = Time.unscaledTime;
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (other != null && other.CompareTag("Player"))
            lastPlayerTouchTime = Time.unscaledTime;
    }

    public void DespawnFromSave()
    {
        consumedByLoad = true;
        gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (consumedByLoad || string.IsNullOrEmpty(pickupId)) return;
        if (Time.unscaledTime - lastPlayerTouchTime <= 1.0f)
        {
            OnPickupCollected?.Invoke(pickupId);
        }
    }
}