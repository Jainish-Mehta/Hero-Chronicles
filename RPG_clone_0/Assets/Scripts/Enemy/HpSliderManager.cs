using UnityEngine;
using UnityEngine.UI;

public class HpSliderManager : MonoBehaviour
{
    public Slider hpSlider;
    public EnemyHealth enemyHealth;

    void Start()
    {
        if (enemyHealth != null && hpSlider != null)
        {
            hpSlider.maxValue = enemyHealth.maxHealth;
            hpSlider.value = enemyHealth.currentHealth;
        }
    }
    
    public void RefreshSlider(int currentHealth)
    {
        if (enemyHealth != null && hpSlider != null)
        {
            hpSlider.value = currentHealth;
        }
    }
}
