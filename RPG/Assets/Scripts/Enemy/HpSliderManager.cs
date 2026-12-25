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
        // Keep world X scale strictly positive so HP always drains right-to-left even when enemy flips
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
        if (enemyHealth == null || hpSlider == null) return;

        hpSlider.direction = Slider.Direction.LeftToRight;
        hpSlider.minValue = 0f;
        hpSlider.maxValue = Mathf.Max(1, enemyHealth.maxHealth);
        hpSlider.value = Mathf.Clamp(currentHealth, 0, enemyHealth.maxHealth);
    }

    public void NormalizeSliderLayout()
    {
        if (hpSlider == null) return;

        hpSlider.direction = Slider.Direction.LeftToRight;
        hpSlider.handleRect = null;

        // Ensure slider and fill scales are positive so LeftToRight isn't mirrored
        Vector3 sliderScale = hpSlider.transform.localScale;
        hpSlider.transform.localScale = new Vector3(Mathf.Abs(sliderScale.x), Mathf.Abs(sliderScale.y), sliderScale.z);

        Transform handleArea = hpSlider.transform.Find("Handle Slide Area");
        if (handleArea != null) handleArea.gameObject.SetActive(false);

        Transform fillAreaTr = hpSlider.transform.Find("Fill Area");
        if (fillAreaTr is RectTransform fillAreaRect)
        {
            fillAreaRect.localScale = Vector3.one;
            fillAreaRect.anchorMin = new Vector2(0f, 0.25f);
            fillAreaRect.anchorMax = new Vector2(1f, 0.75f);
            fillAreaRect.offsetMin = Vector2.zero;
            fillAreaRect.offsetMax = Vector2.zero;
        }

        if (hpSlider.fillRect != null)
        {
            hpSlider.fillRect.localScale = Vector3.one;
            hpSlider.fillRect.pivot = new Vector2(0.5f, 0.5f);
            hpSlider.fillRect.anchorMin = Vector2.zero;
            hpSlider.fillRect.anchorMax = Vector2.one;
            hpSlider.fillRect.offsetMin = Vector2.zero;
            hpSlider.fillRect.offsetMax = Vector2.zero;

            Image fillImg = hpSlider.fillRect.GetComponent<Image>();
            if (fillImg != null) fillImg.fillAmount = 1f;
        }
    }
}