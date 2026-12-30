using UnityEngine;

public class QuestRewardHandler : MonoBehaviour
{
    public GameObject lootPrefab;

    public void DropQuestRewards(QuestSO quest, Vector3 dropOrigin)
    {
        if (quest == null || quest.rewardItems == null || quest.rewardItems.Count == 0) return;

        InventoryManager inv = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);

        foreach (QuestReward reward in quest.rewardItems)
        {
            if (reward == null || reward.item == null || reward.amount <= 0) continue;

            // Grant Gold directly into Inventory so large Gold rewards never litter the floor
            if (reward.item.isGold)
            {
                if (inv != null)
                {
                    inv.AddGold(reward.amount);
                    continue;
                }
            }

            // Grant stackable consumables/materials directly into Bag if space is available;
            // fall back to physical loot drop only when bag tab is full.
            if (inv != null && inv.HasSpaceForItem(reward.item))
            {
                inv.AddItem(reward.item, reward.amount, dropOrigin);
                continue;
            }

            if (lootPrefab == null)
            {
                Debug.LogWarning("[QuestRewardHandler] lootPrefab missing and bag full for " + quest.questName);
                continue;
            }

            Vector3 offset = new Vector3(Random.Range(-0.85f, 0.85f), Random.Range(-0.85f, 0.85f), 0f);
            GameObject droppedObj = Instantiate(lootPrefab, dropOrigin + offset, Quaternion.identity);

            Loot lootScript = droppedObj.GetComponent<Loot>();
            if (lootScript != null)
                lootScript.Initialize(reward.item, reward.amount, true);
        }

        Debug.Log("[QuestRewardHandler] Delivered rewards for: " + quest.questName);
    }
}