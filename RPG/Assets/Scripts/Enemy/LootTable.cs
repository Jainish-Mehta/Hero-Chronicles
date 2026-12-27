using UnityEngine;
using System.Collections.Generic;

[System.Serializable]
public class LootEntry
{
    public ItemSO item;
    [Range(0, 100)] public float baseDropChance;
    public int maxPossibleDrops = 3;
    [Range(0, 100)] public float chanceDecay;
}

public class LootTable : MonoBehaviour
{
    [Header("Setup")]
    public GameObject lootPrefab;
    public List<LootEntry> lootEntries;

    [Header("Settings")]
    public float scatterRadius = 0.5f;

    public void SpawnLoot(float dropChanceMultiplier = 1f)
    {
        if (lootPrefab == null) return;

        float mult = Mathf.Max(0f, dropChanceMultiplier);

        foreach (var entry in lootEntries)
        {
            if (entry.item == null) continue;

            float currentChance = entry.baseDropChance * mult;

            for (int i = 0; i < entry.maxPossibleDrops; i++)
            {
                float roll = Random.Range(0f, 100f);

                if (roll <= currentChance)
                {
                    Vector3 spawnOffset = new Vector3(
                        Random.Range(-scatterRadius, scatterRadius),
                        Random.Range(-scatterRadius, scatterRadius),
                        0
                    );

                    GameObject droppedObj = Instantiate(lootPrefab, transform.position + spawnOffset, Quaternion.identity);

                    Loot lootScript = droppedObj.GetComponent<Loot>();
                    if (lootScript != null)
                    {
                        lootScript.Initialize(entry.item, 1, true);
                    }

                    currentChance -= entry.chanceDecay * mult;

                    if (currentChance <= 0) break;
                }
                else
                {
                    break;
                }
            }
        }
    }
}