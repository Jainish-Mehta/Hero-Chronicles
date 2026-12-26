using System.Collections;
using UnityEngine;

public class UseItem : MonoBehaviour
{
    public void ApplyItemEffect(ItemSO itemSO)
    {
        if (itemSO == null || StatsManager.instance == null) return;

        if (itemSO.currentHealth > 0) StatsManager.instance.UpdateHealth(itemSO.currentHealth);
        if (itemSO.maxHealth > 0) StatsManager.instance.UpdateMaxHealth(itemSO.maxHealth);

        if (itemSO.damage > 0)
        {
            if (itemSO.duration <= 0f)
                StatsManager.instance.UpdateDamage(itemSO.damage, true);
            else
                StartCoroutine(RemoveDamageAfterDelay(itemSO.name, itemSO.damage, itemSO.duration));
        }

        if (itemSO.speed > 0)
        {
            if (itemSO.duration <= 0f)
                StatsManager.instance.UpdateSpeed(itemSO.speed, true);
            else
                StartCoroutine(RemoveSpeedAfterDelay(itemSO.name, itemSO.speed, itemSO.duration));
        }
    }

    private IEnumerator RemoveDamageAfterDelay(string sourceName, int amount, float duration)
    {
        StatsManager.instance.UpdateDamage(amount, false);
        StatsManager.ActiveBuff buff = StatsManager.instance.AddTimedBuff(sourceName, $"+{amount} Dmg", duration);

        yield return new WaitForSeconds(duration);

        if (StatsManager.instance != null)
        {
            StatsManager.instance.RemoveTimedBuff(buff);
            StatsManager.instance.UpdateDamage(-amount, false);
        }
    }

    private IEnumerator RemoveSpeedAfterDelay(string sourceName, int amount, float duration)
    {
        StatsManager.instance.UpdateSpeed(amount, false);
        StatsManager.ActiveBuff buff = StatsManager.instance.AddTimedBuff(sourceName, $"+{amount} Spd", duration);

        yield return new WaitForSeconds(duration);

        if (StatsManager.instance != null)
        {
            StatsManager.instance.RemoveTimedBuff(buff);
            StatsManager.instance.UpdateSpeed(-amount, false);
        }
    }
}