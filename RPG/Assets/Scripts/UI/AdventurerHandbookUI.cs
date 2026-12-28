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
            case GuideSection.Combat:     return "WEAPONS, GEAR & STATS";
            case GuideSection.Magic:      return "COMBAT ENERGY & MAGIC";
            case GuideSection.Quests:     return "ISLANDS, QUESTS & FAST TRAVEL";
            case GuideSection.BagAndShop: return "4-TAB BAG, QUICK-USE & SHOPS";
            case GuideSection.Bestiary:   return "ENEMIES, BRACKETS & SURVIVAL";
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
                    "  - <color=#8CE8FF>B</color> or <color=#8CE8FF>I</color> : 4-Tab Bag, Equipped Gear Bar & Inspector\n" +
                    "  - <color=#8CE8FF>K</color> : Skill Tree     |     <color=#8CE8FF>C</color> : Character Stats\n" +
                    "  - <color=#8CE8FF>J</color> : Quest Log      |     <color=#8CE8FF>M</color> : Interactive World Map\n" +
                    "  - <color=#8CE8FF>H</color> : Guide          |     <color=#8CE8FF>Esc</color> : Close Menu / Settings";

            case GuideSection.Combat:
                return
                    "<color=#FFD966>WEAPONS & 8-SLOT EQUIPMENT</color>\n" +
                    "  - <color=#FFFFFF>3 Weapon Slots ([1] Sword, [2] Bow, [3] Spear):</color> Only the weapon you are actively wielding contributes its stats.\n" +
                    "  - <color=#FFFFFF>5 Gear Slots (Crest, Bracers, Boots, Armour, Crown):</color> Always active once equipped.\n" +
                    "  - <color=#FFFFFF>Clean Stat Layers:</color> Base Stats + Equipment + Timed Food Buffs (5 min non-stacking; Vitality Brew 60s).\n\n" +
                    "<color=#FFD966>PROGRESSION & STATS</color>\n" +
                    "  - Every Level-Up grants <color=#6EFF9A>+5 Max Health</color>, <color=#FFD966>+0.6 Base Attack</color>, and <color=#FFD966>+1 Skill Point</color>.\n" +
                    "  - <color=#FFFFFF>Defence Formula:</color> Incoming damage is reduced by your Defence (always minimum 1).\n" +
                    "  - <color=#FFFFFF>Critical Hits:</color> Deal Crits in <color=#FFD966>Gold (e.g. 12)</color> based on Crit Chance & Crit Damage.\n\n" +
                    "<color=#FFD966>DAMAGE NUMBER COLOR GUIDE</color>\n" +
                    "  - <color=#FFFFFF>White:</color> Physical Hit   |   <color=#FFD966>Gold:</color> Critical Hit   |   <color=#6EFF9A>+Green:</color> Heal\n" +
                    "  - <color=#FF7838>Orange:</color> Fire   |   <color=#7CE8FF>Cyan:</color> Ice   |   <color=#FFF070>Yellow:</color> Thunder   |   <color=#CC78FF>Purple:</color> Poison\n" +
                    "  - <color=#FF4D4D>-Red:</color> Damage taken by your hero.";

            case GuideSection.Magic:
                return
                    "<color=#FFD966>100 COMBAT ENERGY POOL</color>\n" +
                    "  - Spells draw from a shared <color=#7CE8FF>100 Energy</color> bar above your HP bar (1.25s global cast lock).\n" +
                    "  - <color=#FFFFFF>Passive Trickle:</color> +2 Energy/sec while unpaused.\n" +
                    "  - <color=#FFFFFF>Weapon-Hit Recharge:</color> <color=#8CE8FF>+14E</color> Sword/Spear hit, <color=#8CE8FF>+10E</color> Bow arrow hit.\n" +
                    "  - <color=#FFFFFF>Kill Bonus:</color> <color=#6EFF9A>+12E</color> Normal, <color=#FFD966>+20E</color> Elite, <color=#FF6B6B>+35E</color> Boss.\n\n" +
                    "<color=#FFD966>ELEMENTAL SPELLS (COSTS & COOLDOWNS)</color>\n" +
                    "  - <color=#FF7838>Fireball [Q] (35E | 6s-5s CD):</color> Explosive orb dealing high AOE Fire damage.\n" +
                    "  - <color=#7CE8FF>Ice Shard [E] (40E | 9s-8s CD):</color> Impact damage, freezes non-Boss foes, and inflicts 3 Chill ticks.\n" +
                    "  - <color=#FFF070>Thunder Drop [R] (45E | 8s-7s CD):</color> Strikes nearest foe from above with AOE damage and Stun.\n" +
                    "  - <color=#CC78FF>Poison (Passive):</color> Applies damage-over-time and restores HP via Lifesteal.";

            case GuideSection.Quests:
                return
                    "<color=#FFD966>THE SEVEN ISLANDS</color>\n" +
                    "  - <color=#FFFFFF>Hearthvale Crossing</color> (Center-West Village)  |  <color=#FFFFFF>Sunwashed Sands</color> (NW Coast)\n" +
                    "  - <color=#FFFFFF>Redfang Camp</color> (East Stronghold)  |  <color=#FFFFFF>Windspire Isle</color> (NE Floating Isle)\n" +
                    "  - <color=#FFFFFF>Stormridge</color> (SE Highlands)  |  <color=#FFFFFF>Shattered Skyreach</color> (Far SE Floating Isle)\n" +
                    "  - <color=#FFFFFF>Tidewatch Port</color> (SW Harbour & Elite Grounds)\n\n" +
                    "<color=#FFD966>QUEST MARKERS & TRACKING</color>\n" +
                    "  - Overhead markers: <color=#FFD966>Gold ! / ?</color> (Long or Mid Quest), <color=#5CE1FF>Blue ! / ?</color> (Quick or Regular Quest), <color=#CCCCCC>Grey ?</color> (In Progress).\n" +
                    "  - Open <color=#8CE8FF>Quest Log [J]</color> and press <color=#FFD966>TRACK</color> to mark the target area on your World Map and Minimap.\n\n" +
                    "<color=#FFD966>FAST TRAVEL & ESCORTS</color>\n" +
                    "  - Walk near any grey Waypoint Tower to unlock it permanently, then press <color=#8CE8FF>F</color> (or <color=#8CE8FF>M</color>) to <color=#8CE8FF>TELEPORT</color>.\n" +
                    "  - During Escort quests, stay close to your companion so they cross bridges and plateaus safely with you.";

            case GuideSection.BagAndShop:
                return
                    "<color=#FFD966>4-TAB BAG (48 SLOTS) & EQUIPPED GEAR BAR</color>\n" +
                    "  - Press <color=#8CE8FF>B</color> or <color=#8CE8FF>I</color> to browse <color=#FFD966>ITEMS</color>, <color=#FFD966>WEAPONS</color>, <color=#FFD966>GEAR</color>, and <color=#FFD966>MATS</color> (consumables stack up to 2000).\n" +
                    "  - Tap any item to inspect stats and green/red gear comparisons; double-click to equip or consume.\n" +
                    "  - Click any of the 8 slots on the top Equipped Gear Bar to inspect or double-click to unequip.\n\n" +
                    "<color=#FFD966>QUICK-USE SLOT [V] (CONSUMABLES ONLY)</color>\n" +
                    "  - Docked left of your HP bar for instant mid-battle healing and food buffs.\n" +
                    "  - <color=#FFFFFF>Tap (or press V):</color> Uses 1 pinned consumable.  <color=#FFFFFF>Hold (0.35s):</color> Opens the Quick-Pick swap strip.\n\n" +
                    "<color=#FFD966>REGIONAL BUY-ONLY SHOPS</color>\n" +
                    "  - Visit <color=#FFFFFF>Hearthvale Shop</color> (Hearthvale Crossing) and <color=#FFFFFF>Stormridge Shop</color> (Stormridge) and press <color=#8CE8FF>F</color>.\n" +
                    "  - Regional shops are <color=#FFD966>Buy-Only</color> with unique regional food, weapons, and armour.";

            case GuideSection.Bestiary:
                return
                    "<color=#FFD966>WORLD BRACKET SCALING & ANTI-KITE REGEN</color>\n" +
                    "  - Normal goblins match your Player Level. Elites and Bosses scale in world brackets (<color=#FF615C>Lv. 20 / 40 / 60</color> per 10 player levels).\n" +
                    "  - Damaged enemies regenerate <color=#6EFF9A>5% Max Health/s</color> after <color=#FFD966>4.5 seconds</color> without taking a hit.\n" +
                    "  - Retreating out of aggro range for <color=#6EFF9A>5 seconds</color> clears debuffs and heals the enemy back to full.\n\n" +
                    "<color=#FFD966>ENEMY TIERS</color>\n" +
                    "  - <color=#FFFFFF>Torch Goblin (Normal):</color> Vulnerable to Knockback, Freeze, Slow, and Stun.\n" +
                    "  - <color=#FFD966>Elite Goblin (Crowned):</color> High HP & Damage, bonus Gold. <color=#FF9E8A>Immune to Knockback</color>.\n" +
                    "  - <color=#FF6B6B>Goblin Warlord (Boss):</color> Stronghold boss with high EXP & Gold. <color=#FF9E8A>Immune to Knockback, Freeze, Slow & Stun</color> (Ice still applies Chill DoT).\n\n" +
                    "<color=#FFD966>SAVING & SURVIVAL</color>\n" +
                    "  - Your world auto-saves silently (including 4-tab Bag, 8 equipped slots, and real-clock food buff timers).";

            default:
                return "";
        }
    }
}