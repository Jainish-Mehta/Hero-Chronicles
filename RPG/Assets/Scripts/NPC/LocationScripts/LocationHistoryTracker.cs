using System;
using System.Collections.Generic;
using UnityEngine;

public class LocationHistoryTracker : MonoBehaviour
{
    public static event Action<LocationSO> OnLocationFirstDiscovered;

    private readonly HashSet<LocationSO> locationVisited = new HashSet<LocationSO>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        OnLocationFirstDiscovered = null;
    }

    public bool RecordLocations(LocationSO locationSO)
    {
        if (locationSO == null) return false;
        if (!locationVisited.Add(locationSO)) return false;

        if (!SaveSystem.IsRestoring)
        {
            OnLocationFirstDiscovered?.Invoke(locationSO);
            if (SaveSystem.Instance != null)
                SaveSystem.Instance.MarkDirty();
        }
        return true;
    }

    public bool HasVisited(LocationSO locationSO)
    {
        return locationSO != null && locationVisited.Contains(locationSO);
    }

    public List<string> ExportVisitedLocationIds()
    {
        List<string> ids = new List<string>();
        foreach (LocationSO loc in locationVisited)
        {
            if (loc == null) continue;
            string key = SaveAssetRegistry.GetLocationKey(loc);
            if (!string.IsNullOrEmpty(key)) ids.Add(key);
        }
        return ids;
    }

    public void ImportVisitedLocationIds(List<string> ids, SaveAssetRegistry registry)
    {
        locationVisited.Clear();
        if (ids == null || registry == null) return;
        for (int i = 0; i < ids.Count; i++)
        {
            LocationSO loc = registry.FindLocation(ids[i]);
            if (loc != null) locationVisited.Add(loc);
        }
    }

    public void ClearAll()
    {
        locationVisited.Clear();
    }
}