using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Enhances visual contrast between locked and unlocked HUD icons:
/// - AbilityMode: makes locked magic icons & frames clearly dull/desaturated until unlocked.
/// - CharacterMode: keeps locked character buttons dull and boosts brightness of unlocked
///   character portraits using an additive luminance overlay pass.
/// </summary>
[DisallowMultipleComponent]
public class AbilityAndCharIconPolish : MonoBehaviour
{
    public enum SlotMode
    {
        Ability = 0,
        Character = 1
    }

    public SlotMode mode = SlotMode.Character;

    [Header("Character Slot Settings")]
    public Player_ChangeEquipment.WeaponType weaponType = Player_ChangeEquipment.WeaponType.Sword;

    [Header("Ability Slot Settings")]
    public SkillCategory abilityCategory = SkillCategory.FireMagic;

    [Header("Target References (Auto-Resolved if Empty)")]
    public Image iconImage;
    public Image frameImage;

    [Header("Locked / Unlocked Styling")]
    public Color lockedIconColor = new Color(0.16f, 0.17f, 0.20f, 0.46f);
    public Color lockedFrameColor = new Color(0.45f, 0.47f, 0.52f, 0.72f);
    [Range(0f, 0.8f)] public float unlockedCharBrightBoost = 0.28f;
    [Range(0f, 0.8f)] public float activeCharBrightBoost = 0.42f;

    private static Material cachedAdditiveMat;
    private Image brightenOverlay;
    private Color originalFrameColor = Color.white;
    private bool capturedFrameColor;
    private Player_ChangeEquipment cachedEquip;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        cachedAdditiveMat = null;
    }

    private void Awake()
    {
        ResolveTargets();
        if (frameImage != null && !capturedFrameColor)
        {
            originalFrameColor = frameImage.color;
            capturedFrameColor = true;
        }
        if (mode == SlotMode.Character)
            EnsureBrightenOverlay();
    }

    private void LateUpdate()
    {
        ResolveTargets();
        if (iconImage == null) return;

        if (mode == SlotMode.Ability)
            ApplyAbilityState();
        else
            ApplyCharacterState();
    }

    private void ResolveTargets()
    {
        if (frameImage == null)
            frameImage = GetComponent<Image>();

        if (iconImage == null)
        {
            Image[] imgs = GetComponentsInChildren<Image>(true);
            for (int i = 0; i < imgs.Length; i++)
            {
                Image img = imgs[i];
                if (img == null || img == frameImage) continue;
                string n = img.gameObject.name;
                if (n.IndexOf("Overlay", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Lock", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Cooldown", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Glow", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Brighten", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;
                iconImage = img;
                break;
            }
            if (iconImage == null) iconImage = frameImage;
        }

        if (mode == SlotMode.Character && cachedEquip == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) cachedEquip = p.GetComponent<Player_ChangeEquipment>();
        }
    }

    private void ApplyAbilityState()
    {
        bool unlocked = IsAbilityUnlocked();
        if (!unlocked)
        {
            iconImage.color = lockedIconColor;
            if (frameImage != null && frameImage != iconImage)
                frameImage.color = lockedFrameColor;
        }
        else
        {
            if (frameImage != null && frameImage != iconImage && capturedFrameColor)
                frameImage.color = originalFrameColor;
        }
    }

    private void ApplyCharacterState()
    {
        bool unlocked = IsCharacterUnlocked(out bool isActive);

        if (!unlocked)
        {
            iconImage.color = lockedIconColor;
            if (frameImage != null && frameImage != iconImage)
                frameImage.color = lockedFrameColor;
            if (brightenOverlay != null && brightenOverlay.gameObject.activeSelf)
                brightenOverlay.gameObject.SetActive(false);
            return;
        }

        // Unlocked character: pure full-brightness white + crisp additive luminance boost!
        iconImage.color = Color.white;
        if (frameImage != null && frameImage != iconImage && capturedFrameColor)
            frameImage.color = isActive ? Color.white : Color.Lerp(originalFrameColor, Color.white, 0.5f);

        EnsureBrightenOverlay();
        if (brightenOverlay != null)
        {
            brightenOverlay.sprite = iconImage.sprite;
            brightenOverlay.preserveAspect = iconImage.preserveAspect;
            float boost = isActive ? activeCharBrightBoost : unlockedCharBrightBoost;
            brightenOverlay.color = new Color(1f, 0.99f, 0.95f, boost);
            if (!brightenOverlay.gameObject.activeSelf)
                brightenOverlay.gameObject.SetActive(true);
        }
    }

    private bool IsAbilityUnlocked()
    {
        if (StatsManager.instance == null) return false;
        switch (abilityCategory)
        {
            case SkillCategory.FireMagic:    return StatsManager.instance.fireMagicRank > 0;
            case SkillCategory.IceMagic:     return StatsManager.instance.iceMagicRank > 0;
            case SkillCategory.ThunderMagic: return StatsManager.instance.thunderMagicRank > 0;
            default:                         return true;
        }
    }

    private bool IsCharacterUnlocked(out bool isActive)
    {
        isActive = false;
        if (cachedEquip == null)
        {
            isActive = weaponType == Player_ChangeEquipment.WeaponType.Sword;
            return isActive;
        }

        isActive = cachedEquip.currentWeapon == weaponType;
        switch (weaponType)
        {
            case Player_ChangeEquipment.WeaponType.Sword: return true;
            case Player_ChangeEquipment.WeaponType.Bow:   return cachedEquip.bowUnlocked;
            case Player_ChangeEquipment.WeaponType.Spear: return cachedEquip.spearUnlocked;
            default:                                      return true;
        }
    }

    private void EnsureBrightenOverlay()
    {
        if (brightenOverlay != null || iconImage == null) return;

        Transform existing = iconImage.transform.Find("UnlockedBrightenOverlay");
        GameObject ovObj;
        if (existing != null)
        {
            ovObj = existing.gameObject;
        }
        else
        {
            ovObj = new GameObject("UnlockedBrightenOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            ovObj.transform.SetParent(iconImage.transform, false);
            ovObj.layer = iconImage.gameObject.layer;
        }

        RectTransform rt = ovObj.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.localScale = Vector3.one;

        Image img = ovObj.GetComponent<Image>();
        img.sprite = iconImage.sprite;
        img.preserveAspect = iconImage.preserveAspect;
        img.raycastTarget = false;

        Material addMat = GetOrCreateAdditiveMaterial();
        if (addMat != null)
            img.material = addMat;

        brightenOverlay = img;
        ovObj.SetActive(false);
    }

    private static Material GetOrCreateAdditiveMaterial()
    {
        if (cachedAdditiveMat != null) return cachedAdditiveMat;
        Shader sh = Shader.Find("Dungeon/UIAdditiveBrighten");
        if (sh == null) sh = Resources.Load<Shader>("Shaders/UIAdditiveBrighten");
        if (sh != null)
        {
            cachedAdditiveMat = new Material(sh);
            cachedAdditiveMat.hideFlags = HideFlags.HideAndDontSave;
        }
        return cachedAdditiveMat;
    }
}
