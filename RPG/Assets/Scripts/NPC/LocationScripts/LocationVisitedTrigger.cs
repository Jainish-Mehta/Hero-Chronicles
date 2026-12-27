using System;
using UnityEngine;

public class LocationVisitedTrigger : MonoBehaviour
{
    public static LocationSO CurrentLocation { get; private set; }
    public static event Action<LocationSO> OnPlayerEnteredLocation;

    [SerializeField] private LocationSO locationVisited;

    private bool hasRecordedVisit;

    public LocationSO Location => locationVisited;

    private void OnTriggerEnter2D(Collider2D collider)
    {
        if (!collider.CompareTag("Player") || locationVisited == null) return;

        CurrentLocation = locationVisited;
        OnPlayerEnteredLocation?.Invoke(locationVisited);

        if (!hasRecordedVisit)
        {
            hasRecordedVisit = true;
            if (GameManager.Instance != null && GameManager.Instance.LocationHistoryTracker != null)
                GameManager.Instance.LocationHistoryTracker.RecordLocations(locationVisited);
        }
    }
}
