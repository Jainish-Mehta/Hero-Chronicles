using UnityEngine;
using System.Collections;

public class UseItem : MonoBehaviour
{
    private Coroutine damageTimer;
    private Coroutine speedTimer;

    public void ApplyItemEffect(ItemSO itemSO)
    {
        if (itemSO.currentHealth > 0)
            StatsManager.instance.UpdateHealth(itemSO.currentHealth);

        if (itemSO.maxHealth > 0)
            StatsManager.instance.UpdateMaxHealth(itemSO.maxHealth);

        if (itemSO.damage > 0)
        {
            if (itemSO.duration <= 0)
            {
                StatsManager.instance.UpdateDamage(itemSO.damage);
                Debug.Log($"Permanent Damage Buff added: +{itemSO.damage}");
            }
            else
            {
                HandleTemporaryDamage(itemSO.damage, itemSO.duration);
            }
        }

        if (itemSO.speed > 0)
        {
            if (itemSO.duration <= 0)
            {
                StatsManager.instance.UpdateSpeed(itemSO.speed);
            }
            else
            {
                HandleTemporarySpeed(itemSO.speed, itemSO.duration);
            }
        }
    }

    private void HandleTemporaryDamage(float amount, float duration)
    {
        if (damageTimer != null)
        {
            StopCoroutine(damageTimer);
        }
        else
        {
            StatsManager.instance.UpdateDamage(amount);
        }

        damageTimer = StartCoroutine(RemoveDamageAfterDelay(amount, duration));
    }

    private IEnumerator RemoveDamageAfterDelay(float amount, float duration)
    {
        yield return new WaitForSeconds(duration);

        StatsManager.instance.UpdateDamage(-amount);
        damageTimer = null;
        Debug.Log("Temporary Damage Buff expired.");
    }

    private void HandleTemporarySpeed(float amount, float duration)
    {
        if (speedTimer != null) StopCoroutine(speedTimer);
        else StatsManager.instance.UpdateSpeed(amount);

        speedTimer = StartCoroutine(RemoveSpeedAfterDelay(amount, duration));
    }

    private IEnumerator RemoveSpeedAfterDelay(float amount, float duration)
    {
        yield return new WaitForSeconds(duration);
        StatsManager.instance.UpdateSpeed(-amount);
        speedTimer = null;
    }
}