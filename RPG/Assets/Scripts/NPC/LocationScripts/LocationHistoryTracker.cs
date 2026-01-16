using UnityEngine;
using System.Collections.Generic;
using System.Collections;

public class LocationHistoryTracker : MonoBehaviour
{
    private readonly HashSet<LocationSO> locationVisited = new HashSet<LocationSO>();


    public void RecordLocations(LocationSO locationSO)
    {
        if (!locationVisited.Contains(locationSO))
        {
            locationVisited.Add(locationSO);
            //Debug.Log($"Just visited to : {locationSO.displayName}");
        }
    }

    public bool HasVisited(LocationSO locationSO)
    {
        return locationVisited.Contains(locationSO);
    }
}
