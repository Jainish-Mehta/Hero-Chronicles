using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "SaveAssetRegistry", menuName = "Hero Chronicles/Save Asset Registry")]
public class SaveAssetRegistry : ScriptableObject
{
    public const string ResourcePath = "SaveAssetRegistry";

    public List<ItemSO> items = new List<ItemSO>();
    public List<QuestSO> quests = new List<QuestSO>();
    public List<LocationSO> locations = new List<LocationSO>();
    public List<ActorSO> actors = new List<ActorSO>();

    private Dictionary<string, ItemSO> itemMap;
    private Dictionary<string, QuestSO> questMap;
    private Dictionary<string, LocationSO> locationMap;
    private Dictionary<string, ActorSO> actorMap;

    private static SaveAssetRegistry cached;

    public static SaveAssetRegistry Load()
    {
        if (cached != null) return cached;
        cached = Resources.Load<SaveAssetRegistry>(ResourcePath);
        if (cached != null) cached.BuildMaps();
        return cached;
    }

    public void BuildMaps()
    {
        itemMap = new Dictionary<string, ItemSO>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < items.Count; i++)
        {
            ItemSO it = items[i];
            if (it == null) continue;
            if (!string.IsNullOrEmpty(it.name)) itemMap[it.name] = it;
            if (!string.IsNullOrEmpty(it.itemName)) itemMap[it.itemName] = it;
        }

        questMap = new Dictionary<string, QuestSO>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < quests.Count; i++)
        {
            QuestSO q = quests[i];
            if (q == null) continue;
            if (!string.IsNullOrEmpty(q.questId)) questMap[q.questId] = q;
            if (!string.IsNullOrEmpty(q.name)) questMap[q.name] = q;
        }

        locationMap = new Dictionary<string, LocationSO>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < locations.Count; i++)
        {
            LocationSO loc = locations[i];
            if (loc == null) continue;
            if (!string.IsNullOrEmpty(loc.name)) locationMap[loc.name] = loc;
            if (!string.IsNullOrEmpty(loc.displayName)) locationMap[loc.displayName] = loc;
        }

        actorMap = new Dictionary<string, ActorSO>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < actors.Count; i++)
        {
            ActorSO a = actors[i];
            if (a == null) continue;
            if (!string.IsNullOrEmpty(a.name)) actorMap[a.name] = a;
            if (!string.IsNullOrEmpty(a.actorName)) actorMap[a.actorName] = a;
        }
    }

    public static string GetItemKey(ItemSO item)
    {
        if (item == null) return "";
        return !string.IsNullOrEmpty(item.name) ? item.name : item.itemName;
    }

    public static string GetQuestKey(QuestSO quest)
    {
        if (quest == null) return "";
        return !string.IsNullOrEmpty(quest.questId) ? quest.questId : quest.name;
    }

    public static string GetLocationKey(LocationSO loc)
    {
        if (loc == null) return "";
        return !string.IsNullOrEmpty(loc.name) ? loc.name : loc.displayName;
    }

    public static string GetActorKey(ActorSO actor)
    {
        if (actor == null) return "";
        return !string.IsNullOrEmpty(actor.name) ? actor.name : actor.actorName;
    }

    public ItemSO FindItem(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        if (itemMap == null) BuildMaps();
        return itemMap.TryGetValue(key, out ItemSO found) ? found : null;
    }

    public QuestSO FindQuest(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        if (questMap == null) BuildMaps();
        return questMap.TryGetValue(key, out QuestSO found) ? found : null;
    }

    public LocationSO FindLocation(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        if (locationMap == null) BuildMaps();
        return locationMap.TryGetValue(key, out LocationSO found) ? found : null;
    }

    public ActorSO FindActor(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        if (actorMap == null) BuildMaps();
        return actorMap.TryGetValue(key, out ActorSO found) ? found : null;
    }
}