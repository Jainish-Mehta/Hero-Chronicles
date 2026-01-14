using UnityEngine;
using System.Collections;

public class UseItem : MonoBehaviour
{
    private Coroutine damageTimer;
    private Coroutine speedTimer;

    public void ApplyItemEffect(ItemSO itemSO)
    {
        // Health logic usually doesn't need "Permanent vs Temporary" logic 
        // because it modifies a current/max value directly.
        if (itemSO.currentHealth > 0) StatsManager.instance.UpdateHealth(itemSO.currentHealth);
        if (itemSO.maxHealth > 0) StatsManager.instance.UpdateMaxHealth(itemSO.maxHealth);

        // Handle Damage
        if (itemSO.damage > 0)
        {
            if (itemSO.duration <= 0)
                StatsManager.instance.UpdateDamage(itemSO.damage, true); // Permanent
            else
                HandleTemporaryDamage(itemSO.damage, itemSO.duration);
        }

        // Handle Speed
        if (itemSO.speed > 0)
        {
            if (itemSO.duration <= 0)
                StatsManager.instance.UpdateSpeed(itemSO.speed, true); // Permanent
            else
                HandleTemporarySpeed(itemSO.speed, itemSO.duration);
        }
    }

    private void HandleTemporaryDamage(int amount, float duration)
    {
        // Start a new independent timer for every buff
        StartCoroutine(RemoveDamageAfterDelay(amount, duration));
    }

    private IEnumerator RemoveDamageAfterDelay(int amount, float duration)
    {
        // 1. Add the bonus immediately
        StatsManager.instance.UpdateDamage(amount, false);

        // 2. Wait for this specific item's duration
        yield return new WaitForSeconds(duration);

        // 3. Remove ONLY this item's specific bonus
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