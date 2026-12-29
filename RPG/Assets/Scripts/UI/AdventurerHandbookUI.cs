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
            case GuideSection.Combat:     return "WEAPONS, DEFENCE & LEVELING";
            case GuideSection.Magic:      return "COMBAT ENERGY & SKILL TREE";
            case GuideSection.Quests:     return "ISLANDS, TRIALS & SMART TRACKING";
            case GuideSection.BagAndShop: return "BAG, MERGE ENHANCE & MERCHANTS";
            case GuideSection.Bestiary:   return "ENEMIES, ELITES & BOSS BRACKETS";
            default:                      return "GUIDE";
        }
    }

    private static string GetSectionBody(GuideSection section)
    {
        switch (section)
        {
            case GuideSection.Controls:
                return
                    "<color=#FFD966>MOVEMENT & UNIFIED INTERACT</color>\n" +
                    "  - Move: <color=#8CE8FF>W A S D</color> / Arrow Keys (or Left Joystick on Mobile)\n" +
                    "  - Interact (NPCs, Shops, Merchants, Waypoint Teleport): <color=#8CE8FF>F</color> (or tap prompt)\n" +
                    "  - Primary Attack: <color=#8CE8FF>Space</color> (or Bottom-Right Attack Button)\n" +
                    "  - Quick-Use Consumable (NRE): <color=#8CE8FF>V</color> (Tap to consume / Hold 0.35s to swap)\n\n" +
                    "<color=#FFD966>WEAPONS & MAGIC</color>\n" +
                    "  - Switch Weapons: <color=#8CE8FF>1</color> Sword   |   <color=#8CE8FF>2</color> Bow   |   <color=#8CE8FF>3</color> Spear\n" +
                    "  - Cast Magic: <color=#FF9966>Q</color> Fireball   |   <color=#7CE8FF>E</color> Ice Shard   |   <color=#FFF070>R</color> Thunder Drop\n\n" +
                    "<color=#FFD966>MENUS & NAVIGATION</color>\n" +
                    "  - <color=#8CE8FF>B</color> or <color=#8CE8FF>I</color> : Scrollable 4-Tab Bag (144 Slots), Merge & Equipped Gear\n" +
                    "  - <color=#8CE8FF>K</color> : Skill Tree     |     <color=#8CE8FF>C</color> : Character Stats\n" +
                    "  - <color=#8CE8FF>J</color> : Quest Log      |     <color=#8CE8FF>M</color> : Interactive World Map\n" +
                    "  - <color=#8CE8FF>H</color> : Guide          |     <color=#8CE8FF>Esc</color> : Close Menu / Shop / Settings";

            case GuideSection.Combat:
                return
                    "<color=#FFD966>THREE WEAPON STYLES (AUTO-SWAPPED STATS)</color>\n" +
                    "  - <color=#FFFFFF>Sword [1]:</color> Fast slashes (<color=#7CE8FF>+14 Energy</color>/hit).  <color=#FFFFFF>Bow [2]:</color> Ranged (<color=#7CE8FF>+10 Energy</color>/hit).  <color=#FFFFFF>Spear [3]:</color> Reach (<color=#7CE8FF>+14 Energy</color>/hit).\n" +
                    "  - Only the weapon currently in hand contributes weapon stats; all 5 Gear slots apply continuously.\n\n" +
                    "<color=#FFD966>LEVELING, HYBRID DEFENCE & SKILL POINTS</color>\n" +
                    "  - Level-Up grants <color=#6EFF9A>+5 Max Health</color>, <color=#FFD966>+0.6 Base DMG</color>, <color=#9BD4FF>+1 Base DEF every 4 levels</color> (Lv.4, 8, 12...), and bracket SP (<color=#FFD966>+1 / +2 / +3 SP</color>).\n" +
                    "  - <color=#FFFFFF>Hybrid Defence:</color> Smoothly reduces both small hits and heavy Boss strikes (minimum 1 DMG).\n" +
                    "  - <color=#FFFFFF>Healing Scaling:</color> Food & potions heal <color=#6EFF9A>Flat + % of your Base Max Health</color>, scaling naturally as you level.\n" +
                    "  - <color=#FFFFFF>EXP Curve:</color> Ramps at <color=#FFB86C>2x (Lv.6+)</color>, <color=#FFB86C>2.6x (Lv.11+)</color>, and <color=#FFB86C>3.2x (Lv.21+)</color>.\n\n" +
                    "<color=#FFD966>DAMAGE NUMBER COLOR GUIDE</color>\n" +
                    "  - <color=#FFFFFF>White:</color> Physical  |  <color=#FFD966>Gold:</color> Crit  |  <color=#6EFF9A>+Green:</color> Heal  |  <color=#FF4D4D>-Red:</color> Damage Taken\n" +
                    "  - <color=#FF7838>Orange:</color> Fire  |  <color=#7CE8FF>Cyan:</color> Ice  |  <color=#FFF070>Yellow:</color> Thunder  |  <color=#CC78FF>Purple:</color> Poison";

            case GuideSection.Magic:
                return
                    "<color=#FFD966>SHARED COMBAT ENERGY (100 POOL)</color>\n" +
                    "  - Spells draw from a <color=#7CE8FF>100 Energy</color> bar above Health (<color=#7CE8FF>+2E/s</color> passive, 1.25s cast lock).\n" +
                    "  - Recharge actively: Melee hit <color=#7CE8FF>+14E</color>, Bow hit <color=#7CE8FF>+10E</color>, Kills <color=#7CE8FF>+12 / +20 / +35E</color> (Normal/Elite/Boss).\n\n" +
                    "<color=#FFD966>SKILL TREE COSTS (1 / 3 / 6 SP) & SPELL POWER</color>\n" +
                    "  - Stage 1 nodes cost <color=#6EFF9A>1 SP</color>/rank, Stage 2 cost <color=#FFB86C>3 SP</color>/rank, and Stage 3 cost <color=#FF7A7A>6 SP</color>/rank.\n" +
                    "  - Earn extra SP from <color=#FFD966>Level Challenge Trials (Lv.5/10/15/20/25/30)</color> and <color=#6CEEFF>World Feats</color> (Islands +1, Waypoints +1, First Bracket Elite/Boss +3/+5).\n" +
                    "  - <color=#FF7838>Fireball [Q]</color> (35E | 6-5s CD): 15 -> 153 AOE Fire DMG.\n" +
                    "  - <color=#7CE8FF>Ice Shard [E]</color> (40E | 9-8s CD): 6+3x3 -> 50+9x3 DMG + Freeze (non-Boss).\n" +
                    "  - <color=#FFF070>Thunder Drop [R]</color> (45E | 8-7s CD): 15 -> 153 AOE DMG + Stun.\n" +
                    "  - <color=#CC78FF>Poison (Passive):</color> 3 -> 20 DPS with 35%-45% Lifesteal.";

            case GuideSection.Quests:
                return
                    "<color=#FFD966>THE SEVEN ISLANDS</color>\n" +
                    "  - <color=#FFFFFF>Hearthvale Crossing</color> (Shop & Merchant Tolan)  |  <color=#FFFFFF>Sunwashed Sands</color> (NW Shore)\n" +
                    "  - <color=#FFFFFF>Redfang Camp</color> (East Stronghold & Boss Arena)  |  <color=#FFFFFF>Windspire Isle</color> (NE Isle)\n" +
                    "  - <color=#FFFFFF>Stormridge</color> (Shop & Merchant Corin)  |  <color=#FFFFFF>Shattered Skyreach</color> (SE Isle)\n" +
                    "  - <color=#FFFFFF>Tidewatch Port</color> (SW Harbour & Elite Grounds)\n\n" +
                    "<color=#FFD966>LEVEL TRIALS, TREE QUESTS & SMART A* GUIDE</color>\n" +
                    "  - Reaching <color=#FFD966>Lv. 5, 10, 15, 20, 25, 30</color> unlocks a real <color=#6CEEFF>Level Challenge Trial</color> in <color=#8CE8FF>Quest Log [J]</color> â€” complete its objectives and press <color=#6EFF9A>COMPLETE</color> in [J] to claim Gold, EXP, SP & supplies.\n" +
                    "  - Track any quest in <color=#8CE8FF>[J]</color> to draw a live golden <color=#FFD966>Smart A* Bridge Trail</color> on both your Minimap and World Map [M].\n" +
                    "  - Guided Escorts pause invulnerably (<color=#6CEEFF>SAFE</color>) if you step away and save progress at route Checkpoints.";

            case GuideSection.BagAndShop:
                return
                    "<color=#FFD966>SCROLLABLE 4-TAB BAG (144 SLOTS) & COPY MERGE (+100%)</color>\n" +
                    "  - Each tab (<color=#FFFFFF>ITEMS, WEAPONS, GEAR, MATS</color>) holds <color=#8CE8FF>36 scrollable slots</color> and auto-shifts left when items are used or removed.\n" +
                    "  - <color=#FFD966>Rarity Tiers:</color> <color=#9BA7B4>Common</color> -> <color=#2ECC71>Uncommon</color> -> <color=#3B9EFF>Rare</color> -> <color=#F252B8>Epic</color> -> <color=#FFD700>Legendary</color>.\n" +
                    "  - <color=#6EFF9A>Copy Merge Enhancement:</color> Select any Weapon or Gear (Bag or Equipped) with duplicate copies in your Bag and press <color=#6EFF9A>MERGE</color>. Each merged copy adds <color=#FFD966>+5% to ALL stats</color> up to <color=#FFD966>+19 merges (+100% MAX)</color>!\n\n" +
                    "<color=#FFD966>BUY-ONLY SHOPS & GLOBAL 20G/DAY MERCHANTS</color>\n" +
                    "  - <color=#FFFFFF>Hearthvale Shop</color> and <color=#FFFFFF>Stormridge Shop</color> are buy-only (stocking regional gear & 5-min non-stacking buffs).\n" +
                    "  - Visit <color=#6EFF9A>Merchant Tolan</color> or <color=#6EFF9A>Merchant Corin</color> (emerald pins on Map) to sell surplus Materials up to the shared <color=#FFD966>20 G/day Global Cap</color>.\n" +
                    "  - Weapons & Gear cannot be dropped, and sell freely to Merchants with <color=#6EFF9A>NO DAILY CAP</color>!";

            case GuideSection.Bestiary:
                return
                    "<color=#FFD966>WORLD BRACKET LEVELING & ANTI-KITE REGEN</color>\n" +
                    "  - Normal enemies scale with Player Level (HP ramps smoothly at Lv.11+, Lv.21+, Lv.41+) and regen <color=#6EFF9A>5% HP/s</color> after 4.5s unhit.\n" +
                    "  - <color=#FF9E8A>Elites & Bosses</color> scale by bracket: <color=#FF6B6B>Lv.20</color> (P1-10), <color=#FF6B6B>Lv.40</color> (P11-20), <color=#FF6B6B>Lv.60</color> (P21-30) and regen <color=#6EFF9A>3% HP/s</color> after 4.5s unhit.\n\n" +
                    "<color=#FFD966>ENEMY TIERS (V2.1 LIVE BRACKETS)</color>\n" +
                    "  - <color=#FFFFFF>Torch Goblin (Normal):</color> Lv.1 = 24 HP / 3 DMG. Vulnerable to all CC.\n" +
                    "  - <color=#FFD966>Elite Goblin:</color> Lv.20 (123 HP / 9 DMG / 28 EXP / 5G) | Lv.40 (320 / 24 / 55 EXP) | Lv.60 (600 / 40 / 95 EXP). Knockback Immune.\n" +
                    "  - <color=#FF6B6B>Goblin Warlord Boss:</color> Lv.20 (334 HP / 18 DMG / 80 EXP / 15G) | Lv.40 (646 / 36 / 160 EXP) | Lv.60 (1207 / 59 / 280 EXP). CC Immune.\n\n" +
                    "<color=#FFD966>SAVING</color>\n" +
                    "  - World Save v2 persists your 144-slot Bag, 8 Equipped slots, Copy Merge levels, UTC buff timers, Level Trials, Feats & Waypoints.";

            default:
                return "";
        }
    }
}