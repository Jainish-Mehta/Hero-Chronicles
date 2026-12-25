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
        NormalizeSliderLayout();
    }

    private void Start()
    {
        if (enemyHealth != null)
            RefreshSlider(enemyHealth.currentHealth);
    }

    private void LateUpdate()
    {
        // Keep HP bar draining cleanly left-to-right even when enemy flips localScale.x = -1
        if (transform.parent == null) return;
        float parentSign = transform.parent.lossyScale.x < 0f ? -1f : 1f;
        Vector3 ls = transform.localScale;
        float absX = Mathf.Abs(ls.x);
        if (absX > 0f && !Mathf.Approximately(ls.x, absX * parentSign))
        {
            transform.localScale = new Vector3(absX * parentSign, ls.y, ls.z);
        }
    }

    public void RefreshSlider(int currentHealth)
    {
        if (enemyHealth != null && hpSlider != null)
        {
            hpSlider.minValue = 0f;
            hpSlider.maxValue = Mathf.Max(1, enemyHealth.maxHealth);
            hpSlider.value = Mathf.Clamp(currentHealth, 0, enemyHealth.maxHealth);
        }
    }

    public void NormalizeSliderLayout()
    {
        if (hpSlider == null) return;

        hpSlider.handleRect = null;

        Transform handleArea = hpSlider.transform.Find("Handle Slide Area");
        if (handleArea != null) handleArea.gameObject.SetActive(false);

        Transform fillAreaTr = hpSlider.transform.Find("Fill Area");
        if (fillAreaTr is RectTransform fillAreaRect)
        {
            fillAreaRect.anchorMin = new Vector2(0f, 0.25f);
            fillAreaRect.anchorMax = new Vector2(1f, 0.75f);
            fillAreaRect.offsetMin = Vector2.zero;
            fillAreaRect.offsetMax = Vector2.zero;
        }

        if (hpSlider.fillRect != null)
        {
            hpSlider.fillRect.pivot = new Vector2(0.5f, 0.5f);
            hpSlider.fillRect.offsetMin = Vector2.zero;
            hpSlider.fillRect.offsetMax = Vector2.zero;

            Image fillImg = hpSlider.fillRect.GetComponent<Image>();
            if (fillImg != null) fillImg.fillAmount = 1f;
        }
    }
}