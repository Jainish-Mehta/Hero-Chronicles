using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class AdventurerHandbookUI : MonoBehaviour
{
    public enum GuideSection
    {
        Controls = 0,
        Combat = 1,
        Magic = 2,
        Quests = 3,
        BagAndShop = 4,
        Bestiary = 5
    }

    [Header("Navigation Buttons (6 Sections)")]
    public Button[] sectionButtons;
    public Button closeButton;

    [Header("Content Display")]
    public TMP_Text sectionHeadingText;
    public TMP_Text sectionBodyText;
    public ScrollRect contentScrollRect;

    private GuideSection currentSection = GuideSection.Controls;

    private static readonly Color ActiveTabColor = new Color(1.00f, 0.92f, 0.62f, 1f);
    private static readonly Color InactiveTabColor = new Color(0.74f, 0.78f, 0.86f, 1f);

    private void Awake()
    {
        if (sectionButtons != null)
        {
            for (int i = 0; i < sectionButtons.Length; i++)
            {
                if (sectionButtons[i] == null) continue;
                int captured = i;
                sectionButtons[i].onClick.RemoveAllListeners();
                sectionButtons[i].onClick.AddListener(() => SelectSection((GuideSection)captured));
            }
        }

        if (closeButton != null)
        {
            closeButton.onClick.RemoveAllListeners();
            closeButton.onClick.AddListener(() =>
            {
                if (UIManager.Instance != null) UIManager.Instance.CloseAllMenus();
            });
        }
    }

    private void OnEnable()
    {
        RefreshContent();
    }

    public void SelectSection(GuideSection section)
    {
        currentSection = section;
        if (SFXManager.Instance != null) SFXManager.Instance.PlayUiClick();
        RefreshContent();
    }

    public void RefreshContent()
    {
        UpdateTabVisuals();

        if (sectionHeadingText != null)
            sectionHeadingText.text = GetSectionTitle(currentSection);

        if (sectionBodyText != null)
            sectionBodyText.text = GetSectionBody(currentSection);

        if (contentScrollRect != null)
        {
            Canvas.ForceUpdateCanvases();
            contentScrollRect.verticalNormalizedPosition = 1f;
        }
    }

    private void UpdateTabVisuals()
    {
        if (sectionButtons == null) return;
        for (int i = 0; i < sectionButtons.Length; i++)
        {
            if (sectionButtons[i] == null) continue;
            bool active = i == (int)currentSection;
            if (sectionButtons[i].targetGraphic != null)
                sectionButtons[i].targetGraphic.color = active ? ActiveTabColor : InactiveTabColor;
            sectionButtons[i].transform.localScale = active ? new Vector3(1.04f, 1.04f, 1f) : Vector3.one;
        }
    }

    private static string GetSectionTitle(GuideSection section)
    {
        switch (section)
        {
            case GuideSection.Controls:   return "GUIDE - BASICS & CONTROLS";
            case GuideSection.Combat:     return "WEAPONS, STATS & COMBAT";
            case GuideSection.Magic:      return "ELEMENTAL MAGIC & STATUS";
            case GuideSection.Quests:     return "QUESTS, WORLD MAP & TELEPORT";
            case GuideSection.BagAndShop: return "BAG, QUICK-USE & ECONOMY";
            case GuideSection.Bestiary:   return "ENEMIES, ELITES & WARLORD BOSS";
            default:                      return "GUIDE";
        }
    }

    private static string GetSectionBody(GuideSection section)
    {
        switch (section)
        {
            case GuideSection.Controls:
                return
                    "<color=#FFD966>MOVEMENT & INTERACTION</color>\n" +
                    "  - Move: <color=#8CE8FF>W A S D</color> / Arrow Keys (or Left Joystick on Mobile)\n" +
                    "  - Interact (Talk, Shop, Waypoint, Quest Board): <color=#8CE8FF>F</color> (or tap Interact prompt)\n" +
                    "  - Primary Attack: <color=#8CE8FF>Space</color> (or Bottom-Right Attack Button)\n" +
                    "  - Quick-Use Consumable (NRE): <color=#8CE8FF>V</color> (or Tap slot / Hold 0.35s to swap)\n\n" +
                    "<color=#FFD966>WEAPONS & MAGIC</color>\n" +
                    "  - Switch Weapons: <color=#8CE8FF>1</color> Sword   |   <color=#8CE8FF>2</color> Bow   |   <color=#8CE8FF>3</color> Spear\n" +
                    "  - Cast Magic: <color=#FF9966>Q</color> Fireball   |   <color=#7CE8FF>E</color> Ice Shard   |   <color=#FFF070>R</color> Thunder Drop\n\n" +
                    "<color=#FFD966>MENUS & NAVIGATION</color>\n" +
                    "  - <color=#8CE8FF>B</color> or <color=#8CE8FF>I</color> : Full-Screen Bag & Item Inspector\n" +
                    "  - <color=#8CE8FF>K</color> : Skill Tree     |     <color=#8CE8FF>C</color> : Character Stats\n" +
                    "  - <color=#8CE8FF>J</color> : Quest Log      |     <color=#8CE8FF>M</color> : Interactive World Map\n" +
                    "  - <color=#8CE8FF>H</color> : Guide          |     <color=#8CE8FF>Esc</color> : Close Menu / Settings";

            case GuideSection.Combat:
                return
                    "<color=#FFD966>THREE WEAPON STYLES</color>\n" +
                    "  - <color=#FFFFFF>Sword (Default):</color> Balanced close-range slashes with fast recovery.\n" +
                    "  - <color=#FFFFFF>Bow (Unlock in Skills):</color> Ranged arrows to kite elites and trigger camps safely.\n" +
                    "  - <color=#FFFFFF>Spear (Unlock in Skills):</color> Extended 1.5x melee reach for hitting across narrow gaps.\n\n" +
                    "<color=#FFD966>PROGRESSION & STATS</color>\n" +
                    "  - Every Level-Up grants <color=#6EFF9A>+5 Max HP</color>, <color=#FFD966>+0.6 Base Attack</color>, and <color=#FFD966>+1 Skill Point</color>.\n" +
                    "  - <color=#FFFFFF>Defence Formula:</color> Incoming damage is reduced by your Defence (always minimum 1).\n" +
                    "  - <color=#FFFFFF>Critical Hits:</color> Deal Crits in <color=#FFD966>Gold (e.g. 12)</color> based on Crit Chance & Crit Damage.\n" +
                    "  - <color=#FFFFFF>Passive Regen:</color> Slowly restores HP out of danger while alive.\n\n" +
                    "<color=#FFD966>DAMAGE NUMBER COLOR GUIDE</color>\n" +
                    "  - <color=#FFFFFF>White:</color> Physical Hit   |   <color=#FFD966>Gold:</color> Critical Hit   |   <color=#6EFF9A>+Green:</color> Heal\n" +
                    "  - <color=#FF7838>Orange:</color> Fire   |   <color=#7CE8FF>Cyan:</color> Ice   |   <color=#FFF070>Yellow:</color> Thunder   |   <color=#CC78FF>Purple:</color> Poison\n" +
                    "  - <color=#FF4D4D>-Red:</color> Damage taken by your hero.";

            case GuideSection.Magic:
                return
                    "<color=#FFD966>UNLOCKING & UPGRADING SPELLS</color>\n" +
                    "  - Open the <color=#8CE8FF>Skills Panel (K)</color> when the golden badge appears on the Top-Right Skills icon.\n" +
                    "  - Magic spells start dimmed on your HUD and unlock automatically at Rank 1.\n" +
                    "  - Higher stages unlock once the prerequisite tier reaches its max rank.\n\n" +
                    "<color=#FFD966>ELEMENTAL SKILLS (1.5s Global Cast Lock)</color>\n" +
                    "  - <color=#FF7838>Fireball [Q]:</color> Launches an explosive orb dealing high AOE Fire damage.\n" +
                    "  - <color=#7CE8FF>Ice Shard [E]:</color> Deals impact damage, freezes non-Boss foes, and inflicts 3 Chill DoT ticks.\n" +
                    "  - <color=#FFF070>Thunder Drop [R]:</color> Strikes the nearest enemy from above with AOE damage and Stun.\n" +
                    "  - <color=#CC78FF>Poison (Passive):</color> Applies damage-over-time and restores HP via Lifesteal.\n\n" +
                    "<color=#FFD966>COMBAT TIP</color>\n" +
                    "  - Spells automatically aim at the closest same-elevation enemy within range, or fire along your movement direction.";

            case GuideSection.Quests:
                return
                    "<color=#FFD966>FINDING & TRACKING QUESTS</color>\n" +
                    "  - Overhead markers above villagers: <color=#FFD966>Gold ! / ?</color> (Long or Mid Quest), <color=#5CE1FF>Blue ! / ?</color> (Quick or Regular Quest), <color=#CCCCCC>Grey ?</color> (In Progress).\n" +
                    "  - Open <color=#8CE8FF>Quest Log (J)</color> and press <color=#FFD966>TRACK</color> to display a golden search area on your World Map and Minimap.\n" +
                    "  - When your tracked objective is off the Minimap, follow the golden rim arrow around the compass ring.\n\n" +
                    "<color=#FFD966>WORLD MAP & FAST TRAVEL</color>\n" +
                    "  - Press <color=#8CE8FF>M</color> (or tap the Minimap) to open the zoomable, scrollable World Map.\n" +
                    "  - Walk near any grey Waypoint Tower to unlock it permanently, then tap any unlocked blue Waypoint on the World Map to <color=#8CE8FF>TELEPORT</color>.\n\n" +
                    "<color=#FFD966>ELEVATION & ESCORT QUESTS</color>\n" +
                    "  - Use stairs to climb onto high plateaus. Attacks and spells only strike foes on your current elevation.\n" +
                    "  - During Escort quests, stay close to your companion so they navigate bridges and clear enemies with you.";

            case GuideSection.BagAndShop:
                return
                    "<color=#FFD966>FULL-SCREEN BAG (UP TO 2000 PER STACK)</color>\n" +
                    "  - Press <color=#8CE8FF>B</color> or <color=#8CE8FF>I</color> to open your 12-slot Bag with your live Gold total in the top banner.\n" +
                    "  - Tap any slot to inspect exact healing/buff values in the right-hand Inspector, double-click (or press <color=#6EFF9A>USE ITEM</color>) to consume, or press <color=#FFD966>PIN TO QUICK-USE</color>.\n\n" +
                    "<color=#FFD966>NRE QUICK-USE SLOT [V]</color>\n" +
                    "  - Docked left of your bottom-center HP bar for instant mid-battle healing.\n" +
                    "  - <color=#FFFFFF>Tap (or press V):</color> Consumes 1 equipped item and starts its radial cooldown.\n" +
                    "  - <color=#FFFFFF>Hold (0.35s):</color> Opens the Quick-Pick strip above the slot to swap consumables without pausing.\n\n" +
                    "<color=#FFD966>VILLAGE SHOPS</color>\n" +
                    "  - Approach any Shop from any side and press <color=#8CE8FF>F</color> (or tap OPEN SHOP).\n" +
                    "  - Your Bag automatically docks on the left side: tap any item inside the docked Bag to sell it for 50% of its shop price.";

            case GuideSection.Bestiary:
                return
                    "<color=#FFD966>DYNAMIC WORLD SCALING</color>\n" +
                    "  - Enemies scale with your Player Level so every island stays rewarding as you grow stronger.\n" +
                    "  - If you retreat out of an enemy's aggro range for <color=#6EFF9A>5 seconds</color>, it clears debuffs and heals back to full HP.\n\n" +
                    "<color=#FFD966>ENEMY TIERS</color>\n" +
                    "  - <color=#FFFFFF>Torch Goblin (Normal):</color> 1.0x HP, 1.0x Damage, 1.0x EXP. Vulnerable to Knockback, Freeze, Slow, and Stun.\n" +
                    "  - <color=#FFD966>Elite Goblin (Crowned):</color> 2.5x HP, 2.0x Damage, 2.4x EXP, +5 Bonus Gold. <color=#FF9E8A>Immune to Knockback</color>. Moves at 75% player speed with fast swings.\n" +
                    "  - <color=#FF6B6B>Goblin Warlord (Boss):</color> 4.7x HP, 3.0x Damage, 6.0x EXP, +21 Bonus Gold. <color=#FF9E8A>Immune to Knockback, Freeze, Slow & Stun</color> (Ice still applies Chill DoT). Returns to its stronghold if left alone for 7 seconds.\n\n" +
                    "<color=#FFD966>SAVING & SURVIVAL</color>\n" +
                    "  - Your world auto-saves silently after quests, level-ups, waypoints, and shop visits. If defeated, you respawn cleanly at the sanctuary respawn point.";

            default:
                return "";
        }
    }
}