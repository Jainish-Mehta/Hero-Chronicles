using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SaveSystem : MonoBehaviour
{
    public const string SaveFileName = "hero_chronicles_save.json";
    public const string SinglePlayerSceneName = "SinglePlayerScene";
    public const string HomeSceneName = "Home Scene";

    public static SaveSystem Instance { get; private set; }
    public static bool IsRestoring { get; private set; }

    [Header("Auto-Save Timing (Zero-Stutter)")]
    public float debounceSeconds = 2.5f;
    public float periodicFallbackSeconds = 300f;

    private static readonly object WriteLock = new object();

    private readonly HashSet<string> collectedPickupIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private bool isDirty;
    private float dirtyTimer;
    private float periodicTimer;
    private Vector3 lastSavedPlayerPos;

    public static string SaveFilePath => Path.Combine(Application.persistentDataPath, SaveFileName);
    private static bool IsOffline => NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        IsRestoring = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void BootstrapOnLaunch()
    {
        EnsureInstance();
    }

    public static SaveSystem EnsureInstance()
    {
        if (Instance != null) return Instance;
        SaveSystem existing = FindAnyObjectByType<SaveSystem>(FindObjectsInactive.Include);
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }

        GameObject go = new GameObject("SaveSystem_Root");
        DontDestroyOnLoad(go);
        return go.AddComponent<SaveSystem>();
    }

    public static bool HasSaveFile()
    {
        return File.Exists(SaveFilePath);
    }

    public static bool TryPeekSavedLevel(out int level)
    {
        level = 1;
        if (!File.Exists(SaveFilePath)) return false;
        try
        {
            string json = File.ReadAllText(SaveFilePath);
            GameSaveData data = JsonUtility.FromJson<GameSaveData>(json);
            if (data != null && data.level > 0)
            {
                level = data.level;
                return true;
            }
        }
        catch { }
        return false;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (transform.parent == null)
            DontDestroyOnLoad(gameObject);
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;

        QuestEvents.OnQuestAccepted += HandleQuestMilestone;
        QuestEvents.OnQuestCompleted += HandleQuestMilestone;
        QuestTracker.OnQuestProgressUpdated += HandleQuestMilestone;
        ExpManager.OnLevelUp += HandleLevelUpMilestone;
        SkillSlot.OnAbilityPointSpent += HandleSkillMilestone;
        TeleportPoint.OnWaypointUnlocked += HandleWaypointMilestone;
        ShopManager.OnShopStateChanged += HandleShopStateChanged;
        EquipmentManager.OnEquipmentChanged += MarkDirty;
        NewElevationEntry.OnElevationChanged += MarkDirty;
        NewElevationExit.OnElevationChanged += MarkDirty;
        PersistentPickup.OnPickupCollected += HandlePickupCollected;

        SettingsPanelUI.OnManualSaveRequested += HandleManualSaveRequested;
        SettingsPanelUI.OnResetSaveRequested += HandleResetSaveRequested;
        SettingsPanelUI.OnReturnToTitleRequested += HandleReturnToTitleRequested;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;

        QuestEvents.OnQuestAccepted -= HandleQuestMilestone;
        QuestEvents.OnQuestCompleted -= HandleQuestMilestone;
        QuestTracker.OnQuestProgressUpdated -= HandleQuestMilestone;
        ExpManager.OnLevelUp -= HandleLevelUpMilestone;
        SkillSlot.OnAbilityPointSpent -= HandleSkillMilestone;
        TeleportPoint.OnWaypointUnlocked -= HandleWaypointMilestone;
        ShopManager.OnShopStateChanged -= HandleShopStateChanged;
        EquipmentManager.OnEquipmentChanged -= MarkDirty;
        NewElevationEntry.OnElevationChanged -= MarkDirty;
        NewElevationExit.OnElevationChanged -= MarkDirty;
        PersistentPickup.OnPickupCollected -= HandlePickupCollected;

        SettingsPanelUI.OnManualSaveRequested -= HandleManualSaveRequested;
        SettingsPanelUI.OnResetSaveRequested -= HandleResetSaveRequested;
        SettingsPanelUI.OnReturnToTitleRequested -= HandleReturnToTitleRequested;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (!IsInSinglePlayerGameplay()) return;
        if (IsRestoring) return;

        if (isDirty)
        {
            dirtyTimer += Time.unscaledDeltaTime;
            if (dirtyTimer >= debounceSeconds)
            {
                isDirty = false;
                dirtyTimer = 0f;
                SaveNow(synchronous: false, showToast: false);
            }
        }

        periodicTimer += Time.unscaledDeltaTime;
        if (periodicTimer >= periodicFallbackSeconds)
        {
            periodicTimer = 0f;
            if (CanRunPeriodicSave())
                SaveNow(synchronous: false, showToast: false);
        }
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus && IsInSinglePlayerGameplay() && !IsRestoring)
            SaveNow(synchronous: true, showToast: false);
    }

    private void OnApplicationQuit()
    {
        if (IsInSinglePlayerGameplay() && !IsRestoring)
            SaveNow(synchronous: true, showToast: false);
    }

    private bool IsInSinglePlayerGameplay()
    {
        if (!IsOffline) return false;
        Scene active = SceneManager.GetActiveScene();
        return active.IsValid() && string.Equals(active.name, SinglePlayerSceneName, StringComparison.OrdinalIgnoreCase);
    }

    private bool CanRunPeriodicSave()
    {
        if (GameManager.Instance != null && GameManager.Instance.DialogueManager != null &&
            GameManager.Instance.DialogueManager.isDialogueActive)
            return false;

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) return false;

        PlayerHealth ph = player.GetComponent<PlayerHealth>();
        if (ph != null && ph.IsDead) return false;

        return Vector3.SqrMagnitude(player.transform.position - lastSavedPlayerPos) > 0.25f;
    }

    private void HandleQuestMilestone(QuestSO _) => MarkDirty();
    private void HandleLevelUpMilestone(int _) => MarkDirty();
    private void HandleSkillMilestone(SkillSlot _) => MarkDirty();
    private void HandleWaypointMilestone(TeleportPoint _) => MarkDirty();

    private void HandleShopStateChanged(ShopManager _, bool open)
    {
        if (!open) MarkDirty();
    }

    private void HandlePickupCollected(string pickupId)
    {
        if (!string.IsNullOrEmpty(pickupId))
            collectedPickupIds.Add(pickupId);
        MarkDirty();
    }

    public void MarkDirty()
    {
        if (!IsInSinglePlayerGameplay() || IsRestoring) return;
        isDirty = true;
        dirtyTimer = 0f;
    }

    private void HandleManualSaveRequested()
    {
        if (!IsInSinglePlayerGameplay()) return;
        SaveNow(synchronous: false, showToast: true);
    }

    private void HandleReturnToTitleRequested()
    {
        if (IsInSinglePlayerGameplay() && !IsRestoring)
            SaveNow(synchronous: true, showToast: false);

        SceneLoaderOverlay.EnsureInstance().LoadScene(
            HomeSceneName,
            "RETURNING TO TITLE...",
            teardownGameplayBeforeLoad: true,
            waitForSaveRestore: false);
    }

    private void HandleResetSaveRequested()
    {
        DeleteSaveFileAndGameplayPrefs();

        bool wasInGameplay = IsInSinglePlayerGameplay();
        if (wasInGameplay)
        {
            SceneLoaderOverlay.EnsureInstance().LoadScene(
                SinglePlayerSceneName,
                "STARTING FRESH WORLD...",
                teardownGameplayBeforeLoad: true,
                waitForSaveRestore: false);
        }
        else
        {
            HomeScreenController home = FindAnyObjectByType<HomeScreenController>(FindObjectsInactive.Include);
            if (home != null) home.RefreshStartButtonState();
            GameToastUI.Show("SAVE RESET", "World progress cleared. Ready for a fresh Lv. 1 adventure.");
        }
    }

    public void DeleteSaveFileAndGameplayPrefs()
    {
        collectedPickupIds.Clear();
        if (ProgressionMilestoneManager.Instance != null) ProgressionMilestoneManager.Instance.ClearAllState();
        isDirty = false;
        dirtyTimer = 0f;

        lock (WriteLock)
        {
            try
            {
                if (File.Exists(SaveFilePath)) File.Delete(SaveFilePath);
                string tmp = SaveFilePath + ".tmp";
                if (File.Exists(tmp)) File.Delete(tmp);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SaveSystem] Could not delete save file: " + ex.Message);
            }
        }

        PlayerPrefs.DeleteKey(QuickUseSlotUI.EquippedPrefKey);
        TeleportPoint[] waypoints = FindObjectsByType<TeleportPoint>(FindObjectsInactive.Include);
        for (int i = 0; i < waypoints.Length; i++)
        {
            if (waypoints[i] != null && !string.IsNullOrEmpty(waypoints[i].waypointId))
                PlayerPrefs.DeleteKey("Dungeon_WP_" + waypoints[i].waypointId);
        }
        PlayerPrefs.Save();
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!string.Equals(scene.name, SinglePlayerSceneName, StringComparison.OrdinalIgnoreCase))
        {
            IsRestoring = false;
            return;
        }

        if (!IsOffline) return;

        if (HasSaveFile())
        {
            IsRestoring = true;
            StartCoroutine(RestoreAfterSceneStartRoutine());
        }
        else
        {
            collectedPickupIds.Clear();
            IsRestoring = false;
        }
    }

    private IEnumerator RestoreAfterSceneStartRoutine()
    {
        IsRestoring = true;
        yield return null;

        GameSaveData data = ReadSaveFile();
        SaveAssetRegistry registry = SaveAssetRegistry.Load();

        if (data != null && registry != null)
        {
            ApplySnapshot(data, registry);
            yield return new WaitForFixedUpdate();
            yield return null;
        }
        else if (registry == null)
        {
            Debug.LogWarning("[SaveSystem] Resources/SaveAssetRegistry.asset missing!");
        }

        isDirty = false;
        dirtyTimer = 0f;
        periodicTimer = 0f;
        IsRestoring = false;
    }

    public void SaveNow(bool synchronous = false, bool showToast = false)
    {
        if (!IsInSinglePlayerGameplay() || IsRestoring) return;

        GameSaveData data = CaptureSnapshot();
        if (data == null) return;

        string json = JsonUtility.ToJson(data, prettyPrint: true);
        string targetPath = SaveFilePath;

        if (synchronous)
            WriteAtomicFile(targetPath, json);
        else
            Task.Run(() => WriteAtomicFile(targetPath, json));

        periodicTimer = 0f;
        isDirty = false;

        if (showToast)
            GameToastUI.Show("GAME SAVED", "Your progress and exact location have been saved.");
    }

    private static void WriteAtomicFile(string targetPath, string json)
    {
        lock (WriteLock)
        {
            try
            {
                string dir = Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                string tmpPath = targetPath + ".tmp";
                File.WriteAllText(tmpPath, json, System.Text.Encoding.UTF8);

                if (File.Exists(targetPath))
                    File.Delete(targetPath);
                File.Move(tmpPath, targetPath);
            }
            catch (Exception ex)
            {
                Debug.LogError("[SaveSystem] Save write failed: " + ex.Message);
            }
        }
    }

    private static GameSaveData ReadSaveFile()
    {
        lock (WriteLock)
        {
            if (!File.Exists(SaveFilePath)) return null;
            try
            {
                string json = File.ReadAllText(SaveFilePath, System.Text.Encoding.UTF8);
                return JsonUtility.FromJson<GameSaveData>(json);
            }
            catch (Exception ex)
            {
                Debug.LogError("[SaveSystem] Failed reading save file: " + ex.Message);
                return null;
            }
        }
    }

    private GameSaveData CaptureSnapshot()
    {
        GameSaveData data = new GameSaveData();
        data.saveVersion = 2;
        data.savedAtUtc = DateTime.UtcNow.ToString("o");

        // 1. Player Position, Elevation, Facing & Health
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            data.hasSavedPosition = true;
            data.playerPosX = player.transform.position.x;
            data.playerPosY = player.transform.position.y;
            lastSavedPlayerPos = player.transform.position;

            Player_Movement move = player.GetComponent<Player_Movement>();
            if (move != null) data.facingDirection = move.facingDirection;

            int order = ReadPlayerSortingOrder(player);
            data.sortingOrder = order;
            data.isElevated = order >= 15;

            PlayerHealth ph = player.GetComponent<PlayerHealth>();
            if (ph != null)
            {
                data.currentHealth = ph.CurrentHealth;
                data.wasDead = ph.IsDead || ph.CurrentHealth <= 0;
            }
            else if (StatsManager.instance != null)
            {
                data.currentHealth = StatsManager.instance.currentHealth;
                data.wasDead = data.currentHealth <= 0;
            }

            Player_ChangeEquipment equip = player.GetComponent<Player_ChangeEquipment>();
            if (equip != null)
            {
                data.bowUnlocked = equip.bowUnlocked;
                data.spearUnlocked = equip.spearUnlocked;
                data.currentWeapon = (int)equip.currentWeapon;
            }
        }

        // 2. EXP & Stats
        ExpManager expMgr = ExpManager.Instance != null
            ? ExpManager.Instance
            : FindAnyObjectByType<ExpManager>(FindObjectsInactive.Include);
        if (expMgr != null) expMgr.ExportSaveData(data);

        if (StatsManager.instance != null)
            StatsManager.instance.ExportSaveData(data);

        // 3. Skill Tree
        SkillTreeManager stm = FindAnyObjectByType<SkillTreeManager>(FindObjectsInactive.Include);
        if (stm != null) data.availableSkillPoints = stm.availablePoints;

        SkillSlot[] skillSlots = FindObjectsByType<SkillSlot>(FindObjectsInactive.Include);
        for (int i = 0; i < skillSlots.Length; i++)
        {
            SkillSlot slot = skillSlots[i];
            if (slot == null) continue;
            data.skillSlots.Add(new SkillSlotSaveEntry
            {
                slotKey = GetSkillSlotKey(slot),
                currentLevel = slot.currentLevel,
                isUnlocked = slot.isUnlocked
            });
        }

        // 4. 4-Tab Bag, Gold, Active Timed Buffs (UTC expiry) & Quick-Use
        InventoryManager inv = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
        if (inv != null)
        {
            inv.ExportAllTabsToSave(data);
            if (inv.useItem != null)
                data.activeTimedBuffs = inv.useItem.ExportActiveTimedBuffs();
        }

        // 4b. 8 Equipped Slots (3 Weapons + 5 Gear)
        EquipmentManager equipMgr = EquipmentManager.Instance != null
            ? EquipmentManager.Instance
            : FindAnyObjectByType<EquipmentManager>(FindObjectsInactive.Include);
        if (equipMgr != null)
        {
            for (int slotIdx = 1; slotIdx <= 8; slotIdx++)
            {
                ItemSO eq = equipMgr.GetEquipped((EquipmentSlotType)slotIdx);
                if (eq == null) continue;
                data.equippedItems.Add(new EquippedSlotSaveEntry
                {
                    equipSlot = slotIdx,
                    itemId = SaveAssetRegistry.GetItemKey(eq),
                    enhanceLevel = equipMgr.GetEquippedEnhanceLevel((EquipmentSlotType)slotIdx)
                });
            }
        }

        QuickUseSlotUI quickUse = FindAnyObjectByType<QuickUseSlotUI>(FindObjectsInactive.Include);
        if (quickUse != null && quickUse.EquippedItem != null)
            data.quickUseItemId = SaveAssetRegistry.GetItemKey(quickUse.EquippedItem);

        // 5. Quests & History
        if (QuestManager.Instance != null)
            QuestManager.Instance.ExportSaveData(data);

        if (GameManager.Instance != null && GameManager.Instance.LocationHistoryTracker != null)
            data.visitedLocationIds = GameManager.Instance.LocationHistoryTracker.ExportVisitedLocationIds();

        if (GameManager.Instance != null && GameManager.Instance.DialogueHistoryTracker != null)
            data.spokenActorIds = GameManager.Instance.DialogueHistoryTracker.ExportSpokenActorIds();

        // 6. Unlocked Waypoints
        TeleportPoint[] waypoints = FindObjectsByType<TeleportPoint>(FindObjectsInactive.Include);
        for (int i = 0; i < waypoints.Length; i++)
        {
            TeleportPoint wp = waypoints[i];
            if (wp != null && wp.IsUnlocked && !string.IsNullOrEmpty(wp.waypointId))
            {
                if (!data.unlockedWaypointIds.Contains(wp.waypointId))
                    data.unlockedWaypointIds.Add(wp.waypointId);
            }
        }

        // 7. One-Time Collected Pickups
        foreach (string pid in collectedPickupIds)
            data.collectedPickupIds.Add(pid);

        // 8. Balance v2.1 Milestones, World Feats & One-Time 10-Level Trials
        ProgressionMilestoneManager.EnsureInstance().ExportSaveData(data);

        return data;
    }

    private void ApplySnapshot(GameSaveData data, SaveAssetRegistry registry)
    {
        // 1. StatsManager base stats (auto-sync Lv/4 Base DEF for existing pre-v2.1 saves!)
        if (StatsManager.instance != null)
        {
            StatsManager.instance.ImportSaveData(data);
            int expectedBaseDef = Mathf.Max(0, data.level / 4);
            if (StatsManager.instance.baseDefence < expectedBaseDef)
                StatsManager.instance.UpdateDefence(expectedBaseDef - StatsManager.instance.baseDefence, true);
        }

        // 2. ExpManager
        ExpManager expMgr = ExpManager.Instance != null
            ? ExpManager.Instance
            : FindAnyObjectByType<ExpManager>(FindObjectsInactive.Include);
        if (expMgr != null)
            expMgr.ImportSaveData(data);

        // 3. SkillTreeManager & SkillSlots
        SkillTreeManager stm = FindAnyObjectByType<SkillTreeManager>(FindObjectsInactive.Include);
        if (stm != null)
        {
            stm.availablePoints = Mathf.Max(0, data.availableSkillPoints);
            RefreshSkillTreePointsText(stm);
        }

        if (data.skillSlots != null && data.skillSlots.Count > 0)
        {
            Dictionary<string, SkillSlotSaveEntry> slotMap = new Dictionary<string, SkillSlotSaveEntry>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < data.skillSlots.Count; i++)
            {
                if (data.skillSlots[i] != null && !string.IsNullOrEmpty(data.skillSlots[i].slotKey))
                    slotMap[data.skillSlots[i].slotKey] = data.skillSlots[i];
            }

            SkillSlot[] sceneSlots = FindObjectsByType<SkillSlot>(FindObjectsInactive.Include);
            for (int i = 0; i < sceneSlots.Length; i++)
            {
                SkillSlot slot = sceneSlots[i];
                if (slot == null) continue;
                if (slotMap.TryGetValue(GetSkillSlotKey(slot), out SkillSlotSaveEntry savedSlot))
                {
                    slot.currentLevel = savedSlot.currentLevel;
                    slot.isUnlocked = savedSlot.isUnlocked;
                    slot.UpdateUI();
                }
            }
        }

        // 4. Weapons & Magic Button Visibility
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            Player_ChangeEquipment equip = player.GetComponent<Player_ChangeEquipment>();
            if (equip != null)
            {
                equip.bowUnlocked = data.bowUnlocked;
                equip.spearUnlocked = data.spearUnlocked;
                ApplySavedWeapon(equip, (Player_ChangeEquipment.WeaponType)data.currentWeapon);
            }

            PlayerMagicController magic = player.GetComponent<PlayerMagicController>();
            if (magic != null) magic.RefreshButtonVisibility();
        }

        // 5. Restore 8 Equipped Slots BEFORE restoring currentHealth so Max Health matches
        EquipmentManager equipMgr = EquipmentManager.Instance != null
            ? EquipmentManager.Instance
            : FindAnyObjectByType<EquipmentManager>(FindObjectsInactive.Include);
        if (equipMgr != null)
        {
            equipMgr.ClearAllEquipped(reapplyStats: false);
            if (data.equippedItems != null)
            {
                for (int i = 0; i < data.equippedItems.Count; i++)
                {
                    EquippedSlotSaveEntry eqEntry = data.equippedItems[i];
                    if (eqEntry == null || eqEntry.equipSlot <= 0) continue;
                    ItemSO eqItem = registry.FindItem(eqEntry.itemId);
                    if (eqItem != null)
                        equipMgr.SetSlotDirect((EquipmentSlotType)eqEntry.equipSlot, eqItem, eqEntry.enhanceLevel);
                }
            }
            equipMgr.RecalculateAndApplyStats();
        }

        // 6. Inventory (4-Tab Bag + v1 migration), Gold, Real-Clock UTC Timed Buffs & Quick-Use
        InventoryManager inv = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
        if (inv != null)
        {
            inv.ImportAllTabsFromSave(data, registry);
            if (inv.useItem != null)
                inv.useItem.ImportActiveTimedBuffs(data.activeTimedBuffs);
        }

        QuickUseSlotUI quickUse = FindAnyObjectByType<QuickUseSlotUI>(FindObjectsInactive.Include);
        if (quickUse != null)
        {
            ItemSO quItem = registry.FindItem(data.quickUseItemId);
            quickUse.SelectQuickUseItem(quItem);
        }

        // 7. Location & Dialogue History + Quests + NPC Offering Pruning
        if (GameManager.Instance != null && GameManager.Instance.LocationHistoryTracker != null)
            GameManager.Instance.LocationHistoryTracker.ImportVisitedLocationIds(data.visitedLocationIds, registry);

        if (GameManager.Instance != null && GameManager.Instance.DialogueHistoryTracker != null)
            GameManager.Instance.DialogueHistoryTracker.ImportSpokenActorIds(data.spokenActorIds, registry);

        if (QuestManager.Instance != null)
            QuestManager.Instance.ImportSaveData(data, registry);

        NPC_Talk[] allNpcs = FindObjectsByType<NPC_Talk>(FindObjectsInactive.Include);
        for (int i = 0; i < allNpcs.Length; i++)
        {
            if (allNpcs[i] != null) allNpcs[i].PruneOfferingsForSavedQuests();
        }

        // 8. Teleport Waypoints
        HashSet<string> unlockedWp = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (data.unlockedWaypointIds != null)
        {
            for (int i = 0; i < data.unlockedWaypointIds.Count; i++)
                if (!string.IsNullOrEmpty(data.unlockedWaypointIds[i])) unlockedWp.Add(data.unlockedWaypointIds[i]);
        }

        TeleportPoint[] waypoints = FindObjectsByType<TeleportPoint>(FindObjectsInactive.Include);
        for (int i = 0; i < waypoints.Length; i++)
        {
            TeleportPoint wp = waypoints[i];
            if (wp == null || string.IsNullOrEmpty(wp.waypointId)) continue;
            string prefKey = "Dungeon_WP_" + wp.waypointId;
            if (unlockedWp.Contains(wp.waypointId))
                PlayerPrefs.SetInt(prefKey, 1);
            else
                PlayerPrefs.DeleteKey(prefKey);

            InvokeMethodSafe(wp, "RefreshWorldVisual");
        }
        PlayerPrefs.Save();

        WorldMapController mapCtrl = FindAnyObjectByType<WorldMapController>(FindObjectsInactive.Include);
        if (mapCtrl != null)
        {
            mapCtrl.RefreshWaypointStates();
            mapCtrl.RefreshQuestSearchZone();
        }

        // 8b. Restore Balance v2.1 Milestones, World Feats & One-Time 10-Level Trials
        ProgressionMilestoneManager.EnsureInstance().ImportSaveData(data);

        // 9. Despawn already collected one-time world pickups
        collectedPickupIds.Clear();
        if (data.collectedPickupIds != null)
        {
            for (int i = 0; i < data.collectedPickupIds.Count; i++)
                if (!string.IsNullOrEmpty(data.collectedPickupIds[i])) collectedPickupIds.Add(data.collectedPickupIds[i]);
        }

        PersistentPickup[] pickups = FindObjectsByType<PersistentPickup>(FindObjectsInactive.Include);
        for (int i = 0; i < pickups.Length; i++)
        {
            if (pickups[i] != null && !string.IsNullOrEmpty(pickups[i].pickupId) &&
                collectedPickupIds.Contains(pickups[i].pickupId))
            {
                pickups[i].DespawnFromSave();
            }
        }

        // 10. Exact Last Location, Elevation & Survival Safety (after Equipment + UTC Buffs set real Max Health)
        if (player != null)
        {
            PlayerHealth ph = player.GetComponent<PlayerHealth>();
            Player_Movement move = player.GetComponent<Player_Movement>();

            if (data.wasDead || data.currentHealth <= 0)
            {
                NewElevationEntry.RestorePlayerElevation(player, isElevated: false, sortingOrder: 9);
                if (ph != null) ph.ApplySavedHealth(0, wasSavedDead: true);
            }
            else
            {
                if (data.hasSavedPosition)
                {
                    Vector3 oldPos = player.transform.position;
                    Vector3 savedPos = new Vector3(data.playerPosX, data.playerPosY, oldPos.z);
                    if (ph != null) ph.WarpToSavedPosition(savedPos);
                    else player.transform.position = savedPos;
                    lastSavedPlayerPos = savedPos;
                    SnapCameraAfterWarp(player.transform, savedPos - oldPos);
                }

                if (move != null) move.ApplySavedFacing(data.facingDirection);
                NewElevationEntry.RestorePlayerElevation(player, data.isElevated, data.sortingOrder);
                if (ph != null) ph.ApplySavedHealth(data.currentHealth, wasSavedDead: false);
            }
        }

        Debug.Log($"[SaveSystem] Restored world save v{data.saveVersion} (Lv.{data.level}, Gold {data.gold}, Equipped={data.equippedItems.Count}).");
    }

    private static string GetSkillSlotKey(SkillSlot slot)
    {
        string soName = slot.skillSO != null ? slot.skillSO.name : "Slot";
        return $"{slot.gameObject.name}_{soName}_S{slot.stage}";
    }

    private static int ReadPlayerSortingOrder(GameObject player)
    {
        SpriteRenderer sr = player.GetComponent<SpriteRenderer>();
        if (sr == null) sr = player.GetComponentInChildren<SpriteRenderer>();
        return sr != null ? sr.sortingOrder : 9;
    }

    private static void RefreshSkillTreePointsText(SkillTreeManager stm)
    {
        if (stm == null) return;
        FieldInfo txtField = typeof(SkillTreeManager).GetField("pointsText", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (txtField != null && txtField.GetValue(stm) is TMP_Text tmp && tmp != null)
            tmp.text = "Points: " + stm.availablePoints;

        InvokeMethodSafe(stm, "UpdatePointsUI");
        InvokeMethodSafe(stm, "UpdateAbilityPoints", new object[] { 0 });
    }

    private static void ApplySavedWeapon(Player_ChangeEquipment equip, Player_ChangeEquipment.WeaponType weapon)
    {
        if (weapon == Player_ChangeEquipment.WeaponType.Bow && !equip.bowUnlocked)
            weapon = Player_ChangeEquipment.WeaponType.Sword;
        if (weapon == Player_ChangeEquipment.WeaponType.Spear && !equip.spearUnlocked)
            weapon = Player_ChangeEquipment.WeaponType.Sword;

        switch (weapon)
        {
            case Player_ChangeEquipment.WeaponType.Bow:
                if (!InvokeMethodSafe(equip, "EquipBow"))
                    InvokeMethodSafe(equip, "SwitchWeapon", new object[] { weapon });
                break;
            case Player_ChangeEquipment.WeaponType.Spear:
                if (!InvokeMethodSafe(equip, "EquipSpear"))
                    InvokeMethodSafe(equip, "SwitchWeapon", new object[] { weapon });
                break;
            default:
                if (!InvokeMethodSafe(equip, "EquipSword"))
                    InvokeMethodSafe(equip, "SwitchWeapon", new object[] { weapon });
                break;
        }
        InvokeMethodSafe(equip, "RefreshWeaponButtons");
    }

    private static void SnapCameraAfterWarp(Transform target, Vector3 delta)
    {
        if (target == null) return;

        bool notifiedCinemachine = false;
        MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude);
        for (int i = 0; i < behaviours.Length; i++)
        {
            MonoBehaviour mb = behaviours[i];
            if (mb == null) continue;
            MethodInfo warpMethod = mb.GetType().GetMethod(
                "OnTargetObjectWarped",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                new[] { typeof(Transform), typeof(Vector3) },
                null);

            if (warpMethod != null)
            {
                try
                {
                    warpMethod.Invoke(mb, new object[] { target, delta });
                    notifiedCinemachine = true;
                }
                catch { }
            }
        }

        if (Camera.main != null)
        {
            Vector3 camPos = Camera.main.transform.position;
            if (!notifiedCinemachine)
                Camera.main.transform.position = new Vector3(target.position.x, target.position.y, camPos.z);
        }
    }

    private static bool InvokeMethodSafe(object target, string methodName, object[] args = null)
    {
        if (target == null) return false;
        MethodInfo[] methods = target.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        int argCount = args != null ? args.Length : 0;
        for (int i = 0; i < methods.Length; i++)
        {
            if (methods[i].Name != methodName) continue;
            ParameterInfo[] p = methods[i].GetParameters();
            if (p.Length != argCount) continue;
            try
            {
                methods[i].Invoke(target, args);
                return true;
            }
            catch { return false; }
        }
        return false;
    }
}