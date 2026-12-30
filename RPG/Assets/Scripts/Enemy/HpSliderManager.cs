using UnityEngine;
using UnityEngine.UI;

public class HpSliderManager : MonoBehaviour
{
    public Slider hpSlider;
    public EnemyHealth enemyHealth;

    [Tooltip("Replaces stretched rounded UISprite on Fill/Background with crisp solid rectangles.")]
    public bool useSolidFlatBar = true;

    private Image fillImage;

    private void Awake()
    {
        if (enemyHealth == null) enemyHealth = GetComponentInParent<EnemyHealth>();
        if (hpSlider == null) hpSlider = GetComponentInChildren<Slider>(true);
        NormalizeSliderLayout();
    }

    private void OnEnable()
    {
        SyncFromEnemyHealth();
    }

    private void Start()
    {
        NormalizeSliderLayout();
        SyncFromEnemyHealth();
    }

    private void LateUpdate()
    {
        // 1. Keep world X scale strictly positive so HP always drains right-to-left even when enemy flips
        if (transform.parent != null)
        {
            float parentSign = transform.parent.lossyScale.x < 0f ? -1f : 1f;
            Vector3 ls = transform.localScale;
            float absX = Mathf.Abs(ls.x);
            if (absX > 0f && !Mathf.Approximately(ls.x, absX * parentSign))
            {
                transform.localScale = new Vector3(absX * parentSign, ls.y, ls.z);
            }
        }

        // 2. Self-heal slider so clone HP bars can never drift from EnemyHealth
        if (enemyHealth != null && hpSlider != null)
        {
            int expectedMax = Mathf.Max(1, enemyHealth.maxHealth);
            int expectedVal = Mathf.Clamp(enemyHealth.currentHealth, 0, expectedMax);
            if (!Mathf.Approximately(hpSlider.maxValue, expectedMax) ||
                !Mathf.Approximately(hpSlider.value, expectedVal))
            {
                RefreshSlider(expectedVal);
            }
        }
    }

    private void SyncFromEnemyHealth()
    {
        if (enemyHealth == null || hpSlider == null) return;

        int hp = (!enemyHealth.IsDead && enemyHealth.currentHealth <= 0 && enemyHealth.maxHealth > 0)
            ? enemyHealth.maxHealth
            : enemyHealth.currentHealth;

        RefreshSlider(hp);
    }

    public void RefreshSlider(int currentHealth)
    {
        if (enemyHealth == null || hpSlider == null) return;

        int maxHp = Mathf.Max(1, enemyHealth.maxHealth);
        int clampedHp = Mathf.Clamp(currentHealth, 0, maxHp);
        float ratio = (float)clampedHp / maxHp;

        hpSlider.direction = Slider.Direction.LeftToRight;
        hpSlider.minValue = 0f;
        hpSlider.maxValue = maxHp;
        hpSlider.SetValueWithoutNotify(clampedHp);

        if (hpSlider.fillRect != null)
        {
            hpSlider.fillRect.anchorMin = Vector2.zero;
            hpSlider.fillRect.anchorMax = new Vector2(ratio, 1f);
            hpSlider.fillRect.offsetMin = Vector2.zero;
            hpSlider.fillRect.offsetMax = Vector2.zero;

            if (fillImage == null)
                fillImage = hpSlider.fillRect.GetComponent<Image>();

            if (fillImage != null)
                fillImage.enabled = clampedHp > 0;
        }
    }

    public void NormalizeSliderLayout()
    {
        Canvas hpCanvas = GetComponent<Canvas>();
        if (hpCanvas == null) hpCanvas = GetComponentInParent<Canvas>();
        if (hpCanvas != null && hpCanvas.renderMode == RenderMode.WorldSpace && hpCanvas.sortingOrder < 25)
        {
            hpCanvas.overrideSorting = true;
            hpCanvas.sortingOrder = 25;
        }

        if (hpSlider == null) return;

        hpSlider.direction = Slider.Direction.LeftToRight;
        hpSlider.handleRect = null;

        Vector3 sliderScale = hpSlider.transform.localScale;
        hpSlider.transform.localScale = new Vector3(Mathf.Abs(sliderScale.x), Mathf.Abs(sliderScale.y), sliderScale.z);

        Transform handleArea = hpSlider.transform.Find("Handle Slide Area");
        if (handleArea != null) handleArea.gameObject.SetActive(false);

        RectTransform bgRect = hpSlider.transform.Find("Background") as RectTransform;
        if (useSolidFlatBar && bgRect != null)
        {
            Image bgImg = bgRect.GetComponent<Image>();
            if (bgImg != null)
            {
                bgImg.sprite = null;
                bgImg.type = Image.Type.Simple;
            }
        }

        // Align Fill Area pixel-for-pixel with Background
        RectTransform fillAreaRect = hpSlider.fillRect != null
            ? hpSlider.fillRect.parent as RectTransform
            : hpSlider.transform.Find("Fill Area") as RectTransform;

        if (fillAreaRect != null && fillAreaRect != hpSlider.transform)
        {
            fillAreaRect.localScale = Vector3.one;
            if (bgRect != null)
            {
                fillAreaRect.anchorMin = bgRect.anchorMin;
                fillAreaRect.anchorMax = bgRect.anchorMax;
                fillAreaRect.offsetMin = bgRect.offsetMin;
                fillAreaRect.offsetMax = bgRect.offsetMax;
            }
            else
            {
                fillAreaRect.anchorMin = new Vector2(0f, 0.25f);
                fillAreaRect.anchorMax = new Vector2(1f, 0.75f);
                fillAreaRect.offsetMin = Vector2.zero;
                fillAreaRect.offsetMax = Vector2.zero;
            }
        }

        if (hpSlider.fillRect != null)
        {
            hpSlider.fillRect.localScale = Vector3.one;
            hpSlider.fillRect.pivot = new Vector2(0.5f, 0.5f);
            hpSlider.fillRect.anchorMin = Vector2.zero;
            hpSlider.fillRect.anchorMax = Vector2.one;
            hpSlider.fillRect.offsetMin = Vector2.zero;
            hpSlider.fillRect.offsetMax = Vector2.zero;

            fillImage = hpSlider.fillRect.GetComponent<Image>();
            if (fillImage != null)
            {
                if (useSolidFlatBar && fillImage.sprite != null && fillImage.sprite.name == "UISprite")
                    fillImage.sprite = null;

                fillImage.type = Image.Type.Simple;
            }

        }
    }
}