using System;
using UnityEngine;

public class LocationVisitedTrigger : MonoBehaviour
{
    public static LocationSO CurrentLocation { get; private set; }
    public static event Action<LocationSO> OnPlayerEnteredLocation;

    [SerializeField] private LocationSO locationVisited;

    private bool pendingVisitAfterRestore;

    public LocationSO Location => locationVisited;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        CurrentLocation = null;
        OnPlayerEnteredLocation = null;
    }

    private void Update()
    {
        if (!pendingVisitAfterRestore || SaveSystem.IsRestoring) return;

        pendingVisitAfterRestore = false;
        TryRecordDiscovery();
    }

    private void OnTriggerEnter2D(Collider2D collider)
    {
        if (!collider.CompareTag("Player") || locationVisited == null) return;

        CurrentLocation = locationVisited;
        OnPlayerEnteredLocation?.Invoke(locationVisited);

        // Wait until SaveSystem finishes loading visitedLocationIds so saved islands never re-announce
        if (SaveSystem.IsRestoring)
        {
            pendingVisitAfterRestore = true;
            return;
        }

        TryRecordDiscovery();
    }

    private void OnTriggerExit2D(Collider2D collider)
    {
        if (collider.CompareTag("Player"))
            pendingVisitAfterRestore = false;
    }

    private void TryRecordDiscovery()
    {
        if (locationVisited == null) return;
        if (GameManager.Instance == null || GameManager.Instance.LocationHistoryTracker == null) return;

        if (!GameManager.Instance.LocationHistoryTracker.HasVisited(locationVisited))
            GameManager.Instance.LocationHistoryTracker.RecordLocations(locationVisited);
    }
}