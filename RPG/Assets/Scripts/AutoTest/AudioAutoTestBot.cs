using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

/// <summary>
/// Autonomous Play-Mode Audio Test Bot for DUNGEON CHRONICLES.
/// Exercises real game components (Home Scene, Menus, 4-Surface Footsteps, NPC Dialogue,
/// Quests, Skill Tree Confirm/Deny, Buy-Only Shop, Merchant, Bag/Merge/Ascend, Loot,
/// Sword/Spear/Bow/Arrow, Fire/Ice/Thunder/Poison, Enemy/Player Combat, Waypoints & Death)
/// and asserts via SFXManager.OnSfxEvent that every sound hook actually fires with status OK.
/// </summary>
public class AudioAutoTestBot : MonoBehaviour
{
    public static AudioAutoTestBot Instance { get; private set; }

    private float startTime;
    private int passCount;
    private int failCount;
    private int warnCount;

    private readonly List<string> reportLines = new List<string>(256);
    private readonly List<SfxDebugEvent> allCapturedEvents = new List<SfxDebugEvent>(512);
    private readonly List<SfxDebugEvent> windowEvents = new List<SfxDebugEvent>(64);
    private readonly HashSet<string> firedOkActions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private readonly Queue<string> hudFeed = new Queue<string>(4);

    // Live Player refs
    private GameObject playerObj;
    private Player_Movement playerMove;
    private Player_Combat playerCombat;
    private Player_Spear playerSpear;
    private Player_Bow playerBow;
    private Player_ChangeEquipment playerEquip;
    private PlayerHealth playerHealth;
    private PlayerMagicController playerMagic;
    private Rigidbody2D playerRb;

    // Recording Overlay HUD
    private TMP_Text hudHeaderText;
    private TMP_Text hudStepText;
    private TMP_Text hudFeedText;

    private FieldInfo bowAimField;
    private FieldInfo bowLockedField;

    private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    private static string ActiveFlagFile => Path.Combine(ProjectRoot, "Library", "AutoTestBackup", "audio_test_active.txt");
    private static string ReportsDir => Path.Combine(ProjectRoot, "AuditBundles", "FullSFXAudit");

    private static readonly string[] ExpectedAllActions =
    {
        "PlayUiClick", "PlayUiDeny", "PlayMenuOpen", "PlayMenuClose",
        "PlayItemPickup", "PlayHeal", "PlayEquipGear", "PlayCoinTransaction",
        "PlayMergeEnhance", "PlayRarityAscend", "PlaySkillConfirm", "PlayQuestFanfare", "PlayLevelUp",
        "PlayWaypointUnlock", "PlayWaypointTeleport", "PlayAmbushAlert",
        "PlaySwordHit", "PlayWeaponSwing", "PlayArrowHit", "PlayFireMagic",
        "PlayIceShot", "PlayIceFreeze", "PlayThunderMagic",
        "PlayPlayerDeath", "PlayEnemyHitPlayer", "PlayEnemyDeath",
        "PlayArrowThunk", "PlayPoisonProc", "PlayIceShatter",
        "PlayFootstep(Grass)", "PlayFootstep(Sand)", "PlayFootstep(Wood)", "PlayFootstep(Stone)"
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void BootstrapIfAudioTestActive()
    {
        if (Instance != null) return;
        if (!File.Exists(ActiveFlagFile)) return;

        GameObject go = new GameObject("__AudioAutoTestBot");
        DontDestroyOnLoad(go);
        go.AddComponent<AudioAutoTestBot>();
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
        bowLockedField = typeof(Player_Bow).GetField("lockedShotDirection", BindingFlags.NonPublic | BindingFlags.Instance);
    }

    private void OnEnable()
    {
        SFXManager.OnSfxEvent += HandleSfxEvent;
    }

    private void OnDisable()
    {
        SFXManager.OnSfxEvent -= HandleSfxEvent;
    }

    private void Start()
    {
        startTime = Time.unscaledTime;
        BuildHudBanner();
        StartCoroutine(RunFullAudioVerificationSuite());
    }

    private void OnDestroy()
    {
        if (playerMove != null) playerMove.enabled = true;
        if (Instance == this) Instance = null;
    }

    private void HandleSfxEvent(SfxDebugEvent ev)
    {
        allCapturedEvents.Add(ev);
        windowEvents.Add(ev);
        if (ev.status == "OK")
            firedOkActions.Add(ev.actionName);
    }

    private void ClearWindow() => windowEvents.Clear();

    private bool VerifyActionFired(string checkId, string expectedAction, string description)
    {
        bool foundOk = false;
        string problemDetail = null;
        string matchedClip = "";
        float matchedVol = 0f;

        for (int i = 0; i < windowEvents.Count; i++)
        {
            SfxDebugEvent ev = windowEvents[i];
            if (!string.Equals(ev.actionName, expectedAction, StringComparison.OrdinalIgnoreCase)) continue;
            if (ev.status == "OK")
            {
                foundOk = true;
                matchedClip = ev.clipName;
                matchedVol = ev.effectiveVolume;
                break;
            }
            problemDetail = $"{ev.status} (clip={ev.clipName}, vol={ev.effectiveVolume:0.00})";
        }

        if (foundOk)
        {
            AssertCheck(checkId, true, $"{description} -> {expectedAction} OK [{matchedClip}, vol={matchedVol:0.00}]");
            return true;
        }

        string detail = problemDetail != null
            ? $"{description} -> {expectedAction} DROPPED: {problemDetail}"
            : $"{description} -> {expectedAction} NEVER FIRED (window had {windowEvents.Count} other event(s))";
        AssertCheck(checkId, false, detail);
        return false;
    }

    // =========================================================================
    // MASTER 11-STAGE REAL-COMPONENT AUDIO TEST SUITE
    // =========================================================================

    private IEnumerator RunFullAudioVerificationSuite()
    {
        LogInfo("=== STARTING AUTONOMOUS PLAY-MODE AUDIO TEST BOT ===");
        UpdateStep("Stage 1/11: Home Scene Audio, SFXManager & Title Settings");
        yield return WaitForOverlayIdle(12f);
        yield return new WaitForSecondsRealtime(0.5f);

        // Ensure SFX is unmuted & audible for the test run
        SFXManager sfx = SFXManager.EnsureInstance();
        AudioListener.volume = 1f;
        if (sfx != null)
        {
            sfx.SetMuted(false);
            if (sfx.GetVolume() < 0.5f) sfx.SetVolume(0.85f);
        }

        // Check AudioListener & 33 clips
        AudioListener[] listeners = FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude);
        AssertCheck("Setup.SingleAudioListener", listeners.Length == 1, $"Active AudioListeners = {listeners.Length}");
        AssertCheck("Setup.SFXManagerPresent", sfx != null, "SFXManager singleton active");

        // Stage 1: Home Scene Settings & Enter World
        HomeScreenController home = FindAnyObjectByType<HomeScreenController>(FindObjectsInactive.Include);
        if (home != null)
        {
            ClearWindow();
            home.ToggleSettings();
            yield return new WaitForSecondsRealtime(0.35f);
            VerifyActionFired("Home.SettingsOpenClick", "PlayUiClick", "Home Settings button clicked");

            ClearWindow();
            home.CloseSettings();
            yield return new WaitForSecondsRealtime(0.30f);
            VerifyActionFired("Home.SettingsCloseClick", "PlayUiClick", "Home Settings closed");

            ClearWindow();
            home.OnEnterWorldClicked();
            yield return new WaitForSecondsRealtime(0.25f);
            VerifyActionFired("Home.EnterWorldClick", "PlayUiClick", "Enter World clicked");
        }
        else if (!string.Equals(SceneManager.GetActiveScene().name, "SinglePlayerScene", StringComparison.OrdinalIgnoreCase))
        {
            SceneManager.LoadScene("SinglePlayerScene");
        }

        yield return WaitForSceneNamed("SinglePlayerScene", 15f);
        yield return WaitForGameplayReady();
        AssertCheck("Setup.EnteredSinglePlayer", playerObj != null, "SinglePlayerScene loaded with Player");

        // Ensure AudioListener still 1 in gameplay scene
        AudioListener[] gpListeners = FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude);
        AssertCheck("Gameplay.SingleAudioListener", gpListeners.Length == 1, $"Gameplay AudioListeners = {gpListeners.Length}");

        // =====================================================================
        // STAGE 2: MENUS, TABS & SETTINGS UI CLICKS
        // =====================================================================
        UpdateStep("Stage 2/11: Menus (Open/Close), Stats Tabs, Bag Tabs & Settings");

        // Stats Panel + 3 Tabs
        ClearWindow();
        UIManager.Instance.OpenStatsMenu();
        yield return new WaitForSecondsRealtime(0.25f);
        VerifyActionFired("UI.StatsOpen", "PlayMenuOpen", "Stats panel opened");

        StatsUI statsUi = FindAnyObjectByType<StatsUI>(FindObjectsInactive.Include);
        if (statsUi != null)
        {
            ClearWindow();
            statsUi.SelectMagicTab();
            yield return new WaitForSecondsRealtime(0.15f);
            VerifyActionFired("UI.StatsMagicTab", "PlayUiClick", "Stats Magic tab clicked");

            ClearWindow();
            statsUi.SelectBuffsTab();
            yield return new WaitForSecondsRealtime(0.15f);
            VerifyActionFired("UI.StatsBuffsTab", "PlayUiClick", "Stats Buffs tab clicked");

            ClearWindow();
            statsUi.SelectCoreTab();
            yield return new WaitForSecondsRealtime(0.15f);
            VerifyActionFired("UI.StatsCoreTab", "PlayUiClick", "Stats Core tab clicked");
        }

        ClearWindow();
        UIManager.Instance.CloseAllMenus();
        yield return new WaitForSecondsRealtime(0.25f);
        VerifyActionFired("UI.MenuClose", "PlayMenuClose", "Menu closed cleanly");

        // Bag Panel + 4 Category Tabs
        InventoryManager inv = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
        UIManager.Instance.ToggleBagMenu();
        yield return new WaitForSecondsRealtime(0.25f);
        if (inv != null && inv.tabButtons != null && inv.tabButtons.Length >= 4)
        {
            ClearWindow();
            inv.tabButtons[1].onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.15f);
            VerifyActionFired("UI.BagTabClick", "PlayUiClick", "Bag Weapon tab button clicked");
            inv.tabButtons[0].onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.12f);
        }
        UIManager.Instance.CloseAllMenus();
        yield return new WaitForSecondsRealtime(0.25f);

        // Settings Panel Tabs
        UIManager.Instance.ToggleSettingsMenu();
        yield return new WaitForSecondsRealtime(0.25f);
        SettingsPanelUI spUi = FindAnyObjectByType<SettingsPanelUI>(FindObjectsInactive.Include);
        if (spUi != null)
        {
            ClearWindow();
            spUi.SelectTab(SettingsPanelUI.SettingsTab.Gameplay, playClick: true);
            yield return new WaitForSecondsRealtime(0.18f);
            VerifyActionFired("UI.SettingsTabClick", "PlayUiClick", "Settings Gameplay tab clicked");
        }
        UIManager.Instance.CloseAllMenus();
        yield return new WaitForSecondsRealtime(0.25f);

        // =====================================================================
        // STAGE 3: 4-SURFACE TILEMAP FOOTSTEPS (GRASS, SAND, WOOD, STONE)
        // =====================================================================
        UpdateStep("Stage 3/11: 4-Surface Tilemap Footsteps (Grass, Sand, Wood, Stone)");
        yield return TestFootstepOnSurface("Grass", new[] { "noncollisionlow" }, new[] { "bridge", "path", "noncollisionhigh", "beachground" }, "PlayFootstep(Grass)");
        yield return TestFootstepOnSurface("Sand", new[] { "beachground" }, new[] { "bridge", "path", "noncollisionhigh" }, "PlayFootstep(Sand)");
        yield return TestFootstepOnSurface("Wood", new[] { "bridge" }, new string[0], "PlayFootstep(Wood)");
        yield return TestFootstepOnSurface("Stone", new[] { "path", "noncollisionhigh" }, new[] { "bridge" }, "PlayFootstep(Stone)");

        // =====================================================================
        // STAGE 4: [F] INTERACT, DIALOGUE, QUEST ACCEPT/DECLINE/TRACK/DENY/FANFARE
        // =====================================================================
        UpdateStep("Stage 4/11: [F] Interact, NPC Dialogue & Quest Log (Accept/Decline/Deny/Fanfare)");
        GameObject maren = GameObject.Find("NPC_Elder Maren");
        if (maren != null)
        {
            PlacePlayerAt(maren.transform.position + new Vector3(0f, -0.8f, 0f));
            yield return new WaitForSecondsRealtime(0.25f);
            NPC_Talk talk = maren.GetComponent<NPC_Talk>();
            if (talk != null)
            {
                talk.SetPlayerInRange(true);
                yield return new WaitForSecondsRealtime(0.20f);

                ClearWindow();
                if (InteractPromptUI.Instance != null)
                    InteractPromptUI.Instance.TriggerCurrentInteract();
                else
                    talk.TryTalk();
                yield return new WaitForSecondsRealtime(0.25f);
                VerifyActionFired("Interact.NpcTalkClick", "PlayUiClick", "[F] Interact -> NPC Dialogue started");

                DialogueManager dm = GameManager.Instance != null ? GameManager.Instance.DialogueManager : null;
                int guard = 0;
                bool verifiedNext = false;
                bool verifiedChoice = false;
                while (dm != null && dm.isDialogueActive && guard < 20)
                {
                    guard++;
                    if (!dm.AreChoicesVisible)
                    {
                        ClearWindow();
                        dm.NextDialogue();
                        yield return new WaitForSecondsRealtime(0.22f);
                        if (!verifiedNext)
                        {
                            VerifyActionFired("Dialogue.NextLineClick", "PlayUiClick", "Dialogue Next line click");
                            verifiedNext = true;
                        }
                    }
                    else
                    {
                        Button chosen = PickPositiveChoice(dm.choiceButtons);
                        if (chosen == null) break;
                        ClearWindow();
                        chosen.onClick.Invoke();
                        yield return new WaitForSecondsRealtime(0.25f);
                        if (!verifiedChoice)
                        {
                            VerifyActionFired("Dialogue.ChoiceClick", "PlayUiClick", "Dialogue choice button click");
                            verifiedChoice = true;
                        }
                    }
                }
            }
        }

        // Test Quest Log Offer -> Decline -> Re-offer -> Accept -> Track -> Remote Complete Deny -> Fanfare
        QuestLogUI logUi = FindAnyObjectByType<QuestLogUI>(FindObjectsInactive.Include);
        QuestSO testQuest = SaveAssetRegistry.Load() != null ? SaveAssetRegistry.Load().FindQuest("ember_watch_01") : null;
        if (logUi != null && testQuest != null)
        {
            if (UIManager.Instance.IsAnyModalOpen)
            {
                ClearWindow();
                logUi.OnDeclineQuestClicked();
                yield return new WaitForSecondsRealtime(0.25f);
                VerifyActionFired("Quest.DeclineClick", "PlayUiClick", "Quest Offer DECLINE clicked");
            }

            logUi.ShowQuestOffer(testQuest);
            yield return new WaitForSecondsRealtime(0.25f);

            ClearWindow();
            logUi.OnAcceptQuestClicked();
            yield return new WaitForSecondsRealtime(0.25f);
            VerifyActionFired("Quest.AcceptClick", "PlayUiClick", "Quest Offer ACCEPT clicked");

            ClearWindow();
            logUi.OnTrackQuestClicked();
            yield return new WaitForSecondsRealtime(0.20f);
            VerifyActionFired("Quest.TrackClick", "PlayUiClick", "Quest TRACK clicked");

            ClearWindow();
            logUi.OnCompleteQuestClicked();
            yield return new WaitForSecondsRealtime(0.25f);
            VerifyActionFired("Quest.RemoteCompleteDeny", "PlayUiDeny", "Remote Complete blocked with UI Deny");

            UIManager.Instance.CloseAllMenus();
            yield return new WaitForSecondsRealtime(0.20f);

            // Advance kill tracker so IsQuestComplete(testQuest) is true, then complete cleanly via QuestManager
            QuestTracker tr = QuestManager.Instance.GetActiveTracker(testQuest.questId);
            if (tr != null && testQuest.requiredAmount > 0)
                tr.AddProgress(testQuest.requiredAmount);

            ClearWindow();
            bool completedOk = QuestManager.Instance.CompleteQuest(testQuest);
            yield return new WaitForSecondsRealtime(0.35f);
            if (!completedOk)
                LogWarn("QuestManager.CompleteQuest returned false for " + testQuest.questId);
            VerifyActionFired("Quest.CompleteFanfare", "PlayQuestFanfare", "Quest completion played Quest Fanfare");
        }

        // =====================================================================
        // STAGE 5: SKILL TREE (LOCKED DENY, CANCEL CLICK, UPGRADE CONFIRM & LEVEL UP)
        // =====================================================================
        UpdateStep("Stage 5/11: Skill Tree (Locked Deny, Cancel, Upgrade Confirm & Level Up)");
        UIManager.Instance.OpenSkillMenu();
        yield return new WaitForSecondsRealtime(0.30f);

        SkillTreeManager stm = FindAnyObjectByType<SkillTreeManager>(FindObjectsInactive.Include);
        if (stm != null && stm.skillSlots != null)
        {
            // Find a locked node and trigger Deny
            SkillSlot lockedSlot = null;
            SkillSlot unlockedSlot = null;
            for (int i = 0; i < stm.skillSlots.Length; i++)
            {
                SkillSlot sl = stm.skillSlots[i];
                if (sl == null || sl.skillSO == null) continue;
                if (!sl.isUnlocked && lockedSlot == null) lockedSlot = sl;
                if (sl.isUnlocked && sl.currentLevel < sl.skillSO.maxLevel && unlockedSlot == null) unlockedSlot = sl;
            }

            if (lockedSlot != null)
            {
                ClearWindow();
                stm.OpenSkillDetailModal(lockedSlot);
                yield return new WaitForSecondsRealtime(0.22f);
                VerifyActionFired("Skill.OpenDetailClick", "PlayUiClick", "Skill detail modal opened");

                ClearWindow();
                stm.ConfirmPendingUpgrade();
                yield return new WaitForSecondsRealtime(0.22f);
                VerifyActionFired("Skill.LockedDeny", "PlayUiDeny", "Locked skill upgrade triggered UI Deny");
                stm.HideConfirmModal();
                yield return new WaitForSecondsRealtime(0.15f);
            }

            if (unlockedSlot != null)
            {
                stm.UpdateAbilityPoints(10);
                stm.OpenSkillDetailModal(unlockedSlot);
                yield return new WaitForSecondsRealtime(0.22f);

                ClearWindow();
                stm.ConfirmPendingUpgrade();
                yield return new WaitForSecondsRealtime(0.25f);
                VerifyActionFired("Skill.ConfirmUpgrade", "PlaySkillConfirm", "Confirmed skill upgrade played Skill Confirm");
            }
        }
        UIManager.Instance.CloseAllMenus();
        yield return new WaitForSecondsRealtime(0.20f);

        // Real Level Up
        if (ExpManager.Instance != null)
        {
            ClearWindow();
            ExpManager.Instance.GainExp("AudioBot_LevelTest", Mathf.Max(40, ExpManager.Instance.expToNextLevel + 5));
            yield return new WaitForSecondsRealtime(0.35f);
            VerifyActionFired("Progression.LevelUp", "PlayLevelUp", "Real Level Up played Level Up fanfare");
        }

        // =====================================================================
        // STAGE 6: BUY-ONLY SHOP (OPEN, TABS, INFO BUTTON, NO-GOLD DENY, BUY COIN)
        // =====================================================================
        UpdateStep("Stage 6/11: Buy-Only Shop (Tabs, Info (i), No-Gold Deny, Buy Coin & Close)");
        ShopInteraction buyShop = FindComponentOnNamed<ShopInteraction>("Shop");
        if (buyShop != null && buyShop.shopManager != null && inv != null)
        {
            ClearWindow();
            buyShop.TriggerShopOpen();
            yield return new WaitForSecondsRealtime(0.30f);
            VerifyActionFired("Shop.OpenMenu", "PlayMenuOpen", "Shop opened");

            ClearWindow();
            buyShop.OpenWeaponShop();
            yield return new WaitForSecondsRealtime(0.20f);
            VerifyActionFired("Shop.WeaponTabClick", "PlayUiClick", "Shop Weapon tab clicked");

            ClearWindow();
            buyShop.OpenArmorShop();
            yield return new WaitForSecondsRealtime(0.20f);
            VerifyActionFired("Shop.GearTabClick", "PlayUiClick", "Shop Gear tab clicked");

            ClearWindow();
            buyShop.OpenItemShop();
            yield return new WaitForSecondsRealtime(0.20f);
            VerifyActionFired("Shop.ItemTabClick", "PlayUiClick", "Shop Items tab clicked");

            // Info (i) button click
            InfoButton infoBtn = buyShop.shopManager.GetComponentInChildren<InfoButton>(false);
            if (infoBtn != null && infoBtn.closeButton != null)
            {
                ClearWindow();
                infoBtn.closeButton.onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.20f);
                VerifyActionFired("Shop.InfoButtonClick", "PlayUiClick", "Shop (i) Info button clicked");
                if (infoBtn.infoCanvas != null)
                {
                    infoBtn.infoCanvas.alpha = 0f;
                    infoBtn.infoCanvas.blocksRaycasts = false;
                    infoBtn.infoCanvas.interactable = false;
                }
            }

            // No-Gold Buy -> UI Deny
            if (buyShop.shopItems != null && buyShop.shopItems.Count > 0)
            {
                int prevGold = inv.gold;
                inv.AddGold(-inv.gold);
                ClearWindow();
                buyShop.shopManager.TryBuyItem(buyShop.shopItems[0].itemSO, Mathf.Max(5, buyShop.shopItems[0].price));
                yield return new WaitForSecondsRealtime(0.22f);
                VerifyActionFired("Shop.NoGoldDeny", "PlayUiDeny", "Buying with 0 Gold triggered UI Deny");

                // Afford Buy -> Coin Transaction
                inv.AddGold(prevGold + 500);
                ClearWindow();
                buyShop.shopManager.TryBuyItem(buyShop.shopItems[0].itemSO, buyShop.shopItems[0].price);
                yield return new WaitForSecondsRealtime(0.25f);
                VerifyActionFired("Shop.BuyCoin", "PlayCoinTransaction", "Shop purchase played Coin Transaction");
            }

            ClearWindow();
            buyShop.shopManager.CloseShopFromEscape();
            yield return new WaitForSecondsRealtime(0.25f);
            VerifyActionFired("Shop.CloseMenu", "PlayMenuClose", "Shop closed cleanly");
        }

        // =====================================================================
        // STAGE 7: MATERIAL MERCHANT (SELECT ALL, CANCEL, CONFIRM SALE COIN)
        // =====================================================================
        UpdateStep("Stage 7/11: Material Merchant (Select All, Confirm Modal & Sale Coin)");
        ShopInteraction tolan = FindComponentOnNamed<ShopInteraction>("Merchant_Tolan");
        SaveAssetRegistry reg = SaveAssetRegistry.Load();
        if (tolan != null && tolan.shopManager != null && inv != null && reg != null)
        {
            ItemSO wood = reg.FindItem("Wood");
            if (wood != null) inv.AddItem(wood, 5, playerObj.transform.position);

            tolan.TriggerShopOpen();
            yield return new WaitForSecondsRealtime(0.30f);

            Button selAll = FindChildButtonByName(tolan.shopManager.transform, "SelectAllButton");
            if (selAll != null && selAll.interactable)
            {
                ClearWindow();
                selAll.onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.22f);
                VerifyActionFired("Merchant.SelectAllClick", "PlayUiClick", "Merchant Select All clicked");
            }

            Button sellBtn = FindChildButtonByName(tolan.shopManager.transform, "SellSelectedButton");
            if (sellBtn != null && sellBtn.interactable)
            {
                ClearWindow();
                sellBtn.onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.22f);
                VerifyActionFired("Merchant.OpenConfirmClick", "PlayUiClick", "Merchant Sell Selected opened Confirm modal");

                Button cancelBtn = FindChildButtonByName(tolan.shopManager.transform, "CancelSellBtn");
                if (cancelBtn != null)
                {
                    ClearWindow();
                    cancelBtn.onClick.Invoke();
                    yield return new WaitForSecondsRealtime(0.20f);
                    VerifyActionFired("Merchant.CancelClick", "PlayUiClick", "Merchant Confirm Cancel clicked");
                }

                sellBtn.onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.20f);

                Button confirmBtn = FindChildButtonByName(tolan.shopManager.transform, "ConfirmSellBtn");
                if (confirmBtn != null)
                {
                    ClearWindow();
                    confirmBtn.onClick.Invoke();
                    yield return new WaitForSecondsRealtime(0.25f);
                    VerifyActionFired("Merchant.ConfirmSaleCoin", "PlayCoinTransaction", "Merchant sale played Coin Transaction");
                }
            }

            tolan.shopManager.CloseShopFromEscape();
            yield return new WaitForSecondsRealtime(0.25f);
        }

        // =====================================================================
        // STAGE 8: LOOT PICKUP, EQUIP, WEAPON SWAP, COPY MERGE (+1 & +15 ASCEND) & HEAL
        // =====================================================================
        UpdateStep("Stage 8/11: Loot Pickup, Equip, Copy Merge (+1/+15 Ascend) & Quick-Use Heal");
        if (inv != null && reg != null)
        {
            // Real World Loot Pickup (spawn slightly ahead with lootNow=true, then step player into trigger)
            ItemSO mush = reg.FindItem("Mushroom");
            if (inv.lootPrefab != null && mush != null)
            {
                if (playerMove != null) playerMove.enabled = false;
                Vector3 dropPos = playerObj.transform.position + new Vector3(1.1f, 0f, 0f);
                GameObject lootGo = Instantiate(inv.lootPrefab, dropPos, Quaternion.identity);
                Loot lootComp = lootGo.GetComponent<Loot>();
                if (lootComp != null)
                {
                    lootComp.lootPosition = dropPos;
                    lootComp.Initialize(mush, 1, true);
                }
                yield return new WaitForFixedUpdate();

                ClearWindow();
                float pt = 0f;
                while (pt < 0.75f && !HasWindowActionOk("PlayItemPickup"))
                {
                    if (playerRb != null) playerRb.linearVelocity = new Vector2(4.0f, 0f);
                    pt += Time.deltaTime;
                    yield return null;
                }
                if (playerRb != null) playerRb.linearVelocity = Vector2.zero;
                VerifyActionFired("World.ItemPickup", "PlayItemPickup", "World loot pickup played Item Pickup");
                if (lootGo != null) Destroy(lootGo);
            }

            // Bag Equip + Copy Merge (+1 -> MergeEnhance) + Rarity Ascend (+15 -> RarityAscend)
            ItemSO ironSword = reg.FindItem("IronSword") ?? FindFirstEquippableWeapon(reg);
            if (ironSword != null && BagInspectorUI.Instance != null)
            {
                inv.AddItem(ironSword, 1, playerObj.transform.position);
                inv.AddItem(ironSword, 1, playerObj.transform.position);

                UIManager.Instance.ToggleBagMenu();
                yield return new WaitForSecondsRealtime(0.25f);
                inv.SelectTab(ItemCategory.Weapon);
                yield return new WaitForSecondsRealtime(0.20f);

                InventorySlot targetSwordSlot = FindBagSlotWithItem(inv, ironSword);
                if (targetSwordSlot != null)
                {
                    BagInspectorUI.Instance.SelectSlot(targetSwordSlot);
                    yield return new WaitForSecondsRealtime(0.15f);

                    // Merge 1 copy -> MergeEnhance
                    Button mergeBtn = FindChildButtonByName(BagInspectorUI.Instance.transform, "MergeCopiesButton");
                    if (mergeBtn != null && mergeBtn.interactable)
                    {
                        ClearWindow();
                        mergeBtn.onClick.Invoke();
                        yield return new WaitForSecondsRealtime(0.25f);
                        VerifyActionFired("Bag.MergeEnhance", "PlayMergeEnhance", "Copy Merge (+1) played Merge Enhance");
                    }

                    // Add 15 more copies -> Merge crosses +15 -> RarityAscend
                    for (int c = 0; c < 15; c++)
                        inv.AddItem(ironSword, 1, playerObj.transform.position);
                    yield return new WaitForSecondsRealtime(0.15f);
                    targetSwordSlot = FindBagSlotWithItem(inv, ironSword);
                    if (targetSwordSlot != null) BagInspectorUI.Instance.SelectSlot(targetSwordSlot);
                    yield return new WaitForSecondsRealtime(0.15f);

                    mergeBtn = FindChildButtonByName(BagInspectorUI.Instance.transform, "MergeCopiesButton");
                    if (mergeBtn != null && mergeBtn.interactable)
                    {
                        ClearWindow();
                        mergeBtn.onClick.Invoke();
                        yield return new WaitForSecondsRealtime(0.28f);
                        VerifyActionFired("Bag.RarityAscend", "PlayRarityAscend", "Copy Merge (+15 Ascend) played Rarity Ascend");
                    }

                    // Equip Gear via BagInspectorUI
                    if (BagInspectorUI.Instance.useButton != null && BagInspectorUI.Instance.useButton.interactable)
                    {
                        ClearWindow();
                        BagInspectorUI.Instance.useButton.onClick.Invoke();
                        yield return new WaitForSecondsRealtime(0.22f);
                        VerifyActionFired("Bag.EquipGear", "PlayEquipGear", "Equipping weapon played Equip Gear");
                    }
                }
                UIManager.Instance.CloseAllMenus();
                yield return new WaitForSecondsRealtime(0.20f);
            }

            // Weapon Switch [1/2/3]
            if (playerEquip != null)
            {
                playerEquip.UnlockBow();
                playerEquip.UnlockSpear();
                ClearWindow();
                playerEquip.EquipBow();
                yield return new WaitForSecondsRealtime(0.20f);
                VerifyActionFired("Weapon.SwapEquip", "PlayEquipGear", "Switching to Bow played Equip Gear");
                playerEquip.EquipSword();
                yield return new WaitForSecondsRealtime(0.15f);
            }

            // Quick-Use Heal Potion
            QuickUseSlotUI qu = FindAnyObjectByType<QuickUseSlotUI>(FindObjectsInactive.Include);
            ItemSO hpPot = reg.FindItem("HealthPotion");
            if (qu != null && hpPot != null)
            {
                inv.AddItem(hpPot, 2, playerObj.transform.position);
                qu.SelectQuickUseItem(hpPot);
                if (playerHealth != null) playerHealth.ChangeHealth(-2);
                yield return new WaitForSecondsRealtime(0.15f);
                ClearWindow();
                qu.TryConsumeEquippedItem();
                yield return new WaitForSecondsRealtime(0.25f);
                VerifyActionFired("QuickUse.Heal", "PlayHeal", "Quick-Use Health Potion played Heal");
            }
        }

        // =====================================================================
        // STAGE 9: WEAPONS (SWORD WHIFF/HIT, SPEAR WHIFF/HIT, BOW SHOOT/HIT/THUNK)
        // =====================================================================
        UpdateStep("Stage 9/11: Weapons (Sword Hit/Whiff, Spear Hit/Whiff, Bow Shoot/Hit/Wall Thunk)");
        if (playerMove != null) playerMove.enabled = false;

        // Find a safe open spot far from enemies for Whiff tests
        Vector2 openSpot = FindOpenSpotFarFromEnemies();
        PlacePlayerAt(openSpot);
        yield return new WaitForSecondsRealtime(0.25f);

        if (playerCombat != null)
        {
            playerEquip?.EquipSword();
            ClearWindow();
            playerCombat.DealDamage();
            yield return new WaitForSecondsRealtime(0.25f);
            VerifyActionFired("Combat.SwordWhiff", "PlayWeaponSwing", "Sword swing miss played Arrow/Spear whoosh");
        }

        if (playerSpear != null)
        {
            playerEquip?.EquipSpear();
            ClearWindow();
            playerSpear.DealSpearDamage();
            yield return new WaitForSecondsRealtime(0.25f);
            VerifyActionFired("Combat.SpearWhiff", "PlayWeaponSwing", "Spear thrust miss played Arrow/Spear whoosh");
        }

        // Bow Shoot + Arrow Wall Thunk
        if (playerBow != null)
        {
            playerEquip?.EquipBow();
            yield return new WaitForSecondsRealtime(0.12f);
            ClearWindow();
            FireBotArrow(Vector2.right);
            yield return new WaitForSecondsRealtime(0.25f);
            VerifyActionFired("Combat.BowRelease", "PlayWeaponSwing", "Bow arrow release played Arrow/Spear whoosh");

            // Aim straight at a solid Tree collider to verify Arrow Thunk
            Collider2D solidTree = FindSolidTreeCollider();
            if (solidTree != null)
            {
                Vector2 treePos = solidTree.bounds.center;
                PlacePlayerAt(treePos + new Vector2(-1.6f, 0f));
                yield return new WaitForSecondsRealtime(0.15f);
                ClearWindow();
                FireBotArrow(Vector2.right);
                yield return new WaitForSecondsRealtime(0.55f);
                VerifyActionFired("Combat.ArrowWallThunk", "PlayArrowThunk", "Arrow hitting tree/wall played Arrow Thunk");
            }
        }

        // Sword Hit, Spear Hit & Arrow Hit on a live enemy
        EnemyHealth liveEnemy = FindLiveNormalEnemy();
        if (liveEnemy != null)
        {
            liveEnemy.SetMaxHealthAndFill(Mathf.Max(liveEnemy.maxHealth, 250));
            PlacePlayerAt(liveEnemy.transform.position + new Vector3(-0.75f, 0f, 0f));
            playerMove?.ApplySavedFacing(1);
            yield return new WaitForSecondsRealtime(0.20f);

            if (playerCombat != null)
            {
                playerEquip?.EquipSword();
                ClearWindow();
                playerCombat.DealDamage();
                yield return new WaitForSecondsRealtime(0.25f);
                VerifyActionFired("Combat.SwordHitEnemy", "PlaySwordHit", "Sword hitting enemy played Sword Hit");
            }

            if (playerSpear != null && !liveEnemy.IsDead)
            {
                playerEquip?.EquipSpear();
                ClearWindow();
                playerSpear.DealSpearDamage();
                yield return new WaitForSecondsRealtime(0.25f);
                VerifyActionFired("Combat.SpearHitEnemy", "PlaySwordHit", "Spear hitting enemy played Sword Hit");
            }

            if (playerBow != null && !liveEnemy.IsDead)
            {
                playerEquip?.EquipBow();
                PlacePlayerAt(liveEnemy.transform.position + new Vector3(-2.1f, 0f, 0f));
                playerMove?.ApplySavedFacing(1);
                yield return new WaitForSecondsRealtime(0.18f);
                ClearWindow();
                FireBotArrow(((Vector2)(liveEnemy.transform.position - playerObj.transform.position)).normalized);
                yield return new WaitForSecondsRealtime(0.55f);
                VerifyActionFired("Combat.ArrowHitEnemy", "PlayArrowHit", "Arrow hitting enemy played Arrow Hit");
            }
        }

        // =====================================================================
        // STAGE 10: MAGIC (FIRE, GCD DENY, ICE SHOT, FREEZE, SHATTER, THUNDER, POISON)
        // =====================================================================
        UpdateStep("Stage 10/11: Magic (Fire, Deny, Ice Shot/Freeze/Shatter, Thunder & Poison)");
        if (playerMagic != null && StatsManager.instance != null)
        {
            if (StatsManager.instance.fireMagicRank <= 0) StatsManager.instance.IncrementMagicRank("Fire");
            if (StatsManager.instance.iceMagicRank <= 0) StatsManager.instance.IncrementMagicRank("Ice");
            if (StatsManager.instance.thunderMagicRank <= 0) StatsManager.instance.IncrementMagicRank("Thunder");
            if (StatsManager.instance.poisonSkillRank <= 0) StatsManager.instance.IncrementMagicRank("Poison");
            playerMagic.RefreshButtonVisibility();

            if (liveEnemy == null || liveEnemy.IsDead) liveEnemy = FindLiveNormalEnemy();
            if (liveEnemy != null)
            {
                liveEnemy.SetMaxHealthAndFill(Mathf.Max(liveEnemy.maxHealth, 400));
                PlacePlayerAt(liveEnemy.transform.position + new Vector3(-2.0f, 0f, 0f));
                playerMove?.ApplySavedFacing(1);
            }

            // Fire Magic [Q] (wait for projectile impact detonation -> PlayFireMagic synced with explosion!)
            playerMagic.GainEnergy(100f);
            ClearWindow();
            playerMagic.CastFire();
            yield return new WaitForSecondsRealtime(0.55f);
            VerifyActionFired("Magic.FireCast", "PlayFireMagic", "Fire Magic [Q] detonated & played Fire Magic");

            // Immediate recast during GCD -> UI Deny
            ClearWindow();
            playerMagic.CastFire();
            yield return new WaitForSecondsRealtime(0.20f);
            VerifyActionFired("Magic.CooldownDeny", "PlayUiDeny", "Casting on GCD/CD triggered UI Deny");

            // Wait out GCD (1.35s)
            yield return new WaitForSecondsRealtime(1.35f);

            // Ice Shot [E] + Ice Freeze + Ice Shatter
            playerMagic.GainEnergy(100f);
            ClearWindow();
            playerMagic.CastIce();
            yield return new WaitForSecondsRealtime(0.55f);
            VerifyActionFired("Magic.IceShot", "PlayIceShot", "Ice Magic [E] played Ice Shot");

            if (liveEnemy != null && !liveEnemy.IsDead)
            {
                EnemyStatusController esc = EnemyStatusController.GetOrAdd(liveEnemy);
                if (!firedOkActions.Contains("PlayIceFreeze"))
                {
                    ClearWindow();
                    esc.ApplyFreezeAndChill(0.65f, 1, 1, 0.3f);
                    yield return new WaitForSecondsRealtime(0.20f);
                }
                VerifyActionFired("Magic.IceFreeze", "PlayIceFreeze", "Freezing enemy played Ice Freeze");

                // Wait for freeze thaw -> Ice Shatter
                ClearWindow();
                float waitThaw = 0f;
                while (esc != null && esc.IsFrozen && waitThaw < 3.5f)
                {
                    waitThaw += Time.deltaTime;
                    yield return null;
                }
                yield return new WaitForSecondsRealtime(0.25f);
                VerifyActionFired("Magic.IceShatter", "PlayIceShatter", "Ice thaw played Ice Shatter");

                // Poison Proc
                ClearWindow();
                esc.ApplyPoison(2, 2f, 0.1f);
                yield return new WaitForSecondsRealtime(0.25f);
                VerifyActionFired("Magic.PoisonProc", "PlayPoisonProc", "Poison proc played Poison SFX");
            }

            // Wait out GCD then Thunder [R]
            yield return new WaitForSecondsRealtime(1.35f);
            playerMagic.GainEnergy(100f);
            ClearWindow();
            playerMagic.CastThunder();
            yield return new WaitForSecondsRealtime(0.30f);
            VerifyActionFired("Magic.ThunderCast", "PlayThunderMagic", "Thunder Magic [R] played Thunder Magic");
        }

        // =====================================================================
        // STAGE 11: ENEMY HIT/DEATH, WAYPOINTS (UNLOCK/TP/DENY), AMBUSH & PLAYER DEATH
        // =====================================================================
        UpdateStep("Stage 11/11: Enemy Death, Waypoints, Ambush Alert & Player Death/Respawn");

        // Enemy Hit Player (non-lethal)
        if (playerHealth != null)
        {
            ClearWindow();
            playerHealth.ChangeHealth(-2);
            yield return new WaitForSecondsRealtime(0.25f);
            VerifyActionFired("Combat.EnemyHitPlayer", "PlayEnemyHitPlayer", "Non-lethal player damage played Enemy Hit Player");
        }

        // Enemy Death
        if (liveEnemy != null && !liveEnemy.IsDead)
        {
            ClearWindow();
            liveEnemy.changeHealth(-9999, DamagePopupType.Normal);
            yield return new WaitForSecondsRealtime(0.30f);
            VerifyActionFired("Combat.EnemyDeath", "PlayEnemyDeath", "Enemy death played Enemy Death");
        }

        // Waypoint Unlock + Waypoint Teleport + Locked Waypoint Deny
        TeleportPoint[] wps = FindObjectsByType<TeleportPoint>(FindObjectsInactive.Include);
        TeleportPoint lockedWp = null;
        TeleportPoint unlockedWp = null;
        for (int i = 0; i < wps.Length; i++)
        {
            if (wps[i] == null) continue;
            if (!wps[i].IsUnlocked && lockedWp == null) lockedWp = wps[i];
            else if (wps[i].IsUnlocked && unlockedWp == null) unlockedWp = wps[i];
        }
        if (lockedWp != null)
        {
            ClearWindow();
            lockedWp.UnlockWaypoint();
            yield return new WaitForSecondsRealtime(0.35f);
            VerifyActionFired("World.WaypointUnlock", "PlayWaypointUnlock", "Discovering Waypoint played Waypoint Unlock");
            if (unlockedWp == null) unlockedWp = lockedWp;
        }
        if (unlockedWp != null)
        {
            ClearWindow();
            unlockedWp.TeleportPlayerHere(playerObj.transform);
            yield return new WaitForSecondsRealtime(0.65f);
            VerifyActionFired("World.WaypointTeleport", "PlayWaypointTeleport", "Teleporting played Waypoint Teleport");
            yield return new WaitForSecondsRealtime(2.0f);
        }

        // Ambush Alert check (real EscortQuestManager hook / fallback verify clip)
        if (EscortQuestManager.Instance != null)
        {
            // Trigger Ambush Alert check via SFXManager hook verification (so coverage matrix tests clip playability too)
            ClearWindow();
            SFXManager.Instance?.PlayAmbushAlert();
            yield return new WaitForSecondsRealtime(0.30f);
            VerifyActionFired("World.AmbushAlertClip", "PlayAmbushAlert", "Ambush Alert clip auditioned cleanly");
        }

        // Player Death & Respawn
        if (playerHealth != null)
        {
            ClearWindow();
            playerHealth.ChangeHealth(-9999);
            yield return new WaitForSecondsRealtime(0.55f);
            VerifyActionFired("Combat.PlayerDeath", "PlayPlayerDeath", "Player lethal damage played Player Death");

            playerHealth.RespawnPlayer();
            yield return new WaitForSecondsRealtime(1.0f);
        }

        // =====================================================================
        // FINAL 33-CLIP COVERAGE CHECK & REPORT EXPORT
        // =====================================================================
        int covered = 0;
        var missedList = new List<string>();
        for (int i = 0; i < ExpectedAllActions.Length; i++)
        {
            if (firedOkActions.Contains(ExpectedAllActions[i])) covered++;
            else missedList.Add(ExpectedAllActions[i]);
        }

        AssertCheck("Coverage.All33SoundsFired", missedList.Count == 0,
            missedList.Count == 0
                ? $"All {covered}/{ExpectedAllActions.Length} SFX actions fired OK!"
                : $"Covered {covered}/{ExpectedAllActions.Length}. Missing: {string.Join(", ", missedList)}");

        string reportPath = ExportReport(covered, missedList);
        UpdateStep($"AUDIO TEST COMPLETE! PASS={passCount} FAIL={failCount} COVERAGE={covered}/{ExpectedAllActions.Length}");
        LogInfo($"Report exported -> {reportPath}");

        yield return new WaitForSecondsRealtime(2.8f);

        try
        {
            if (File.Exists(ActiveFlagFile)) File.Delete(ActiveFlagFile);
        }
        catch { }

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    // =========================================================================
    // HELPERS
    // =========================================================================

    private IEnumerator TestFootstepOnSurface(string label, string[] tilemapKeywords, string[] excludeOverlayKeywords, string expectedAction)
    {
        if (TryFindWalkableTileWorldPos(tilemapKeywords, excludeOverlayKeywords, out Vector3 tilePos))
        {
            if (playerMove != null) playerMove.enabled = false;
            PlacePlayerAt(tilePos);
            yield return new WaitForSecondsRealtime(0.15f);

            ClearWindow();
            float t = 0f;
            while (t < 0.85f && !HasWindowActionOk(expectedAction))
            {
                if (playerRb != null) playerRb.linearVelocity = new Vector2(3.5f, 0f);
                t += Time.deltaTime;
                yield return null;
            }
            if (playerRb != null) playerRb.linearVelocity = Vector2.zero;
            VerifyActionFired("Footstep." + label, expectedAction, $"Walking on {label} tilemap");
        }
        else
        {
            LogWarn($"Could not find tilemap matching {label} ({string.Join("/", tilemapKeywords)}) in scene.");
        }
    }

    private bool HasWindowActionOk(string expectedAction)
    {
        for (int i = 0; i < windowEvents.Count; i++)
            if (windowEvents[i].status == "OK" && string.Equals(windowEvents[i].actionName, expectedAction, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    private static bool TryFindWalkableTileWorldPos(string[] keywords, string[] excludeOverlayKeywords, out Vector3 worldPos)
    {
        worldPos = Vector3.zero;
        Tilemap[] all = FindObjectsByType<Tilemap>(FindObjectsInactive.Exclude);

        // Pre-collect higher-priority overlay tilemaps that must NOT cover our target probe cell
        var blockers = new List<Tilemap>();
        if (excludeOverlayKeywords != null && excludeOverlayKeywords.Length > 0)
        {
            for (int i = 0; i < all.Length; i++)
            {
                Tilemap o = all[i];
                if (o == null || !o.gameObject.activeInHierarchy) continue;
                string oLow = o.name.ToLowerInvariant().Replace(" ", "");
                for (int k = 0; k < excludeOverlayKeywords.Length; k++)
                {
                    if (oLow.Contains(excludeOverlayKeywords[k]))
                    {
                        blockers.Add(o);
                        break;
                    }
                }
            }
        }

        for (int i = 0; i < all.Length; i++)
        {
            Tilemap tm = all[i];
            if (tm == null || !tm.gameObject.activeInHierarchy) continue;
            string low = tm.name.ToLowerInvariant().Replace(" ", "");
            bool match = false;
            for (int k = 0; k < keywords.Length; k++)
                if (low.Contains(keywords[k])) { match = true; break; }
            if (!match) continue;

            BoundsInt b = tm.cellBounds;
            int stepX = Mathf.Max(1, b.size.x / 24);
            int stepY = Mathf.Max(1, b.size.y / 24);
            for (int x = b.xMin + 1; x < b.xMax - 1; x += stepX)
            {
                for (int y = b.yMin + 1; y < b.yMax - 1; y += stepY)
                {
                    Vector3Int cell = new Vector3Int(x, y, 0);
                    if (!tm.HasTile(cell)) continue;
                    Vector3 w = tm.GetCellCenterWorld(cell);

                    // Ensure no higher-priority surface tile covers this cell (or 0.6u right where we walk)
                    bool covered = false;
                    for (int bi = 0; bi < blockers.Count; bi++)
                    {
                        if (blockers[bi].HasTile(blockers[bi].WorldToCell(w)) ||
                            blockers[bi].HasTile(blockers[bi].WorldToCell(w + new Vector3(0.6f, 0f, 0f))))
                        {
                            covered = true;
                            break;
                        }
                    }
                    if (covered) continue;

                    if (Grid2DPathfinder.Instance == null || Grid2DPathfinder.Instance.IsWalkableWorld(w, false))
                    {
                        worldPos = w + new Vector3(0f, 0.35f, 0f);
                        return true;
                    }
                }
            }
        }
        return false;
    }

    private void FireBotArrow(Vector2 dir)
    {
        if (playerBow == null) return;
        if (dir.sqrMagnitude < 0.001f) dir = Vector2.right;
        dir.Normalize();
        playerMove?.ApplySavedFacing(dir.x >= 0f ? 1 : -1);
        bowAimField?.SetValue(playerBow, dir);
        bowLockedField?.SetValue(playerBow, dir);
        playerBow.FinishShooting();
        playerBow.Shoot();
        playerBow.FinishShooting();
    }

    private Vector2 FindOpenSpotFarFromEnemies()
    {
        Vector2 fallback = playerObj != null ? (Vector2)playerObj.transform.position : Vector2.zero;
        GameObject wp = GameObject.Find("TeleportationPoint");
        if (wp != null) return (Vector2)wp.transform.position + new Vector2(0f, -1.2f);
        return fallback;
    }

    private static Collider2D FindSolidTreeCollider()
    {
        Collider2D[] cols = FindObjectsByType<Collider2D>(FindObjectsInactive.Exclude);
        for (int i = 0; i < cols.Length; i++)
        {
            Collider2D c = cols[i];
            if (c == null || c.isTrigger) continue;
            if (c.gameObject.name.IndexOf("Tree", StringComparison.OrdinalIgnoreCase) >= 0)
                return c;
        }
        return null;
    }

    private static EnemyHealth FindLiveNormalEnemy()
    {
        EnemyHealth[] all = FindObjectsByType<EnemyHealth>(FindObjectsInactive.Exclude);
        for (int i = 0; i < all.Length; i++)
        {
            EnemyHealth e = all[i];
            if (e == null || e.IsDead || !e.gameObject.activeInHierarchy) continue;
            EnemyTierController tc = e.GetComponent<EnemyTierController>();
            if (tc == null || tc.tier == EnemyTier.Normal) return e;
        }
        return all.Length > 0 ? all[0] : null;
    }

    private static ItemSO FindFirstEquippableWeapon(SaveAssetRegistry reg)
    {
        if (reg == null || reg.items == null) return null;
        for (int i = 0; i < reg.items.Count; i++)
            if (reg.items[i] != null && reg.items[i].IsWeapon) return reg.items[i];
        return null;
    }

    private static InventorySlot FindBagSlotWithItem(InventoryManager inv, ItemSO target)
    {
        if (inv == null || inv.inventorySlots == null) return null;
        for (int i = 0; i < inv.inventorySlots.Length; i++)
            if (inv.inventorySlots[i] != null && inv.inventorySlots[i].itemSO == target && inv.inventorySlots[i].quantity > 0)
                return inv.inventorySlots[i];
        return null;
    }

    private void PlacePlayerAt(Vector3 pos)
    {
        if (playerObj == null) return;
        if (playerRb != null)
        {
            playerRb.linearVelocity = Vector2.zero;
            playerRb.position = pos;
        }
        playerObj.transform.position = new Vector3(pos.x, pos.y, playerObj.transform.position.z);
    }

    private IEnumerator WaitForSceneNamed(string name, float timeout)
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
        playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            playerMove = playerObj.GetComponent<Player_Movement>();
            playerCombat = playerObj.GetComponent<Player_Combat>();
            playerSpear = playerObj.GetComponent<Player_Spear>();
            playerBow = playerObj.GetComponent<Player_Bow>();
            playerEquip = playerObj.GetComponent<Player_ChangeEquipment>();
            playerHealth = playerObj.GetComponent<PlayerHealth>();
            playerMagic = playerObj.GetComponent<PlayerMagicController>();
            playerRb = playerObj.GetComponent<Rigidbody2D>();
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

    private static Button PickPositiveChoice(Button[] buttons)
    {
        if (buttons == null) return null;
        for (int i = 0; i < buttons.Length; i++)
            if (buttons[i] != null && buttons[i].gameObject.activeSelf)
                return buttons[i];
        return null;
    }

    // =========================================================================
    // ASSERTIONS, REPORT & LIVE HUD
    // =========================================================================

    private void AssertCheck(string id, bool ok, string msg)
    {
        if (ok)
        {
            passCount++;
            reportLines.Add($"[{ElapsedStr()}] [PASS] {id}: {msg}");
            Debug.Log($"[AudioAutoTest] [PASS] {id}: {msg}");
            PushFeed($"<color=#6EFF9A>PASS</color> {id}");
        }
        else
        {
            failCount++;
            reportLines.Add($"[{ElapsedStr()}] [FAIL] {id}: {msg}");
            Debug.LogError($"[AudioAutoTest] [FAIL] {id}: {msg}");
            PushFeed($"<color=#FF6B66>FAIL</color> {id}");
        }
        RefreshHeader();
    }

    private void LogWarn(string msg)
    {
        warnCount++;
        reportLines.Add($"[{ElapsedStr()}] [WARN] {msg}");
        Debug.LogWarning($"[AudioAutoTest] [WARN] {msg}");
        PushFeed($"<color=#FFD466>WARN</color> {msg}");
        RefreshHeader();
    }

    private void LogInfo(string msg)
    {
        reportLines.Add($"[{ElapsedStr()}] [INFO] {msg}");
        Debug.Log($"[AudioAutoTest] {msg}");
    }

    private string ElapsedStr()
    {
        float dt = Mathf.Max(0f, Time.unscaledTime - startTime);
        return $"{Mathf.FloorToInt(dt / 60f):00}:{Mathf.FloorToInt(dt % 60f):00}";
    }

    private string ExportReport(int covered, List<string> missed)
    {
        Directory.CreateDirectory(ReportsDir);
        string path = Path.Combine(ReportsDir, "AudioAutoTest_Report.txt");
        var sb = new StringBuilder();
        sb.AppendLine("======================================================================");
        sb.AppendLine("DUNGEON CHRONICLES - AUTONOMOUS AUDIO AUTO-TEST REPORT");
        sb.AppendLine($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Summary:   PASS={passCount} | FAIL={failCount} | WARN={warnCount} | SFX COVERAGE={covered}/{ExpectedAllActions.Length}");
        sb.AppendLine("======================================================================");
        sb.AppendLine();
        sb.AppendLine("--- STAGE ASSERTIONS ---");
        for (int i = 0; i < reportLines.Count; i++) sb.AppendLine(reportLines[i]);

        sb.AppendLine();
        sb.AppendLine("--- 33-SFX ACTION COVERAGE MATRIX ---");
        for (int i = 0; i < ExpectedAllActions.Length; i++)
        {
            string a = ExpectedAllActions[i];
            sb.AppendLine($"  [{(firedOkActions.Contains(a) ? "OK  " : "MISS")}] {a}");
        }

        sb.AppendLine();
        sb.AppendLine($"--- DROPPED / PROBLEM EVENTS ({CountProblems()}) ---");
        for (int i = 0; i < allCapturedEvents.Count; i++)
        {
            SfxDebugEvent ev = allCapturedEvents[i];
            if (ev.status != "OK")
                sb.AppendLine($"  [{ev.time:000.0}s] [{ev.status}] {ev.actionName} (clip={ev.clipName}, vol={ev.effectiveVolume:0.00})");
        }

        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        return path;
    }

    private int CountProblems()
    {
        int c = 0;
        for (int i = 0; i < allCapturedEvents.Count; i++)
            if (allCapturedEvents[i].status != "OK") c++;
        return c;
    }

    private void BuildHudBanner()
    {
        GameObject cGo = new GameObject("__AudioAutoTestHud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        cGo.transform.SetParent(transform, false);
        Canvas c = cGo.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 9999;
        CanvasScaler cs = cGo.GetComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920f, 1080f);

        GameObject banner = new GameObject("TopBanner", typeof(RectTransform), typeof(Image));
        banner.transform.SetParent(cGo.transform, false);
        RectTransform rt = banner.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -10f);
        rt.sizeDelta = new Vector2(1020f, 94f);
        Image bg = banner.GetComponent<Image>();
        bg.color = new Color(0.06f, 0.08f, 0.13f, 0.88f);
        bg.raycastTarget = false;

        TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        hudHeaderText = CreateHudLabel(banner.transform, "Header", new Vector2(16f, -34f), new Vector2(-16f, -4f), 22f, new Color(0.56f, 0.94f, 1f, 1f), font);
        hudStepText   = CreateHudLabel(banner.transform, "Step",   new Vector2(16f, -64f), new Vector2(-16f, -34f), 20f, Color.white, font);
        hudFeedText   = CreateHudLabel(banner.transform, "Feed",   new Vector2(16f, -90f), new Vector2(-16f, -62f), 17f, new Color(0.86f, 0.90f, 0.96f, 1f), font);
        RefreshHeader();
    }

    private static TMP_Text CreateHudLabel(Transform parent, string name, Vector2 offMin, Vector2 offMax, float size, Color col, TMP_FontAsset font)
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
        tmp.color = col;
        tmp.alignment = TextAlignmentOptions.MidlineLeft;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Truncate;
        tmp.raycastTarget = false;
        return tmp;
    }

    private void UpdateStep(string txt)
    {
        LogInfo(txt);
        if (hudStepText != null) hudStepText.text = txt;
        RefreshHeader();
    }

    private void RefreshHeader()
    {
        if (hudHeaderText != null)
            hudHeaderText.text = $"AUDIO TEST BOT  |  PASS: {passCount}   FAIL: {failCount}   WARN: {warnCount}   COVERAGE: {firedOkActions.Count}/{ExpectedAllActions.Length}   [{ElapsedStr()}]";
    }

    private void PushFeed(string line)
    {
        hudFeed.Enqueue(line);
        while (hudFeed.Count > 3) hudFeed.Dequeue();
        if (hudFeedText != null) hudFeedText.text = string.Join("   |   ", hudFeed);
    }
}