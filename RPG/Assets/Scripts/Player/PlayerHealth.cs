using UnityEngine;
using TMPro;
using System.Collections;
using System.Collections.Generic;

public class PlayerHealth : MonoBehaviour
{
    public TMP_Text healthText;
    public Animator hpAnim;

    void Start()
    {
        StatsManager.instance.currentHealth = StatsManager.instance.maxHealth;
        healthText.text = "HP: " + StatsManager.instance.currentHealth.ToString() + "/" + StatsManager.instance.maxHealth.ToString();
    }

    public void changeHealth(int amount)
    {
        StatsManager.instance.currentHealth += amount;
        hpAnim.Play("HP UI");
        healthText.text = "HP: " + StatsManager.instance.currentHealth.ToString() + "/" + StatsManager.instance.maxHealth.ToString();
        if (StatsManager.instance.currentHealth <=0)
        {
            gameObject.SetActive(false);
        }
    }
}
