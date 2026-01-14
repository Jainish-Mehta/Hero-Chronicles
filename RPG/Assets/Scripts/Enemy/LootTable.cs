using UnityEngine;
using System.Collections.Generic;

[System.Serializable]
public class LootEntry
{
    public ItemSO item;
    [Range(0, 100)] public float baseDropChance; // e.g., 80%
    public int maxPossibleDrops = 3;             // e.g., 3 steaks
    [Range(0, 100)] public float chanceDecay;   // e.g., 30% (80% -> 50% -> 20%)
}

public class LootTable : MonoBehaviour
{
    [Header("Setup")]
    public GameObject lootPrefab; // Your 'Loot' script prefab
    public List<LootEntry> lootEntries;

    [Header("Settings")]
    public float scatterRadius = 0.5f; // Prevents items from stacking

    public void SpawnLoot()
    {
        if (lootPrefab == null) return;

        foreach (var entry in lootEntries)
        {
            if (entry.item == null) continue;

            float currentChance = entry.baseDropChance;

            for (int i = 0; i < entry.maxPossibleDrops; i++)
            {
                float roll = Random.Range(0f, 100f);

                if (roll <= currentChance)
                {
                    // Calculate a small random offset so they spread out
                    Vector3 spawnOffset = new Vector3(
                        Random.Range(-scatterRadius, scatterRadius),
                        Random.Range(-scatterRadius, scatterRadius),
                        0
                    );

                    // Spawn the Loot shell
                    GameObject droppedObj = Instantiate(lootPrefab, transform.position + spawnOffset, Quaternion.identity);

                    // Initialize the item
                    Loot lootScript = droppedObj.GetComponent<Loot>();
                    if (lootScript != null)
                    {
                        lootScript.Initialize(entry.item, 1,true);
                    }

                    // Reduce the chance for the NEXT item in this stack
                    currentChance -= entry.chanceDecay;

                    // If chance hits 0, stop rolling for this item type
                    if (currentChance <= 0) break;
                }
                else
                {
                    // If the roll fails once, we stop the sequence for this item
                    break;
                }
            }
        }
    }
}