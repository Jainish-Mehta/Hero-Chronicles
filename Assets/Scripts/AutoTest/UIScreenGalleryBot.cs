using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Permanent Autonomous UI Screen Gallery Exporter for HERO CHRONICLES.
/// Captures a clean, full-resolution, 100%-accurate Game View PNG of EVERY screen, menu,
/// tab, sub-view, shop, merchant, dialogue, loading screen, and modal across both
/// Home Scene and SinglePlayerScene, plus generates an HTML visual contact sheet!
/// </summary>
public class UIScreenGalleryBot : MonoBehaviour
{
    public static UIScreenGalleryBot Instance { get; private set; }

    private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    private static string ActiveFlagFile => Path.Combine(ProjectRoot, "Library", "AutoTestBackup", "ui_gallery_active.txt");
    private static string OutputDir => Path.Combine(ProjectRoot, "AuditBundles", "UIScreenGallery");

    private readonly List<(string file, string category, string title)> capturedList = new List<(string, string, string)>(64);
    private int shotIndex;

    // Minimal floating progress HUD (hidden completely before every single screenshot!)
    private GameObject botHudCanvasGo;
    private TMP_Text botHudLabel;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void BootstrapIfActive()
    {
        if (Instance != null) return;
        if (!File.Exists(ActiveFlagFile)) return;

        GameObject go = new GameObject("__UIScreenGalleryBot");
        DontDestroyOnLoad(go);
        go.AddComponent<UIScreenGalleryBot>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        BuildMinimalProgressHud();
        StartCoroutine(CaptureAllGameScreensRoutine());
    }

    private void OnDestroy()
    {
        GameToastUI.SuppressNotifications = false;
        if (Instance == this) Instance = null;
    }

    private IEnumerator CaptureAllGameScreensRoutine()
    {
        Directory.CreateDirectory(OutputDir);
        // Clean old PNGs so folder always reflects current exact game state
        try
        {
            foreach (string ext in new[] { "*.png", "*.jpg", "*.jpeg" })
            {
                foreach (string f in Directory.GetFiles(OutputDir, ext))
                    File.Delete(f);
            }
        }
        catch { }

        // =====================================================================
        // SECTION A: HOME SCENE (TITLE + ALL 4 SETTINGS VIEWS + RESET CONFIRM)
        // =====================================================================
        SetStatus("Section A: Capturing Home Scene & Title Settings...");
        yield return WaitForOverlayIdle(12f);
        yield return new WaitForSecondsRealtime(0.45f);

        HomeScreenController home = FindAnyObjectByType<HomeScreenController>(FindObjectsInactive.Include);
        if (home != null)
        {
            yield return CaptureShot("Home Scene", "Home_TitleScreen", "Title Screen (HERO CHRONICLES)");

            home.ToggleSettings();
            yield return WaitFrames(3);
            SettingsPanelUI hSp = home.settingsPanel != null
                ? home.settingsPanel
                : FindAnyObjectByType<SettingsPanelUI>(FindObjectsInactive.Include);

            if (hSp != null)
            {
                hSp.SelectTab(SettingsPanelUI.SettingsTab.Audio, playClick: false);
                yield return WaitFrames(3);
                yield return CaptureShot("Home Settings", "Home_Settings_Audio", "Title Settings - Audio Tab");

                hSp.OpenAdvancedAudioView();
                yield return WaitFrames(3);
                yield return CaptureShot("Home Settings", "Home_Settings_Audio_MoreMixer", "Title Settings - Audio -> More Audio (2-Col 38-Ch Mixer)");

                hSp.HideAdvancedAudioView(playClick: false);
                hSp.SelectTab(SettingsPanelUI.SettingsTab.Gameplay, playClick: false);
                yield return WaitFrames(3);
                yield return CaptureShot("Home Settings", "Home_Settings_Gameplay", "Title Settings - Gameplay Tab");

                hSp.SelectTab(SettingsPanelUI.SettingsTab.System, playClick: false);
                yield return WaitFrames(3);
                yield return CaptureShot("Home Settings", "Home_Settings_System", "Title Settings - System Tab");

                if (hSp.resetSaveButton != null)
                {
                    hSp.resetSaveButton.onClick.Invoke();
                    yield return WaitFrames(3);
                    yield return CaptureShot("Home Settings", "Home_Settings_ResetConfirm_Step1", "Title Settings - Reset Progress (Step 1 of 2)");
                    if (hSp.resetCancelButton != null) hSp.resetCancelButton.onClick.Invoke();
                    yield return WaitFrames(2);
                }
            }

            home.CloseSettings();
            yield return WaitFrames(3);
            home.OnEnterWorldClicked();
        }
        else if (!string.Equals(SceneManager.GetActiveScene().name, "SinglePlayerScene", StringComparison.OrdinalIgnoreCase))
        {
            SceneManager.LoadScene("SinglePlayerScene");
        }

        yield return WaitForSceneNamed("SinglePlayerScene", 15f);
        yield return WaitForGameplayReady();

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        PlayerHealth playerHealth = playerObj != null ? playerObj.GetComponent<PlayerHealth>() : null;
        PlayerMagicController playerMagic = playerObj != null ? playerObj.GetComponent<PlayerMagicController>() : null;
        InventoryManager inv = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
        SaveAssetRegistry reg = SaveAssetRegistry.Load();

        // Populate rich sample items & unlock magic so Bag, Stats, Skill Tree & HUD look representative!
        if (StatsManager.instance != null)
        {
            if (StatsManager.instance.fireMagicRank <= 0) StatsManager.instance.IncrementMagicRank("Fire");
            if (StatsManager.instance.iceMagicRank <= 0) StatsManager.instance.IncrementMagicRank("Ice");
            if (StatsManager.instance.thunderMagicRank <= 0) StatsManager.instance.IncrementMagicRank("Thunder");
        }
        if (playerMagic != null) playerMagic.RefreshButtonVisibility();

        if (inv != null && reg != null)
        {
            inv.AddGold(250);
            Vector3 p = playerObj != null ? playerObj.transform.position : Vector3.zero;
            TryGrantSample(inv, reg, "HealthPotion", 3, p);
            TryGrantSample(inv, reg, "Mushroom", 4, p);
            TryGrantSample(inv, reg, "IronSword", 2, p);
            TryGrantSample(inv, reg, "HuntersShortbow", 1, p);
            TryGrantSample(inv, reg, "OakwoodLongbow", 1, p);
            TryGrantSample(inv, reg, "Wood", 8, p);
            // Grant one gear item if present
            if (reg.items != null)
            {
                for (int i = 0; i < reg.items.Count; i++)
                {
                    if (reg.items[i] != null && reg.items[i].category == ItemCategory.Gear)
                    {
                        inv.AddItem(reg.items[i], 1, p);
                        break;
                    }
                }
            }
        }
        yield return WaitFrames(4);

        // Suppress stray gameplay toasts across all gallery shots except the single dedicated Toast screenshot
        GameToastUI.SuppressNotifications = true;
        GameToastUI.ClearActiveImmediately();

        // =====================================================================
        // SECTION B: GAMEPLAY HUD, INTERACT PROMPT, TOAST & LOADING SCREEN
        // =====================================================================
        SetStatus("Section B: Capturing Gameplay HUD, Toast & Loading Screen...");
        yield return CaptureShot("Gameplay HUD", "Gameplay_MainHUD", "Live Gameplay HUD (HP, Energy, EXP, Minimap, Combat Buttons)");

        GameToastUI.SuppressNotifications = false;
        GameToastUI.Show("EXPLORATION FEAT", "Hearthvale Crossing discovered! (+1 SP)");
        yield return new WaitForSecondsRealtime(0.26f);
        yield return CaptureShot("Gameplay HUD", "Gameplay_ToastBanner", "Gameplay HUD with Achievement Toast Notification");
        GameToastUI.ClearActiveImmediately();
        GameToastUI.SuppressNotifications = true;
        yield return WaitFrames(2);

        // Clean White Teleport / Respawn Loading Screen
        FadeInOut fade = FindAnyObjectByType<FadeInOut>(FindObjectsInactive.Include);
        if (fade != null)
        {
            fade.ShowInstantPreviewForCapture("SUNWASHED SANDS");
            yield return WaitFrames(3);
            yield return CaptureShot("Gameplay Overlays", "Overlay_TeleportLoadingScreen", "Teleport / Respawn White Loading Screen & Tip");
            fade.HideInstantPreviewForCapture();
            yield return WaitFrames(2);
        }

        // =====================================================================
        // SECTION C: IN-GAME SETTINGS (ALL 3 TABS + MORE AUDIO MIXER + RESET 1 & 2)
        // =====================================================================
        SetStatus("Section C: Capturing In-Game Settings (All 4 Views + Reset Modals)...");
        UIManager.Instance.ToggleSettingsMenu();
        yield return WaitFrames(3);
        SettingsPanelUI sp = FindAnyObjectByType<SettingsPanelUI>(FindObjectsInactive.Include);
        if (sp != null)
        {
            sp.SelectTab(SettingsPanelUI.SettingsTab.Audio, playClick: false);
            yield return WaitFrames(3);
            yield return CaptureShot("In-Game Settings", "Settings_01_Audio", "In-Game Settings - Audio Tab (Master, BGM, SFX, MORE AUDIO)");

            sp.OpenAdvancedAudioView();
            yield return WaitFrames(3);
            yield return CaptureShot("In-Game Settings", "Settings_02_Audio_MoreMixer", "In-Game Settings - Detailed Audio Mixer (2-Column 38 Channels)");

            sp.HideAdvancedAudioView(playClick: false);
            sp.SelectTab(SettingsPanelUI.SettingsTab.Gameplay, playClick: false);
            yield return WaitFrames(3);
            yield return CaptureShot("In-Game Settings", "Settings_03_Gameplay", "In-Game Settings - Gameplay Tab");

            sp.SelectTab(SettingsPanelUI.SettingsTab.System, playClick: false);
            yield return WaitFrames(3);
            yield return CaptureShot("In-Game Settings", "Settings_04_System", "In-Game Settings - System Tab (Save, Title, Reset, Quit)");

            if (sp.resetSaveButton != null)
            {
                sp.resetSaveButton.onClick.Invoke();
                yield return WaitFrames(3);
                yield return CaptureShot("In-Game Settings", "Settings_05_ResetConfirm_Step1", "In-Game Settings - Reset Confirm Modal (Step 1 of 2)");

                if (sp.resetConfirmActionButton != null)
                {
                    sp.resetConfirmActionButton.onClick.Invoke();
                    yield return WaitFrames(3);
                    yield return CaptureShot("In-Game Settings", "Settings_06_ResetConfirm_Step2", "In-Game Settings - Reset Confirm Modal (Step 2 of 2)");
                }
                if (sp.resetCancelButton != null) sp.resetCancelButton.onClick.Invoke();
                yield return WaitFrames(2);
            }
        }
        UIManager.Instance.CloseAllMenus();
        yield return WaitFrames(3);

        // =====================================================================
        // SECTION D: CHARACTER STATS (ALL 3 TABS: CORE, MAGIC, BUFFS)
        // =====================================================================
        SetStatus("Section D: Capturing Character Stats (3 Tabs)...");
        UIManager.Instance.OpenStatsMenu();
        yield return WaitFrames(3);
        StatsUI statsUi = FindAnyObjectByType<StatsUI>(FindObjectsInactive.Include);
        if (statsUi != null)
        {
            statsUi.SelectCoreTab();
            yield return WaitFrames(3);
            yield return CaptureShot("Stats Menu", "Stats_01_Core", "Character Stats - Core Tab");

            statsUi.SelectMagicTab();
            yield return WaitFrames(3);
            yield return CaptureShot("Stats Menu", "Stats_02_Magic", "Character Stats - Magic & Skills Tab");

            statsUi.SelectBuffsTab();
            yield return WaitFrames(3);
            yield return CaptureShot("Stats Menu", "Stats_03_Buffs", "Character Stats - Active Buffs Tab");
        }
        UIManager.Instance.CloseAllMenus();
        yield return WaitFrames(3);

        // =====================================================================
        // SECTION E: BAG & INSPECTOR (ALL 4 TABS: ITEMS, WEAPONS, GEAR, MATS)
        // =====================================================================
        SetStatus("Section E: Capturing Bag & Inspector (All 4 Tabs)...");
        UIManager.Instance.ToggleBagMenu();
        yield return WaitFrames(3);
        if (inv != null)
        {
            ItemCategory[] cats = (ItemCategory[])Enum.GetValues(typeof(ItemCategory));
            for (int c = 0; c < cats.Length; c++)
            {
                inv.SelectTab(cats[c]);
                string catName = cats[c].ToString();
                yield return WaitFrames(3);
                if (BagInspectorUI.Instance != null)
                {
                    BagInspectorUI.Instance.EnsureValidSelection();
                    BagInspectorUI.Instance.RefreshInspector();
                }
                yield return WaitFrames(2);
                yield return CaptureShot("Bag Menu", $"Bag_{c + 1:00}_{catName}", $"Bag Menu - {catName} Tab + Inspector & Equipped Bar");
            }
        }
        UIManager.Instance.CloseAllMenus();
        yield return WaitFrames(3);

        // =====================================================================
        // SECTION F: SKILL TREE (MAIN VIEW + NODE DETAIL CONFIRM MODAL)
        // =====================================================================
        SetStatus("Section F: Capturing Skill Tree & Upgrade Confirm Modal...");
        UIManager.Instance.OpenSkillMenu();
        yield return WaitFrames(3);
        yield return CaptureShot("Skill Tree", "SkillTree_01_Main", "Skill Tree - Full Tree Overview");

        SkillTreeManager stm = FindAnyObjectByType<SkillTreeManager>(FindObjectsInactive.Include);
        if (stm != null && stm.skillSlots != null)
        {
            SkillSlot sampleSlot = null;
            for (int i = 0; i < stm.skillSlots.Length; i++)
                if (stm.skillSlots[i] != null && stm.skillSlots[i].skillSO != null) { sampleSlot = stm.skillSlots[i]; break; }

            if (sampleSlot != null)
            {
                stm.OpenSkillDetailModal(sampleSlot);
                yield return WaitFrames(3);
                yield return CaptureShot("Skill Tree", "SkillTree_02_DetailModal", "Skill Tree - Node Detail & Upgrade Confirmation Modal");
                stm.HideConfirmModal();
                yield return WaitFrames(2);
            }
        }
        UIManager.Instance.CloseAllMenus();
        yield return WaitFrames(3);

        // =====================================================================
        // SECTION G: QUEST LOG (OFFER, ACTIVE QUEST + DETAIL, WORLD MAP WITH TRACKED TRAIL)
        // =====================================================================
        SetStatus("Section G: Capturing Quest Log (Offer & Active) + World Map...");
        QuestLogUI qLog = FindAnyObjectByType<QuestLogUI>(FindObjectsInactive.Include);
        QuestSO starterQuest = reg != null ? reg.FindQuest("ember_watch_01") : null;
        if (qLog != null && starterQuest != null)
        {
            qLog.ShowQuestOffer(starterQuest);
            yield return WaitFrames(3);
            yield return CaptureShot("Quest Log", "QuestLog_01_OfferView", "Quest Log - Quest Offer Modal (Accept / Decline)");

            qLog.OnAcceptQuestClicked();
            yield return WaitFrames(3);
            qLog.OnTrackQuestClicked();
            yield return WaitFrames(3);
            yield return CaptureShot("Quest Log", "QuestLog_02_ActiveQuest", "Quest Log - Active Quest Objectives & Tracked State");
        }
        UIManager.Instance.CloseAllMenus();
        yield return WaitFrames(3);

        // World Map [M] (with tracked quest golden A* trail!)
        UIManager.Instance.ToggleWorldMap();
        yield return WaitFrames(4);
        yield return CaptureShot("World Map", "WorldMap_Interactive", "Interactive World Map (7 Islands, Waypoints, Merchants & Tracked Route)");
        UIManager.Instance.CloseAllMenus();
        yield return WaitFrames(3);

        // =====================================================================
        // SECTION H: ADVENTURER CODEX / HANDBOOK (ALL 7 VISUAL CATEGORIES!)
        // =====================================================================
        SetStatus("Section H: Capturing Visual Adventurer Codex (All 7 Categories)...");
        UIManager.Instance.ToggleHandbookMenu();
        yield return WaitFrames(5);
        AdventurerHandbookUI hb = FindAnyObjectByType<AdventurerHandbookUI>(FindObjectsInactive.Include);
        if (hb != null)
        {
            string[] secNames = { "Basics", "CombatAndMagic", "Armory", "Items", "WorldAndNPCs", "Bestiary", "QuestsAndLevel" };
            int secCount = System.Enum.GetValues(typeof(AdventurerHandbookUI.GuideSection)).Length;
            for (int s = 0; s < secCount; s++)
            {
                hb.SelectSection((AdventurerHandbookUI.GuideSection)s);
                yield return WaitFrames(5);
                string sName = s < secNames.Length ? secNames[s] : ("Section" + (s + 1));
                yield return CaptureShot("Guide Handbook", $"Guide_0{s + 1}_{sName}", $"Adventurer Codex - {sName}");
            }
        }
        UIManager.Instance.CloseAllMenus();
        yield return WaitFrames(3);

        // =====================================================================
        // SECTION I: BUY-ONLY SHOPS (HEARTHVALE + STORMRIDGE, ALL 3 TABS + INFO POPUP)
        // =====================================================================
        SetStatus("Section I: Capturing Hearthvale Shop & Stormridge Shop (All Tabs + Info Popup)...");
        yield return CaptureBuyOnlyShop("Shop", "HearthvaleShop", "Hearthvale Shop", captureInfoPopup: true);
        yield return CaptureBuyOnlyShop("Shop (1)", "StormridgeShop", "Stormridge Shop", captureInfoPopup: false);

        // =====================================================================
        // SECTION J: MATERIAL MERCHANT (TOLAN + DOCKED BAG + CONFIRM SALE MODAL)
        // =====================================================================
        SetStatus("Section J: Capturing Material Merchant (Tolan + Docked Bag + Confirm Modal)...");
        ShopInteraction tolan = FindComponentOnNamed<ShopInteraction>("Merchant_Tolan");
        if (tolan != null && tolan.shopManager != null)
        {
            tolan.TriggerShopOpen();
            yield return WaitFrames(4);

            Button selAll = FindChildButtonByName(tolan.shopManager.transform, "SelectAllButton");
            if (selAll != null && selAll.interactable)
            {
                selAll.onClick.Invoke();
                yield return WaitFrames(3);
            }
            yield return CaptureShot("Material Merchant", "Merchant_01_Tolan_MainAndDockedBag", "Merchant Tolan - Bulk Sell View + Left-Docked Bag");

            Button sellBtn = FindChildButtonByName(tolan.shopManager.transform, "SellSelectedButton");
            if (sellBtn != null && sellBtn.interactable)
            {
                sellBtn.onClick.Invoke();
                yield return WaitFrames(3);
                yield return CaptureShot("Material Merchant", "Merchant_02_Tolan_ConfirmSaleModal", "Merchant Tolan - Confirm Sale Modal");

                Button cancelBtn = FindChildButtonByName(tolan.shopManager.transform, "CancelSellBtn");
                if (cancelBtn != null) cancelBtn.onClick.Invoke();
                yield return WaitFrames(2);
            }

            tolan.shopManager.CloseShopFromEscape();
            yield return WaitFrames(3);
        }

        // =====================================================================
        // SECTION K: NPC STORY DIALOGUE + REAL BRANCHING CHOICE BUTTONS (>= 2 OPTIONS)
        // =====================================================================
        SetStatus("Section K: Capturing NPC Dialogue & Branching Choice Buttons...");
        {
            DialogueManager dm = GameManager.Instance != null ? GameManager.Instance.DialogueManager : null;
            if (dm != null)
            {
                // 1) Capture a clean story dialogue line from Elder Maren (or first valid NPC)
                GameObject maren = GameObject.Find("NPC_Elder Maren");
                if (maren != null)
                {
                    NPC_Talk marenTalk = maren.GetComponent<NPC_Talk>();
                    if (marenTalk != null)
                    {
                        marenTalk.SetPlayerInRange(true);
                        marenTalk.TryTalk();
                        yield return WaitFrames(4);
                        if (dm.isDialogueActive)
                        {
                            yield return CaptureShot("NPC Dialogue", "Dialogue_01_Line", "NPC Story Dialogue (Elder Maren)");
                            int closeGuard = 0;
                            while (dm.isDialogueActive && closeGuard < 18)
                            {
                                closeGuard++;
                                if (dm.AreChoicesVisible)
                                {
                                    Button lastBtn = null;
                                    if (dm.choiceButtons != null)
                                    {
                                        for (int bi = dm.choiceButtons.Length - 1; bi >= 0; bi--)
                                        {
                                            if (dm.choiceButtons[bi] != null && dm.choiceButtons[bi].gameObject.activeInHierarchy)
                                            {
                                                lastBtn = dm.choiceButtons[bi];
                                                break;
                                            }
                                        }
                                    }
                                    if (lastBtn != null) lastBtn.onClick.Invoke();
                                    else dm.NextDialogue();
                                }
                                else
                                {
                                    dm.NextDialogue();
                                }
                                yield return WaitFrames(3);
                            }
                            UIManager.Instance.CloseAllMenus();
                            yield return WaitFrames(2);
                        }
                    }
                }

                // 2) Find an NPC with >= 2 ACTIVE choice buttons (e.g., Bram, Alec, BlueBob, Garrick, Rowan, Solomon)
                //    so Dialogue_02_Choices NEVER captures a single "END" button!
                string[] preferredBranchNpcs = new[]
                {
                    "Villager",       // Bram (Hearthvale)
                    "Alec",           // World Tour Chronicles
                    "BlueBob",        // Lost Brothers / Greeting choices
                    "NPC (1)",        // Rowan
                    "YellowNPC (1)",  // Garrick
                    "YellowNPC",      // Solomon
                    "RedBob",
                    "PurpleBob"
                };

                List<NPC_Talk> candidates = new List<NPC_Talk>();
                foreach (string npcName in preferredBranchNpcs)
                {
                    GameObject go = GameObject.Find(npcName);
                    if (go != null)
                    {
                        NPC_Talk t = go.GetComponent<NPC_Talk>();
                        if (t != null && !candidates.Contains(t)) candidates.Add(t);
                    }
                }
                NPC_Talk[] allSceneTalks = FindObjectsByType<NPC_Talk>(FindObjectsInactive.Exclude);
                foreach (NPC_Talk t in allSceneTalks)
                {
                    if (t != null && !candidates.Contains(t)) candidates.Add(t);
                }

                GameObject playerGo = GameObject.FindGameObjectWithTag("Player");
                Vector3 savedPlayerPos = playerGo != null ? playerGo.transform.position : Vector3.zero;
                bool capturedBranching = false;

                foreach (NPC_Talk cand in candidates)
                {
                    if (cand == null) continue;
                    if (playerGo != null)
                        playerGo.transform.position = cand.transform.position + new Vector3(0f, -1.25f, 0f);
                    yield return WaitFrames(4);

                    cand.SetPlayerInRange(true);
                    cand.TryTalk();
                    yield return WaitFrames(4);

                    if (!dm.isDialogueActive) continue;

                    int guard = 0;
                    while (dm.isDialogueActive && !dm.AreChoicesVisible && guard < 18)
                    {
                        guard++;
                        dm.NextDialogue();
                        yield return WaitFrames(3);
                    }

                    int activeChoices = 0;
                    Button declineBtn = null;
                    if (dm.isDialogueActive && dm.AreChoicesVisible && dm.choiceButtons != null)
                    {
                        for (int bi = 0; bi < dm.choiceButtons.Length; bi++)
                        {
                            if (dm.choiceButtons[bi] != null && dm.choiceButtons[bi].gameObject.activeInHierarchy)
                            {
                                activeChoices++;
                                declineBtn = dm.choiceButtons[bi];
                            }
                        }
                    }

                    if (activeChoices >= 2)
                    {
                        yield return CaptureShot("NPC Dialogue", "Dialogue_02_Choices", $"Branching Dialogue Choices ({cand.gameObject.name}, {activeChoices} Options)");
                        capturedBranching = true;
                    }

                    // Close dialogue cleanly (prefer last button = Decline/Not Interested)
                    int closeGuard = 0;
                    while (dm.isDialogueActive && closeGuard < 18)
                    {
                        closeGuard++;
                        if (dm.AreChoicesVisible && dm.choiceButtons != null)
                        {
                            Button lastActive = null;
                            for (int bi = dm.choiceButtons.Length - 1; bi >= 0; bi--)
                            {
                                if (dm.choiceButtons[bi] != null && dm.choiceButtons[bi].gameObject.activeInHierarchy)
                                {
                                    lastActive = dm.choiceButtons[bi];
                                    break;
                                }
                            }
                            if (lastActive != null) lastActive.onClick.Invoke();
                            else dm.NextDialogue();
                        }
                        else
                        {
                            dm.NextDialogue();
                        }
                        yield return WaitFrames(3);
                    }

                    UIManager.Instance.CloseAllMenus();
                    yield return WaitFrames(2);

                    if (capturedBranching) break;
                }

                if (playerGo != null)
                {
                    playerGo.transform.position = savedPlayerPos;
                    yield return WaitFrames(3);
                }
            }
        }

        // =====================================================================
        // SECTION L: FULL-SCREEN DEATH SCREEN ("YOU HAVE FALLEN")
        // =====================================================================
        SetStatus("Section L: Capturing Full-Screen Medieval Death Screen...");
        if (playerHealth != null)
        {
            playerHealth.ChangeHealth(-9999);
            yield return new WaitForSecondsRealtime(0.45f);
            yield return CaptureShot("Death Screen", "DeathScreen_YouHaveFallen", "Full-Screen Death Screen (YOU HAVE FALLEN - Background Frozen)");
        }

        // =====================================================================
        // EXPORT HTML VISUAL GALLERY INDEX & EXIT
        // =====================================================================
        string htmlPath = ExportHtmlGalleryIndex();
        Debug.Log($"[UIScreenGalleryBot] Captured {capturedList.Count} full-resolution UI screenshots! Gallery -> {htmlPath}");

        try { if (File.Exists(ActiveFlagFile)) File.Delete(ActiveFlagFile); } catch { }
        yield return new WaitForSecondsRealtime(0.5f);

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    private IEnumerator CaptureBuyOnlyShop(string goName, string prefix, string displayTitle, bool captureInfoPopup)
    {
        ShopInteraction shop = FindComponentOnNamed<ShopInteraction>(goName);
        if (shop == null || shop.shopManager == null) yield break;

        shop.TriggerShopOpen();
        yield return WaitFrames(4);

        shop.OpenItemShop();
        yield return WaitFrames(3);
        yield return CaptureShot("Shops", $"{prefix}_01_Items", $"{displayTitle} - Items Tab");

        shop.OpenWeaponShop();
        yield return WaitFrames(3);
        yield return CaptureShot("Shops", $"{prefix}_02_Weapons", $"{displayTitle} - Weapons Tab");

        if (captureInfoPopup)
        {
            InfoButton infoBtn = shop.shopManager.GetComponentInChildren<InfoButton>(false);
            if (infoBtn != null && infoBtn.closeButton != null)
            {
                infoBtn.closeButton.onClick.Invoke();
                yield return WaitFrames(3);
                yield return CaptureShot("Shops", $"{prefix}_02b_ItemInfoPopup", $"{displayTitle} - (i) Item Info Popup");
                if (infoBtn.infoCanvas != null)
                {
                    infoBtn.infoCanvas.alpha = 0f;
                    infoBtn.infoCanvas.blocksRaycasts = false;
                    infoBtn.infoCanvas.interactable = false;
                }
                yield return WaitFrames(2);
            }
        }

        shop.OpenArmorShop();
        yield return WaitFrames(3);
        yield return CaptureShot("Shops", $"{prefix}_03_Gear", $"{displayTitle} - Gear Tab");

        shop.shopManager.CloseShopFromEscape();
        yield return WaitFrames(3);
    }

    private IEnumerator CaptureShot(string category, string shortName, string title)
    {
        shotIndex++;
        string fileName = $"{shotIndex:00}_{shortName}.png";
        string fullPath = Path.Combine(OutputDir, fileName);

        // Hide our own bot progress HUD completely so ZERO bot UI ever appears in any screenshot!
        if (botHudCanvasGo != null) botHudCanvasGo.SetActive(false);

        yield return new WaitForEndOfFrame();

        Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
        if (tex != null)
        {
            byte[] png = tex.EncodeToPNG();
            File.WriteAllBytes(fullPath, png);
            Destroy(tex);
            capturedList.Add((fileName, category, title));
            Debug.Log($"[UIScreenGallery] [{shotIndex:00}] Captured {fileName} ({title})");
        }

        if (botHudCanvasGo != null) botHudCanvasGo.SetActive(true);
        SetStatus($"Captured [{shotIndex:00}] {title}");
    }

    private string ExportHtmlGalleryIndex()
    {
        string htmlPath = Path.Combine(OutputDir, "INDEX_UI_Gallery.html");
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'><title>HERO CHRONICLES - Complete UI Screen Gallery</title>");
        sb.AppendLine("<style>");
        sb.AppendLine("body{margin:0;padding:24px;background:#0e1118;color:#eef2f8;font-family:'Segoe UI',Arial,sans-serif;}");
        sb.AppendLine("h1{color:#ffd966;margin:0 0 6px 0;} .sub{color:#9aa7bd;margin-bottom:24px;font-size:14px;}");
        sb.AppendLine("h2{color:#7ce8ff;border-bottom:1px solid #2b3446;padding-bottom:6px;margin-top:30px;}");
        sb.AppendLine(".grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(420px,1fr));gap:18px;}");
        sb.AppendLine(".card{background:#171c28;border:1px solid #2e384d;border-radius:10px;overflow:hidden;transition:transform .12s;}");
        sb.AppendLine(".card:hover{transform:translateY(-2px);border-color:#ffd966;}");
        sb.AppendLine(".card img{width:100%;display:block;background:#000;}");
        sb.AppendLine(".cap{padding:10px 12px;font-size:13px;} .fname{color:#8ea0bd;font-family:Consolas,monospace;font-size:11px;margin-top:3px;}");
        sb.AppendLine("</style></head><body>");
        sb.AppendLine($"<h1>HERO CHRONICLES - Complete UI Screen Gallery ({capturedList.Count} Screens)</h1>");
        sb.AppendLine($"<div class='sub'>Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss} &nbsp;|&nbsp; Click any screenshot to open full resolution.</div>");

        string currentCat = null;
        for (int i = 0; i < capturedList.Count; i++)
        {
            var item = capturedList[i];
            if (item.category != currentCat)
            {
                if (currentCat != null) sb.AppendLine("</div>");
                currentCat = item.category;
                sb.AppendLine($"<h2>{EscapeHtml(currentCat)}</h2><div class='grid'>");
            }
            sb.AppendLine($"<div class='card'><a href='{EscapeHtml(item.file)}' target='_blank'><img src='{EscapeHtml(item.file)}' loading='lazy'/></a>");
            sb.AppendLine($"<div class='cap'><b>{EscapeHtml(item.title)}</b><div class='fname'>{EscapeHtml(item.file)}</div></div></div>");
        }
        if (currentCat != null) sb.AppendLine("</div>");
        sb.AppendLine("</body></html>");

        File.WriteAllText(htmlPath, sb.ToString(), new UTF8Encoding(false));
        return htmlPath;
    }

    private static string EscapeHtml(string s) => (s ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("'", "&#39;");

    private static void TryGrantSample(InventoryManager inv, SaveAssetRegistry reg, string id, int qty, Vector3 pos)
    {
        ItemSO item = reg.FindItem(id);
        if (item != null) inv.AddItem(item, qty, pos);
    }

    private static T FindComponentOnNamed<T>(string goName) where T : Component
    {
        GameObject go = GameObject.Find(goName);
        return go != null ? go.GetComponent<T>() : null;
    }

    private static Button FindChildButtonByName(Transform root, string childName)
    {
        if (root == null) return null;
        Button[] all = root.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < all.Length; i++)
            if (all[i] != null && all[i].gameObject.name == childName)
                return all[i];
        return null;
    }

    private static IEnumerator WaitFrames(int count)
    {
        for (int i = 0; i < count; i++) yield return null;
    }

    private static IEnumerator WaitForSceneNamed(string name, float timeout)
    {
        float t = 0f;
        while (t < timeout)
        {
            if (string.Equals(SceneManager.GetActiveScene().name, name, StringComparison.OrdinalIgnoreCase))
                yield break;
            t += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    private static IEnumerator WaitForOverlayIdle(float timeout)
    {
        float t = 0f;
        while (t < timeout && SceneLoaderOverlay.Instance != null && SceneLoaderOverlay.Instance.IsTransitioning)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    private static IEnumerator WaitForGameplayReady()
    {
        yield return WaitForOverlayIdle(12f);
        float t = 0f;
        while (t < 8f && SaveSystem.IsRestoring)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        yield return new WaitForSecondsRealtime(0.55f);
    }

    private void BuildMinimalProgressHud()
    {
        botHudCanvasGo = new GameObject("__UIScreenGalleryHud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        botHudCanvasGo.transform.SetParent(transform, false);
        Canvas c = botHudCanvasGo.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 10000;
        CanvasScaler cs = botHudCanvasGo.GetComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920f, 1080f);

        GameObject bar = new GameObject("Bar", typeof(RectTransform), typeof(Image));
        bar.transform.SetParent(botHudCanvasGo.transform, false);
        RectTransform rt = bar.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -8f);
        rt.sizeDelta = new Vector2(920f, 44f);
        Image bg = bar.GetComponent<Image>();
        bg.color = new Color(0.05f, 0.08f, 0.14f, 0.90f);
        bg.raycastTarget = false;

        GameObject txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtGo.transform.SetParent(bar.transform, false);
        RectTransform trt = txtGo.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(14f, 4f); trt.offsetMax = new Vector2(-14f, -4f);
        botHudLabel = txtGo.GetComponent<TextMeshProUGUI>();
        TMP_FontAsset f = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        if (f != null) botHudLabel.font = f;
        botHudLabel.fontSize = 20f;
        botHudLabel.fontStyle = FontStyles.Bold;
        botHudLabel.color = new Color(0.55f, 0.95f, 1f, 1f);
        botHudLabel.alignment = TextAlignmentOptions.Center;
        botHudLabel.text = "UI SCREEN GALLERY BOT - STARTING...";
    }

    private void SetStatus(string msg)
    {
        if (botHudLabel != null) botHudLabel.text = "UI GALLERY BOT | " + msg;
    }
}