using UnityEngine;
using System.Collections;

public class UseItem : MonoBehaviour
{
    private Coroutine damageTimer;
    private Coroutine speedTimer;

    public void ApplyItemEffect(ItemSO itemSO)
    {
        if (itemSO.currentHealth > 0) StatsManager.instance.UpdateHealth(itemSO.currentHealth);
        if (itemSO.maxHealth > 0) StatsManager.instance.UpdateMaxHealth(itemSO.maxHealth);

        if (itemSO.damage > 0)
        {
            if (itemSO.duration <= 0)
                StatsManager.instance.UpdateDamage(itemSO.damage, true);
            else
                HandleTemporaryDamage(itemSO.damage, itemSO.duration);
        }

        if (itemSO.speed > 0)
        {
            if (itemSO.duration <= 0)
                StatsManager.instance.UpdateSpeed(itemSO.speed, true);
            else
                HandleTemporarySpeed(itemSO.speed, itemSO.duration);
        }
    }

    private void HandleTemporaryDamage(int amount, float duration)
    {
        StartCoroutine(RemoveDamageAfterDelay(amount, duration));
    }

    private IEnumerator RemoveDamageAfterDelay(int amount, float duration)
    {
        StatsManager.instance.UpdateDamage(amount, false);

        yield return new WaitForSeconds(duration);

        StatsManager.instance.UpdateDamage(-amount, false);
    }

    private void HandleTemporarySpeed(int amount, float duration)
    {
        StartCoroutine(RemoveSpeedAfterDelay(amount, duration));
    }

    private IEnumerator RemoveSpeedAfterDelay(int amount, float duration)
    {
        StatsManager.instance.UpdateSpeed(amount, false);
        yield return new WaitForSeconds(duration);
        StatsManager.instance.UpdateSpeed(-amount, false);
    }
}