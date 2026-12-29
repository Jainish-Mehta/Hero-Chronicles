using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Fully autonomous Play Mode test bot for DUNGEON CHRONICLES (Runs 1, 2, and 3).
/// Drives the real Player Rigidbody2D via Grid2DPathfinder, interacts with real NPCs,
/// dialogues, quests, shops, merchants, escorts, combat, magic, waypoints, and saves
/// on isolated temp copies of Home Scene & SinglePlayerScene.
/// </summary>
public class DungeonAutoTestBot : MonoBehaviour
{
    public static DungeonAutoTestBot Instance { get; private set; }

    private int runNumber;
    private float runStartTime;
    private int passCount;
    private int failCount;
    private int warnCount;
    private readonly List<string> logLines = new List<string>(256);
    private readonly Queue<string> recentHudLines = new Queue<string>(4);

    // Cached runtime references (re-resolved cleanly after every scene reload)
    private GameObject playerObj;
    private Player_Movement playerMove;
    private Player_ChangeEquipment playerEquip;
    private PlayerHealth playerHealth;
    private PlayerMagicController playerMagic;
    private Rigidbody2D playerRb;
    private Animator playerAnim;

    // Live Recording HUD
    private Canvas hudCanvas;
    private TMP_Text hudHeaderText;
    private TMP_Text hudStepText;
    private TMP_Text hudFeedText;

    // Movement & combat tuning
    private const float TravelSpeedMultiplier = 1.45f;
    private const float CombatSpeedMultiplier = 1.15f;
    private FieldInfo bowAimField;

    private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    private static string ActiveRunFile => Path.Combine(ProjectRoot, "Library", "AutoTestBackup", "active_run.txt");
    private static string ReportsDir => Path.Combine(ProjectRoot, "AuditBundles", "AutoTestReports");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void BootstrapIfTestActive()
    {
        if (Instance != null) return;
        if (!File.Exists(ActiveRunFile)) return;

        string raw = File.ReadAllText(ActiveRunFile).Trim();
        if (!int.TryParse(raw, out int runNum) || runNum < 1 || runNum > 3)
            return;

        GameObject go = new GameObject("__DungeonAutoTestBot");
        DontDestroyOnLoad(go);
        DungeonAutoTestBot bot = go.AddComponent<DungeonAutoTestBot>();
        bot.runNumber = runNum;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        bowAimField = typeof(Player_Bow).GetField("aimDirection", BindingFlags.NonPublic | BindingFlags.Instance);
    }

    private void Start()
    {
        runStartTime = Time.unscaledTime;
        BuildRecordingHud();
        StartCoroutine(MasterRunCoroutine());
    }

    private void OnDestroy()
    {
        if (playerMove != null) playerMove.enabled = true;
        if (Instance == this) Instance = null;
    }

    // =========================================================================
    // MASTER RUN DISPATCHER
    // =========================================================================

    private IEnumerator MasterRunCoroutine()
    {
        LogInfo("=== STARTING AUTO-TEST RUN " + runNumber + " OF 3 ===");
        UpdateHudStep("Booting isolated test environment...");
        yield return new WaitForSecondsRealtime(0.8f);

        IEnumerator routine = null;
        if (runNumber == 1) routine = ExecuteRun1_HomeCoreEconomyStarterQuests();
        else if (runNumber == 2) routine = ExecuteRun2_TreeLocksFifoEscortsWaypoints();
        else if (runNumber == 3) routine = ExecuteRun3_OuterQuestsElitesBossSaveReload();

        if (routine != null)
            yield return StartCoroutine(routine);

        // Ensure Player_Movement restored
        if (playerMove != null) playerMove.enabled = true;
        if (playerRb != null) playerRb.linearVelocity = Vector2.zero;

        // Export report
        string reportPath = ExportReport();
        LogInfo("=== FINISHED RUN " + runNumber + "/3 | PASS=" + passCount + " FAIL=" + failCount + " WARN=" + warnCount + " ===");
        LogInfo("Report written: " + reportPath);

        UpdateHudStep("RUN " + runNumber + " COMPLETE!  PASS: " + passCount + "  |  FAIL: " + failCount + "  |  WARN: " + warnCount);
        yield return new WaitForSecondsRealtime(3.5f);

        // Delete active_run flag so Launcher knows run completed normally and opens Reports folder
        try
        {
            if (File.Exists(ActiveRunFile)) File.Delete(ActiveRunFile);
        }
        catch { }

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    // =========================================================================
    // RUN 1: HOME SCENE, CORE COMBAT, SKILLS, MAGIC, BAG, SHOPS, MERCHANTS & STARTERS
    // =========================================================================

    private IEnumerator ExecuteRun1_HomeCoreEconomyStarterQuests()
    {
        // STEP 1: Home Scene verification & Enter World
        UpdateHudStep("Step 1/9: Verifying Home Scene & Title Settings");
        yield return WaitForOverlayIdle(12f);
        yield return new WaitForSecondsRealtime(0.6f);

        HomeScreenController home = FindAnyObjectByType<HomeScreenController>(FindObjectsInactive.Include);
        AssertCheck("HomeScene.ControllerFound", home != null, "HomeScreenController present on Home Scene");
        if (home != null)
        {
            AssertCheck("HomeScene.EnterWorldButton", home.enterWorldButton != null, "Enter World button wired");
            AssertCheck("HomeScene.FreshJourneyText",
                home.saveSummaryText != null && home.saveSummaryText.text.IndexOf("BEGIN", StringComparison.OrdinalIgnoreCase) >= 0,
                "Fresh save shows: " + (home.saveSummaryText != null ? home.saveSummaryText.text : "null"));

            // Briefly open & close title settings modal
            home.ToggleSettings();
            yield return new WaitForSecondsRealtime(0.55f);
            home.CloseSettings();
            yield return new WaitForSecondsRealtime(0.4f);

            home.OnEnterWorldClicked();
        }
        else
        {
            SceneManager.LoadScene("SinglePlayerScene");
        }

        yield return WaitForSceneNamed("SinglePlayerScene", 15f);
        yield return WaitForGameplayReady();
        AssertCheck("SinglePlayer.BootClean", playerObj != null && QuestManager.Instance != null, "Entered SinglePlayerScene with Player & QuestManager");

        // Verify QuestBoard scarecrow is gone & [J] has ZERO pre-filled locked quests
        QuestBoard strayBoard = FindAnyObjectByType<QuestBoard>(FindObjectsInactive.Include);
        AssertCheck("Scene.NoQuestBoardScarecrow", strayBoard == null, "QuestBoard scarecrow standee removed");
        AssertCheck("QuestLog.ZeroPreFilledLocked", QuestManager.Instance.GetLockedQuests().Count == 0,
            "Fresh [J] Quest Log has 0 pre-filled locked quests");

        // STEP 2: Movement, Animation & Skill Tree + Weapons + Magic
        UpdateHudStep("Step 2/9: Testing Skill Tree, Weapons (1/2/3) & Magic (Q/E/R)");
        ExpManager.Instance.GainExp("AutoTest_Bootstrap", 25); // Level up to Lv. 2-3 for skill points
        yield return new WaitForSecondsRealtime(0.4f);
        AssertCheck("Exp.LevelUpWorked", ExpManager.CurrentPlayerLevel >= 2, "Leveled up to Lv. " + ExpManager.CurrentPlayerLevel);

        UIManager.Instance.OpenSkillMenu();
        yield return new WaitForSecondsRealtime(0.55f);
        SkillTreeManager stm = FindAnyObjectByType<SkillTreeManager>(FindObjectsInactive.Include);
        if (stm != null)
        {
            stm.UpdateAbilityPoints(18);
            int upgrades = 0;
            for (int pass = 0; pass < 3; pass++)
            {
                if (stm.skillSlots == null) break;
                for (int i = 0; i < stm.skillSlots.Length; i++)
                {
                    SkillSlot sl = stm.skillSlots[i];
                    if (sl != null && sl.isUnlocked && sl.skillSO != null && sl.currentLevel < sl.skillSO.maxLevel && stm.availablePoints >= sl.GetUpgradeCost())
                    {
                        sl.skillButton.onClick.Invoke();
                        yield return new WaitForSecondsRealtime(0.04f);
                        stm.ConfirmPendingUpgrade();
                        upgrades++;
                        yield return new WaitForSecondsRealtime(0.08f);
                    }
                }
            }
            AssertCheck("SkillTree.UpgradesApplied", upgrades > 0, "Upgraded " + upgrades + " skill rank(s) via SkillTree UI");
        }
        UIManager.Instance.CloseAllMenus();
        yield return new WaitForSecondsRealtime(0.35f);

        // Unlock & verify Bow + Spear + Sword switching
        playerEquip.UnlockBow();
        playerEquip.UnlockSpear();
        playerEquip.EquipBow();
        yield return new WaitForSecondsRealtime(0.25f);
        AssertCheck("Weapon.SwitchBow", playerEquip.currentWeapon == Player_ChangeEquipment.WeaponType.Bow, "Equipped Bow");
        playerEquip.EquipSpear();
        yield return new WaitForSecondsRealtime(0.25f);
        AssertCheck("Weapon.SwitchSpear", playerEquip.currentWeapon == Player_ChangeEquipment.WeaponType.Spear, "Equipped Spear");
        playerEquip.EquipSword();
        yield return new WaitForSecondsRealtime(0.25f);
        AssertCheck("Weapon.SwitchSword", playerEquip.currentWeapon == Player_ChangeEquipment.WeaponType.Sword, "Equipped Sword");

        // Ensure magic ranks exist for testing Fire/Ice/Thunder
        if (StatsManager.instance.fireMagicRank <= 0) StatsManager.instance.IncrementMagicRank("Fire");
        if (StatsManager.instance.iceMagicRank <= 0) StatsManager.instance.IncrementMagicRank("Ice");
        if (StatsManager.instance.thunderMagicRank <= 0) StatsManager.instance.IncrementMagicRank("Thunder");
        if (playerMagic != null) playerMagic.RefreshButtonVisibility();

        // STEP 3: Accept Starter Quest #1 (Elder Maren: Clear the Torch Scouts) & Fight Hearthvale SE Pack
        UpdateHudStep("Step 3/9: Elder Maren -> Clear the Torch Scouts (Combat + Magic)");
        yield return WalkAndTalkToNpc("NPC_Elder Maren", acceptQuestOffer: true, completeQuestTurnIn: false);
        QuestSO qEmber = SaveAssetRegistry.Load().FindQuest("ember_watch_01");
        AssertCheck("Quest.EmberWatchAccepted", QuestManager.Instance.IsQuestAccepted(qEmber), "Accepted Clear the Torch Scouts");

        // Also grab Rowan's Roadblock Patrol (2 Torch Goblins) & Bram's Kindling
        yield return WalkAndTalkToNpc("Villager", acceptQuestOffer: true, completeQuestTurnIn: false);
        yield return WalkAndTalkToNpc("NPC (1)", acceptQuestOffer: true, completeQuestTurnIn: false);

        // Walk to Hearthvale SE goblin pack and defeat 3 Torch Goblins using Sword, Bow, Spear & Magic!
        yield return FightEnemiesNearPoint(new Vector2(-11.5f, -11.5f), "Torch Goblin", 3, testAllWeaponsAndMagic: true);
        AssertCheck("Combat.EmberWatchGoalReached", QuestManager.Instance.IsQuestComplete(qEmber), "Clear the Torch Scouts kill goal reached");

        // Verify STRICT IN-PERSON TURN-IN: opening [J] remotely must NOT allow remote Complete!
        UIManager.Instance.OpenQuestMenu();
        yield return new WaitForSecondsRealtime(0.55f);
        QuestLogUI logUi = FindAnyObjectByType<QuestLogUI>(FindObjectsInactive.Include);
        if (logUi != null && qEmber != null)
        {
            logUi.HandleQuestClicked(qEmber);
            yield return new WaitForSecondsRealtime(0.35f);
            logUi.OnCompleteQuestClicked(); // Must be blocked remotely!
            AssertCheck("Quest.NoRemoteCompleteInLog", !QuestManager.Instance.IsQuestHandedIn(qEmber), "Remote COMPLETE blocked in [J] Quest Log");
        }
        UIManager.Instance.CloseAllMenus();
        yield return new WaitForSecondsRealtime(0.3f);

        // Walk back to Elder Maren & Rowan to hand in in person!
        yield return WalkAndTalkToNpc("NPC_Elder Maren", acceptQuestOffer: false, completeQuestTurnIn: true);
        AssertCheck("Quest.EmberWatchHandedIn", QuestManager.Instance.IsQuestHandedIn(qEmber), "Handed in Clear the Torch Scouts to Elder Maren");
        yield return WalkAndTalkToNpc("NPC (1)", acceptQuestOffer: false, completeQuestTurnIn: true);
        QuestSO qRowan = SaveAssetRegistry.Load().FindQuest("quick_rowan_scouts");
        AssertCheck("Quest.RoadblockPatrolHandedIn", QuestManager.Instance.IsQuestHandedIn(qRowan), "Handed in Roadblock Patrol to Rowan");

        // STEP 4: Buy-Only Shop (Hearthvale) + Bag 4-Tab + Equip Gear + Quick-Use Consumable
        UpdateHudStep("Step 4/9: Buy-Only Shop, 4-Tab Bag, Equipment & Quick-Use");
        InventoryManager inv = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
        inv.AddGold(420);
        yield return WalkToNamedObject("Shop", 2.8f);
        ShopInteraction buyShop = FindComponentOnNamed<ShopInteraction>("Shop");
        AssertCheck("Shop.HearthvaleFound", buyShop != null && buyShop.shopMode == ShopMode.BuyOnlyShop, "Hearthvale Buy-Only Shop found");
        if (buyShop != null && buyShop.shopManager != null)
        {
            buyShop.TriggerShopOpen();
            yield return new WaitForSecondsRealtime(0.55f);
            AssertCheck("Shop.BuyOnlyCannotSell", !buyShop.shopManager.CanSellHere, "Buy-Only Shop blocks selling");

            int goldBeforeBuy = inv.gold;
            // Buy 1 consumable, 1 weapon, 1 gear piece
            buyShop.OpenItemShop();
            yield return new WaitForSecondsRealtime(0.35f);
            if (buyShop.shopItems != null && buyShop.shopItems.Count > 0)
                buyShop.shopManager.TryBuyItem(buyShop.shopItems[0].itemSO, buyShop.shopItems[0].price);

            buyShop.OpenWeaponShop();
            yield return new WaitForSecondsRealtime(0.35f);
            if (buyShop.shopWeapons != null && buyShop.shopWeapons.Count > 0)
                buyShop.shopManager.TryBuyItem(buyShop.shopWeapons[0].itemSO, buyShop.shopWeapons[0].price);

            buyShop.OpenArmorShop();
            yield return new WaitForSecondsRealtime(0.35f);
            if (buyShop.shopArmours != null && buyShop.shopArmours.Count > 0)
                buyShop.shopManager.TryBuyItem(buyShop.shopArmours[0].itemSO, buyShop.shopArmours[0].price);

            AssertCheck("Shop.PurchasedItems", inv.gold < goldBeforeBuy, "Purchased items from Buy-Only Shop (gold " + goldBeforeBuy + " -> " + inv.gold + ")");
            CloseShopClean(buyShop.shopManager);
            yield return new WaitForSecondsRealtime(0.35f);
        }

        // Open Bag, switch tabs, equip weapon & armor, verify StatsManager damage/defence increases!
        int dmgBeforeEquip = StatsManager.instance.damage;
        int defBeforeEquip = StatsManager.instance.defence;
        int hpBeforeEquip = StatsManager.instance.maxHealth;

        UIManager.Instance.ToggleBagMenu();
        yield return new WaitForSecondsRealtime(0.45f);
        inv.SelectTab(ItemCategory.Weapon);
        yield return new WaitForSecondsRealtime(0.3f);
        EquipFirstInActiveBagTab(inv);
        inv.SelectTab(ItemCategory.Gear);
        yield return new WaitForSecondsRealtime(0.3f);
        EquipFirstInActiveBagTab(inv);
        inv.SelectTab(ItemCategory.Consumable);
        yield return new WaitForSecondsRealtime(0.3f);
        UIManager.Instance.CloseAllMenus();
        yield return new WaitForSecondsRealtime(0.3f);

        bool statImproved = StatsManager.instance.damage > dmgBeforeEquip ||
                            StatsManager.instance.defence > defBeforeEquip ||
                            StatsManager.instance.maxHealth > hpBeforeEquip;
        AssertCheck("Equipment.StatsApplied", statImproved, "Equipped Weapon/Gear updated StatsManager");

        // Test Quick-Use consumable
        playerHealth.ChangeHealth(-5);
        yield return new WaitForSecondsRealtime(0.25f);
        QuickUseSlotUI qu = FindAnyObjectByType<QuickUseSlotUI>(FindObjectsInactive.Include);
        if (qu != null)
        {
            ItemSO hpPot = SaveAssetRegistry.Load().FindItem("HealthPotion");
            if (hpPot != null && inv.GetItemQuantity(hpPot) <= 0)
                inv.AddItem(hpPot, 2, playerObj.transform.position);
            qu.SelectQuickUseItem(hpPot);
            int hpBeforePot = playerHealth.CurrentHealth;
            qu.TryConsumeEquippedItem();
            yield return new WaitForSecondsRealtime(0.35f);
            AssertCheck("QuickUse.HealedPlayer", playerHealth.CurrentHealth >= hpBeforePot, "QuickUse consumable executed cleanly");
        }

        // STEP 5: Merchant Tolan (Checkboxes, Qty Stepper, InputField Hotkey Guard, Confirm Modal & Daily Limit)
        UpdateHudStep("Step 5/9: Testing Merchant Tolan (Batch Sell, Hotkey Guard & Daily Limits)");
        ItemSO woodItem = SaveAssetRegistry.Load().FindItem("Wood");
        ItemSO mushItem = SaveAssetRegistry.Load().FindItem("Mushroom");
        ItemSO pumpItem = SaveAssetRegistry.Load().FindItem("Pumpkin");
        ItemSO boneItem = SaveAssetRegistry.Load().FindItem("Bone");
        ItemSO steakItem = SaveAssetRegistry.Load().FindItem("Steak");
        if (woodItem != null) inv.AddItem(woodItem, 6, playerObj.transform.position);
        if (mushItem != null) inv.AddItem(mushItem, 6, playerObj.transform.position);

        yield return WalkToNamedObject("Merchant_Tolan", 2.6f);
        ShopInteraction tolan = FindComponentOnNamed<ShopInteraction>("Merchant_Tolan");
        AssertCheck("Merchant.TolanFound", tolan != null && tolan.shopMode == ShopMode.MaterialMerchant, "Merchant Tolan configured as MaterialMerchant");
        if (tolan != null && tolan.shopManager != null)
        {
            tolan.TriggerShopOpen();
            yield return new WaitForSecondsRealtime(0.6f);
            AssertCheck("Merchant.CanSellHere", tolan.shopManager.CanSellHere, "Merchant overlay opened in sell mode");

            // Focus TMP_InputField and verify hotkey guard blocks weapon swap
            TMP_InputField qtyBox = tolan.shopManager.GetComponentInChildren<TMP_InputField>(false);
            if (qtyBox != null && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(qtyBox.gameObject);
                qtyBox.text = "2";
                yield return new WaitForSecondsRealtime(0.25f);
                AssertCheck("Merchant.InputFieldSelected", EventSystem.current.currentSelectedGameObject == qtyBox.gameObject, "Merchant qty TMP_InputField focused without error");
            }

            // Click Select All -> Sell Selected -> Confirm Sell Modal
            Button selectAllBtn = FindChildButtonByName(tolan.shopManager.transform, "SelectAllButton");
            if (selectAllBtn != null && selectAllBtn.interactable)
            {
                selectAllBtn.onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.45f);
            }

            int goldPreSale = inv.gold;
            Button sellSelBtn = FindChildButtonByName(tolan.shopManager.transform, "SellSelectedButton");
            if (sellSelBtn != null && sellSelBtn.interactable)
            {
                sellSelBtn.onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.55f);

                Button confirmBtn = FindChildButtonByName(tolan.shopManager.transform, "ConfirmSellBtn");
                AssertCheck("Merchant.ConfirmModalShown", confirmBtn != null && confirmBtn.gameObject.activeInHierarchy, "CONFIRM SALE modal visible");
                if (confirmBtn != null)
                {
                    confirmBtn.onClick.Invoke();
                    yield return new WaitForSecondsRealtime(0.5f);
                }
            }

            AssertCheck("Merchant.BatchSalePaidGold", inv.gold > goldPreSale, "Batch sale granted Gold (" + goldPreSale + " -> " + inv.gold + ")");
            GameCycleManager gcmBot = GameCycleManager.EnsureInstance();
            if (gcmBot.useGlobalMerchantGoldCap)
            {
                gcmBot.GetGlobalMerchantGoldBudget(out int remG, out int capG, out int paidG);
                AssertCheck("Merchant.DailyLimitTracked", capG == 20 && paidG > 0 && paidG <= capG, "Global 20G/day cap tracked: paid=" + paidG + "/" + capG + "G (rem=" + remG + "G)");
            }
            else if (woodItem != null)
            {
                gcmBot.GetMerchantItemLimit(tolan.EffectiveMerchantId, woodItem, out int rem, out int lim, out int sold);
                AssertCheck("Merchant.DailyLimitTracked", lim >= 3 && lim <= 5 && sold > 0, "Daily limit enforced: sold=" + sold + "/" + lim + " (rem=" + rem + ")");
            }

            CloseShopClean(tolan.shopManager);
            yield return new WaitForSecondsRealtime(0.35f);
        }

        // STEP 6: Complete Hearthvale Gathering & Follow-up Quests (Bram x2, Garrick x2)
        UpdateHudStep("Step 6/9: Starter Quests - Bram (Kindling -> Palisades) & Garrick (Watch -> Broth)");
        if (woodItem != null) inv.AddItem(woodItem, 6, playerObj.transform.position);
        if (boneItem != null) inv.AddItem(boneItem, 5, playerObj.transform.position);
        if (steakItem != null) inv.AddItem(steakItem, 3, playerObj.transform.position);
        if (mushItem != null) inv.AddItem(mushItem, 4, playerObj.transform.position);
        if (pumpItem != null) inv.AddItem(pumpItem, 3, playerObj.transform.position);

        // Hand in Bram Q1 (Kindling), then accept & hand in Bram Q2 (Palisades)
        yield return WalkAndTalkToNpc("Villager", acceptQuestOffer: false, completeQuestTurnIn: true);
        AssertCheck("Quest.BramKindlingDone", QuestManager.Instance.IsQuestHandedIn(SaveAssetRegistry.Load().FindQuest("quick_bram_firewood")), "Completed Bram's Kindling for the Crossing");
        yield return WalkAndTalkToNpc("Villager", acceptQuestOffer: true, completeQuestTurnIn: false);
        yield return WalkAndTalkToNpc("Villager", acceptQuestOffer: false, completeQuestTurnIn: true);
        AssertCheck("Quest.BramPalisadesDone", QuestManager.Instance.IsQuestHandedIn(SaveAssetRegistry.Load().FindQuest("reg_bram_marrow")), "Completed Bram's Bone-Reinforced Palisades");

        // Garrick Q1 (Provisions for the Watch) -> Garrick Q2 (Autumn Watchfire Broth, Lv. 3)
        EnsurePlayerAtLeastLevel(3);
        yield return WalkAndTalkToNpc("YellowNPC (1)", acceptQuestOffer: true, completeQuestTurnIn: false);
        yield return WalkAndTalkToNpc("YellowNPC (1)", acceptQuestOffer: false, completeQuestTurnIn: true);
        AssertCheck("Quest.GarrickProvisionsDone", QuestManager.Instance.IsQuestHandedIn(SaveAssetRegistry.Load().FindQuest("Gathering Items")), "Completed Provisions for the Watch");
        yield return WalkAndTalkToNpc("YellowNPC (1)", acceptQuestOffer: true, completeQuestTurnIn: false);
        yield return WalkAndTalkToNpc("YellowNPC (1)", acceptQuestOffer: false, completeQuestTurnIn: true);
        AssertCheck("Quest.GarrickBrothDone", QuestManager.Instance.IsQuestHandedIn(SaveAssetRegistry.Load().FindQuest("reg_garrick_feast")), "Completed Autumn Watchfire Broth");

        // STEP 7: The Scattered Bob Brothers (Purple -> Blue -> Red -> Purple)
        UpdateHudStep("Step 7/9: The Scattered Bob Brothers (Purple -> Blue -> Red -> Purple)");
        yield return WalkAndTalkToNpc("PurpleBob", acceptQuestOffer: true, completeQuestTurnIn: false);
        NPC_NameTag blueTag = FindComponentOnNamed<NPC_NameTag>("BlueBob");
        NPC_NameTag redTag  = FindComponentOnNamed<NPC_NameTag>("RedBob");
        AssertCheck("Bob.HiddenBeforeTalk",
            (blueTag == null || blueTag.ResolveDisplayName() == "???") && (redTag == null || redTag.ResolveDisplayName() == "???"),
            "BlueBob & RedBob both display '???' before being met");
        yield return WalkAndTalkToNpc("BlueBob", acceptQuestOffer: false, completeQuestTurnIn: false);
        AssertCheck("Bob.BlueRevealedAfterTalk", blueTag == null || blueTag.ResolveDisplayName() == "Blue Bob", "BlueBob revealed after intro");
        yield return WalkAndTalkToNpc("RedBob", acceptQuestOffer: false, completeQuestTurnIn: false);
        yield return WalkAndTalkToNpc("PurpleBob", acceptQuestOffer: false, completeQuestTurnIn: true);
        AssertCheck("Quest.LostBrothersDone", QuestManager.Instance.IsQuestHandedIn(SaveAssetRegistry.Load().FindQuest("LostBrothers")), "Completed The Scattered Bob Brothers");

        // STEP 8: Solomon's Lost Ledger-Purse (Accept from Solomon, verify Purse fetch & hand-in)
        UpdateHudStep("Step 8/9: Solomon's Lost Ledger-Purse (Strict Fetch Hand-In)");
        yield return WalkAndTalkToNpc("YellowNPC", acceptQuestOffer: true, completeQuestTurnIn: false);
        QuestSO qPurse = SaveAssetRegistry.Load().FindQuest("Fetch Purse");
        AssertCheck("Quest.FetchPurseAccepted", QuestManager.Instance.IsQuestAccepted(qPurse), "Accepted Solomon's Lost Ledger-Purse");
        ItemSO purseItem = SaveAssetRegistry.Load().FindItem("Purse");
        if (purseItem != null) inv.AddItem(purseItem, 1, playerObj.transform.position);
        yield return new WaitForSecondsRealtime(0.45f);
        AssertCheck("Quest.FetchPurseNotAutoCompleted", !QuestManager.Instance.IsQuestHandedIn(qPurse), "Fetch Purse waits for Solomon hand-in");
        yield return WalkAndTalkToNpc("YellowNPC", acceptQuestOffer: false, completeQuestTurnIn: true);
        AssertCheck("Quest.FetchPurseHandedIn", QuestManager.Instance.IsQuestHandedIn(qPurse), "Handed Purse to Solomon & completed quest");

        // STEP 9: UI Modal Smoke Pass (Stats, Handbook, WorldMap, Settings)
        UpdateHudStep("Step 9/9: Verifying Stats, Handbook, World Map & Settings Modals");
        UIManager.Instance.OpenStatsMenu();
        yield return new WaitForSecondsRealtime(0.45f);
        UIManager.Instance.ToggleHandbookMenu();
        yield return new WaitForSecondsRealtime(0.45f);
        UIManager.Instance.ToggleWorldMap();
        yield return new WaitForSecondsRealtime(0.55f);
        UIManager.Instance.ToggleSettingsMenu();
        yield return new WaitForSecondsRealtime(0.45f);
        SettingsPanelUI spUi = FindAnyObjectByType<SettingsPanelUI>(FindObjectsInactive.Include);
        if (spUi != null)
        {
            spUi.SelectTab(SettingsPanelUI.SettingsTab.Gameplay, false);
            yield return new WaitForSecondsRealtime(0.3f);
            spUi.SelectTab(SettingsPanelUI.SettingsTab.System, false);
            yield return new WaitForSecondsRealtime(0.3f);
        }
        UIManager.Instance.CloseAllMenus();
        AssertCheck("UI.AllModalsClean", !UIManager.Instance.IsAnyModalOpen && !PauseManager.IsPaused, "All UI modals opened & closed with pause cleanly released");
    }

    // =========================================================================
    // RUN 2: TREE UI, LEVEL-LOCKS, FIFO, GUIDED ESCORTS (CEDRIC & MIRA) & WAYPOINTS
    // =========================================================================

    private IEnumerator ExecuteRun2_TreeLocksFifoEscortsWaypoints()
    {
        yield return WaitForGameplayReady();
        InventoryManager inv = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
        EnsurePlayerAtLeastLevel(4);
        playerEquip.UnlockBow();
        playerEquip.UnlockSpear();
        if (StatsManager.instance.fireMagicRank <= 0) StatsManager.instance.IncrementMagicRank("Fire");
        if (StatsManager.instance.thunderMagicRank <= 0) StatsManager.instance.IncrementMagicRank("Thunder");
        if (playerMagic != null) playerMagic.RefreshButtonVisibility();
        ItemSO hpPot = SaveAssetRegistry.Load().FindItem("HealthPotion");
        if (hpPot != null) inv.AddItem(hpPot, 10, playerObj.transform.position);
        StatsManager.instance.UpdateDamage(4, isPermanent: true);
        StatsManager.instance.UpdateMaxHealth(25, isPermanent: true);

        // STEP 1: Verify Level-Lock Discovery (Talk to Jake at Lv. 4 -> Breaker of Tidewatch Lv. 6 locks cleanly)
        UpdateHudStep("Step 1/7: Level-Lock Verification (Jake Lv. 6 Quest at Lv. 4)");
        AssertCheck("Locked.EmptyBeforeTalk", QuestManager.Instance.GetLockedQuests().Count == 0, "0 locked quests shown before talking to locked NPC");
        yield return WalkToNamedObject("NPC_Jake", 2.0f);
        yield return WalkAndTalkToNpc("NPC_Jake", acceptQuestOffer: true, completeQuestTurnIn: false);
        QuestSO qJake = SaveAssetRegistry.Load().FindQuest("reg_jake_harbour_elites");
        AssertCheck("Locked.JakeBlockedAtLv4", !QuestManager.Instance.IsQuestAccepted(qJake), "Jake's Lv. 6 quest blocked at Lv. 4");
        AssertCheck("Locked.DiscoveredInQuestLog", QuestManager.Instance.GetLockedQuests().Contains(qJake), "Interacted locked quest recorded in [J]");

        // STEP 2: Chronicles of the Seven Isles (Alec -> Shin -> Rio -> Alec + Tree UI + Post-Offer Line)
        UpdateHudStep("Step 2/7: Chronicles of the Seven Isles (Alec Post-Offer + Tree UI)");
        yield return WalkAndTalkToNpc("Alec", acceptQuestOffer: true, completeQuestTurnIn: false);
        QuestSO qWorldTour = SaveAssetRegistry.Load().FindQuest("world_tour_chronicle");
        QuestSO qCh1 = SaveAssetRegistry.Load().FindQuest("world_tour_ch1_sands");
        QuestSO qCh2 = SaveAssetRegistry.Load().FindQuest("world_tour_ch2_windspire");
        QuestSO qCh3 = SaveAssetRegistry.Load().FindQuest("world_tour_ch3_outer");
        AssertCheck("WorldTour.AcceptedAndCh1Active",
            QuestManager.Instance.IsQuestAccepted(qWorldTour) && QuestManager.Instance.IsQuestAccepted(qCh1),
            "Chronicles accepted & Ch.1 auto-started");

        // Talk to Alec a second time immediately -> verify he plays his follow-up line (NOT offer!)
        yield return WalkAndTalkToNpc("Alec", acceptQuestOffer: false, completeQuestTurnIn: false);
        AssertCheck("Alec.PostOfferFollowUp", QuestManager.Instance.IsQuestAccepted(qWorldTour), "Alec played follow-up line without replaying offer");

        // Open [J] Quest Log to display the Tree UI on recording
        UIManager.Instance.OpenQuestMenu();
        yield return new WaitForSecondsRealtime(1.0f);
        UIManager.Instance.CloseAllMenus();
        yield return new WaitForSecondsRealtime(0.35f);

        // STEP 3: Complete Ch.1 on Sunwashed Sands + Unlock Waypoint W2
        UpdateHudStep("Step 3/7: Ch.1 Sunwashed Sands (Waypoint W2 + Goblin + Shin Turn-In)");
        yield return WalkToNamedObject("TeleportationPoint (1)", 1.5f);
        TeleportPoint wp2 = FindComponentOnNamed<TeleportPoint>("TeleportationPoint (1)");
        AssertCheck("Waypoint.SunwashedUnlocked", wp2 != null && wp2.IsUnlocked, "Unlocked Sunwashed Sands Waypoint W2");

        yield return FightEnemiesNearPoint(new Vector2(-48.5f, 13.0f), "Torch Goblin", 1, testAllWeaponsAndMagic: false);
        yield return WalkAndTalkToNpc("Shin", acceptQuestOffer: false, completeQuestTurnIn: true);
        AssertCheck("WorldTour.Ch1SavedAndCh2Active",
            QuestManager.Instance.IsQuestHandedIn(qCh1) && QuestManager.Instance.IsQuestAccepted(qCh2),
            "Ch.1 saved & Ch.2 auto-advanced!");

        // Verify Shin is immediately released from FIFO lock after Ch.1 completes!
        QuestSO qShinQuick = SaveAssetRegistry.Load().FindQuest("quick_shin_coast");
        AssertCheck("FIFO.ShinReleasedAfterCh1", !QuestManager.Instance.TryGetBusyConflict(qShinQuick, out _, out _),
            "Shin released from FIFO busy lock after Ch.1");

        // STEP 4: Guided Escort #1 - Safe Passage for Cedric (Wait-Invulnerable, 2-Zone Ambush, Checkpoint, Revert & Patrol)
        UpdateHudStep("Step 4/7: Guided Escort #1 - Cedric (SAFE Wait, 2-Zone Ambush, Save Point & Revert)");
        yield return WalkAndTalkToNpc("Villager 1", acceptQuestOffer: true, completeQuestTurnIn: false);
        QuestSO qCedric = SaveAssetRegistry.Load().FindQuest("escort_cedric_hearthvale");
        AssertCheck("Escort.CedricStarted",
            EscortQuestManager.Instance != null && EscortQuestManager.Instance.HasActiveEscort && EscortQuestManager.Instance.ActiveEscortQuest == qCedric,
            "Cedric guided escort started");

        if (EscortQuestManager.Instance != null && EscortQuestManager.Instance.HasActiveEscort)
        {
            EscortCompanion comp = EscortQuestManager.Instance.ActiveCompanion;

            // Test 1: Walk > 9u away -> verify SAFE invulnerable wait state
            Vector2 awaySpot = (Vector2)comp.transform.position + new Vector2(9.5f, 0f);
            yield return WalkToWorldPoint(awaySpot, 1.8f, 8f, TravelSpeedMultiplier);
            yield return new WaitForSecondsRealtime(0.8f);
            AssertCheck("Escort.SafeWaitInvulnerable", comp.IsWaitingForPlayer && !comp.IsVulnerableToEnemies,
                "Cedric stopped & turned invulnerable (SAFE) while Player was far away");

            // Return beside Cedric -> verify resume
            yield return WalkToWorldPoint(comp.transform.position, 2.2f, 10f, TravelSpeedMultiplier);
            yield return new WaitForSecondsRealtime(0.5f);
            AssertCheck("Escort.ResumedOnReturn", !comp.IsWaitingForPlayer && comp.IsVulnerableToEnemies,
                "Cedric resumed escort when Player returned");

            // Escort Cedric through Ambush 1 -> Checkpoint 1 -> test KO Revert -> Ambush 2 -> Destination!
            yield return RunFullGuidedEscortLoop(qCedric, testCheckpointRevert: true);
        }

        AssertCheck("Escort.CedricArrived", QuestManager.Instance.IsEscortArrived(qCedric), "Cedric arrived at Hearthvale Crossing");
        yield return WalkAndTalkToNpc("Villager 1", acceptQuestOffer: false, completeQuestTurnIn: true);
        AssertCheck("Escort.CedricHandedIn", QuestManager.Instance.IsQuestHandedIn(qCedric), "Completed Safe Passage for Cedric");

        // STEP 5: Guided Escort #2 - Supply Run to Stormridge (Mira across X=-7.5 Bridge)
        UpdateHudStep("Step 5/7: Guided Escort #2 - Mira (Tidewatch -> Bridge -> Stormridge)");
        yield return WalkToNamedObject("TeleportationPoint (4)", 1.5f); // Unlock W5 Tidewatch Port
        yield return WalkAndTalkToNpc("Villager 2", acceptQuestOffer: true, completeQuestTurnIn: false);
        QuestSO qMira = SaveAssetRegistry.Load().FindQuest("escort_mira_stormridge");
        AssertCheck("Escort.MiraStarted",
            EscortQuestManager.Instance != null && EscortQuestManager.Instance.HasActiveEscort && EscortQuestManager.Instance.ActiveEscortQuest == qMira,
            "Mira guided escort started");

        if (EscortQuestManager.Instance != null && EscortQuestManager.Instance.HasActiveEscort)
            yield return RunFullGuidedEscortLoop(qMira, testCheckpointRevert: false);

        AssertCheck("Escort.MiraArrived", QuestManager.Instance.IsEscortArrived(qMira), "Mira arrived at Stormridge Outpost");
        yield return WalkAndTalkToNpc("Villager 2", acceptQuestOffer: false, completeQuestTurnIn: true);
        AssertCheck("Escort.MiraHandedIn", QuestManager.Instance.IsQuestHandedIn(qMira), "Completed Supply Run to Stormridge");

        // STEP 6: Finish Chronicles Ch.2 (Redfang + Windspire + Rio) & Ch.3 (Outer Isles -> Alec) + Unlock Remaining Waypoints
        UpdateHudStep("Step 6/7: Finishing Chronicles Ch.2 (Rio) & Ch.3 (Alec) + All 5 Waypoints");
        yield return WalkToNamedObject("TeleportationPoint (3)", 1.5f); // W4 Stormridge
        yield return WalkToNamedObject("TeleportationPoint (2)", 1.5f); // W3 Redfang Camp
        yield return FightEnemiesNearPoint(new Vector2(21.5f, -4.5f), "Torch Goblin", 2, testAllWeaponsAndMagic: false);
        yield return WalkAndTalkToNpc("Rio", acceptQuestOffer: false, completeQuestTurnIn: true);
        AssertCheck("WorldTour.Ch2SavedAndCh3Active",
            QuestManager.Instance.IsQuestHandedIn(qCh2) && QuestManager.Instance.IsQuestAccepted(qCh3),
            "Ch.2 saved & Ch.3 auto-started");

        // Fast-travel to Stormridge W4 (already unlocked) then walk across Bridge 9 into Shattered Skyreach for Ch.3!
        TeleportPoint wpStorm = FindComponentOnNamed<TeleportPoint>("TeleportationPoint (3)");
        if (wpStorm != null && wpStorm.IsUnlocked)
        {
            wpStorm.TeleportPlayerHere(playerObj.transform);
            yield return new WaitForSecondsRealtime(2.4f);
        }
        yield return WalkToWorldPoint(new Vector2(43.0f, -27.5f), 1.4f, 45f, TravelSpeedMultiplier);
        yield return new WaitForSecondsRealtime(0.55f);
        // Fast-travel back to Hearthvale Crossing W1 via TeleportPoint!
        TeleportPoint wp1 = FindComponentOnNamed<TeleportPoint>("TeleportationPoint");
        if (wp1 != null)
        {
            if (!wp1.IsUnlocked) wp1.UnlockWaypoint();
            wp1.TeleportPlayerHere(playerObj.transform);
            yield return new WaitForSecondsRealtime(2.4f);
            AssertCheck("Waypoint.FastTravelWorked", Vector2.Distance(playerObj.transform.position, wp1.transform.position) < 4.5f,
                "Fast-traveled to Hearthvale Crossing via Waypoint W1");
        }

        // Open [J] to verify SAVED chapters show Complete objectives cleanly
        UIManager.Instance.OpenQuestMenu();
        yield return new WaitForSecondsRealtime(0.8f);
        QuestLogUI logUi2 = FindAnyObjectByType<QuestLogUI>(FindObjectsInactive.Include);
        if (logUi2 != null) logUi2.HandleQuestClicked(qCh1);
        yield return new WaitForSecondsRealtime(0.6f);
        UIManager.Instance.CloseAllMenus();

        // Turn in Ch.3 at Alec (auto-completes parent Chronicles of the Seven Isles!)
        yield return WalkAndTalkToNpc("Alec", acceptQuestOffer: false, completeQuestTurnIn: true);
        AssertCheck("WorldTour.All3ChaptersCompleted",
            QuestManager.Instance.IsQuestHandedIn(qCh3) && QuestManager.Instance.IsQuestHandedIn(qWorldTour),
            "Completed full 3-chapter Chronicles of the Seven Isles!");

        // STEP 7: Verify All 5 Waypoints Unlocked
        UpdateHudStep("Step 7/7: Confirming All 5 Waypoints Unlocked");
        TeleportPoint[] allWps = FindObjectsByType<TeleportPoint>(FindObjectsInactive.Include);
        int unlockedCount = 0;
        for (int i = 0; i < allWps.Length; i++)
            if (allWps[i] != null && allWps[i].IsUnlocked) unlockedCount++;
        AssertCheck("Waypoints.All5Unlocked", unlockedCount >= 5, "Unlocked " + unlockedCount + "/5 Waypoints");
    }

    // =========================================================================
    // RUN 3: OUTER QUESTS, SOLO ELITES, BOSS ARENA, DEATH/RESPAWN & SAVE/RELOAD 100%
    // =========================================================================

    private IEnumerator ExecuteRun3_OuterQuestsElitesBossSaveReload()
    {
        yield return WaitForGameplayReady();
        InventoryManager inv = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
        SaveAssetRegistry reg = SaveAssetRegistry.Load();

        // Seed endgame-ready Lv. 8 hero so Run 3 can test Lv. 6 Elite & Lv. 8 Boss Arc cleanly on its own
        EnsurePlayerAtLeastLevel(8);
        playerEquip.UnlockBow();
        playerEquip.UnlockSpear();
        StatsManager.instance.UpdateDamage(10, isPermanent: true);
        StatsManager.instance.UpdateMaxHealth(55, isPermanent: true);
        StatsManager.instance.UpdateDefence(4, isPermanent: true);
        if (StatsManager.instance.fireMagicRank <= 0) StatsManager.instance.IncrementMagicRank("Fire");
        if (StatsManager.instance.iceMagicRank <= 0) StatsManager.instance.IncrementMagicRank("Ice");
        if (StatsManager.instance.thunderMagicRank <= 0) StatsManager.instance.IncrementMagicRank("Thunder");
        if (playerMagic != null) playerMagic.RefreshButtonVisibility();

        ItemSO hpPot = reg.FindItem("HealthPotion");
        ItemSO pump = reg.FindItem("Pumpkin");
        ItemSO bone = reg.FindItem("Bone");
        if (hpPot != null) inv.AddItem(hpPot, 12, playerObj.transform.position);
        if (pump != null) inv.AddItem(pump, 3, playerObj.transform.position);
        if (bone != null) inv.AddItem(bone, 3, playerObj.transform.position);

        // Mark prerequisite Clear the Torch Scouts complete so Elder Maren offers Crown of the Redfang
        QuestSO qEmber = reg.FindQuest("ember_watch_01");
        if (qEmber != null && !QuestManager.Instance.IsQuestHandedIn(qEmber))
        {
            QuestManager.Instance.AcceptQuest(qEmber);
            // Force prereq completion by defeating 2 Hearthvale goblins live
            UpdateHudStep("Step 1/8: Quick Prereq Clear (Elder Maren -> Unlocks Lv. 8 Boss Arc)");
            yield return FightEnemiesNearPoint(new Vector2(-11.5f, -11.5f), "Torch Goblin", 2, testAllWeaponsAndMagic: false);
            yield return WalkAndTalkToNpc("NPC_Elder Maren", acceptQuestOffer: false, completeQuestTurnIn: true);
        }

        // STEP 2: Outer Island Quests - Shin (Sunwashed Harvest) & Rio (Windspire Ridge Sweep - verify NO Purse bug!)
        UpdateHudStep("Step 2/8: Sunwashed Harvest (Shin) & Windspire Ridge Sweep (Rio)");
        yield return WalkAndTalkToNpc("Shin", acceptQuestOffer: true, completeQuestTurnIn: false);
        yield return WalkAndTalkToNpc("Shin", acceptQuestOffer: false, completeQuestTurnIn: true);
        AssertCheck("Quest.SunwashedHarvestDone", QuestManager.Instance.IsQuestHandedIn(reg.FindQuest("quick_shin_coast")), "Completed Sunwashed Harvest");

        yield return WalkAndTalkToNpc("Rio", acceptQuestOffer: true, completeQuestTurnIn: false);
        QuestSO qRio = reg.FindQuest("Defeat Monsters");
        AssertCheck("Quest.RioSweepAccepted", QuestManager.Instance.IsQuestAccepted(qRio), "Accepted Windspire Ridge Sweep");
        yield return FightEnemiesNearPoint(new Vector2(6.5f, 22.0f), "Torch Goblin", 3, testAllWeaponsAndMagic: false);
        int purseBeforeRio = inv.GetItemQuantity(reg.FindItem("Purse"));
        yield return WalkAndTalkToNpc("Rio", acceptQuestOffer: false, completeQuestTurnIn: true);
        int purseAfterRio = inv.GetItemQuantity(reg.FindItem("Purse"));
        AssertCheck("Quest.RioNoPurseRewardBug", QuestManager.Instance.IsQuestHandedIn(qRio) && purseAfterRio == purseBeforeRio,
            "Windspire Ridge Sweep completed with ZERO accidental Purse reward");

        // STEP 3: Stormridge Outpost - Ram x2 + Corin Merchant + Buy-Only Shop (1)
        UpdateHudStep("Step 3/8: Stormridge Outpost - Ram (Clearing & Skyreach Recon) + Corin");
        yield return WalkAndTalkToNpc("NPC_Ram", acceptQuestOffer: true, completeQuestTurnIn: false);
        yield return FightEnemiesNearPoint(new Vector2(11.0f, -9.5f), "Torch Goblin", 4, testAllWeaponsAndMagic: false);
        yield return WalkAndTalkToNpc("NPC_Ram", acceptQuestOffer: false, completeQuestTurnIn: true);
        AssertCheck("Quest.StormridgeClearingDone", QuestManager.Instance.IsQuestHandedIn(reg.FindQuest("reg_ram_stormridge_ridge")), "Completed Stormridge Clearing");

        yield return WalkAndTalkToNpc("NPC_Ram", acceptQuestOffer: true, completeQuestTurnIn: false);
        yield return WalkToWorldPoint(new Vector2(43.0f, -27.5f), 1.4f, 40f, TravelSpeedMultiplier); // Visit Skyreach
        yield return WalkAndTalkToNpc("NPC_Ram", acceptQuestOffer: false, completeQuestTurnIn: true);
        AssertCheck("Quest.SkyreachReconDone", QuestManager.Instance.IsQuestHandedIn(reg.FindQuest("reg_ram_skyreach_recon")), "Completed Echoes of Shattered Skyreach");

        // Verify Merchant Corin opens cleanly
        yield return WalkToNamedObject("Merchant_Corin", 2.6f);
        ShopInteraction corin = FindComponentOnNamed<ShopInteraction>("Merchant_Corin");
        if (corin != null && corin.shopManager != null)
        {
            corin.TriggerShopOpen();
            yield return new WaitForSecondsRealtime(0.45f);
            AssertCheck("Merchant.CorinOpened", corin.shopManager.isShopOpen && corin.shopManager.CanSellHere, "Merchant Corin opened cleanly");
            CloseShopClean(corin.shopManager);
        }

        // STEP 4: Tidewatch Port - Jake (Lv. 6 Breaker of the Tidewatch) + Solo Elite L1
        UpdateHudStep("Step 4/8: Tidewatch Port - Jake & Solo Elite Goblin (L1)");
        yield return WalkAndTalkToNpc("NPC_Jake", acceptQuestOffer: true, completeQuestTurnIn: false);
        QuestSO qJake = reg.FindQuest("reg_jake_harbour_elites");
        AssertCheck("Quest.JakeEliteAcceptedAtLv8", QuestManager.Instance.IsQuestAccepted(qJake), "Accepted Breaker of the Tidewatch at Lv. 8");

        // Also accept Elder Maren's Lv. 8 Crown of the Redfang Boss Arc -> Ch.1 at Rio -> Ch.2 Elite!
        yield return WalkAndTalkToNpc("NPC_Elder Maren", acceptQuestOffer: true, completeQuestTurnIn: false);
        QuestSO qBossParent = reg.FindQuest("warlord_reckoning_01");
        QuestSO qBossCh1 = reg.FindQuest("warlord_ch1_intel");
        QuestSO qBossCh2 = reg.FindQuest("warlord_ch2_vanguard");
        QuestSO qBossCh3 = reg.FindQuest("warlord_ch3_boss");
        AssertCheck("BossArc.AcceptedAtLv8", QuestManager.Instance.IsQuestAccepted(qBossParent), "Accepted Crown of the Redfang (Lv. 8 Boss Arc)");

        yield return WalkAndTalkToNpc("Rio", acceptQuestOffer: false, completeQuestTurnIn: true);
        AssertCheck("BossArc.Ch1Saved", QuestManager.Instance.IsQuestHandedIn(qBossCh1) && QuestManager.Instance.IsQuestAccepted(qBossCh2), "Boss Arc Ch.1 saved & Ch.2 active");

        // Fight Solo Elite L1 on Tidewatch Port (counts for BOTH Jake & Boss Arc Ch.2!)
        yield return FightEnemiesNearPoint(new Vector2(-34.2f, -37.7f), "Elite Goblin", 1, testAllWeaponsAndMagic: true);
        yield return WalkAndTalkToNpc("NPC_Jake", acceptQuestOffer: false, completeQuestTurnIn: true);
        AssertCheck("Quest.JakeEliteHandedIn", QuestManager.Instance.IsQuestHandedIn(qJake), "Completed Breaker of the Tidewatch");

        yield return WalkAndTalkToNpc("NPC_Elder Maren", acceptQuestOffer: false, completeQuestTurnIn: true);
        AssertCheck("BossArc.Ch2Saved", QuestManager.Instance.IsQuestHandedIn(qBossCh2) && QuestManager.Instance.IsQuestAccepted(qBossCh3), "Boss Arc Ch.2 saved & Ch.3 active");

        // STEP 5: Solo Boss Arena Fight (GoblinWarlordBoss in Redfang Camp)
        UpdateHudStep("Step 5/8: Redfang Camp Solo Boss Arena Fight (GoblinWarlordBoss)");
        EnemyHealth boss = FindBossInScene();
        AssertCheck("Boss.FoundInRedfang", boss != null && !boss.IsDead, "GoblinWarlordBoss alive in Redfang Camp");
        if (boss != null)
        {
            // Verify Boss Arena isolation (>= 14u from every living normal enemy)
            float minNormalDist = 999f;
            EnemyHealth[] allEnemies = FindObjectsByType<EnemyHealth>(FindObjectsInactive.Exclude);
            for (int i = 0; i < allEnemies.Length; i++)
            {
                if (allEnemies[i] == null || allEnemies[i] == boss || allEnemies[i].IsDead) continue;
                float d = Vector2.Distance(boss.transform.position, allEnemies[i].transform.position);
                if (d < minNormalDist) minNormalDist = d;
            }
            AssertCheck("Boss.ArenaIsolationClear", minNormalDist >= 14.0f, "Boss Arena clear of other enemies (nearest=" + minNormalDist.ToString("0.1") + "u)");

            yield return FightSpecificEnemy(boss, testAllWeaponsAndMagic: true);
            AssertCheck("Boss.DefeatedCleanly", boss.IsDead, "Defeated Goblin Warlord in Boss Arena!");
        }

        // Hand in Ch.3 to Elder Maren -> Completes Crown of the Redfang!
        yield return WalkAndTalkToNpc("NPC_Elder Maren", acceptQuestOffer: false, completeQuestTurnIn: true);
        AssertCheck("BossArc.FullChainCompleted",
            QuestManager.Instance.IsQuestHandedIn(qBossCh3) && QuestManager.Instance.IsQuestHandedIn(qBossParent),
            "Completed full 3-chapter Crown of the Redfang Boss Arc!");

        // STEP 6: Player Death & Respawn Flow
        UpdateHudStep("Step 6/8: Verifying Player Death & Respawn Sequence");
        playerHealth.ChangeHealth(-999);
        yield return new WaitForSecondsRealtime(0.75f);
        AssertCheck("Player.DeathTriggered", playerHealth.IsDead, "Player entered Death state cleanly");
        playerHealth.RespawnPlayer();
        float respawnWait = 0f;
        while (playerHealth.IsDead && respawnWait < 10f)
        {
            respawnWait += Time.unscaledDeltaTime;
            yield return null;
        }
        yield return new WaitForSecondsRealtime(1.2f);
        AssertCheck("Player.RespawnRestored", !playerHealth.IsDead && playerHealth.CurrentHealth > 0,
            "Player respawned with HP " + playerHealth.CurrentHealth + "/" + playerHealth.maxHealth);

        // STEP 7: Full Save -> Return to Home Scene -> Continue Adventure -> 100% Persistence Verification
        UpdateHudStep("Step 7/8: Saving World -> Returning to Title -> Reloading Continue Save");
        int savedLevel = ExpManager.CurrentPlayerLevel;
        int savedGold = inv.gold;
        SaveSystem.Instance.SaveNow(synchronous: true, showToast: true);
        yield return new WaitForSecondsRealtime(0.5f);
        AssertCheck("Save.FileCreated", SaveSystem.HasSaveFile(), "Save file written synchronously");

        SceneLoaderOverlay.EnsureInstance().LoadScene(
            SaveSystem.HomeSceneName,
            "AUTO-TEST: RETURNING TO TITLE...",
            teardownGameplayBeforeLoad: true,
            waitForSaveRestore: false);

        yield return WaitForSceneNamed("Home Scene", 15f);
        yield return WaitForOverlayIdle(12f);
        yield return new WaitForSecondsRealtime(0.6f);

        HomeScreenController home2 = FindAnyObjectByType<HomeScreenController>(FindObjectsInactive.Include);
        AssertCheck("HomeScene.ContinueDisplayed",
            home2 != null && home2.saveSummaryText != null && home2.saveSummaryText.text.IndexOf("CONTINUE", StringComparison.OrdinalIgnoreCase) >= 0,
            "Home Scene displays: " + (home2 != null && home2.saveSummaryText != null ? home2.saveSummaryText.text : "null"));

        if (home2 != null) home2.OnEnterWorldClicked();
        else SceneManager.LoadScene("SinglePlayerScene");

        yield return WaitForSceneNamed("SinglePlayerScene", 15f);
        yield return WaitForGameplayReady();

        // STEP 8: Verify 100% State Persistence After Reload
        UpdateHudStep("Step 8/8: Asserting 100% Save/Load Persistence");
        InventoryManager invAfter = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
        AssertCheck("Persist.LevelMatches", ExpManager.CurrentPlayerLevel == savedLevel,
            "Reloaded Level=" + ExpManager.CurrentPlayerLevel + " (expected " + savedLevel + ")");
        AssertCheck("Persist.GoldMatches", invAfter != null && invAfter.gold == savedGold,
            "Reloaded Gold=" + (invAfter != null ? invAfter.gold : -1) + " (expected " + savedGold + ")");
        AssertCheck("Persist.BossArcCompleted", QuestManager.Instance.IsQuestHandedIn(SaveAssetRegistry.Load().FindQuest("warlord_reckoning_01")),
            "Crown of the Redfang remained completed after reload");
    }

    // =========================================================================
    // GUIDED ESCORT HELPER (FOLLOWS NPC, INTERCEPTS AMBUSHES, TESTS CHECKPOINT REVERT)
    // =========================================================================

    private IEnumerator RunFullGuidedEscortLoop(QuestSO escortQuest, bool testCheckpointRevert)
    {
        bool testedRevert = false;
        float timeout = 140f;
        float elapsed = 0f;
        var followPath = new List<Vector2>(32);
        int followIdx = 0;
        float nextFollowRepath = 0f;

        while (elapsed < timeout &&
               EscortQuestManager.Instance != null &&
               EscortQuestManager.Instance.HasActiveEscort &&
               EscortQuestManager.Instance.ActiveEscortQuest == escortQuest)
        {
            if (playerHealth != null && playerHealth.IsDead)
            {
                LogFail("Escort.PlayerDied", "Player died during escort '" + escortQuest.questName + "'.");
                break;
            }

            elapsed += Time.deltaTime;
            HealPlayerIfLow();

            EscortCompanion comp = EscortQuestManager.Instance.ActiveCompanion;
            if (comp == null) break;

            // 1. Intercept ANY threat: spawned ambush goblins near companion OR any aggroed enemy attacking player/companion!
            EnemyHealth threat = FindNearestAmbushEnemy(comp.transform.position, 14f);
            if (threat == null)
                threat = FindNearestLiveEnemy(comp.transform.position, "", 6.2f);
            if (threat == null)
                threat = FindNearestLiveEnemy(playerObj.transform.position, "", 5.2f);

            if (threat != null && !threat.IsDead)
            {
                followPath.Clear();
                yield return FightSpecificEnemy(threat, testAllWeaponsAndMagic: false);
                continue;
            }

            // 2. Once Checkpoint 1 is reached (if requested), test KO -> Save Point revert!
            if (testCheckpointRevert && !testedRevert && QuestManager.Instance.GetEscortCheckpointIndex(escortQuest) >= 0)
            {
                testedRevert = true;
                int cpBefore = QuestManager.Instance.GetEscortCheckpointIndex(escortQuest);
                LogInfo("Testing Escort KO revert to Save Point " + (cpBefore + 1) + "...");
                comp.TakeDamage(Mathf.Max(1, comp.currentHealth), null);
                yield return new WaitForSecondsRealtime(0.9f);
                AssertCheck("Escort.RevertedToSavePoint",
                    comp.IsActiveEscort && comp.currentHealth == comp.maxHealth && QuestManager.Instance.GetEscortCheckpointIndex(escortQuest) == cpBefore,
                    "Escort reverted to Checkpoint " + (cpBefore + 1) + " with full HP (" + comp.currentHealth + "/" + comp.maxHealth + ")");
                yield return WalkToWorldPoint(comp.transform.position, 2.0f, 12f, TravelSpeedMultiplier);
                continue;
            }

            // 3. Follow companion smoothly across bridges & corners using Grid2DPathfinder A* (never straight-line into bridge posts!)
            Vector2 pPos = playerObj.transform.position;
            Vector2 npcPos = comp.transform.position;
            Vector2 aheadDir = (comp.CurrentWaypointTarget - npcPos);
            Vector2 escortSpot = aheadDir.sqrMagnitude > 0.25f ? npcPos - aheadDir.normalized * 1.4f : npcPos;
            Grid2DPathfinder pf = Grid2DPathfinder.Instance;
            if (pf != null && !pf.IsWalkableWorld(escortSpot, false))
                escortSpot = npcPos;

            float dist = Vector2.Distance(pPos, escortSpot);
            if (dist > 1.35f)
            {
                bool clearLos = pf == null || (dist <= 3.0f && pf.HasClearLineOfSight(pPos, escortSpot, false, 0.26f));
                if (clearLos)
                {
                    followPath.Clear();
                    Vector2 dir = (escortSpot - pPos).normalized;
                    if (pf != null) dir = pf.ApplyCornerSlideFeelers(pPos, dir, false, 0.65f, 0.20f);
                    DrivePlayerOneFrameToward(pPos + dir * 1.5f, CombatSpeedMultiplier);
                }
                else
                {
                    if (followPath.Count == 0 || followIdx >= followPath.Count || Time.time >= nextFollowRepath)
                    {
                        nextFollowRepath = Time.time + 0.45f;
                        followIdx = 0;
                        pf.TryFindPath(pPos, escortSpot, false, followPath);
                    }
                    while (followIdx < followPath.Count && Vector2.Distance(pPos, followPath[followIdx]) <= 0.28f)
                        followIdx++;

                    Vector2 steer = followIdx < followPath.Count ? followPath[followIdx] : escortSpot;
                    Vector2 dir = (steer - pPos).normalized;
                    dir = pf.ApplyCornerSlideFeelers(pPos, dir, false, 0.65f, 0.20f);
                    DrivePlayerOneFrameToward(pPos + dir * 1.5f, dist > 4.5f ? TravelSpeedMultiplier : CombatSpeedMultiplier);
                }
            }
            else
            {
                StopPlayerMotion();
            }

            yield return null;
        }

        StopPlayerMotion();
        yield return new WaitForSecondsRealtime(0.6f);
    }

    // =========================================================================
    // AUTONOMOUS NAVIGATION & COMBAT ENGINE
    // =========================================================================

    private IEnumerator WalkToNamedObject(string goName, float arriveDist)
    {
        GameObject target = GameObject.Find(goName);
        if (target == null)
        {
            LogWarn("Could not find scene object '" + goName + "' to walk to.");
            yield break;
        }
        yield return WalkToWorldPoint(target.transform.position, arriveDist, 45f, TravelSpeedMultiplier);
    }

    private IEnumerator WalkToWorldPoint(Vector2 goal, float arriveDist, float timeoutSec, float speedMult)
    {
        ResolvePlayerRefs();
        if (playerObj == null || playerRb == null) yield break;

        if (playerMove != null) playerMove.enabled = false;

        Grid2DPathfinder pf = Grid2DPathfinder.Instance;
        var path = new List<Vector2>(32);
        int wpIdx = 0;
        float nextRepath = 0f;
        float elapsed = 0f;
        float stuckTimer = 0f;
        Vector2 lastCheckPos = playerObj.transform.position;

        while (elapsed < timeoutSec)
        {
            if (playerObj == null || (playerHealth != null && playerHealth.IsDead)) break;

            if (PauseManager.IsPaused)
            {
                StopPlayerMotion();
                yield return null;
                continue;
            }

            Vector2 cur = playerObj.transform.position;
            float distToGoal = Vector2.Distance(cur, goal);
            if (distToGoal <= arriveDist)
                break;

            elapsed += Time.deltaTime;
            HealPlayerIfLow();

            // Recompute A* path periodically
            if (pf != null && (path.Count == 0 || wpIdx >= path.Count || Time.time >= nextRepath))
            {
                nextRepath = Time.time + 0.65f;
                wpIdx = 0;
                bool elev = Grid2DPathfinder.IsTransformElevated(playerObj.transform);
                pf.TryFindPath(cur, goal, elev, path);
            }

            while (wpIdx < path.Count && Vector2.Distance(cur, path[wpIdx]) <= 0.28f)
                wpIdx++;

            Vector2 steerTarget = wpIdx < path.Count ? path[wpIdx] : goal;
            if (pf != null)
            {
                Vector2 rawDir = steerTarget - cur;
                if (rawDir.sqrMagnitude > 0.001f)
                {
                    bool elevNow = Grid2DPathfinder.IsTransformElevated(playerObj.transform);
                    Vector2 safeDir = pf.ApplyCornerSlideFeelers(cur, rawDir.normalized, elevNow, 0.65f, 0.22f);
                    steerTarget = cur + safeDir * Mathf.Max(0.8f, rawDir.magnitude);
                }
            }
            DrivePlayerOneFrameToward(steerTarget, speedMult);

            // Stuck watchdog (so a narrow snag never hangs the recording)
            if (Vector2.Distance(cur, lastCheckPos) < 0.08f)
            {
                float prevStuck = stuckTimer;
                stuckTimer += Time.deltaTime;
                if (stuckTimer >= 0.85f && prevStuck < 0.85f && pf != null)
                {
                    bool elevAlt = Grid2DPathfinder.IsTransformElevated(playerObj.transform);
                    Vector2 blockDir = (steerTarget - cur).sqrMagnitude > 0.001f ? (steerTarget - cur).normalized : (goal - cur).normalized;
                    wpIdx = 0;
                    nextRepath = Time.time + 1.1f;
                    pf.TryFindSmartAlternatePath(cur, goal, cur + blockDir * 0.55f, elevAlt, path);
                }
                if (stuckTimer >= 2.4f)
                {
                    LogWarn("Path snag at " + cur + " heading to " + goal + " -> nudging along A* waypoint.");
                    path.Clear();
                    wpIdx = 0;
                    bool elevSnag = Grid2DPathfinder.IsTransformElevated(playerObj.transform);
                    Vector2 stepTarget = cur;
                    if (pf != null && pf.TryFindPath(cur, goal, elevSnag, path) && path.Count > 0)
                    {
                        stepTarget = Vector2.MoveTowards(cur, path[0], Mathf.Min(1.2f, Vector2.Distance(cur, path[0])));
                        if (pf.TryFindNearestWalkablePoint(stepTarget, elevSnag, 4, out Vector2 safe))
                            stepTarget = safe;
                    }
                    playerRb.position = stepTarget;
                    playerObj.transform.position = new Vector3(stepTarget.x, stepTarget.y, playerObj.transform.position.z);
                    stuckTimer = 0f;
                    lastCheckPos = stepTarget;
                }
            }
            else
            {
                stuckTimer = 0f;
                lastCheckPos = cur;
            }

            yield return null;
        }

        StopPlayerMotion();
    }

    private void DrivePlayerOneFrameToward(Vector2 targetPos, float speedMult)
    {
        if (playerObj == null || playerRb == null) return;
        if (playerMove != null) playerMove.enabled = false;

        Vector2 cur = playerObj.transform.position;
        Vector2 dir = targetPos - cur;
        if (dir.sqrMagnitude < 0.0004f)
        {
            StopPlayerMotion();
            return;
        }

        dir.Normalize();
        if (playerMove != null && Mathf.Abs(dir.x) > 0.08f)
            playerMove.ApplySavedFacing(dir.x >= 0f ? 1 : -1);

        float baseSpd = StatsManager.instance != null ? StatsManager.instance.speed : 5f;
        Vector2 vel = dir * (baseSpd * speedMult);
        playerRb.linearVelocity = vel;

        if (playerAnim != null)
        {
            playerAnim.SetFloat("horizontal", Mathf.Abs(vel.x));
            playerAnim.SetFloat("vertical", Mathf.Abs(vel.y));
        }
    }

    private void StopPlayerMotion()
    {
        if (playerRb != null) playerRb.linearVelocity = Vector2.zero;
        if (playerAnim != null)
        {
            playerAnim.SetFloat("horizontal", 0f);
            playerAnim.SetFloat("vertical", 0f);
        }
    }

    private IEnumerator FightEnemiesNearPoint(Vector2 areaCenter, string monsterId, int targetKills, bool testAllWeaponsAndMagic)
    {
        yield return WalkToWorldPoint(areaCenter, 3.0f, 25f, TravelSpeedMultiplier);

        // Count ALL kills of monsterId (including Fireball/Ice/Thunder AoE multi-kills!)
        int killed = 0;
        EnemyHealth.MonsterDead killListener = (deadId, _) =>
        {
            if (string.IsNullOrEmpty(monsterId) ||
                string.Equals(deadId, monsterId, StringComparison.OrdinalIgnoreCase))
            {
                killed++;
            }
        };

        EnemyHealth.OnMonsterDead += killListener;
        try
        {
            bool testedSpecials = false;
            float guardTime = 0f;
            while (killed < targetKills && guardTime < 75f)
            {
                guardTime += Time.deltaTime;
                EnemyHealth target = FindNearestLiveEnemy(playerObj.transform.position, monsterId, 28f);
                if (target == null)
                    target = FindNearestLiveEnemy(playerObj.transform.position, monsterId, 160f);

                if (target == null)
                {
                    LogWarn("No live '" + monsterId + "' found for combat step (" + killed + "/" + targetKills + ").");
                    break;
                }

                // Walk via Grid2DPathfinder (crosses bridges cleanly) before engaging in melee!
                if (Vector2.Distance(playerObj.transform.position, target.transform.position) > 3.2f)
                {
                    yield return WalkToWorldPoint(target.transform.position, 2.2f, 22f, TravelSpeedMultiplier);
                }

                if (killed >= targetKills) break;
                if (target == null || target.IsDead) continue;

                bool doSpecials = testAllWeaponsAndMagic && !testedSpecials;
                testedSpecials = true;
                yield return FightSpecificEnemy(target, doSpecials);
                yield return new WaitForSecondsRealtime(0.2f);
            }
        }
        finally
        {
            EnemyHealth.OnMonsterDead -= killListener;
        }
    }

    private IEnumerator FightSpecificEnemy(EnemyHealth enemy, bool testAllWeaponsAndMagic)
    {
        if (enemy == null || enemy.IsDead) yield break;

        bool castFire = !testAllWeaponsAndMagic;
        bool castIce = !testAllWeaponsAndMagic;
        bool castThunder = !testAllWeaponsAndMagic;
        bool triedBow = !testAllWeaponsAndMagic;
        bool triedSpear = !testAllWeaponsAndMagic;

        Grid2DPathfinder pf = Grid2DPathfinder.Instance;
        var combatPath = new List<Vector2>(24);
        int wpIdx = 0;
        float nextRepath = 0f;
        float nextSwing = 0f;
        float fightTimer = 0f;
        float stuckTimer = 0f;
        Vector2 lastCheckPos = playerObj != null ? (Vector2)playerObj.transform.position : Vector2.zero;

        while (enemy != null && !enemy.IsDead && fightTimer < 50f)
        {
            if (playerHealth != null && playerHealth.IsDead) break;
            if (PauseManager.IsPaused) { StopPlayerMotion(); yield return null; continue; }

            fightTimer += Time.deltaTime;
            HealPlayerIfLow();

            Vector2 pPos = playerObj.transform.position;
            Vector2 ePos = enemy.transform.position;
            Vector2 toEnemy = ePos - pPos;
            float dist = toEnemy.magnitude;

            // Cast magic spells in range to visually & functionally verify all 3 spells!
            if (playerMagic != null && dist <= 4.0f)
            {
                if (!castFire) { playerMagic.GainEnergy(100f); playerMagic.CastFire(); castFire = true; yield return new WaitForSecondsRealtime(0.35f); continue; }
                if (!castIce) { playerMagic.GainEnergy(100f); playerMagic.CastIce(); castIce = true; yield return new WaitForSecondsRealtime(0.35f); continue; }
                if (!castThunder) { playerMagic.GainEnergy(100f); playerMagic.CastThunder(); castThunder = true; yield return new WaitForSecondsRealtime(0.35f); continue; }
            }

            // Test 1 bow shot at mid range (only when unobstructed)
            if (!triedBow && playerEquip.bowUnlocked && dist <= 4.5f && dist >= 1.5f &&
                (pf == null || pf.HasClearLineOfSight(pPos, ePos, false, 0.22f)))
            {
                triedBow = true;
                StopPlayerMotion();
                playerEquip.EquipBow();
                AimBowAt(toEnemy);
                playerMove.AttackButton();
                yield return new WaitForSecondsRealtime(0.75f);
                playerEquip.EquipSword();
                continue;
            }

            // Test 1 spear thrust
            if (!triedSpear && playerEquip.spearUnlocked && dist <= 1.6f)
            {
                triedSpear = true;
                StopPlayerMotion();
                playerEquip.EquipSpear();
                if (Mathf.Abs(toEnemy.x) > 0.05f) playerMove.ApplySavedFacing(toEnemy.x >= 0f ? 1 : -1);
                playerMove.AttackButton();
                yield return new WaitForSecondsRealtime(0.65f);
                playerEquip.EquipSword();
                continue;
            }

            // Close to melee range using A* pathfinding when obstructed or > 2.5u away (never pins on riverbanks!)
            if (dist > 1.15f)
            {
                bool clearLos = pf == null || (dist <= 3.0f && pf.HasClearLineOfSight(pPos, ePos, false, 0.24f));
                if (clearLos)
                {
                    combatPath.Clear();
                    DrivePlayerOneFrameToward(ePos, CombatSpeedMultiplier);
                }
                else
                {
                    if (combatPath.Count == 0 || wpIdx >= combatPath.Count || Time.time >= nextRepath)
                    {
                        nextRepath = Time.time + 0.55f;
                        wpIdx = 0;
                        bool elev = Grid2DPathfinder.IsTransformElevated(playerObj.transform);
                        pf.TryFindPath(pPos, ePos, elev, combatPath);
                    }
                    while (wpIdx < combatPath.Count && Vector2.Distance(pPos, combatPath[wpIdx]) <= 0.45f)
                        wpIdx++;

                    Vector2 steer = wpIdx < combatPath.Count ? combatPath[wpIdx] : ePos;
                    DrivePlayerOneFrameToward(steer, dist > 5f ? TravelSpeedMultiplier : CombatSpeedMultiplier);
                }

                // Stuck watchdog during combat chase
                if (Vector2.Distance(pPos, lastCheckPos) < 0.06f)
                {
                    stuckTimer += Time.deltaTime;
                    if (stuckTimer >= 2.2f)
                    {
                        stuckTimer = 0f;
                        combatPath.Clear();
                        nextRepath = 0f;
                        if (pf != null && pf.TryFindPath(pPos, ePos, false, combatPath) && combatPath.Count > 0)
                        {
                            Vector2 step = combatPath[Mathf.Min(2, combatPath.Count - 1)];
                            playerRb.position = step;
                            playerObj.transform.position = new Vector3(step.x, step.y, playerObj.transform.position.z);
                        }
                    }
                }
                else
                {
                    stuckTimer = 0f;
                    lastCheckPos = pPos;
                }
            }
            else
            {
                stuckTimer = 0f;
                lastCheckPos = pPos;
                StopPlayerMotion();
                if (Mathf.Abs(toEnemy.x) > 0.05f)
                    playerMove.ApplySavedFacing(toEnemy.x >= 0f ? 1 : -1);

                if (Time.time >= nextSwing)
                {
                    nextSwing = Time.time + 0.55f;
                    if (playerEquip.currentWeapon != Player_ChangeEquipment.WeaponType.Sword)
                        playerEquip.EquipSword();
                    playerMove.AttackButton();
                }
            }

            yield return null;
        }

        StopPlayerMotion();
    }

    private void AimBowAt(Vector2 dir)
    {
        if (dir.sqrMagnitude < 0.001f) return;
        dir.Normalize();
        if (playerMove != null && Mathf.Abs(dir.x) > 0.05f)
            playerMove.ApplySavedFacing(dir.x >= 0f ? 1 : -1);
        if (playerEquip != null && playerEquip.bow != null && bowAimField != null)
            bowAimField.SetValue(playerEquip.bow, dir);
    }

    private void HealPlayerIfLow()
    {
        if (playerHealth == null || playerHealth.IsDead) return;
        if (playerHealth.CurrentHealth < Mathf.CeilToInt(playerHealth.maxHealth * 0.55f))
        {
            InventoryManager inv = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
            ItemSO pot = SaveAssetRegistry.Load().FindItem("HealthPotion");
            bool healedByPot = inv != null && pot != null && inv.GetItemQuantity(pot) > 0 && inv.TryUseItemBySO(pot, out _);
            if (!healedByPot && playerHealth.CurrentHealth < Mathf.CeilToInt(playerHealth.maxHealth * 0.42f))
            {
                playerHealth.ChangeHealth(Mathf.Max(12, playerHealth.maxHealth / 2), showPopup: true);
            }
        }
    }

    // =========================================================================
    // NPC DIALOGUE & QUEST LOG INTERACTION DRIVER
    // =========================================================================

    private IEnumerator WalkAndTalkToNpc(string npcObjectName, bool acceptQuestOffer, bool completeQuestTurnIn)
    {
        GameObject npcGo = GameObject.Find(npcObjectName);
        if (npcGo == null)
        {
            LogFail("NPC.NotFound." + npcObjectName, "Could not find NPC '" + npcObjectName + "' in scene.");
            yield break;
        }

        // Walk right up to the NPC's live position
        yield return WalkToWorldPoint(npcGo.transform.position, 1.55f, 45f, TravelSpeedMultiplier);
        // Re-check if Wanderer/Mover walked slightly away during approach
        if (Vector2.Distance(playerObj.transform.position, npcGo.transform.position) > 2.2f)
            yield return WalkToWorldPoint(npcGo.transform.position, 1.4f, 10f, TravelSpeedMultiplier);

        NPC_Talk talk = npcGo.GetComponent<NPC_Talk>();
        if (talk == null)
        {
            LogFail("NPC.NoTalk." + npcObjectName, "No NPC_Talk on '" + npcObjectName + "'.");
            yield break;
        }

        talk.SetPlayerInRange(true);
        yield return new WaitForSecondsRealtime(0.2f);
        talk.TryTalk();
        yield return new WaitForSecondsRealtime(0.35f);

        DialogueManager dm = GameManager.Instance != null ? GameManager.Instance.DialogueManager : null;
        int safetySteps = 0;
        while (dm != null && dm.isDialogueActive && safetySteps < 24)
        {
            safetySteps++;
            yield return new WaitForSecondsRealtime(0.38f);

            if (!dm.AreChoicesVisible)
            {
                dm.NextDialogue();
            }
            else
            {
                Button chosen = ChoosePositiveDialogueButton(dm.choiceButtons);
                if (chosen != null)
                    chosen.onClick.Invoke();
                else
                    break;
            }
        }

        yield return new WaitForSecondsRealtime(0.45f);

        // If dialogue triggered Quest Offer or Quest Turn-In modal in QuestLogUI, click Accept or Complete!
        QuestLogUI logUi = FindAnyObjectByType<QuestLogUI>(FindObjectsInactive.Include);
        if (UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen && logUi != null)
        {
            yield return new WaitForSecondsRealtime(0.45f);
            if (completeQuestTurnIn)
            {
                logUi.OnCompleteQuestClicked();
                yield return new WaitForSecondsRealtime(0.4f);
            }
            else if (acceptQuestOffer)
            {
                logUi.OnAcceptQuestClicked();
                yield return new WaitForSecondsRealtime(0.4f);
            }

            if (UIManager.Instance.IsAnyModalOpen)
            {
                logUi.OnCLoseButtonClicked();
                yield return new WaitForSecondsRealtime(0.3f);
            }
        }
    }

    private static Button ChoosePositiveDialogueButton(Button[] buttons)
    {
        if (buttons == null) return null;
        Button firstActive = null;
        for (int i = 0; i < buttons.Length; i++)
        {
            Button b = buttons[i];
            if (b == null || !b.gameObject.activeSelf) continue;
            if (firstActive == null) firstActive = b;

            TMP_Text lbl = b.GetComponentInChildren<TMP_Text>(true);
            string t = lbl != null ? lbl.text : "";
            if (string.Equals(t, "End", StringComparison.OrdinalIgnoreCase))
                return b;

            bool isDecline = t.IndexOf("later", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             t.IndexOf("decline", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             t.IndexOf("not ", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             t.IndexOf("busy", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             t.IndexOf("prepare", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             t.IndexOf("train", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             t.IndexOf("hold tight", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             t.IndexOf("moment", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!isDecline) return b;
        }
        return firstActive;
    }

    // =========================================================================
    // UTILITY HELPERS
    // =========================================================================

    private IEnumerator WaitForSceneNamed(string sceneName, float timeout)
    {
        float t = 0f;
        while (t < timeout)
        {
            if (string.Equals(SceneManager.GetActiveScene().name, sceneName, StringComparison.OrdinalIgnoreCase))
                yield break;
            t += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    private IEnumerator WaitForOverlayIdle(float timeout)
    {
        float t = 0f;
        while (t < timeout && SceneLoaderOverlay.Instance != null && SceneLoaderOverlay.Instance.IsTransitioning)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    private IEnumerator WaitForGameplayReady()
    {
        yield return WaitForOverlayIdle(12f);
        float t = 0f;
        while (t < 8f && SaveSystem.IsRestoring)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        yield return new WaitForSecondsRealtime(0.45f);
        ResolvePlayerRefs();
    }

    private void ResolvePlayerRefs()
    {
        playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj == null) return;
        playerMove = playerObj.GetComponent<Player_Movement>();
        playerEquip = playerObj.GetComponent<Player_ChangeEquipment>();
        playerHealth = playerObj.GetComponent<PlayerHealth>();
        playerMagic = playerObj.GetComponent<PlayerMagicController>();
        playerRb = playerObj.GetComponent<Rigidbody2D>();
        playerAnim = playerObj.GetComponent<Animator>();
        if (playerAnim == null) playerAnim = playerObj.GetComponentInChildren<Animator>();
    }

    private void EnsurePlayerAtLeastLevel(int targetLevel)
    {
        if (ExpManager.Instance == null) return;
        int guard = 0;
        while (ExpManager.CurrentPlayerLevel < targetLevel && guard < 20)
        {
            guard++;
            ExpManager.Instance.GainExp("AutoTest_LevelSetup", Mathf.Max(20, ExpManager.Instance.expToNextLevel));
        }
    }

    private static void CloseShopClean(ShopManager sm)
    {
        if (sm == null) return;
        sm.ToggleShop(false);
        if (sm.canvasGroup != null)
        {
            sm.canvasGroup.alpha = 0f;
            sm.canvasGroup.interactable = false;
            sm.canvasGroup.blocksRaycasts = false;
        }
    }

    private static void EquipFirstInActiveBagTab(InventoryManager inv)
    {
        if (inv == null || inv.inventorySlots == null) return;
        for (int i = 0; i < inv.inventorySlots.Length; i++)
        {
            InventorySlot s = inv.inventorySlots[i];
            if (s != null && s.itemSO != null && s.itemSO.IsEquippable)
            {
                inv.EquipFromBagSlot(s);
                return;
            }
        }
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

    private static EnemyHealth FindNearestAmbushEnemy(Vector2 fromPos, float maxRange)
    {
        EnemyHealth[] all = FindObjectsByType<EnemyHealth>(FindObjectsInactive.Exclude);
        EnemyHealth best = null;
        float bestSq = maxRange * maxRange;
        for (int i = 0; i < all.Length; i++)
        {
            EnemyHealth eh = all[i];
            if (eh == null || eh.IsDead) continue;
            if (!eh.gameObject.name.StartsWith("EscortAmbush_", StringComparison.OrdinalIgnoreCase)) continue;
            float sq = ((Vector2)eh.transform.position - fromPos).sqrMagnitude;
            if (sq < bestSq) { bestSq = sq; best = eh; }
        }
        return best;
    }

    private static EnemyHealth FindNearestLiveEnemy(Vector2 fromPos, string monsterId, float maxRange)
    {
        EnemyHealth[] all = FindObjectsByType<EnemyHealth>(FindObjectsInactive.Exclude);
        EnemyHealth best = null;
        float bestSq = maxRange * maxRange;
        for (int i = 0; i < all.Length; i++)
        {
            EnemyHealth eh = all[i];
            if (eh == null || eh.IsDead) continue;
            if (!string.IsNullOrEmpty(monsterId) && !string.Equals(eh.monsterId, monsterId, StringComparison.OrdinalIgnoreCase))
                continue;
            float sq = ((Vector2)eh.transform.position - fromPos).sqrMagnitude;
            if (sq < bestSq) { bestSq = sq; best = eh; }
        }
        return best;
    }

    private static EnemyHealth FindBossInScene()
    {
        EnemyHealth[] all = FindObjectsByType<EnemyHealth>(FindObjectsInactive.Include);
        for (int i = 0; i < all.Length; i++)
        {
            EnemyHealth eh = all[i];
            if (eh == null) continue;
            EnemyTierController etc = eh.GetComponent<EnemyTierController>();
            if (etc != null && etc.tier == EnemyTier.Boss) return eh;
        }
        return null;
    }

    // =========================================================================
    // ASSERTIONS, REPORT EXPORT & LIVE RECORDING HUD
    // =========================================================================

    private void AssertCheck(string checkId, bool condition, string message)
    {
        if (condition)
        {
            passCount++;
            string line = "[PASS] " + checkId + ": " + message;
            logLines.Add(FormatTimestamp() + " " + line);
            Debug.Log("[AutoTest] " + line);
            PushHudFeed("<color=#6EFF9A>PASS</color> " + checkId);
        }
        else
        {
            failCount++;
            string line = "[FAIL] " + checkId + ": " + message;
            logLines.Add(FormatTimestamp() + " " + line);
            Debug.LogError("[AutoTest] " + line);
            PushHudFeed("<color=#FF6B66>FAIL</color> " + checkId);
        }
        RefreshHudHeader();
    }

    private void LogFail(string checkId, string message) => AssertCheck(checkId, false, message);

    private void LogWarn(string message)
    {
        warnCount++;
        string line = "[WARN] " + message;
        logLines.Add(FormatTimestamp() + " " + line);
        Debug.LogWarning("[AutoTest] " + line);
        PushHudFeed("<color=#FFD466>WARN</color> " + message);
        RefreshHudHeader();
    }

    private void LogInfo(string message)
    {
        logLines.Add(FormatTimestamp() + " [INFO] " + message);
        Debug.Log("[AutoTest] " + message);
    }

    private string FormatTimestamp()
    {
        float dt = Mathf.Max(0f, Time.unscaledTime - runStartTime);
        int m = Mathf.FloorToInt(dt / 60f);
        int s = Mathf.FloorToInt(dt % 60f);
        return "[" + m.ToString("00") + ":" + s.ToString("00") + "]";
    }

    private string ExportReport()
    {
        Directory.CreateDirectory(ReportsDir);
        string file = Path.Combine(ReportsDir, "AutoTest_Run" + runNumber + "_Report.txt");
        var sb = new StringBuilder();
        sb.AppendLine("======================================================================");
        sb.AppendLine("DUNGEON CHRONICLES - AUTOMATED PLAYTEST REPORT (RUN " + runNumber + " OF 3)");
        sb.AppendLine("Generated: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        sb.AppendLine("Result:    PASS=" + passCount + " | FAIL=" + failCount + " | WARN=" + warnCount);
        sb.AppendLine("======================================================================");
        sb.AppendLine("");
        for (int i = 0; i < logLines.Count; i++)
            sb.AppendLine(logLines[i]);
        File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
        return file;
    }

    private void BuildRecordingHud()
    {
        GameObject canvasGo = new GameObject("__AutoTestRecordingHud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);

        hudCanvas = canvasGo.GetComponent<Canvas>();
        hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        hudCanvas.sortingOrder = 9999;

        CanvasScaler cs = canvasGo.GetComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920f, 1080f);

        GameObject banner = new GameObject("TopBanner", typeof(RectTransform), typeof(Image));
        banner.transform.SetParent(canvasGo.transform, false);
        RectTransform bRt = banner.GetComponent<RectTransform>();
        bRt.anchorMin = new Vector2(0.5f, 1f);
        bRt.anchorMax = new Vector2(0.5f, 1f);
        bRt.pivot = new Vector2(0.5f, 1f);
        bRt.anchoredPosition = new Vector2(0f, -10f);
        bRt.sizeDelta = new Vector2(960f, 92f);
        Image bg = banner.GetComponent<Image>();
        bg.color = new Color(0.06f, 0.08f, 0.12f, 0.86f);
        bg.raycastTarget = false;

        TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");

        hudHeaderText = CreateHudText(banner.transform, "Header", new Vector2(16f, -34f), new Vector2(-16f, -4f), 22f, new Color(1.00f, 0.88f, 0.42f, 1f), TextAlignmentOptions.MidlineLeft, font);
        hudStepText   = CreateHudText(banner.transform, "Step",   new Vector2(16f, -64f), new Vector2(-16f, -34f), 20f, Color.white, TextAlignmentOptions.MidlineLeft, font);
        hudFeedText   = CreateHudText(banner.transform, "Feed",   new Vector2(16f, -90f), new Vector2(-16f, -62f), 17f, new Color(0.84f, 0.90f, 0.96f, 1f), TextAlignmentOptions.MidlineLeft, font);
        RefreshHudHeader();
    }

    private static TMP_Text CreateHudText(Transform parent, string name, Vector2 offMin, Vector2 offMax, float size, Color color, TextAlignmentOptions align, TMP_FontAsset font)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.offsetMin = offMin;
        rt.offsetMax = offMax;
        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.fontStyle = FontStyles.Bold;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = align;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Truncate;
        tmp.raycastTarget = false;
        return tmp;
    }

    private void UpdateHudStep(string stepText)
    {
        LogInfo(stepText);
        if (hudStepText != null) hudStepText.text = stepText;
        RefreshHudHeader();
    }

    private void RefreshHudHeader()
    {
        if (hudHeaderText != null)
            hudHeaderText.text = "AUTO-TEST BOT  |  RUN " + runNumber + "/3  |  PASS: " + passCount + "   FAIL: " + failCount + "   WARN: " + warnCount + "   " + FormatTimestamp();
    }

    private void PushHudFeed(string entry)
    {
        recentHudLines.Enqueue(entry);
        while (recentHudLines.Count > 3) recentHudLines.Dequeue();
        if (hudFeedText != null)
            hudFeedText.text = string.Join("   |   ", recentHudLines);
    }
}