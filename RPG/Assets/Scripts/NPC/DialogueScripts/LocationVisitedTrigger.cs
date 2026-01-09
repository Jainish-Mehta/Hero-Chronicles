using UnityEngine;

public class LocationVisitedTrigger : MonoBehaviour
{
    [SerializeField] private LocationSO locationVisited;

    private void OnTriggerEnter2D(Collider2D collider)
    {
        if (collider.CompareTag("Player"))
        {
            LocationHistoryTracker.Instance.RecordLocations(locationVisited);
            Destroy(gameObject);
        }
    }
}
