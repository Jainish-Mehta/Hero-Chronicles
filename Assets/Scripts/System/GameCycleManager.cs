using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class MerchantItemLimitRecord
{
    public string merchantId;
    public string itemKey;
    public int dailyLimit;
    public int soldToday;
}

[Serializable]
public class GameCycleSaveData
{
    public int cycleVersion = 1;
    public string cycleKey = "";
    public int cycleDayNumber = 1;
    public int dailySeed = 1001;
    public long nextRefreshUtcTicks = 0;
    public int globalMerchantGoldPaidToday = 0;
    public List<MerchantItemLimitRecord> merchantLimits = new List<MerchantItemLimitRecord>();
}

/// <summary>
/// Central fixed-period refresh coordinator attached to GameManager.
/// Manages daily UTC resets for Merchant buyback limits (3-5/item/day) and
/// provides hooks for future Daily Quest Gen, Rewards, and Shop Sales.
/// </summary>
public class GameCycleManager : MonoBehaviour
{
    public const string CyclePrefKey = "Dungeon_GameCycle_State_v1";

    public static GameCycleManager Instance { get; private set; }

    [Header("Refresh Schedule")]
    [Tooltip("True = resets every day at 00:00 UTC. False = uses customRefreshHours.")]
    public bool resetDailyAtUtcMidnight = true;
    [Range(0.25f, 168f)]
    public float customRefreshHours = 24f;
    public float pollIntervalSeconds = 15f;

    [Header("Global Merchant Daily Gold Cap (Shared Across ALL Merchants)")]
    public bool useGlobalMerchantGoldCap = true;
    public int globalMerchantDailyGoldCap = 20;

    [Header("Legacy Per-Item Daily Limits (Used only if Global Gold Cap is OFF)")]
    public int merchantMinDailyLimit = 3;
    public int merchantMaxDailyLimit = 5;

    // Subscribe future systems (Quest Generator, Daily Rewards, Daily Shop Discounts) here
    public static event Action<string, int> OnDailyRefresh;

    private GameCycleSaveData state = new GameCycleSaveData();
    private float nextPollTime;
    private bool initialized;

    public string CurrentCycleKey
    {
        get { EnsureInitialized(); return state.cycleKey; }
    }

    public int CycleDayNumber
    {
        get { EnsureInitialized(); return state.cycleDayNumber; }
    }

    public int DailySeed
    {
        get { EnsureInitialized(); return state.dailySeed; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        OnDailyRefresh = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        EnsureInitialized();
    }

    private void OnEnable()
    {
        SettingsPanelUI.OnResetSaveRequested += HandleSaveReset;
    }

    private void OnDisable()
    {
        SettingsPanelUI.OnResetSaveRequested -= HandleSaveReset;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (Time.unscaledTime < nextPollTime) return;
        nextPollTime = Time.unscaledTime + Mathf.Max(5f, pollIntervalSeconds);
        CheckAndRollCycleIfNeeded();
    }

    public static GameCycleManager EnsureInstance()
    {
        if (Instance != null) return Instance;

        GameCycleManager existing = FindAnyObjectByType<GameCycleManager>(FindObjectsInactive.Include);
        if (existing != null)
        {
            Instance = existing;
            existing.EnsureInitialized();
            return existing;
        }

        if (GameManager.Instance != null)
        {
            GameCycleManager added = GameManager.Instance.gameObject.AddComponent<GameCycleManager>();
            GameManager.Instance.gameCycleManager = added;
            added.EnsureInitialized();
            return added;
        }

        GameObject go = new GameObject("GameCycleManager");
        DontDestroyOnLoad(go);
        GameCycleManager created = go.AddComponent<GameCycleManager>();
        created.EnsureInitialized();
        return created;
    }

    public void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;
        LoadState();
        CheckAndRollCycleIfNeeded();
    }

    private void HandleSaveReset()
    {
        PlayerPrefs.DeleteKey(CyclePrefKey);
        PlayerPrefs.Save();
        state = new GameCycleSaveData();
        StartNewCycle(DateTime.UtcNow, incrementDay: false);
    }

    public void CheckAndRollCycleIfNeeded()
    {
        DateTime nowUtc = DateTime.UtcNow;

        if (string.IsNullOrEmpty(state.cycleKey) || state.nextRefreshUtcTicks <= 0)
        {
            StartNewCycle(nowUtc, incrementDay: false);
            return;
        }

        if (resetDailyAtUtcMidnight)
        {
            string todayKey = nowUtc.ToString("yyyy-MM-dd");
            if (!string.Equals(state.cycleKey, todayKey, StringComparison.Ordinal))
            {
                StartNewCycle(nowUtc, incrementDay: true);
            }
        }
        else if (nowUtc.Ticks >= state.nextRefreshUtcTicks)
        {
            StartNewCycle(nowUtc, incrementDay: true);
        }
    }

    [ContextMenu("Debug: Force Daily Refresh Now")]
    public void ForceRefreshNow()
    {
        EnsureInitialized();
        StartNewCycle(DateTime.UtcNow, incrementDay: true);
    }

    private void StartNewCycle(DateTime nowUtc, bool incrementDay)
    {
        if (state == null) state = new GameCycleSaveData();
        state.cycleDayNumber = incrementDay ? Mathf.Max(1, state.cycleDayNumber + 1) : Mathf.Max(1, state.cycleDayNumber);
        state.cycleKey = nowUtc.ToString("yyyy-MM-dd");
        state.dailySeed = ComputeDailySeed(state.cycleKey, state.cycleDayNumber);

        DateTime nextReset = resetDailyAtUtcMidnight
            ? nowUtc.Date.AddDays(1)
            : nowUtc.AddHours(Mathf.Max(0.25f, customRefreshHours));
        state.nextRefreshUtcTicks = nextReset.Ticks;

        state.globalMerchantGoldPaidToday = 0;
        if (state.merchantLimits == null)
            state.merchantLimits = new List<MerchantItemLimitRecord>();
        else
            state.merchantLimits.Clear();

        SaveState();
        OnDailyRefresh?.Invoke(state.cycleKey, state.dailySeed);
    }

    public TimeSpan GetTimeUntilNextRefresh()
    {
        EnsureInitialized();
        CheckAndRollCycleIfNeeded();
        if (state.nextRefreshUtcTicks <= 0) return TimeSpan.Zero;
        DateTime nextUtc = new DateTime(state.nextRefreshUtcTicks, DateTimeKind.Utc);
        TimeSpan diff = nextUtc - DateTime.UtcNow;
        return diff > TimeSpan.Zero ? diff : TimeSpan.Zero;
    }

    public string GetFormattedTimeUntilRefresh()
    {
        TimeSpan rem = GetTimeUntilNextRefresh();
        int totalHours = (int)Math.Floor(rem.TotalHours);
        int mins = rem.Minutes;
        if (totalHours > 0)
            return totalHours.ToString("00") + "H " + mins.ToString("00") + "M";
        return mins.ToString("00") + "M " + rem.Seconds.ToString("00") + "S";
    }

    // -------------------------------------------------------------------------
    // MERCHANT DAILY LIMIT API (3-5 random limit per item per merchant per day)
    // -------------------------------------------------------------------------

    public void GetGlobalMerchantGoldBudget(out int remainingGold, out int dailyGoldCap, out int paidToday)
    {
        EnsureInitialized();
        CheckAndRollCycleIfNeeded();

        dailyGoldCap = Mathf.Max(1, globalMerchantDailyGoldCap);
        paidToday = Mathf.Clamp(state.globalMerchantGoldPaidToday, 0, dailyGoldCap);
        remainingGold = Mathf.Max(0, dailyGoldCap - paidToday);
    }

    public void GetMerchantItemLimit(string merchantId, ItemSO item, out int remaining, out int dailyLimit, out int soldToday)
    {
        remaining = 0;
        dailyLimit = 0;
        soldToday = 0;
        if (item == null) return;

        EnsureInitialized();
        CheckAndRollCycleIfNeeded();

        if (useGlobalMerchantGoldCap)
        {
            GetGlobalMerchantGoldBudget(out int remGold, out int capGold, out _);
            int unitPrice = Mathf.Max(1, item.EffectiveSellPrice);
            dailyLimit = Mathf.Max(1, capGold / unitPrice);
            remaining = Mathf.Max(0, remGold / unitPrice);
            soldToday = Mathf.Max(0, dailyLimit - remaining);
            return;
        }

        string safeMerchant = string.IsNullOrWhiteSpace(merchantId) ? "default_merchant" : merchantId.Trim();
        string itemKey = ResolveItemKey(item);
        MerchantItemLimitRecord rec = FindOrCreateLimitRecord(safeMerchant, itemKey);

        dailyLimit = rec.dailyLimit;
        soldToday = Mathf.Clamp(rec.soldToday, 0, dailyLimit);
        remaining = Mathf.Max(0, dailyLimit - soldToday);
    }

    public bool RecordMerchantItemSold(string merchantId, ItemSO item, int quantity)
    {
        if (item == null || quantity <= 0) return false;
        EnsureInitialized();
        CheckAndRollCycleIfNeeded();

        if (useGlobalMerchantGoldCap)
        {
            GetGlobalMerchantGoldBudget(out int remGold, out int capGold, out _);
            int unitPrice = Mathf.Max(1, item.EffectiveSellPrice);
            int maxQty = remGold / unitPrice;
            if (maxQty <= 0) return false;

            int appliedQty = Mathf.Min(quantity, maxQty);
            state.globalMerchantGoldPaidToday = Mathf.Clamp(state.globalMerchantGoldPaidToday + (appliedQty * unitPrice), 0, capGold);
            SaveState();
            return appliedQty > 0;
        }

        string safeMerchant = string.IsNullOrWhiteSpace(merchantId) ? "default_merchant" : merchantId.Trim();
        string itemKey = ResolveItemKey(item);
        MerchantItemLimitRecord rec = FindOrCreateLimitRecord(safeMerchant, itemKey);

        int remaining = Mathf.Max(0, rec.dailyLimit - rec.soldToday);
        if (remaining <= 0) return false;

        int applied = Mathf.Min(quantity, remaining);
        rec.soldToday += applied;
        SaveState();
        return applied > 0;
    }

    private MerchantItemLimitRecord FindOrCreateLimitRecord(string merchantId, string itemKey)
    {
        if (state.merchantLimits == null)
            state.merchantLimits = new List<MerchantItemLimitRecord>();

        for (int i = 0; i < state.merchantLimits.Count; i++)
        {
            MerchantItemLimitRecord r = state.merchantLimits[i];
            if (r != null &&
                string.Equals(r.merchantId, merchantId, StringComparison.Ordinal) &&
                string.Equals(r.itemKey, itemKey, StringComparison.Ordinal))
            {
                return r;
            }
        }

        int minLim = Mathf.Max(1, Mathf.Min(merchantMinDailyLimit, merchantMaxDailyLimit));
        int maxLim = Mathf.Max(minLim, merchantMaxDailyLimit);
        int rolled = RollDailyLimit(state.dailySeed, merchantId, itemKey, minLim, maxLim);

        MerchantItemLimitRecord created = new MerchantItemLimitRecord
        {
            merchantId = merchantId,
            itemKey = itemKey,
            dailyLimit = rolled,
            soldToday = 0
        };
        state.merchantLimits.Add(created);
        SaveState();
        return created;
    }

    private static int RollDailySeed(string s)
    {
        uint h = 2166136261u;
        if (!string.IsNullOrEmpty(s))
        {
            for (int i = 0; i < s.Length; i++)
            {
                h ^= s[i];
                h *= 16777619u;
            }
        }
        return (int)(h & 0x7FFFFFFFu);
    }

    private static int ComputeDailySeed(string cycleKey, int dayNumber)
    {
        return RollDailySeed(cycleKey + "_DAY_" + dayNumber);
    }

    private static int RollDailyLimit(int seed, string merchantId, string itemKey, int minInclusive, int maxInclusive)
    {
        int h = RollDailySeed(seed + "|" + merchantId + "|" + itemKey);
        int span = (maxInclusive - minInclusive) + 1;
        return minInclusive + (Mathf.Abs(h) % Mathf.Max(1, span));
    }

    private static string ResolveItemKey(ItemSO item)
    {
        if (item == null) return "";
        return string.IsNullOrWhiteSpace(item.name) ? item.itemName : item.name;
    }

    // -------------------------------------------------------------------------
    // PERSISTENCE (Self-contained PlayerPrefs JSON)
    // -------------------------------------------------------------------------

    private void LoadState()
    {
        string json = PlayerPrefs.GetString(CyclePrefKey, "");
        if (!string.IsNullOrEmpty(json))
        {
            try
            {
                GameCycleSaveData parsed = JsonUtility.FromJson<GameCycleSaveData>(json);
                if (parsed != null)
                {
                    state = parsed;
                    if (state.merchantLimits == null)
                        state.merchantLimits = new List<MerchantItemLimitRecord>();
                    return;
                }
            }
            catch
            {
                // Fall back to fresh state if stored JSON is malformed
            }
        }
        state = new GameCycleSaveData();
    }

    private void SaveState()
    {
        if (state == null) return;
        try
        {
            string json = JsonUtility.ToJson(state);
            PlayerPrefs.SetString(CyclePrefKey, json);
            PlayerPrefs.Save();
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[GameCycleManager] Failed saving cycle state: " + ex.Message);
        }
    }

    // -------------------------------------------------------------------------
    // FUTURE REFRESH HOOKS (Daily Quest Gen, Rewards, Shop Sales)
    // -------------------------------------------------------------------------
    // Future modules can subscribe to GameCycleManager.OnDailyRefresh(cycleKey, dailySeed)
    // and use Deterministic DailySeed for:
    //   - Daily Quest Board generation & bonus rewards
    //   - Daily Buy-Only Shop rotating discounts/featured stock
    //   - Daily Login / Sanctuary bonus claims
}