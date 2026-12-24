using UnityEngine;
using UnityEngine.UI;

public class HpSliderManager : MonoBehaviour
{
    public Slider hpSlider;
    public EnemyHealth enemyHealth;

    private void Awake()
    {
        if (enemyHealth == null) enemyHealth = GetComponentInParent<EnemyHealth>();
        if (hpSlider == null) hpSlider = GetComponentInChildren<Slider>(true);
    }

    private void Start()
    {
        if (enemyHealth != null)
            RefreshSlider(enemyHealth.currentHealth);
    }

    public void RefreshSlider(int currentHealth)
    {
        if (enemyHealth != null && hpSlider != null)
        {
            hpSlider.maxValue = enemyHealth.maxHealth;
            hpSlider.value = Mathf.Clamp(currentHealth, 0, enemyHealth.maxHealth);
        }
    }
}
