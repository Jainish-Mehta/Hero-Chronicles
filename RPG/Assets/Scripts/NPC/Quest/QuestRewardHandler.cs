using UnityEngine;
using System.Collections.Generic;

public class QuestRewardHandler : MonoBehaviour
{
    public GameObject lootPrefab;

    public void DropQuestRewards(QuestSO quest,Vector3 npc)
    {
        if (quest.rewardItems == null || quest.rewardItems.Count == 0) return;

        foreach (ItemSO item in quest.rewardItems)
        {
            Vector3 offset = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 0);

            GameObject droppedObj = Instantiate(lootPrefab, npc + offset, Quaternion.identity);

            Loot lootScript = droppedObj.GetComponent<Loot>();
            if (lootScript != null)
            {
                lootScript.Initialize(item, 1,true);
            }
        }

        Debug.Log($"Dropped rewards for: {quest.questName}");
    }
}