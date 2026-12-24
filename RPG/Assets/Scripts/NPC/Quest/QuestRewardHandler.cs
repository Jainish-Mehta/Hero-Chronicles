using UnityEngine;

public class QuestRewardHandler : MonoBehaviour
{
    public GameObject lootPrefab;

    public void DropQuestRewards(QuestSO quest, Vector3 dropOrigin)
    {
        if (quest == null || quest.rewardItems == null || quest.rewardItems.Count == 0) return;

        if (lootPrefab == null)
        {
            Debug.LogWarning($"[QuestRewardHandler] lootPrefab is not assigned! Cannot drop rewards for {quest.questName}.");
            return;
        }

        foreach (QuestReward reward in quest.rewardItems)
        {
            if (reward == null || reward.item == null || reward.amount <= 0) continue;

            Vector3 offset = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 0);
            GameObject droppedObj = Instantiate(lootPrefab, dropOrigin + offset, Quaternion.identity);

            Loot lootScript = droppedObj.GetComponent<Loot>();
            if (lootScript != null)
                lootScript.Initialize(reward.item, reward.amount, true);
        }

        Debug.Log($"Dropped rewards for: {quest.questName}");
    }
}
