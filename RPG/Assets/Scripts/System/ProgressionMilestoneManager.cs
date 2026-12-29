using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Manages Balance v2.1 progression:
/// 1) Auto-adds visible Level Challenge QuestSOs into [J] Quest Log at Lv. 5, 10, 15, 20, 25, 30
///    (ZERO free rewards â€” players must complete each quest's real objectives and claim it in [J]).
/// 2) First-Time World Feats SP: Island discoveries (+1), Waypoints (+1), First Elite/Boss per bracket (+3/+5).
/// </summary>
public class ProgressionMilestoneManager : MonoBehaviour
{
    public static ProgressionMilestoneManager Instance { get; private set; }

    private static readonly (int reqLevel, string questId)[] LevelChallengeQuests =
    {
        (5,  "level_challenge_05"),
        (10, "level_challenge_10"),
        (15, "level_challenge_15"),
        (20, "level_challenge_20"),
        (25, "level_challenge_25"),
        (30, "level_challenge_30"),
    };

    private readonly HashSet<int> claimedLevelMilestones = new HashSet<int>();
    private readonly HashSet<string> claimedWorldFeatIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> completedTrialIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        EnsureInstance();
    }

    public static ProgressionMilestoneManager EnsureInstance()
    {
        if (Instance != null) return Instance;
        ProgressionMilestoneManager existing = FindAnyObjectByType<ProgressionMilestoneManager>(FindObjectsInactive.Include);
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }
        GameObject go = new GameObject("ProgressionMilestoneManager_Root");
        DontDestroyOnLoad(go);
        return go.AddComponent<ProgressionMilestoneManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        if (transform.parent == null) DontDestroyOnLoad(gameObject);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
        ExpManager.OnLevelUp += HandleLevelUp;
        LocationHistoryTracker.OnLocationFirstDiscovered += HandleIslandDiscovered;
        TeleportPoint.OnWaypointUnlocked += HandleWaypointUnlocked;
        EnemyHealth.OnMonsterDead += HandleMonsterKilled;
        SettingsPanelUI.OnResetSaveRequested += ClearAllState;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        ExpManager.OnLevelUp -= HandleLevelUp;
        LocationHistoryTracker.OnLocationFirstDiscovered -= HandleIslandDiscovered;
        TeleportPoint.OnWaypointUnlocked -= HandleWaypointUnlocked;
        EnemyHealth.OnMonsterDead -= HandleMonsterKilled;
        SettingsPanelUI.OnResetSaveRequested -= ClearAllState;
    }

    private static bool IsInGameplay()
    {
        Scene s = SceneManager.GetActiveScene();
        return s.IsValid() && string.Equals(s.name, SaveSystem.SinglePlayerSceneName, StringComparison.OrdinalIgnoreCase);
    }

    public void ClearAllState()
    {
        claimedLevelMilestones.Clear();
        claimedWorldFeatIds.Clear();
        completedTrialIds.Clear();
    }

    public void ExportSaveData(GameSaveData data)
    {
        if (data == null) return;
        data.claimedLevelMilestones.Clear();
        foreach (int lv in claimedLevelMilestones) data.claimedLevelMilestones.Add(lv);

        data.claimedWorldFeatIds.Clear();
        foreach (string id in claimedWorldFeatIds) data.claimedWorldFeatIds.Add(id);

        data.completedTrialIds.Clear();
        foreach (string id in completedTrialIds) data.completedTrialIds.Add(id);
        data.activeTrialProgress.Clear();
    }

    public void ImportSaveData(GameSaveData data)
    {
        ClearAllState();
        if (data == null) return;

        if (data.claimedLevelMilestones != null)
            for (int i = 0; i < data.claimedLevelMilestones.Count; i++)
                claimedLevelMilestones.Add(data.claimedLevelMilestones[i]);

        if (data.claimedWorldFeatIds != null)
            for (int i = 0; i < data.claimedWorldFeatIds.Count; i++)
                if (!string.IsNullOrEmpty(data.claimedWorldFeatIds[i]))
                    claimedWorldFeatIds.Add(data.claimedWorldFeatIds[i]);

        if (data.completedTrialIds != null)
            for (int i = 0; i < data.completedTrialIds.Count; i++)
                if (!string.IsNullOrEmpty(data.completedTrialIds[i]))
                    completedTrialIds.Add(data.completedTrialIds[i]);

        StartCoroutine(SyncLevelQuestsAfterRestoreRoutine());
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (string.Equals(scene.name, SaveSystem.SinglePlayerSceneName, StringComparison.OrdinalIgnoreCase))
            StartCoroutine(SyncLevelQuestsAfterRestoreRoutine());
    }

    private IEnumerator SyncLevelQuestsAfterRestoreRoutine()
    {
        yield return null;
        float wait = 0f;
        while (SaveSystem.IsRestoring && wait < 3f)
        {
            wait += Time.unscaledDeltaTime;
            yield return null;
        }
        yield return null;
        EnsureUnlockedLevelChallengeQuests(ExpManager.CurrentPlayerLevel, showToast: false);
    }

    private void HandleLevelUp(int _)
    {
        if (!IsInGameplay() || SaveSystem.IsRestoring) return;
        EnsureUnlockedLevelChallengeQuests(ExpManager.CurrentPlayerLevel, showToast: true);
    }

    public void EnsureUnlockedLevelChallengeQuests(int currentLevel, bool showToast)
    {
        if (!IsInGameplay()) return;
        QuestManager qm = QuestManager.Instance;
        SaveAssetRegistry reg = SaveAssetRegistry.Load();
        if (qm == null || reg == null) return;

        bool unlockedAny = false;
        for (int i = 0; i < LevelChallengeQuests.Length; i++)
        {
            var entry = LevelChallengeQuests[i];
            if (currentLevel < entry.reqLevel) continue;

            QuestSO q = reg.FindQuest(entry.questId);
            if (q == null) continue;
            if (qm.IsQuestAccepted(q) || qm.IsQuestHandedIn(q)) continue;

            qm.AcceptQuest(q);
            unlockedAny = true;
            if (showToast)
                GameToastUI.Show("LEVEL TRIAL UNLOCKED", $"{q.questName} added to Quest Log [J]!");
        }

        if (unlockedAny)
        {
            QuestLogUI logUi = FindAnyObjectByType<QuestLogUI>(FindObjectsInactive.Include);
            if (logUi != null) logUi.RefreshQuestList();
            if (SaveSystem.Instance != null) SaveSystem.Instance.MarkDirty();
        }
    }

    private void HandleIslandDiscovered(LocationSO loc)
    {
        if (!IsInGameplay() || SaveSystem.IsRestoring || loc == null) return;
        string key = "feat_island_" + (string.IsNullOrWhiteSpace(loc.locationID) ? loc.name : loc.locationID);
        if (claimedWorldFeatIds.Add(key))
        {
            GrantSkillPoints(1);
            GameToastUI.Show("EXPLORATION FEAT", $"{loc.displayName} discovered! (+1 SP)");
            if (SaveSystem.Instance != null) SaveSystem.Instance.MarkDirty();
        }
    }

    private void HandleWaypointUnlocked(TeleportPoint wp)
    {
        if (!IsInGameplay() || SaveSystem.IsRestoring || wp == null) return;
        string key = "feat_wp_" + (string.IsNullOrWhiteSpace(wp.waypointId) ? wp.gameObject.name : wp.waypointId);
        if (claimedWorldFeatIds.Add(key))
        {
            GrantSkillPoints(1);
            GameToastUI.Show("WAYPOINT FEAT", $"{wp.waypointName} attuned! (+1 SP)");
            if (SaveSystem.Instance != null) SaveSystem.Instance.MarkDirty();
        }
    }

    private void HandleMonsterKilled(string monsterId, int _)
    {
        if (!IsInGameplay() || SaveSystem.IsRestoring || string.IsNullOrEmpty(monsterId)) return;

        bool isBoss = monsterId.IndexOf("Warlord", StringComparison.OrdinalIgnoreCase) >= 0 ||
                      monsterId.IndexOf("Boss", StringComparison.OrdinalIgnoreCase) >= 0;
        bool isElite = !isBoss && monsterId.IndexOf("Elite", StringComparison.OrdinalIgnoreCase) >= 0;

        int playerLv = ExpManager.CurrentPlayerLevel;
        int bracketLv = EnemyTierController.ComputeWorldBracketEnemyLevel(playerLv);

        if (isElite)
        {
            string featKey = "feat_elite_lv" + bracketLv;
            if (claimedWorldFeatIds.Add(featKey))
            {
                GrantSkillPoints(3);
                GameToastUI.Show($"LV.{bracketLv} ELITE SLAYER", "First Elite victory in this bracket! (+3 SP)");
                if (SaveSystem.Instance != null) SaveSystem.Instance.MarkDirty();
            }
        }
        else if (isBoss)
        {
            string featKey = "feat_boss_lv" + bracketLv;
            if (claimedWorldFeatIds.Add(featKey))
            {
                GrantSkillPoints(5);
                GameToastUI.Show($"LV.{bracketLv} WARLORD SLAYER", "First Boss victory in this bracket! (+5 SP)");
                if (SaveSystem.Instance != null) SaveSystem.Instance.MarkDirty();
            }
        }
    }

    private static void GrantSkillPoints(int sp)
    {
        if (sp <= 0) return;
        SkillTreeManager stm = SkillTreeManager.Instance != null
            ? SkillTreeManager.Instance
            : FindAnyObjectByType<SkillTreeManager>(FindObjectsInactive.Include);
        if (stm != null)
            stm.UpdateAbilityPoints(sp);
    }
}