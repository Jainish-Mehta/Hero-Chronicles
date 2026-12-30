using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Permanent Full-Game Management & Balance Snapshot Exporter.
/// Generates 8 categorized HD PNG dashboards + a companion Markdown summary
/// directly from live SinglePlayerScene & ScriptableObject assets into
/// AuditBundles/GameSnapshots/ (outside Assets/ -> zero .meta bloat).
/// </summary>
public static class BalanceSheetPngExporter
{
    private const string OutputFolder = "AuditBundles/GameSnapshots";
    private const string SinglePlayerScenePath = "Assets/Scenes/SinglePlayerScene.unity";

    // Palette
    private static readonly Color BgDark        = new Color(0.075f, 0.095f, 0.135f, 1f);
    private static readonly Color CardBg        = new Color(0.115f, 0.145f, 0.205f, 1f);
    private static readonly Color HeaderBg      = new Color(0.155f, 0.205f, 0.285f, 1f);
    private static readonly Color SectionBg     = new Color(0.145f, 0.185f, 0.255f, 1f);
    private static readonly Color KpiBg         = new Color(0.105f, 0.135f, 0.190f, 1f);
    private static readonly Color RowEven       = new Color(0.095f, 0.122f, 0.172f, 1f);
    private static readonly Color RowOdd        = new Color(0.120f, 0.152f, 0.212f, 1f);
    private static readonly Color RowSubQuest   = new Color(0.088f, 0.118f, 0.168f, 1f);
    private static readonly Color RowHighlight  = new Color(0.155f, 0.185f, 0.210f, 1f);

    private static readonly Color GoldAccent    = new Color(0.97f, 0.81f, 0.34f, 1f);
    private static readonly Color CyanAccent    = new Color(0.45f, 0.88f, 1.00f, 1f);
    private static readonly Color GreenAccent   = new Color(0.45f, 0.94f, 0.58f, 1f);
    private static readonly Color RedAccent     = new Color(1.00f, 0.48f, 0.46f, 1f);
    private static readonly Color OrangeAccent  = new Color(1.00f, 0.72f, 0.38f, 1f);
    private static readonly Color PurpleAccent  = new Color(0.82f, 0.66f, 1.00f, 1f);
    private static readonly Color TextLight     = new Color(0.95f, 0.96f, 0.98f, 1f);
    private static readonly Color TextMuted     = new Color(0.75f, 0.80f, 0.88f, 1f);

    private class TableRow
    {
        public Sprite icon;
        public string[] cells;
        public Color[] cellColors;
        public bool isSectionHeader;
        public bool isSubRow;
        public bool isSummaryRow;
    }

    private class TableSection
    {
        public string sectionTitle;
        public string[] headers;
        public float[] colWidths;
        public bool hasIconColumn = true;
        public float rowHeight = 56f;
        public List<TableRow> rows = new List<TableRow>();
    }

    private struct IslandSpatialInfo
    {
        public LocationVisitedTrigger trigger;
        public string id;
        public string displayName;
        public Vector2 center;
        public Bounds bounds;
    }

    [MenuItem("Hero Chronicles/Audit Tools/Export Full Game Management & Balance Sheets (8 PNGs)", priority = 20)]
    public static void ExportAllSheets()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        // Ensure SinglePlayerScene is open to read live World, NPC, Shop, Enemy & SkillTree state
        Scene active = SceneManager.GetActiveScene();
        if (!active.path.Equals(SinglePlayerScenePath, StringComparison.OrdinalIgnoreCase) && File.Exists(SinglePlayerScenePath))
            EditorSceneManager.OpenScene(SinglePlayerScenePath, OpenSceneMode.Single);

        Directory.CreateDirectory(OutputFolder);

        TMP_FontAsset titleFont = FindFont("Bangers SDF");
        TMP_FontAsset bodyFont  = FindFont("LiberationSans SDF");
        if (bodyFont == null) bodyFont = titleFont;

        string gameTitle = ResolveGameTitle();
        List<IslandSpatialInfo> islands = GatherIslands();
        StringBuilder md = new StringBuilder();
        md.AppendLine("# " + gameTitle + " - Live Game Management & Balance Snapshot");
        md.AppendLine("Generated: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        md.AppendLine();

        int exported = 0;
        if (ExportSheet01_WorldIslands(gameTitle, islands, titleFont, bodyFont, md)) exported++;
        if (ExportSheet02_NpcsAndMerchants(gameTitle, islands, titleFont, bodyFont, md)) exported++;
        if (ExportSheet03_QuestsTree(gameTitle, titleFont, bodyFont, md)) exported++;
        if (ExportSheet04_ItemsCatalog(gameTitle, titleFont, bodyFont, md)) exported++;
        if (ExportSheet05_ShopsAndEconomy(gameTitle, titleFont, bodyFont, md)) exported++;
        if (ExportSheet06_EnemiesAndScaling(gameTitle, islands, titleFont, bodyFont, md)) exported++;
        if (ExportSheet07_PlayerAndLeveling(gameTitle, titleFont, bodyFont, md)) exported++;
        if (ExportSheet08_SkillTreeLv1ToMax(gameTitle, titleFont, bodyFont, md)) exported++;

        string mdPath = Path.Combine(OutputFolder, "00_Game_Snapshot_Summary.md");
        File.WriteAllText(mdPath, md.ToString(), new UTF8Encoding(false));

        EditorUtility.RevealInFinder(Path.GetFullPath(OutputFolder));
        EditorUtility.DisplayDialog(
            "Full Game Snapshot Exported!",
            "Exported " + exported + " categorized HD PNG sheets + 00_Game_Snapshot_Summary.md to:\n\n" +
            Path.GetFullPath(OutputFolder) +
            "\n\nSaved outside Assets/ (zero .meta bloat, auto-ignored by Git).",
            "OK");
    }

    // =========================================================================
    // SHEET 01: WORLD ISLANDS, WAYPOINTS & ENTITY DENSITY
    // =========================================================================
    private static bool ExportSheet01_WorldIslands(
        string gameTitle, List<IslandSpatialInfo> islands,
        TMP_FontAsset titleFont, TMP_FontAsset bodyFont, StringBuilder md)
    {
        TeleportPoint[] waypoints = UnityEngine.Object.FindObjectsByType<TeleportPoint>(FindObjectsInactive.Include);
        ShopInteraction[] shops = UnityEngine.Object.FindObjectsByType<ShopInteraction>(FindObjectsInactive.Include);
        NPC[] npcs = UnityEngine.Object.FindObjectsByType<NPC>(FindObjectsInactive.Include);
        EnemyTierController[] enemies = UnityEngine.Object.FindObjectsByType<EnemyTierController>(FindObjectsInactive.Include);
        Loot[] pickups = UnityEngine.Object.FindObjectsByType<Loot>(FindObjectsInactive.Include);

        int buyShops = shops.Count(s => s != null && s.shopMode == ShopMode.BuyOnlyShop);
        int merchants = shops.Count(s => s != null && s.shopMode == ShopMode.MaterialMerchant);
        Sprite wpSprite = FindWaypointSprite(waypoints);
        Sprite goldSprite = FindGoldSprite();

        string[] kpis =
        {
            "ISLANDS: " + islands.Count,
            "WAYPOINTS: " + waypoints.Length,
            "SHOPS: " + buyShops + " | MERCHANTS: " + merchants,
            "NPCS: " + npcs.Length,
            "ENEMIES: " + enemies.Length + " | PICKUPS: " + pickups.Length
        };

        var secIslands = new TableSection
        {
            sectionTitle = "SEVEN ISLANDS - LIVE ENTITY DISTRIBUTION",
            headers = new[] { "ISLAND (ID)", "CENTER (X, Y)", "SHOPS / MERCHANTS", "WAYPOINT", "NPCS", "ENEMIES", "PICKUPS" },
            colWidths = new[] { 330f, 190f, 360f, 290f, 120f, 220f, 150f },
            hasIconColumn = true,
            rowHeight = 56f
        };

        md.AppendLine("## 01. World Islands & Waypoints");
        md.AppendLine($"Islands: {islands.Count} | Waypoints: {waypoints.Length} | Shops: {buyShops} | Merchants: {merchants} | NPCs: {npcs.Length} | Enemies: {enemies.Length} | Pickups: {pickups.Length}");

        foreach (var isl in islands)
        {
            var shopNames = new List<string>();
            foreach (var s in shops)
            {
                if (s == null) continue;
                if (FindNearestIslandName(s.transform.position, islands) == isl.displayName)
                {
                    if (s.shopMode == ShopMode.MaterialMerchant)
                        shopNames.Add("Merchant " + (string.IsNullOrWhiteSpace(s.merchantDisplayName) ? s.gameObject.name : s.merchantDisplayName));
                    else
                        shopNames.Add(ResolveShopTitle(s));
                }
            }

            string wpName = "-";
            foreach (var w in waypoints)
            {
                if (w == null) continue;
                if (FindNearestIslandName(w.transform.position, islands) == isl.displayName)
                {
                    wpName = w.waypointName + (w.startsUnlocked ? " (Start)" : "");
                    break;
                }
            }

            int npcCnt = npcs.Count(n => n != null && FindNearestIslandName(n.transform.position, islands) == isl.displayName);
            int nNorm = enemies.Count(e => e != null && e.tier == EnemyTier.Normal && FindNearestIslandName(e.transform.position, islands) == isl.displayName);
            int nElite = enemies.Count(e => e != null && e.tier == EnemyTier.Elite && FindNearestIslandName(e.transform.position, islands) == isl.displayName);
            int nBoss = enemies.Count(e => e != null && e.tier == EnemyTier.Boss && FindNearestIslandName(e.transform.position, islands) == isl.displayName);
            int pickCnt = pickups.Count(p => p != null && FindNearestIslandName(p.transform.position, islands) == isl.displayName);

            string enemySummary = FormatEnemyMiniSummary(nNorm, nElite, nBoss);
            string shopsStr = shopNames.Count > 0 ? string.Join(", ", shopNames) : "-";

            secIslands.rows.Add(new TableRow
            {
                icon = shopNames.Count > 0 ? goldSprite : wpSprite,
                cells = new[]
                {
                    isl.displayName + " (" + isl.id + ")",
                    "(" + isl.center.x.ToString("0.0") + ", " + isl.center.y.ToString("0.0") + ")",
                    shopsStr,
                    wpName,
                    npcCnt.ToString(),
                    enemySummary,
                    pickCnt.ToString()
                },
                cellColors = new[]
                {
                    TextLight, TextMuted,
                    shopNames.Count > 0 ? GoldAccent : TextMuted,
                    wpName != "-" ? CyanAccent : TextMuted,
                    npcCnt > 0 ? GreenAccent : TextMuted,
                    nBoss > 0 ? RedAccent : (nElite > 0 ? OrangeAccent : TextMuted),
                    TextMuted
                }
            });

            md.AppendLine($"- **{isl.displayName}** ({isl.id}) @ ({isl.center.x:0.0}, {isl.center.y:0.0}): Shops/Merchants=[{shopsStr}], WP={wpName}, NPCs={npcCnt}, Enemies={enemySummary}, Pickups={pickCnt}");
        }

        var secWp = new TableSection
        {
            sectionTitle = "FAST-TRAVEL WAYPOINT TOWERS",
            headers = new[] { "WAYPOINT NAME", "WAYPOINT ID", "REGION", "POSITION (X, Y)", "INITIAL STATE" },
            colWidths = new[] { 430f, 300f, 330f, 260f, 340f },
            hasIconColumn = true,
            rowHeight = 54f
        };

        var sortedWp = waypoints.Where(w => w != null).OrderBy(w => w.waypointName).ToList();
        foreach (var w in sortedWp)
        {
            Sprite icon = w.unlockedWorldSprite != null ? w.unlockedWorldSprite : wpSprite;
            secWp.rows.Add(new TableRow
            {
                icon = icon,
                cells = new[]
                {
                    w.waypointName,
                    w.waypointId,
                    string.IsNullOrWhiteSpace(w.regionName) ? FindNearestIslandName(w.transform.position, islands) : w.regionName,
                    "(" + w.transform.position.x.ToString("0.0") + ", " + w.transform.position.y.ToString("0.0") + ")",
                    w.startsUnlocked ? "Unlocked at Start" : "Locked (Visit to Unlock)"
                },
                cellColors = new[]
                {
                    TextLight, TextMuted, CyanAccent, TextMuted,
                    w.startsUnlocked ? GreenAccent : OrangeAccent
                }
            });
        }
        md.AppendLine();

        RenderMultiSectionSheet(
            Path.Combine(OutputFolder, "01_World_Islands_And_Waypoints.png"),
            gameTitle + "  -  WORLD ISLANDS & WAYPOINTS",
            "Live SinglePlayerScene archipelago architecture, entity density & fast-travel network",
            kpis, new List<TableSection> { secIslands, secWp }, titleFont, bodyFont);
        return true;
    }

    // =========================================================================
    // SHEET 02: NPCS, MERCHANTS & ESCORT ROSTER
    // =========================================================================
    private static bool ExportSheet02_NpcsAndMerchants(
        string gameTitle, List<IslandSpatialInfo> islands,
        TMP_FontAsset titleFont, TMP_FontAsset bodyFont, StringBuilder md)
    {
        NPC[] npcs = UnityEngine.Object.FindObjectsByType<NPC>(FindObjectsInactive.Include);
        List<ShopInteraction> merchants = UnityEngine.Object.FindObjectsByType<ShopInteraction>(FindObjectsInactive.Include)
            .Where(s => s != null && s.shopMode == ShopMode.MaterialMerchant)
            .OrderBy(s => s.merchantDisplayName)
            .ToList();
        GameCycleManager gcm = UnityEngine.Object.FindAnyObjectByType<GameCycleManager>(FindObjectsInactive.Include);

        List<QuestSO> allQuests = LoadAllQuests();
        int questGiverCount = 0;
        int escortCount = 0;
        int mysteryCount = 0;

        var npcRows = new List<TableRow>();
        var sortedNpcs = npcs.Where(n => n != null)
            .OrderBy(n => FindNearestIslandName(n.transform.position, islands))
            .ThenBy(n => ResolveNpcDisplayName(n))
            .ToList();

        md.AppendLine("## 02. NPCs, Merchants & Escorts");
        md.AppendLine($"Scene NPCs: {sortedNpcs.Count} | Material Merchants: {merchants.Count}");

        foreach (NPC npc in sortedNpcs)
        {
            string dispName = ResolveNpcDisplayName(npc);
            string island = FindNearestIslandName(npc.transform.position, islands);
            NPC_NameTag nt = npc.GetComponent<NPC_NameTag>();
            NPC_Talk talk = npc.GetComponent<NPC_Talk>();
            NPC_Movement mover = npc.GetComponent<NPC_Movement>();

            bool isMystery = (nt != null && nt.hideIdentityUntilMet) ||
                             npc.gameObject.name.Equals("BlueBob", StringComparison.OrdinalIgnoreCase) ||
                             npc.gameObject.name.Equals("RedBob", StringComparison.OrdinalIgnoreCase);

            var linkedQuests = new List<string>();
            bool isEscortNpc = false;

            if (talk != null && talk.Conversations != null)
            {
                var visitedD = new HashSet<DialogueSO>();
                var foundQs = new List<QuestSO>();
                foreach (var c in talk.Conversations)
                    CollectTriggeredQuestsRecursive(c, visitedD, foundQs);
                foreach (var fq in foundQs)
                    if (fq != null && !linkedQuests.Contains(fq.questName))
                        linkedQuests.Add(fq.questName);
            }

            foreach (var q in allQuests)
            {
                if (q == null || !q.isEscortQuest) continue;
                string escName = !string.IsNullOrWhiteSpace(q.escortNpcNameOverride)
                    ? q.escortNpcNameOverride
                    : (q.escortActor != null ? q.escortActor.actorName : "");
                if (!string.IsNullOrWhiteSpace(escName) &&
                    (dispName.IndexOf(escName, StringComparison.OrdinalIgnoreCase) >= 0 ||
                     npc.gameObject.name.IndexOf(escName, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    isEscortNpc = true;
                    if (!linkedQuests.Contains(q.questName)) linkedQuests.Add(q.questName);
                }
            }

            var roles = new List<string>();
            if (linkedQuests.Count > 0) { roles.Add("Quest Giver"); questGiverCount++; }
            if (isEscortNpc) { roles.Add("Guided Escort"); escortCount++; }
            if (isMystery) { roles.Add("Mystery ???"); mysteryCount++; }
            ShopInteraction merchComp = npc.GetComponent<ShopInteraction>();
            if (merchComp != null && merchComp.shopMode == ShopMode.MaterialMerchant) roles.Add("Merchant");
            if (roles.Count == 0) roles.Add("Story / World NPC");

            string moveInfo = npc.currentState.ToString();
            if (npc.currentState == NPC.NPCState.Mover && mover != null && mover.patrolPoints != null)
                moveInfo = "Patrol (" + mover.patrolPoints.Length + " pts)";
            else if (npc.currentState == NPC.NPCState.Wanderer)
                moveInfo = "Wanderer";

            Sprite portrait = ResolveNpcPortraitOrSprite(npc);
            string questsSummary = linkedQuests.Count > 0 ? string.Join(" | ", linkedQuests) : "Dialogue / Objective Stop";

            npcRows.Add(new TableRow
            {
                icon = portrait,
                cells = new[]
                {
                    dispName + " (" + npc.gameObject.name + ")",
                    island + " (" + npc.transform.position.x.ToString("0") + "," + npc.transform.position.y.ToString("0") + ")",
                    string.Join(", ", roles),
                    moveInfo,
                    questsSummary
                },
                cellColors = new[]
                {
                    TextLight, CyanAccent,
                    isEscortNpc ? GoldAccent : (isMystery ? PurpleAccent : (linkedQuests.Count > 0 ? GreenAccent : TextMuted)),
                    TextMuted, TextMuted
                }
            });

            md.AppendLine($"- **{dispName}** (`{npc.gameObject.name}`) @ {island} ({npc.transform.position.x:0.0}, {npc.transform.position.y:0.0}) | {string.Join(", ", roles)} | {moveInfo} | {questsSummary}");
        }

        var secNpcs = new TableSection
        {
            sectionTitle = "ALL SCENE NPCS (" + sortedNpcs.Count + " TOTAL)",
            headers = new[] { "NPC NAME (OBJECT)", "ISLAND & POS", "ROLE / TAGS", "MOVEMENT", "LINKED QUESTS (OVERVIEW)" },
            colWidths = new[] { 340f, 290f, 260f, 180f, 590f },
            hasIconColumn = true,
            rowHeight = 54f,
            rows = npcRows
        };

        var secMerchants = new TableSection
        {
            sectionTitle = "MATERIAL MERCHANTS & DAILY REFRESH SCHEDULE (" + merchants.Count + " TOTAL)",
            headers = new[] { "MERCHANT", "MERCHANT ID & ISLAND", "DAILY LIMIT / ITEM", "RESET CYCLE", "BUYBACK MATERIALS & RATES" },
            colWidths = new[] { 270f, 340f, 210f, 260f, 580f },
            hasIconColumn = true,
            rowHeight = 56f
        };

        bool globalCap = gcm == null || gcm.useGlobalMerchantGoldCap;
        int globalGoldCap = gcm != null ? gcm.globalMerchantDailyGoldCap : 20;
        int minLim = gcm != null ? gcm.merchantMinDailyLimit : 3;
        int maxLim = gcm != null ? gcm.merchantMaxDailyLimit : 5;
        string resetStr = (gcm == null || gcm.resetDailyAtUtcMidnight)
            ? "Daily 00:00 UTC"
            : ("Every " + gcm.customRefreshHours.ToString("0.#") + "h");

        List<ItemSO> mats = LoadAllItems()
            .Where(it => it != null && !it.isGold && !it.isQuestItem && it.category == ItemCategory.Material && it.EffectiveSellPrice > 0)
            .OrderBy(it => it.itemName)
            .ToList();
        string matRates = mats.Count > 0
            ? string.Join(" | ", mats.Select(m => m.itemName + " " + m.EffectiveSellPrice + "G"))
            : "None";

        Sprite goldSpr = FindGoldSprite();
        foreach (var m in merchants)
        {
            string mName = string.IsNullOrWhiteSpace(m.merchantDisplayName) ? m.gameObject.name : m.merchantDisplayName;
            string isl = FindNearestIslandName(m.transform.position, islands);
            Sprite mSpr = ResolveGameObjectSprite(m.gameObject);
            if (mSpr == null) mSpr = goldSpr;

            secMerchants.rows.Add(new TableRow
            {
                icon = mSpr,
                cells = new[]
                {
                    "Merchant " + mName,
                    m.EffectiveMerchantId + " (" + isl + ")",
                    globalCap ? ("GLOBAL " + globalGoldCap + " G/day") : (minLim + "-" + maxLim + " / item / day"),
                    resetStr,
                    matRates
                },
                cellColors = new[] { GoldAccent, CyanAccent, GreenAccent, TextMuted, GoldAccent }
            });
            md.AppendLine($"- **Merchant {mName}** (`{m.EffectiveMerchantId}`) @ {isl} | Limit: {minLim}-{maxLim}/item/day ({resetStr}) | {matRates}");
        }
        md.AppendLine();

        string[] kpis =
        {
            "TOTAL NPCS: " + sortedNpcs.Count,
            "QUEST GIVERS: " + questGiverCount,
            "MERCHANTS: " + merchants.Count,
            "GUIDED ESCORTS: " + escortCount,
            "MYSTERY (???): " + mysteryCount
        };

        RenderMultiSectionSheet(
            Path.Combine(OutputFolder, "02_NPCs_Merchants_And_Escorts.png"),
            gameTitle + "  -  NPC, MERCHANT & ESCORT ROSTER",
            "Every NPC & Merchant in SinglePlayerScene with roles, movement modes & quest overview (no dialogue walls)",
            kpis, new List<TableSection> { secNpcs, secMerchants }, titleFont, bodyFont);
        return true;
    }

    // =========================================================================
    // SHEET 03: QUEST TREE (PARENTS -> INDENTED SUB-QUESTS) & REWARD ECONOMY
    // =========================================================================
    private static bool ExportSheet03_QuestsTree(
        string gameTitle, TMP_FontAsset titleFont, TMP_FontAsset bodyFont, StringBuilder md)
    {
        List<QuestSO> allQuests = LoadAllQuests();
        Dictionary<QuestSO, string> questGiverMap = BuildQuestGiverMap();

        var subQuestSet = new HashSet<QuestSO>();
        foreach (var q in allQuests)
        {
            if (q.IsSubQuest) subQuestSet.Add(q);
            if (q.subQuests != null)
            {
                foreach (var sq in q.subQuests)
                    if (sq != null) subQuestSet.Add(sq);
            }
        }

        var topLevel = allQuests.Where(q => !subQuestSet.Contains(q))
            .OrderBy(q => q.EffectiveRequiredLevel)
            .ThenByDescending(q => (int)q.GetEffectiveLengthTier())
            .ThenBy(q => q.questName)
            .ToList();

        Sprite goldSpr = FindGoldSprite();
        int totalExpAll = 0;
        int totalGoldAll = 0;
        int escortQuests = allQuests.Count(q => q.isEscortQuest);
        int lockedQuests = topLevel.Count(q => q.EffectiveRequiredLevel > 1 || q.prerequisiteQuest != null);

        var secTree = new TableSection
        {
            sectionTitle = "QUEST TREE & OBJECTIVE OVERVIEW (PARENTS -> INDENTED SUB-QUESTS)",
            headers = new[] { "QUEST / SUB-QUEST", "TIER & GIVER", "REQ / PREREQ", "OBJECTIVE OVERVIEW", "EXP", "GOLD", "ITEM REWARDS" },
            colWidths = new[] { 345f, 220f, 200f, 415f, 95f, 95f, 290f },
            hasIconColumn = true,
            rowHeight = 52f
        };

        md.AppendLine("## 03. Quests Tree & Rewards (" + topLevel.Count + " Top-Level / " + allQuests.Count + " Total QuestSOs)");

        int qNum = 0;
        foreach (QuestSO parent in topLevel)
        {
            qNum++;
            AddQuestRow(secTree.rows, parent, false, qNum.ToString("00") + ". ", questGiverMap, goldSpr, ref totalExpAll, ref totalGoldAll, md);

            if (parent.subQuests != null && parent.subQuests.Count > 0)
            {
                for (int s = 0; s < parent.subQuests.Count; s++)
                {
                    QuestSO child = parent.subQuests[s];
                    if (child == null) continue;
                    string prefix = "   |-- Ch." + (s + 1) + ": ";
                    AddQuestRow(secTree.rows, child, true, prefix, questGiverMap, goldSpr, ref totalExpAll, ref totalGoldAll, md);
                }
            }
        }

        secTree.rows.Add(new TableRow
        {
            icon = goldSpr,
            isSummaryRow = true,
            cells = new[]
            {
                "GRAND TOTAL (" + topLevel.Count + " Quests / " + allQuests.Count + " QuestSOs)",
                escortQuests + " Escorts",
                lockedQuests + " Gated",
                "All active QuestSOs (incl. chapters & Level Trials)",
                totalExpAll + " EXP",
                totalGoldAll + " G",
                "Compare vs Shop Sets in Sheet 05"
            },
            cellColors = new[] { GoldAccent, CyanAccent, OrangeAccent, TextLight, CyanAccent, GoldAccent, GreenAccent }
        });

        md.AppendLine($"**Grand Total:** {totalExpAll} EXP | {totalGoldAll} G across {allQuests.Count} QuestSO assets.");
        md.AppendLine();

        string[] kpis =
        {
            "TOP-LEVEL QUESTS: " + topLevel.Count,
            "TOTAL QUESTSOS: " + allQuests.Count,
            "TOTAL QUEST EXP: " + totalExpAll,
            "TOTAL QUEST GOLD: " + totalGoldAll + " G",
            "ESCORTS: " + escortQuests + " | GATED: " + lockedQuests
        };

        RenderMultiSectionSheet(
            Path.Combine(OutputFolder, "03_Quests_Tree_And_Rewards.png"),
            gameTitle + "  -  QUEST TREE, GATING & REWARDS",
            "Hierarchical overview of every quest & sub-quest (no dialogue walls) for progression and Gold balance",
            kpis, new List<TableSection> { secTree }, titleFont, bodyFont);
        return true;
    }

    private static void AddQuestRow(
        List<TableRow> rows, QuestSO q, bool isSub, string prefix,
        Dictionary<QuestSO, string> giverMap, Sprite goldSpr,
        ref int totalExp, ref int totalGold, StringBuilder md)
    {
        ExtractQuestRewards(q, out int goldAmt, out List<string> itemNames, out Sprite rewardIcon);
        totalExp += q.expReward;
        totalGold += goldAmt;

        string tierLbl = isSub ? "Sub-Quest" : (q.isLevelMilestoneQuest ? "Level Trial" : (q.isEscortQuest ? "Mid Escort" : q.GetEffectiveLengthTier().ToString()));
        string giver = giverMap.TryGetValue(q, out string g) ? g
            : (q.escortActor != null ? q.escortActor.actorName
            : (q.isLevelMilestoneQuest ? "Quest Log [J]" : (q.parentQuest != null && giverMap.TryGetValue(q.parentQuest, out string pg) ? pg : "-")));
        string reqStr = "Lv." + q.EffectiveRequiredLevel;
        if (q.prerequisiteQuest != null)
            reqStr += " + " + Shorten(q.prerequisiteQuest.questName, 16);

        string objSummary = BuildQuestObjectiveOverview(q);
        if (q.bonusSkillPoints > 0) itemNames.Insert(0, "+" + q.bonusSkillPoints + " SP");
        string itemsStr = itemNames.Count > 0 ? string.Join(", ", itemNames) : "-";

        Color nameCol = isSub ? CyanAccent : (q.UsesGoldenMarker() ? GoldAccent : TextLight);
        Color tierCol = q.isEscortQuest ? GreenAccent : (q.UsesGoldenMarker() ? GoldAccent : CyanAccent);

        rows.Add(new TableRow
        {
            icon = rewardIcon != null ? rewardIcon : goldSpr,
            isSubRow = isSub,
            cells = new[]
            {
                prefix + q.questName,
                tierLbl + " (" + giver + ")",
                reqStr,
                objSummary,
                q.expReward + " EXP",
                goldAmt + " G",
                itemsStr
            },
            cellColors = new[]
            {
                nameCol, tierCol,
                (q.EffectiveRequiredLevel > 1 || q.prerequisiteQuest != null) ? OrangeAccent : TextMuted,
                TextMuted, CyanAccent, GoldAccent, TextLight
            }
        });

        string mdIndent = isSub ? "  - " : "- ";
        md.AppendLine($"{mdIndent}**{q.questName}** (`{q.questId}`) | {tierLbl} ({giver}) | {reqStr} | Obj: {objSummary} | {q.expReward} EXP, {goldAmt} G, [{itemsStr}]");
    }

    private static string BuildQuestObjectiveOverview(QuestSO q)
    {
        var parts = new List<string>();

        if (q.HasSubQuests)
            parts.Add(q.subQuests.Count + " Chapters");

        if (q.isEscortQuest)
        {
            string dest = q.escortDestinationLocation != null ? q.escortDestinationLocation.displayName : "Destination";
            int cps = q.escortCheckpoints != null ? q.escortCheckpoints.Count : 0;
            int ambs = q.escortAmbushZones != null ? q.escortAmbushZones.Count : 0;
            parts.Add("Escort -> " + dest + " (" + cps + " CPs, " + ambs + " Ambushes, " + q.escortMaxHealth + " HP)");
        }

        if (!string.IsNullOrWhiteSpace(q.targetMonsterId) && q.requiredAmount > 0)
            parts.Add("Kill " + q.requiredAmount + "x " + q.targetMonsterId);

        if (q.objectives != null)
        {
            foreach (var o in q.objectives)
            {
                if (o == null) continue;
                if (o.TargetItem != null)
                    parts.Add("Collect " + o.requiredAmount + "x " + o.TargetItem.itemName);
                else if (o.TargetLocation != null)
                    parts.Add("Visit " + o.TargetLocation.displayName);
                else if (o.TargetActor != null)
                    parts.Add("Meet " + o.TargetActor.actorName);
                else if (!string.IsNullOrWhiteSpace(o.description))
                    parts.Add(o.description);
            }
        }

        return parts.Count > 0 ? string.Join(" + ", parts) : (string.IsNullOrWhiteSpace(q.description) ? "-" : Shorten(q.description, 52));
    }

    // =========================================================================
    // SHEET 04: MASTER ITEMS, WEAPONS, GEAR & MATERIALS CATALOG
    // =========================================================================
    private static bool ExportSheet04_ItemsCatalog(
        string gameTitle, TMP_FontAsset titleFont, TMP_FontAsset bodyFont, StringBuilder md)
    {
        List<ItemSO> all = LoadAllItems().Where(it => it != null && !it.isGold).ToList();
        var consumables = all.Where(i => i.category == ItemCategory.Consumable).OrderBy(i => i.buyPrice).ThenBy(i => i.itemName).ToList();
        var weapons     = all.Where(i => i.category == ItemCategory.Weapon).OrderBy(i => (int)i.equipSlot).ThenBy(i => i.buyPrice).ToList();
        var gear        = all.Where(i => i.category == ItemCategory.Gear).OrderBy(i => (int)i.equipSlot).ThenBy(i => i.buyPrice).ToList();
        var materials   = all.Where(i => i.category == ItemCategory.Material).OrderBy(i => i.isQuestItem).ThenBy(i => i.itemName).ToList();

        var sec = new TableSection
        {
            sectionTitle = "ALL ITEMSO ASSETS (FULL STATS INCLUDING %, REGEN, STUN & DURATIONS)",
            headers = new[] { "ITEM NAME", "SLOT / TYPE", "REGION", "BUY PRICE", "MERCHANT RATE", "COMPLETE STATS & EFFECT" },
            colWidths = new[] { 290f, 220f, 215f, 125f, 165f, 645f },
            hasIconColumn = true,
            rowHeight = 52f
        };

        md.AppendLine("## 04. Master Item Catalog (" + all.Count + " Non-Gold Items)");
        AppendItemGroup(sec.rows, "CONSUMABLES (" + consumables.Count + ")", consumables, md);
        AppendItemGroup(sec.rows, "WEAPONS - AUTO-SWAPPED VIA [1] SWORD / [2] BOW / [3] SPEAR (" + weapons.Count + ")", weapons, md);
        AppendItemGroup(sec.rows, "GEAR - 5 ALWAYS-ACTIVE EQUIPMENT SLOTS (" + gear.Count + ")", gear, md);
        AppendItemGroup(sec.rows, "MATERIALS & QUEST ITEMS (" + materials.Count + ")", materials, md);
        md.AppendLine();

        string[] kpis =
        {
            "TOTAL ITEMS: " + all.Count + " (+ GoldBag)",
            "CONSUMABLES: " + consumables.Count,
            "WEAPONS: " + weapons.Count,
            "GEAR: " + gear.Count,
            "MATERIALS: " + materials.Count + " (1 Quest Lock)"
        };

        RenderMultiSectionSheet(
            Path.Combine(OutputFolder, "04_Items_Weapons_And_Gear.png"),
            gameTitle + "  -  MASTER ITEM, WEAPON & GEAR CATALOG",
            "Live ItemSO.BuildStatLines() output with verified sprites, region tags, buy prices & material merchant rates",
            kpis, new List<TableSection> { sec }, titleFont, bodyFont);
        return true;
    }

    private static void AppendItemGroup(List<TableRow> rows, string groupTitle, List<ItemSO> list, StringBuilder md)
    {
        rows.Add(new TableRow
        {
            isSectionHeader = true,
            cells = new[] { groupTitle }
        });

        md.AppendLine("### " + groupTitle);
        foreach (ItemSO it in list)
        {
            List<string> statLines = it.BuildStatLines(richColor: false);
            string fullStats;
            if (statLines.Count > 0)
            {
                fullStats = string.Join("  |  ", statLines);
                if (it.useCooldown > 0f && it.category == ItemCategory.Consumable)
                    fullStats += "  [CD " + it.useCooldown.ToString("0.#") + "s]";
            }
            else if (it.isQuestItem)
            {
                fullStats = "Quest Item (locked: cannot sell or drop)";
            }
            else
            {
                fullStats = "Gathered Material (quests & Merchant buyback)";
            }

            string region = string.IsNullOrWhiteSpace(it.regionTag)
                ? (it.buyPrice > 0 ? "Everywhere" : "World Drop")
                : it.regionTag;

            string buyStr = it.buyPrice > 0 ? (it.buyPrice + " G") : "-";
            string sellStr;
            Color sellCol;
            if (it.isQuestItem) { sellStr = "Locked"; sellCol = RedAccent; }
            else if (it.category == ItemCategory.Material && it.EffectiveSellPrice > 0) { sellStr = it.EffectiveSellPrice + " G"; sellCol = GreenAccent; }
            else { sellStr = "No Resale"; sellCol = TextMuted; }

            rows.Add(new TableRow
            {
                icon = it.icon,
                cells = new[]
                {
                    it.itemName,
                    it.GetRarityDisplayName() + " " + it.GetSlotDisplayName(),
                    region,
                    buyStr,
                    sellStr,
                    fullStats
                },
                cellColors = new[]
                {
                    it.GetRarityColor(), it.GetRarityColor(),
                    region == "Stormridge" ? OrangeAccent : (region == "Hearthvale Crossing" ? GreenAccent : TextMuted),
                    it.buyPrice > 0 ? GoldAccent : TextMuted,
                    sellCol, TextLight
                }
            });

            md.AppendLine($"- **{it.itemName}** [{it.GetSlotDisplayName()}] ({region}) | Buy: {buyStr} | Merchant: {sellStr} | {fullStats}");
        }
    }

    // =========================================================================
    // SHEET 05: REGIONAL SHOPS & GOLD ECONOMY BALANCE DASHBOARD
    // =========================================================================
    private static bool ExportSheet05_ShopsAndEconomy(
        string gameTitle, TMP_FontAsset titleFont, TMP_FontAsset bodyFont, StringBuilder md)
    {
        ShopInteraction[] allShops = UnityEngine.Object.FindObjectsByType<ShopInteraction>(FindObjectsInactive.Include);
        ShopInteraction hearthvaleShop = allShops.FirstOrDefault(s => s != null && s.shopMode == ShopMode.BuyOnlyShop && !s.gameObject.name.Contains("(1)"));
        ShopInteraction stormridgeShop = allShops.FirstOrDefault(s => s != null && s.shopMode == ShopMode.BuyOnlyShop && s.gameObject.name.Contains("(1)"));
        int merchantCount = allShops.Count(s => s != null && s.shopMode == ShopMode.MaterialMerchant);
        GameCycleManager gcm = UnityEngine.Object.FindAnyObjectByType<GameCycleManager>(FindObjectsInactive.Include);

        var hvMap = CollectShopStock(hearthvaleShop);
        var srMap = CollectShopStock(stormridgeShop);
        var unionItems = hvMap.Keys.Union(srMap.Keys)
            .OrderBy(i => (int)i.category)
            .ThenBy(i => (int)i.equipSlot)
            .ThenBy(i => i.buyPrice)
            .ToList();

        var secStocks = new TableSection
        {
            sectionTitle = "REGIONAL BUY-ONLY SHOP STOCK COMPARISON",
            headers = new[] { "ITEM", "TAB / SLOT", "AVAILABILITY", "PRICE", "KEY STATS" },
            colWidths = new[] { 310f, 190f, 270f, 130f, 760f },
            hasIconColumn = true,
            rowHeight = 48f
        };

        foreach (ItemSO it in unionItems)
        {
            bool inHv = hvMap.TryGetValue(it, out int hvPrice);
            bool inSr = srMap.TryGetValue(it, out int srPrice);
            int price = inHv ? hvPrice : srPrice;

            string avail = (inHv && inSr) ? "Both Shops (Everywhere)"
                         : (inHv ? "Hearthvale Shop Only" : "Stormridge Shop Only");
            Color availCol = (inHv && inSr) ? TextMuted : (inHv ? GreenAccent : OrangeAccent);

            List<string> lines = it.BuildStatLines(false);
            string statStr = lines.Count > 0 ? string.Join(" | ", lines) : "-";

            secStocks.rows.Add(new TableRow
            {
                icon = it.icon,
                cells = new[] { it.itemName, it.GetSlotDisplayName(), avail, price + " G", statStr },
                cellColors = new[] { TextLight, CyanAccent, availCol, GoldAccent, TextMuted }
            });
        }

        List<ItemSO> allItems = LoadAllItems();
        int hvBestWeapon = MaxPriceInRegion(allItems, ItemCategory.Weapon, "Hearthvale Crossing");
        int hvFiveGear = SumBestFiveGear(allItems, "Hearthvale Crossing");
        int hvFullSet = hvBestWeapon + hvFiveGear;

        int srBestWeapon = MaxPriceInRegion(allItems, ItemCategory.Weapon, "Stormridge");
        int srFiveGear = SumBestFiveGear(allItems, "Stormridge");
        int srFullSet = srBestWeapon + srFiveGear;
        int srAll3WeaponsAndGear = SumBestWeaponsAllTypes(allItems, "Stormridge") + srFiveGear;
        int all21Equippables = allItems.Where(i => i != null && i.IsEquippable).Sum(i => i.buyPrice);

        int totalQuestGold = 0;
        foreach (var q in LoadAllQuests())
        {
            ExtractQuestRewards(q, out int gAmt, out _, out _);
            totalQuestGold += gAmt;
        }

        bool globalCap = gcm == null || gcm.useGlobalMerchantGoldCap;
        int globalGoldCap = gcm != null ? gcm.globalMerchantDailyGoldCap : 20;
        int minLim = gcm != null ? gcm.merchantMinDailyLimit : 3;
        int maxLim = gcm != null ? gcm.merchantMaxDailyLimit : 5;
        int matRateSum = allItems
            .Where(i => i != null && !i.isGold && !i.isQuestItem && i.category == ItemCategory.Material && i.EffectiveSellPrice > 0)
            .Sum(i => i.EffectiveSellPrice);
        bool useGlobalCap = gcm == null || gcm.useGlobalMerchantGoldCap;
        int dailyMerchantMin = useGlobalCap ? (gcm != null ? gcm.globalMerchantDailyGoldCap : 20) : (merchantCount * minLim * matRateSum);
        int dailyMerchantMax = useGlobalCap ? dailyMerchantMin : (merchantCount * maxLim * matRateSum);

        Sprite goldSpr = FindGoldSprite();
        var secEconomy = new TableSection
        {
            sectionTitle = "GOLD SINKS VS GOLD SOURCES (LIVE BALANCE DIAGNOSTIC)",
            headers = new[] { "ECONOMY METRIC", "GOLD AMOUNT", "CATEGORY", "BALANCE INTERPRETATION" },
            colWidths = new[] { 420f, 200f, 210f, 830f },
            hasIconColumn = true,
            rowHeight = 52f
        };

        secEconomy.rows.Add(new TableRow
        {
            icon = goldSpr,
            cells = new[] { "Total Quest Gold (All 23 QuestSOs)", totalQuestGold + " G", "One-Time Income", "Includes both parent & sub-chapter Gold payouts" },
            cellColors = new[] { TextLight, GoldAccent, GreenAccent, TextMuted }
        });
        secEconomy.rows.Add(new TableRow
        {
            icon = goldSpr,
            cells = new[] { "Daily Merchant Buyback Cap (" + merchantCount + " Merchants)", useGlobalCap ? (dailyMerchantMin + " G / day (Global)") : (dailyMerchantMin + " - " + dailyMerchantMax + " G / day"), "Recurring Income", useGlobalCap ? "Shared across Tolan & Corin for Materials (Weapons/Gear NO CAP)" : (minLim + "-" + maxLim + "/item/day across Materials") },
            cellColors = new[] { TextLight, GreenAccent, GreenAccent, TextMuted }
        });
        secEconomy.rows.Add(new TableRow
        {
            icon = goldSpr,
            cells = new[] { "Hearthvale Full Build (1 Weapon + 5 Gear)", hvFullSet + " G", "Mid-Game Sink", "1x Hearthvale Weapon (" + hvBestWeapon + "G) + 5x Hearthvale Gear (" + hvFiveGear + "G)" },
            cellColors = new[] { TextLight, OrangeAccent, CyanAccent, TextMuted }
        });
        secEconomy.rows.Add(new TableRow
        {
            icon = goldSpr,
            cells = new[] { "Stormridge Full Build (1 Weapon + 5 Gear)", srFullSet + " G", "End-Game Sink", "1x Stormridge Weapon (" + srBestWeapon + "G) + 5x Stormridge Gear (" + srFiveGear + "G)" },
            cellColors = new[] { TextLight, OrangeAccent, CyanAccent, TextMuted }
        });
        secEconomy.rows.Add(new TableRow
        {
            icon = goldSpr,
            cells = new[] { "Stormridge Tri-Weapon Build (3 Weapons + 5 Gear)", srAll3WeaponsAndGear + " G", "Completion Sink", "Sabre + Warbow + Trident + all 5 Stormridge Gear pieces" },
            cellColors = new[] { TextLight, RedAccent, CyanAccent, TextMuted }
        });
        secEconomy.rows.Add(new TableRow
        {
            icon = goldSpr,
            isSummaryRow = true,
            cells = new[]
            {
                "Quest Gold / Stormridge Full Set Ratio",
                srFullSet > 0 ? Mathf.RoundToInt((totalQuestGold / (float)srFullSet) * 100f) + "%" : "-",
                "Diagnostic",
                totalQuestGold >= srFullSet
                    ? "ALERT: Quests alone fund >=100% of Stormridge Full Set (consider tuning Quest Gold down)"
                    : "Healthy: Players supplement Quest Gold with Boss/Elite kills & daily Merchant sales"
            },
            cellColors = new[] { GoldAccent, totalQuestGold >= srFullSet ? RedAccent : GreenAccent, GoldAccent, totalQuestGold >= srFullSet ? RedAccent : GreenAccent }
        });

        md.AppendLine("## 05. Shops & Economy Balance");
        md.AppendLine($"- Total Quest Gold: **{totalQuestGold} G**");
        md.AppendLine($"- Daily Merchant Cap ({merchantCount} merchants): **{dailyMerchantMin}-{dailyMerchantMax} G/day**");
        md.AppendLine($"- Hearthvale Full Build (1W+5G): **{hvFullSet} G** | Stormridge Full Build (1W+5G): **{srFullSet} G** | Stormridge Tri-Weapon (3W+5G): **{srAll3WeaponsAndGear} G** | All 21 Equippables: **{all21Equippables} G**");
        md.AppendLine();

        string[] kpis =
        {
            "HEARTHVALE STOCK: " + hvMap.Count,
            "STORMRIDGE STOCK: " + srMap.Count,
            "QUEST GOLD: " + totalQuestGold + " G",
            "STORMRIDGE 1W+5G: " + srFullSet + " G",
            useGlobalCap ? ("GLOBAL MERCHANTS: " + dailyMerchantMin + " G/D") : ("DAILY MERCHANTS: " + dailyMerchantMin + "-" + dailyMerchantMax + " G")
        };

        RenderMultiSectionSheet(
            Path.Combine(OutputFolder, "05_Shops_And_Economy_Balance.png"),
            gameTitle + "  -  REGIONAL SHOPS & GOLD ECONOMY",
            "Live Buy-Only Shop catalogs compared against Quest Gold income, Merchant caps & full loadout costs",
            kpis, new List<TableSection> { secEconomy, secStocks }, titleFont, bodyFont);
        return true;
    }

    // =========================================================================
    // SHEET 06: ENEMIES, PACKS & WORLD-BRACKET SCALING
    // =========================================================================
    private static bool ExportSheet06_EnemiesAndScaling(
        string gameTitle, List<IslandSpatialInfo> islands,
        TMP_FontAsset titleFont, TMP_FontAsset bodyFont, StringBuilder md)
    {
        EnemyTierController[] enemies = UnityEngine.Object.FindObjectsByType<EnemyTierController>(FindObjectsInactive.Include);
        EnemyTierController normalRef = enemies.FirstOrDefault(e => e != null && e.tier == EnemyTier.Normal);
        EnemyTierController eliteRef  = enemies.FirstOrDefault(e => e != null && e.tier == EnemyTier.Elite);
        EnemyTierController bossRef   = enemies.FirstOrDefault(e => e != null && e.tier == EnemyTier.Boss);

        Sprite normalSpr = FindEnemySprite(EnemyTier.Normal);
        Sprite eliteSpr  = FindEnemySprite(EnemyTier.Elite);
        Sprite bossSpr   = FindEnemySprite(EnemyTier.Boss);

        int baseHp = normalRef != null ? normalRef.baseLv1Health : 24;
        int hpPerLv = normalRef != null ? normalRef.healthPerPlayerLevel : 5;
        int baseDmg = normalRef != null ? normalRef.baseLv1Damage : 3;
        float dmgPerLv = normalRef != null ? normalRef.damagePerPlayerLevel : 0.6f;
        int baseExp = normalRef != null ? normalRef.baseLv1Exp : 3;
        float expPerLv = normalRef != null ? normalRef.expPerPlayerLevel : 0.5f;

        float eliteSpdPct = eliteRef != null ? eliteRef.elitePlayerSpeedRatio * 100f : 75f;
        float bossSpdPct  = bossRef != null ? bossRef.bossPlayerSpeedRatio * 100f : 30f;

        var secScale = new TableSection
        {
            sectionTitle = "LIVE ENEMY SCALING CURVES (NORMAL LINEAR + ELITE/BOSS WORLD BRACKETS)",
            headers = new[] { "ENEMY TIER", "SCALING BRACKET", "MAX HP", "DAMAGE", "EXP", "BONUS GOLD", "SPEED, LOOT & IMMUNITIES" },
            colWidths = new[] { 230f, 220f, 130f, 130f, 120f, 140f, 690f },
            hasIconColumn = true,
            rowHeight = 52f
        };

        int[] normalSampleLevels = { 1, 5, 10, 20, 30, 40, 60 };
        foreach (int lv in normalSampleLevels)
        {
            float nMult = lv <= 10 ? 1.00f : (lv <= 20 ? 1.15f : (lv <= 40 ? 1.30f : 1.65f));
            int hp = Mathf.FloorToInt((baseHp + (lv - 1) * hpPerLv) * nMult + 0.5f);
            int dmg = baseDmg + Mathf.FloorToInt((lv - 1) * dmgPerLv);
            int exp = baseExp + Mathf.FloorToInt((lv - 1) * expPerLv);
            secScale.rows.Add(new TableRow
            {
                icon = normalSpr,
                cells = new[] { "Torch Goblin", "Lv. " + lv + " (x" + nMult.ToString("0.00") + ")", hp + " HP", dmg + " DMG", exp + " EXP", "0 G", "Base 3.0 spd | 5% Regen (" + (hp * 0.05f).ToString("0.0") + "/s) | All CC" },
                cellColors = new[] { TextLight, TextMuted, GreenAccent, RedAccent, CyanAccent, TextMuted, TextMuted }
            });
        }

        int[] brackets = { 1, 2, 3 };
        foreach (int b in brackets)
        {
            int pMin = (b - 1) * 10 + 1;
            int pMax = b * 10;
            int eLv = b * 20;
            int rawHp = Mathf.Max(20, Mathf.RoundToInt(16f + eLv * 3.0f + eLv * eLv * 0.015f));
            int rawDmg = Mathf.Max(4, Mathf.RoundToInt(eLv * 0.30f));
            float hM = b == 1 ? 1.5f : (b == 2 ? 2.0f : 2.4f);
            float dM = b == 1 ? 1.5f : (b == 2 ? 2.0f : 2.2f);
            int hp = Mathf.FloorToInt(rawHp * hM + 0.5f);
            int dmg = Mathf.FloorToInt(rawDmg * dM + 0.5f);
            int exp = b == 1 ? 28 : (b == 2 ? 55 : 95);
            int gold = 3 + b * 2;
            secScale.rows.Add(new TableRow
            {
                icon = eliteSpr,
                cells = new[] { "Elite Goblin", "Lv. " + eLv + " (P" + pMin + "-" + pMax + ")", hp + " HP", dmg + " DMG", exp + " EXP", gold + " G", eliteSpdPct.ToString("0") + "% Spd | 3% Regen (" + (hp * 0.03f).ToString("0.0") + "/s) | KB Immune" },
                cellColors = new[] { OrangeAccent, OrangeAccent, GreenAccent, RedAccent, CyanAccent, GoldAccent, TextLight }
            });
        }

        foreach (int b in brackets)
        {
            int pMin = (b - 1) * 10 + 1;
            int pMax = b * 10;
            int bLv = b * 20;
            int rawHp = Mathf.Max(40, Mathf.RoundToInt(35f + bLv * 6.0f + bLv * bLv * 0.030f));
            int rawDmg = Mathf.Max(6, Mathf.RoundToInt(bLv * 0.45f));
            float hM = b == 1 ? 2.0f : (b == 2 ? 2.0f : 2.4f);
            float dM = b == 1 ? 2.0f : (b == 2 ? 2.0f : 2.2f);
            int hp = Mathf.FloorToInt(rawHp * hM + 0.5f);
            int dmg = Mathf.FloorToInt(rawDmg * dM + 0.5f);
            int exp = b == 1 ? 80 : (b == 2 ? 160 : 280);
            int gold = 10 + b * 5;
            secScale.rows.Add(new TableRow
            {
                icon = bossSpr,
                cells = new[] { "Goblin Warlord", "Lv. " + bLv + " (P" + pMin + "-" + pMax + ")", hp + " HP", dmg + " DMG", exp + " EXP", gold + " G", bossSpdPct.ToString("0") + "% Spd | 3% Regen (" + (hp * 0.03f).ToString("0.0") + "/s) | CC Immune" },
                cellColors = new[] { RedAccent, RedAccent, GreenAccent, RedAccent, CyanAccent, GoldAccent, TextLight }
            });
        }

        var secDist = new TableSection
        {
            sectionTitle = "LIVE SCENE ENEMY DISTRIBUTION PER ISLAND",
            headers = new[] { "ISLAND", "NORMAL GOBLINS", "SOLO ELITES", "SOLO BOSS", "TACTICAL NOTES" },
            colWidths = new[] { 340f, 220f, 200f, 200f, 700f },
            hasIconColumn = true,
            rowHeight = 50f
        };

        int totN = enemies.Count(e => e != null && e.tier == EnemyTier.Normal);
        int totE = enemies.Count(e => e != null && e.tier == EnemyTier.Elite);
        int totB = enemies.Count(e => e != null && e.tier == EnemyTier.Boss);

        md.AppendLine("## 06. Enemies & Scaling");
        md.AppendLine($"Total Scene Enemies: {totN} Normal, {totE} Elite, {totB} Boss.");
        foreach (var isl in islands)
        {
            int n = enemies.Count(e => e != null && e.tier == EnemyTier.Normal && FindNearestIslandName(e.transform.position, islands) == isl.displayName);
            int el = enemies.Count(e => e != null && e.tier == EnemyTier.Elite && FindNearestIslandName(e.transform.position, islands) == isl.displayName);
            int bo = enemies.Count(e => e != null && e.tier == EnemyTier.Boss && FindNearestIslandName(e.transform.position, islands) == isl.displayName);
            string note = bo > 0 ? "Solo Boss Arena (16u respawn clearance, 0 NPCs)"
                        : (el > 0 ? "Houses Solo World-Bracket Elite"
                        : (n > 0 ? "Standard farming packs" : "Safe / Exploration Island"));

            secDist.rows.Add(new TableRow
            {
                icon = bo > 0 ? bossSpr : (el > 0 ? eliteSpr : normalSpr),
                cells = new[] { isl.displayName, n.ToString(), el.ToString(), bo.ToString(), note },
                cellColors = new[] { TextLight, TextLight, el > 0 ? OrangeAccent : TextMuted, bo > 0 ? RedAccent : TextMuted, TextMuted }
            });
            md.AppendLine($"- **{isl.displayName}:** {n} Normal, {el} Elite, {bo} Boss ({note})");
        }
        md.AppendLine();

        string[] kpis =
        {
            "NORMAL: " + totN,
            "SOLO ELITES: " + totE,
            "SOLO BOSS: " + totB,
            "REGEN: 5% NORM / 3% E&B @ 4.5s",
            "OUT-OF-RANGE RESET: 5.0s"
        };

        RenderMultiSectionSheet(
            Path.Combine(OutputFolder, "06_Enemies_Packs_And_Scaling.png"),
            gameTitle + "  -  ENEMIES, PACKS & WORLD BRACKETS",
            "Live EnemyTierController scaling formulas, anti-kite regen & per-island enemy distribution",
            kpis, new List<TableSection> { secScale, secDist }, titleFont, bodyFont);
        return true;
    }

    // =========================================================================
    // SHEET 07: PLAYER PROGRESSION (LV.1 -> LV.30 -> MAXED BUILD) & EXP CURVE
    // =========================================================================
    private static bool ExportSheet07_PlayerAndLeveling(
        string gameTitle, TMP_FontAsset titleFont, TMP_FontAsset bodyFont, StringBuilder md)
    {
        StatsManager sm = UnityEngine.Object.FindAnyObjectByType<StatsManager>(FindObjectsInactive.Include);
        ExpManager em = UnityEngine.Object.FindAnyObjectByType<ExpManager>(FindObjectsInactive.Include);
        PlayerMagicController pmc = UnityEngine.Object.FindAnyObjectByType<PlayerMagicController>(FindObjectsInactive.Include);
        SkillSlot[] skillSlots = UnityEngine.Object.FindObjectsByType<SkillSlot>(FindObjectsInactive.Include);
        Sprite playerSpr = FindPlayerSprite();

        int bHp = sm != null ? sm.baseMaxHealth : 20;
        int bDmg = sm != null ? sm.baseDamage : 4;
        int bDef = sm != null ? sm.baseDefence : 0;
        float bSpd = sm != null ? sm.baseSpeed : 5f;
        float bCritC = sm != null ? sm.baseCritChance : 5f;
        float bCritD = sm != null ? sm.baseCritDamage : 150f;
        float bRegen = sm != null ? sm.baseHpRegen : 0.2f;
        float bStun = sm != null ? sm.baseStunTime : 0.25f;

        int hpGrow = em != null ? em.healthGrowthPerLevel : 5;
        float dmgGrow = em != null ? em.damageGrowthPerLevel : 0.6f;

        int skillMaxHp = 0;
        float skillRegen = 0f;
        float skillCritC = 0f;
        float skillCritD = 0f;
        foreach (SkillSlot slot in skillSlots)
        {
            if (slot == null || slot.skillSO == null) continue;
            int st = Mathf.Clamp(slot.stage, 1, 3);
            int maxLv = Mathf.Max(1, slot.skillSO.maxLevel);
            if (slot.skillSO.category == SkillCategory.MaxHealth)
            {
                skillMaxHp += maxLv * (st == 1 ? 6 : (st == 2 ? 11 : 15));
                skillRegen += maxLv * (st == 1 ? 0.12f : (st == 2 ? 0.18f : 0.24f));
            }
            else if (slot.skillSO.category == SkillCategory.BrokenHeart)
            {
                skillCritC += maxLv * (st == 1 ? 2.0f : (st == 2 ? 4.0f : 6.0f));
                skillCritD += maxLv * (st == 1 ? 5f : (st == 2 ? 10f : 15f));
            }
        }

        List<ItemSO> items = LoadAllItems();
        ItemSO bestCrest   = PickBestGear(items, EquipmentSlotType.Crest);
        ItemSO bestBracers = PickBestGear(items, EquipmentSlotType.Bracers);
        ItemSO bestBoots   = PickBestGear(items, EquipmentSlotType.Boots);
        ItemSO bestArmour  = PickBestGear(items, EquipmentSlotType.Armour);
        ItemSO bestCrown   = PickBestGear(items, EquipmentSlotType.Crown);
        ItemSO bestWeapon  = items.Where(i => i != null && i.IsWeapon).OrderByDescending(i => i.damage).FirstOrDefault();

        ItemSO[] bisLoadout = { bestWeapon, bestCrest, bestBracers, bestBoots, bestArmour, bestCrown };
        int eqHp = bisLoadout.Where(x => x != null).Sum(x => x.maxHealth);
        int eqDmg = bisLoadout.Where(x => x != null).Sum(x => x.damage);
        int eqDef = bisLoadout.Where(x => x != null).Sum(x => x.defence);
        float eqSpdPct = bisLoadout.Where(x => x != null).Sum(x => x.speedBoostPercent);
        float eqCritC = bisLoadout.Where(x => x != null).Sum(x => x.critChance);
        float eqCritD = bisLoadout.Where(x => x != null).Sum(x => x.critDamage);
        float eqRegen = bisLoadout.Where(x => x != null).Sum(x => x.hpRegen);
        float eqStun = bisLoadout.Where(x => x != null).Sum(x => x.stunTime);

        int lv10Hp = bHp + 9 * hpGrow;
        int lv20Hp = bHp + 19 * hpGrow;
        int lv30Hp = bHp + 29 * hpGrow;
        int maxHpTotal = lv30Hp + skillMaxHp + eqHp + 10;

        int lv10Dmg = bDmg + Mathf.FloorToInt(9 * dmgGrow + 0.0001f);
        int lv20Dmg = bDmg + Mathf.FloorToInt(19 * dmgGrow + 0.0001f);
        int lv30Dmg = bDmg + Mathf.FloorToInt(29 * dmgGrow + 0.0001f);
        int maxPrePctDmg = lv30Dmg + eqDmg;
        int maxDmgTotal = maxPrePctDmg + Mathf.RoundToInt(maxPrePctDmg * 0.20f);

        int lv10Def = bDef + Mathf.FloorToInt(9 * 0.25f + 0.0001f);
        int lv20Def = bDef + Mathf.FloorToInt(19 * 0.25f + 0.0001f);
        int lv30Def = bDef + Mathf.FloorToInt(29 * 0.25f + 0.0001f);
        int maxDefTotal = lv30Def + eqDef + 1;
        float maxSpdTotal = Mathf.Min(15f, bSpd * (1f + (eqSpdPct + 20f) / 100f));
        float maxCritCTotal = Mathf.Min(100f, bCritC + skillCritC + eqCritC + 8f);
        float maxCritDTotal = bCritD + skillCritD + eqCritD + 10f;
        float maxRegenTotal = (bRegen + skillRegen + eqRegen) * 1.30f;
        float maxStunTotal = bStun + eqStun;

        var secStats = new TableSection
        {
            sectionTitle = "PLAYER STAT SCALING: LV. 1 BASE -> LV. 30 BASE -> MAXED ENDGAME BUILD",
            headers = new[] { "PLAYER STAT", "LV. 1 BASE", "LV. 10 BASE", "LV. 20 BASE", "LV. 30 BASE", "MAX BUILD (LV.30 + SKILLS + BIS GEAR + BUFFS)" },
            colWidths = new[] { 230f, 150f, 155f, 155f, 160f, 810f },
            hasIconColumn = true,
            rowHeight = 52f
        };

        secStats.rows.Add(new TableRow
        {
            icon = playerSpr,
            cells = new[] { "Max Health", bHp.ToString(), lv10Hp.ToString(), lv20Hp.ToString(), lv30Hp.ToString(), maxHpTotal + " HP  (+" + skillMaxHp + " Skills, +" + eqHp + " Gear, +10 Fortitude)" },
            cellColors = new[] { TextLight, TextMuted, TextMuted, TextMuted, CyanAccent, GreenAccent }
        });
        secStats.rows.Add(new TableRow
        {
            icon = playerSpr,
            cells = new[] { "Attack Damage", bDmg.ToString(), lv10Dmg.ToString(), lv20Dmg.ToString(), lv30Dmg.ToString(), maxDmgTotal + " DMG  (+" + eqDmg + " Gear/Wpn, +20% Ember Stew)" },
            cellColors = new[] { TextLight, TextMuted, TextMuted, TextMuted, CyanAccent, GoldAccent }
        });
        secStats.rows.Add(new TableRow
        {
            icon = playerSpr,
            cells = new[] { "Defence", bDef.ToString(), lv10Def.ToString(), lv20Def.ToString(), lv30Def.ToString(), maxDefTotal + " DEF (+0.25/lv + Gear | Hybrid: 59 DMG -> 40-44)" },
            cellColors = new[] { TextLight, TextMuted, TextMuted, TextMuted, TextMuted, CyanAccent }
        });
        secStats.rows.Add(new TableRow
        {
            icon = playerSpr,
            cells = new[] { "Move Speed", bSpd.ToString("0.0"), bSpd.ToString("0.0"), bSpd.ToString("0.0"), bSpd.ToString("0.0"), maxSpdTotal.ToString("0.00") + "  (+" + eqSpdPct.ToString("0.#") + "% Gear, +20% Gale Draft)" },
            cellColors = new[] { TextLight, TextMuted, TextMuted, TextMuted, TextMuted, CyanAccent }
        });
        secStats.rows.Add(new TableRow
        {
            icon = playerSpr,
            cells = new[] { "Crit Chance", bCritC.ToString("0.#") + "%", bCritC.ToString("0.#") + "%", bCritC.ToString("0.#") + "%", bCritC.ToString("0.#") + "%", maxCritCTotal.ToString("0.#") + "%  (+" + skillCritC.ToString("0.#") + "% Skills, +" + eqCritC.ToString("0.#") + "% Gear, +12% Hawkeye)" },
            cellColors = new[] { TextLight, TextMuted, TextMuted, TextMuted, TextMuted, OrangeAccent }
        });
        secStats.rows.Add(new TableRow
        {
            icon = playerSpr,
            cells = new[] { "Crit Damage", bCritD.ToString("0.#") + "%", bCritD.ToString("0.#") + "%", bCritD.ToString("0.#") + "%", bCritD.ToString("0.#") + "%", maxCritDTotal.ToString("0.#") + "%  (+" + skillCritD.ToString("0.#") + "% Skills, +" + eqCritD.ToString("0.#") + "% Gear, +20% Hawkeye)" },
            cellColors = new[] { TextLight, TextMuted, TextMuted, TextMuted, TextMuted, OrangeAccent }
        });
        secStats.rows.Add(new TableRow
        {
            icon = playerSpr,
            cells = new[] { "Health Regen/s", bRegen.ToString("0.00") + "/s", bRegen.ToString("0.00") + "/s", bRegen.ToString("0.00") + "/s", bRegen.ToString("0.00") + "/s", maxRegenTotal.ToString("0.00") + "/s  (+" + skillRegen.ToString("0.00") + " Skills, +" + eqRegen.ToString("0.00") + " Gear, x1.30 Vitality)" },
            cellColors = new[] { TextLight, TextMuted, TextMuted, TextMuted, TextMuted, GreenAccent }
        });
        secStats.rows.Add(new TableRow
        {
            icon = playerSpr,
            cells = new[] { "Stun Time", bStun.ToString("0.00") + "s", bStun.ToString("0.00") + "s", bStun.ToString("0.00") + "s", bStun.ToString("0.00") + "s", maxStunTotal.ToString("0.00") + "s  (+" + eqStun.ToString("0.00") + "s from Trident Pike + Vanguard Vambraces)" },
            cellColors = new[] { TextLight, TextMuted, TextMuted, TextMuted, TextMuted, PurpleAccent }
        });

        float maxE = pmc != null ? pmc.maxEnergy : 100f;
        float passE = pmc != null ? pmc.passiveEnergyPerSecond : 2f;
        float meleeE = pmc != null ? pmc.meleeHitEnergyGain : 14f;
        float bowE = pmc != null ? pmc.bowHitEnergyGain : 10f;
        secStats.rows.Add(new TableRow
        {
            icon = playerSpr,
            cells = new[] { "Combat Energy", maxE.ToString("0") + " Max", passE.ToString("0.0") + "/s Pass", "+" + meleeE.ToString("0") + " Melee", "+" + bowE.ToString("0") + " Bow", "Fire 35E | Ice 40E | Thunder 45E | Kill +12/+20/+35E | 1.25s GCD" },
            cellColors = new[] { CyanAccent, CyanAccent, TextMuted, GreenAccent, GreenAccent, TextLight }
        });

        var secExp = new TableSection
        {
            sectionTitle = "MILESTONE EXP CURVE (EXPMANAGER LIVE FORMULA)",
            headers = new[] { "TARGET MILESTONE", "MULT BAND", "EXP FOR NEXT LV", "CUMULATIVE EXP", "UNLOCKED CONTENT & PROGRESSION NOTES" },
            colWidths = new[] { 250f, 180f, 220f, 230f, 780f },
            hasIconColumn = true,
            rowHeight = 48f
        };

        int[] sampleLevels = { 1, 2, 4, 5, 6, 8, 10, 11, 15, 20, 21, 30 };
        int cumExp = 0;
        var cumByLevel = new Dictionary<int, int>();
        cumByLevel[1] = 0;
        for (int l = 1; l <= 30; l++)
        {
            int req = ComputeExpSafe(em, l);
            cumExp += req;
            cumByLevel[l + 1] = cumExp;
        }

        foreach (int lv in sampleLevels)
        {
            int req = ComputeExpSafe(em, lv);
            string band = lv >= 21 ? "3.2x End-Game"
                        : (lv >= 11 ? "2.6x Late-Game"
                        : (lv >= 6 ? "2.0x Mid-Game" : "1.0x Starter"));
            Color bandCol = lv >= 21 ? RedAccent : (lv >= 11 ? OrangeAccent : (lv >= 6 ? GoldAccent : GreenAccent));
            string note = lv == 1 ? "Starter quests (Elder Maren, Bram, Garrick, Shin)"
                        : lv == 2 ? "Unlocks Chronicles of the Seven Isles, Bob Brothers, Solomon, Rowan"
                        : lv == 4 ? "Unlocks Mira Escort & Ram (Stormridge Clearing)"
                        : lv == 6 ? "2.0x EXP jump! Unlocks Jake (Breaker of the Tidewatch)"
                        : lv == 8 ? "Unlocks Crown of the Redfang (Lv.8 Boss Arc)"
                        : lv == 10 ? "Top of Lv.1-10 World Bracket (Elites/Boss Lv.20)"
                        : lv == 11 ? "2.6x EXP jump! Enters Lv.11-20 Bracket (Elites/Boss Lv.40)"
                        : lv == 21 ? "3.2x EXP jump! Enters Lv.21-30 Bracket (Elites/Boss Lv.60)"
                        : "Milestone checkpoint";

            secExp.rows.Add(new TableRow
            {
                icon = playerSpr,
                cells = new[] { "Lv. " + lv + " -> Lv. " + (lv + 1), band, req + " EXP", cumByLevel[lv] + " EXP total", note },
                cellColors = new[] { TextLight, bandCol, CyanAccent, TextMuted, TextMuted }
            });
        }

        md.AppendLine("## 07. Player Stats (Lv.1 -> Max Build) & EXP Curve");
        md.AppendLine($"- Lv.1 Base: {bHp} HP, {bDmg} DMG, {bDef} DEF, {bSpd:0.0} SPD, {bCritC:0.#}% Crit, {bCritD:0.#}% CritDMG, {bRegen:0.00}/s Regen");
        md.AppendLine($"- Max Build (Lv.30 + Max Skills + BiS Stormridge + 5m Buffs): **{maxHpTotal} HP, {maxDmgTotal} DMG, {maxDefTotal} DEF, {maxSpdTotal:0.00} SPD, {maxCritCTotal:0.#}% Crit, {maxCritDTotal:0.#}% CritDMG, {maxRegenTotal:0.00}/s Regen**");
        md.AppendLine($"- Cumulative EXP to Lv.8 (Boss Arc): **{cumByLevel[8]} EXP** | to Lv.11 (Bracket 2): **{cumByLevel[11]} EXP** | to Lv.21 (Bracket 3): **{cumByLevel[21]} EXP**");
        md.AppendLine();

        string[] kpis =
        {
            "LV.1: " + bHp + " HP / " + bDmg + " DMG",
            "GROWTH: +" + hpGrow + " HP, +" + dmgGrow.ToString("0.#") + " DMG/LV",
            "MAX BUILD: " + maxHpTotal + " HP / " + maxDmgTotal + " DMG",
            "LV.8 CUM. EXP: " + cumByLevel[8],
            "LV.11 CUM. EXP: " + cumByLevel[11]
        };

        RenderMultiSectionSheet(
            Path.Combine(OutputFolder, "07_Player_Progression_Lv1_To_Max.png"),
            gameTitle + "  -  PLAYER PROGRESSION (LV.1 -> MAX BUILD)",
            "Base level growth, full endgame build ceiling (Skills + Stormridge Gear + Buffs), Combat Energy & EXP milestones",
            kpis, new List<TableSection> { secStats, secExp }, titleFont, bodyFont);
        return true;
    }

    // =========================================================================
    // SHEET 08: SKILL TREE & MAGIC (RANK 1 -> MAX RANK)
    // =========================================================================
    private static bool ExportSheet08_SkillTreeLv1ToMax(
        string gameTitle, TMP_FontAsset titleFont, TMP_FontAsset bodyFont, StringBuilder md)
    {
        SkillSlot[] sceneSlots = UnityEngine.Object.FindObjectsByType<SkillSlot>(FindObjectsInactive.Include);
        int totalSpToMax = sceneSlots.Where(s => s != null && s.skillSO != null).Sum(s => Mathf.Max(1, s.skillSO.maxLevel) * s.GetUpgradeCost());

        Sprite fireIcon = FindSkillIcon(sceneSlots, SkillCategory.FireMagic);
        Sprite iceIcon  = FindSkillIcon(sceneSlots, SkillCategory.IceMagic);
        Sprite thdIcon  = FindSkillIcon(sceneSlots, SkillCategory.ThunderMagic);
        Sprite psnIcon  = FindSkillIcon(sceneSlots, SkillCategory.Poison);

        var secSpells = new TableSection
        {
            sectionTitle = "ELEMENTAL MAGIC & POISON PASSIVE - RANK 1 VS MID TIER VS MAX RANK",
            headers = new[] { "ABILITY", "COST / MAX RANK", "RANK 1 (UNLOCK)", "MID TIER (STAGE 1-2 MAX)", "MAX RANK (ENDGAME)" },
            colWidths = new[] { 240f, 190f, 390f, 410f, 430f },
            hasIconColumn = true,
            rowHeight = 58f
        };

        SkillManager.GetFireStats(1, out int f1D, out float f1Cd, out float f1A);
        SkillManager.GetFireStats(5, out int f5D, out float f5Cd, out float f5A);
        SkillManager.GetFireStats(10, out int f10D, out float f10Cd, out float f10A);
        SkillManager.GetFireStats(15, out int f15D, out float f15Cd, out float f15A);
        secSpells.rows.Add(new TableRow
        {
            icon = fireIcon,
            cells = new[]
            {
                "Fireball [Q]", "35E | Max R15",
                f1D + " DMG | " + f1A.ToString("0.0") + "u AOE | " + f1Cd.ToString("0.#") + "s CD",
                "R5: " + f5D + " DMG (" + f5Cd.ToString("0.#") + "s)  /  R10: " + f10D + " DMG (" + f10Cd.ToString("0.#") + "s)",
                f15D + " DMG | " + f15A.ToString("0.0") + "u AOE | " + f15Cd.ToString("0.#") + "s CD"
            },
            cellColors = new[] { OrangeAccent, CyanAccent, TextLight, TextMuted, GoldAccent }
        });

        SkillManager.GetIceStats(1, out int i1D, out float i1F, out int i1C, out float i1Cd, out float i1A);
        SkillManager.GetIceStats(5, out int i5D, out float i5F, out int i5C, out float i5Cd, out float i5A);
        SkillManager.GetIceStats(10, out int i10D, out float i10F, out int i10C, out float i10Cd, out float i10A);
        SkillManager.GetIceStats(15, out int i15D, out float i15F, out int i15C, out float i15Cd, out float i15A);
        secSpells.rows.Add(new TableRow
        {
            icon = iceIcon,
            cells = new[]
            {
                "Ice Shard [E]", "40E | Max R15",
                i1D + "+" + i1C + "x3 DMG | " + i1F.ToString("0.00") + "s Frz | " + i1Cd.ToString("0.#") + "s",
                "R5: " + i5D + "+" + i5C + "x3 (" + i5F.ToString("0.0") + "s) / R10: " + i10D + "+" + i10C + "x3 (" + i10F.ToString("0.0") + "s)",
                i15D + "+" + i15C + "x3 DMG | " + i15F.ToString("0.00") + "s Frz | " + i15A.ToString("0.0") + "u | " + i15Cd.ToString("0.#") + "s"
            },
            cellColors = new[] { CyanAccent, CyanAccent, TextLight, TextMuted, GoldAccent }
        });

        SkillManager.GetThunderStats(1, out int t1D, out float t1S, out float t1Cd, out float t1A);
        SkillManager.GetThunderStats(5, out int t5D, out float t5S, out float t5Cd, out float t5A);
        SkillManager.GetThunderStats(10, out int t10D, out float t10S, out float t10Cd, out float t10A);
        SkillManager.GetThunderStats(15, out int t15D, out float t15S, out float t15Cd, out float t15A);
        secSpells.rows.Add(new TableRow
        {
            icon = thdIcon,
            cells = new[]
            {
                "Thunder Drop [R]", "45E | Max R15",
                t1D + " DMG | " + t1S.ToString("0.00") + "s Stun | " + t1Cd.ToString("0.#") + "s",
                "R5: " + t5D + " DMG (" + t5S.ToString("0.0") + "s) / R10: " + t10D + " DMG (" + t10S.ToString("0.0") + "s)",
                t15D + " DMG | " + t15S.ToString("0.00") + "s Stun | " + t15A.ToString("0.0") + "u | " + t15Cd.ToString("0.#") + "s"
            },
            cellColors = new[] { GoldAccent, CyanAccent, TextLight, TextMuted, GoldAccent }
        });

        SkillManager.GetPoisonStats(1, out int p1D, out float p1Dur, out float p1L, out float p1Icd);
        SkillManager.GetPoisonStats(4, out int p4D, out float p4Dur, out float p4L, out float p4Icd);
        SkillManager.GetPoisonStats(6, out int p6D, out float p6Dur, out float p6L, out float p6Icd);
        secSpells.rows.Add(new TableRow
        {
            icon = psnIcon,
            cells = new[]
            {
                "Poison (Passive)", "0E | Max R6",
                p1D + " DPS x " + p1Dur.ToString("0") + "s | " + Mathf.RoundToInt(p1L * 100f) + "% LS | " + p1Icd.ToString("0") + "s ICD",
                "R4: " + p4D + " DPS x " + p4Dur.ToString("0") + "s | " + Mathf.RoundToInt(p4L * 100f) + "% LS | " + p4Icd.ToString("0") + "s ICD",
                p6D + " DPS x " + p6Dur.ToString("0") + "s | " + Mathf.RoundToInt(p6L * 100f) + "% LS | " + p6Icd.ToString("0") + "s ICD"
            },
            cellColors = new[] { PurpleAccent, CyanAccent, TextLight, TextMuted, GoldAccent }
        });

        var secNodes = new TableSection
        {
            sectionTitle = "ALL SCENE SKILL TREE NODES (" + sceneSlots.Length + " SLOTS | " + totalSpToMax + " TOTAL SP TO MAX)",
            headers = new[] { "SKILL NODE", "CATEGORY", "STAGE", "MAX LV", "PER-RANK EFFECT", "MAX-NODE CUMULATIVE", "PREREQUISITE(S)" },
            colWidths = new[] { 260f, 175f, 90f, 95f, 340f, 370f, 330f },
            hasIconColumn = true,
            rowHeight = 50f
        };

        var orderedSlots = sceneSlots.Where(s => s != null && s.skillSO != null)
            .OrderBy(s => (int)s.skillSO.category)
            .ThenBy(s => s.stage)
            .ThenBy(s => s.gameObject.name)
            .ToList();

        md.AppendLine("## 08. Skill Tree (Lv.1 -> Max Rank)");
        md.AppendLine($"Total Nodes: {orderedSlots.Count} | Total SP to Max Tree: **{totalSpToMax} SP**");

        foreach (SkillSlot slot in orderedSlots)
        {
            int st = Mathf.Clamp(slot.stage, 1, 3);
            int maxLv = Mathf.Max(1, slot.skillSO.maxLevel);
            DescribeSkillNode(slot.skillSO.category, st, maxLv, out string perRank, out string cumulative);

            var prereqNames = new List<string>();
            if (slot.prerequisiteSkillsSlots != null)
            {
                foreach (var pre in slot.prerequisiteSkillsSlots)
                {
                    if (pre != null && pre.skillSO != null)
                        prereqNames.Add(pre.skillSO.skillName + " S" + pre.stage);
                }
            }
            string preStr = prereqNames.Count > 0 ? string.Join(", ", prereqNames) : "None (Starter)";

            secNodes.rows.Add(new TableRow
            {
                icon = slot.skillSO.skillIcon,
                cells = new[]
                {
                    slot.skillSO.skillName,
                    slot.skillSO.category.ToString(),
                    "Stage " + st,
                    (maxLv * slot.GetUpgradeCost()) + " SP (" + slot.GetUpgradeCost() + "/rk)",
                    perRank,
                    cumulative,
                    preStr
                },
                cellColors = new[]
                {
                    TextLight, CyanAccent,
                    st == 3 ? GoldAccent : (st == 2 ? OrangeAccent : GreenAccent),
                    GoldAccent, TextMuted, GreenAccent, TextMuted
                }
            });

            md.AppendLine($"- **{slot.skillSO.skillName}** (Stage {st}, Max {maxLv} SP): {perRank} -> Max: {cumulative} | Prereq: {preStr}");
        }
        md.AppendLine();

        string[] kpis =
        {
            "SKILL NODES: " + orderedSlots.Count,
            "TOTAL SP TO MAX: " + totalSpToMax + " SP",
            "FIRE / THUNDER MAX: 153 DMG",
            "ICE MAX: 50+9x3 / 4.45s FRZ",
            "POISON MAX: 20 DPS / 45% LS"
        };

        RenderMultiSectionSheet(
            Path.Combine(OutputFolder, "08_Skill_Tree_Lv1_To_Max.png"),
            gameTitle + "  -  SKILL TREE & MAGIC (RANK 1 -> MAX)",
            "Live SkillManager formulas & every SkillSlot node across Stages 1-3 with exact SP costs and max ceilings",
            kpis, new List<TableSection> { secSpells, secNodes }, titleFont, bodyFont);
        return true;
    }

    private static void DescribeSkillNode(SkillCategory cat, int stage, int maxLv, out string perRank, out string cumulative)
    {
        switch (cat)
        {
            case SkillCategory.MaxHealth:
                int hp = stage == 1 ? 6 : (stage == 2 ? 11 : 15);
                float reg = stage == 1 ? 0.12f : (stage == 2 ? 0.18f : 0.24f);
                perRank = "+" + hp + " Max Health, +" + reg.ToString("0.00") + "/s Regen";
                cumulative = "+" + (hp * maxLv) + " Max Health, +" + (reg * maxLv).ToString("0.00") + "/s Regen";
                return;
            case SkillCategory.BrokenHeart:
                float cc = stage == 1 ? 2.0f : (stage == 2 ? 4.0f : 6.0f);
                float cd = stage == 1 ? 5f : (stage == 2 ? 10f : 15f);
                perRank = "+" + cc.ToString("0.##") + "% Crit, +" + cd.ToString("0.##") + "% CritDMG";
                cumulative = "+" + (cc * maxLv).ToString("0.#") + "% Crit, +" + (cd * maxLv).ToString("0.#") + "% CritDMG";
                return;
            case SkillCategory.Poison:
                int pStart = (stage - 1) * 2 + 1;
                int pEnd = Mathf.Min(6, pStart + maxLv - 1);
                SkillManager.GetPoisonStats(pStart, out int pd1, out _, out _, out _);
                SkillManager.GetPoisonStats(pEnd, out int pd2, out float pdur2, out float pl2, out float picd2);
                perRank = "Ranks " + pStart + "-" + pEnd + " (" + pd1 + "->" + pd2 + " DPS)";
                cumulative = pd2 + " DPS x " + pdur2.ToString("0") + "s | " + Mathf.RoundToInt(pl2 * 100f) + "% LS | " + picd2.ToString("0") + "s ICD";
                return;
            case SkillCategory.FireMagic:
                int fStart = (stage - 1) * 5 + 1;
                int fEnd = Mathf.Min(15, fStart + maxLv - 1);
                SkillManager.GetFireStats(fStart, out int fd1, out _, out _);
                SkillManager.GetFireStats(fEnd, out int fd2, out float fcd2, out float fa2);
                perRank = "Ranks " + fStart + "-" + fEnd + " (" + fd1 + "->" + fd2 + " DMG)";
                cumulative = fd2 + " DMG | " + fa2.ToString("0.0") + "u AOE | " + fcd2.ToString("0.#") + "s CD";
                return;
            case SkillCategory.IceMagic:
                int iStart = (stage - 1) * 5 + 1;
                int iEnd = Mathf.Min(15, iStart + maxLv - 1);
                SkillManager.GetIceStats(iStart, out int id1, out _, out int ic1, out _, out _);
                SkillManager.GetIceStats(iEnd, out int id2, out float if2, out int ic2, out float icd2, out _);
                perRank = "Ranks " + iStart + "-" + iEnd + " (" + id1 + "+" + ic1 + "x3 -> " + id2 + "+" + ic2 + "x3)";
                cumulative = id2 + "+" + ic2 + "x3 | " + if2.ToString("0.00") + "s Frz | " + icd2.ToString("0.#") + "s CD";
                return;
            case SkillCategory.ThunderMagic:
                int tStart = (stage - 1) * 5 + 1;
                int tEnd = Mathf.Min(15, tStart + maxLv - 1);
                SkillManager.GetThunderStats(tStart, out int td1, out _, out _, out _);
                SkillManager.GetThunderStats(tEnd, out int td2, out float ts2, out float tcd2, out float ta2);
                perRank = "Ranks " + tStart + "-" + tEnd + " (" + td1 + "->" + td2 + " DMG)";
                cumulative = td2 + " DMG | " + ts2.ToString("0.00") + "s Stun | " + ta2.ToString("0.0") + "u | " + tcd2.ToString("0.#") + "s";
                return;
            case SkillCategory.UnlockBow:
                perRank = "Unlocks Bow [2] weapon style";
                cumulative = "Ranged Arrows (+10E/hit)";
                return;
            case SkillCategory.UnlockSpear:
                perRank = "Unlocks Spear [3] weapon style";
                cumulative = "Extended Reach Melee (+14E/hit)";
                return;
            default:
                perRank = "-";
                cumulative = "-";
                return;
        }
    }

    // =========================================================================
    // ISOLATED OFFSCREEN HD CANVAS -> PNG RENDERER (ZERO SCENE BLEED!)
    // =========================================================================
    private static void RenderMultiSectionSheet(
        string outputPngPath,
        string title,
        string subtitle,
        string[] kpiPills,
        List<TableSection> sections,
        TMP_FontAsset titleFont,
        TMP_FontAsset bodyFont)
    {
        const int width = 1920;
        float topBannerH = 122f;
        float kpiBarH = (kpiPills != null && kpiPills.Length > 0) ? 54f : 0f;

        float totalContentH = 26f + topBannerH + 14f + (kpiBarH > 0 ? kpiBarH + 18f : 0f);
        foreach (var sec in sections)
        {
            totalContentH += 44f;
            totalContentH += 48f;
            foreach (var r in sec.rows)
                totalContentH += r.isSectionHeader ? 42f : sec.rowHeight;
            totalContentH += 22f;
        }
        totalContentH += 56f;

        int height = Mathf.Clamp(Mathf.CeilToInt(totalContentH), 900, 4096);
        float verticalScale = totalContentH > 4096f ? (4096f / totalContentH) : 1f;

        GameObject root = new GameObject("__TempGameSnapshotRenderer__");
        root.hideFlags = HideFlags.HideAndDontSave;
        // Isolate far away from SinglePlayerScene world-space canvases (Z = -500, XY = 50000) -> ZERO photobombing!
        root.transform.position = new Vector3(50000f, 50000f, -500f);

        try
        {
            GameObject camGo = new GameObject("SnapshotCam", typeof(Camera));
            camGo.transform.SetParent(root.transform, false);
            camGo.transform.localPosition = Vector3.zero;
            Camera cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = BgDark;
            cam.orthographic = true;
            cam.cullingMask = 1 << 5; // UI layer
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 20f;

            GameObject canvasGo = new GameObject("SnapshotCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(root.transform, false);
            canvasGo.layer = 5;

            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 5f;

            RectTransform cRt = canvasGo.GetComponent<RectTransform>();
            cRt.sizeDelta = new Vector2(width, height);

            Image bg = CreatePanel(canvasGo.transform, "BG", BgDark);
            Stretch(bg.rectTransform, 0, 0, 0, 0);

            Image border = CreatePanel(canvasGo.transform, "OuterBorder", GoldAccent);
            Stretch(border.rectTransform, 18, 18, 18, 18);
            Image inner = CreatePanel(border.transform, "InnerBg", BgDark);
            Stretch(inner.rectTransform, 4, 4, 4, 4);

            float curY = 20f;
            Image banner = CreatePanel(inner.transform, "Banner", HeaderBg);
            SetTopBar(banner.rectTransform, curY, topBannerH * verticalScale, 24f);

            TMP_Text tTxt = CreateText(banner.transform, title, 46f * verticalScale, GoldAccent, titleFont, TextAlignmentOptions.Left);
            Stretch(tTxt.rectTransform, 28, 10, 260, 44 * verticalScale);

            TMP_Text sTxt = CreateText(banner.transform, subtitle, 21f * verticalScale, TextMuted, bodyFont, TextAlignmentOptions.Left);
            Stretch(sTxt.rectTransform, 30, 68 * verticalScale, 260, 10);

            TMP_Text stampTxt = CreateText(banner.transform, "LIVE SNAPSHOT\n" + DateTime.Now.ToString("yyyy-MM-dd HH:mm"), 17f * verticalScale, CyanAccent, bodyFont, TextAlignmentOptions.MidlineRight);
            Stretch(stampTxt.rectTransform, 1400, 16, 26, 16);

            curY += topBannerH * verticalScale + 12f * verticalScale;

            if (kpiBarH > 0f)
            {
                float pillH = kpiBarH * verticalScale;
                GameObject kpiRow = new GameObject("KpiStrip", typeof(RectTransform));
                kpiRow.transform.SetParent(inner.transform, false);
                kpiRow.layer = 5;
                RectTransform kRt = kpiRow.GetComponent<RectTransform>();
                SetTopBar(kRt, curY, pillH, 24f);

                float availW = width - 44f - 48f;
                float gap = 12f;
                float pillW = (availW - gap * (kpiPills.Length - 1)) / kpiPills.Length;
                for (int i = 0; i < kpiPills.Length; i++)
                {
                    Image pillBg = CreatePanel(kpiRow.transform, "Kpi_" + i, KpiBg);
                    RectTransform pRt = pillBg.rectTransform;
                    pRt.anchorMin = new Vector2(0f, 0.5f);
                    pRt.anchorMax = new Vector2(0f, 0.5f);
                    pRt.pivot = new Vector2(0f, 0.5f);
                    pRt.anchoredPosition = new Vector2(i * (pillW + gap), 0f);
                    pRt.sizeDelta = new Vector2(pillW, pillH);

                    TMP_Text pTxt = CreateText(pillBg.transform, kpiPills[i], 19f * verticalScale, i == 0 ? GoldAccent : TextLight, bodyFont, TextAlignmentOptions.Center);
                    pTxt.fontStyle = FontStyles.Bold;
                    pTxt.enableAutoSizing = true;
                    pTxt.fontSizeMin = 13f;
                    pTxt.fontSizeMax = 19f * verticalScale;
                    pTxt.textWrappingMode = TextWrappingModes.NoWrap;
                    pTxt.overflowMode = TextOverflowModes.Truncate;
                    Stretch(pTxt.rectTransform, 10, 4, 10, 4);
                }

                curY += pillH + 16f * verticalScale;
            }

            foreach (var sec in sections)
            {
                float secHdrH = 40f * verticalScale;
                Image secBar = CreatePanel(inner.transform, "Sec_" + sec.sectionTitle, SectionBg);
                SetTopBar(secBar.rectTransform, curY, secHdrH, 24f);
                TMP_Text secTxt = CreateText(secBar.transform, sec.sectionTitle, 23f * verticalScale, CyanAccent, titleFont, TextAlignmentOptions.MidlineLeft);
                Stretch(secTxt.rectTransform, 20, 2, 20, 2);
                curY += secHdrH + 3f;

                float thH = 46f * verticalScale;
                Image th = CreatePanel(inner.transform, "TableHeader", CardBg);
                SetTopBar(th.rectTransform, curY, thH, 24f);

                float xStart = sec.hasIconColumn ? 92f : 22f;
                float xCursor = xStart;
                for (int c = 0; c < sec.headers.Length; c++)
                {
                    TMP_Text hTxt = CreateText(th.transform, sec.headers[c], 21f * verticalScale, GoldAccent, titleFont, TextAlignmentOptions.MidlineLeft);
                    hTxt.textWrappingMode = TextWrappingModes.NoWrap;
                    hTxt.overflowMode = TextOverflowModes.Truncate;
                    SetCellRect(hTxt.rectTransform, xCursor, sec.colWidths[c] - 10f, thH);
                    xCursor += sec.colWidths[c];
                }
                curY += thH + 3f;

                int dataIdx = 0;
                for (int r = 0; r < sec.rows.Count; r++)
                {
                    TableRow row = sec.rows[r];
                    if (row.isSectionHeader)
                    {
                        float subH = 38f * verticalScale;
                        Image grp = CreatePanel(inner.transform, "Grp_" + r, HeaderBg);
                        SetTopBar(grp.rectTransform, curY, subH, 24f);
                        TMP_Text gTxt = CreateText(grp.transform, row.cells != null && row.cells.Length > 0 ? row.cells[0] : "", 20f * verticalScale, GoldAccent, titleFont, TextAlignmentOptions.MidlineLeft);
                        Stretch(gTxt.rectTransform, 22, 2, 22, 2);
                        curY += subH + 3f;
                        continue;
                    }

                    float rH = sec.rowHeight * verticalScale;
                    Color bgCol = row.isSummaryRow ? RowHighlight
                                : (row.isSubRow ? RowSubQuest
                                : ((dataIdx % 2 == 0) ? RowEven : RowOdd));
                    dataIdx++;

                    Image rowBg = CreatePanel(inner.transform, "Row_" + r, bgCol);
                    SetTopBar(rowBg.rectTransform, curY, rH - 3f, 24f);

                    if (sec.hasIconColumn && row.icon != null)
                    {
                        GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                        iconGo.transform.SetParent(rowBg.transform, false);
                        iconGo.layer = 5;
                        Image iconImg = iconGo.GetComponent<Image>();
                        iconImg.sprite = row.icon;
                        iconImg.preserveAspect = true;
                        float iconDim = Mathf.Clamp(rH - 12f, 28f, 44f);
                        RectTransform iRt = iconGo.GetComponent<RectTransform>();
                        iRt.anchorMin = new Vector2(0f, 0.5f);
                        iRt.anchorMax = new Vector2(0f, 0.5f);
                        iRt.pivot = new Vector2(0.5f, 0.5f);
                        iRt.anchoredPosition = new Vector2(46f, 0f);
                        iRt.sizeDelta = new Vector2(iconDim, iconDim);
                    }

                    xCursor = xStart;
                    for (int c = 0; c < row.cells.Length && c < sec.colWidths.Length; c++)
                    {
                        Color col = (row.cellColors != null && c < row.cellColors.Length)
                            ? row.cellColors[c]
                            : (c == 0 ? TextLight : TextMuted);

                        float fontSize = (c == 0 ? 19.5f : 18f) * verticalScale;
                        TMP_Text cTxt = CreateText(rowBg.transform, row.cells[c], fontSize, col, bodyFont, TextAlignmentOptions.MidlineLeft);
                        if (c == 0 || row.isSummaryRow) cTxt.fontStyle = FontStyles.Bold;
                        cTxt.enableAutoSizing = true;
                        cTxt.fontSizeMin = 13f;
                        cTxt.fontSizeMax = fontSize;
                        cTxt.textWrappingMode = TextWrappingModes.NoWrap;
                        cTxt.overflowMode = TextOverflowModes.Truncate;
                        SetCellRect(cTxt.rectTransform, xCursor, sec.colWidths[c] - 12f, rH - 4f);
                        xCursor += sec.colWidths[c];
                    }

                    curY += rH;
                }

                curY += 18f * verticalScale;
            }

            TMP_Text footTxt = CreateText(
                inner.transform,
                "Auto-generated from live SinglePlayerScene & ScriptableObjects via Hero Chronicles -> Audit Tools -> Export Full Game Management & Balance Sheets",
                15f, TextMuted, bodyFont, TextAlignmentOptions.Center);
            RectTransform fRt = footTxt.rectTransform;
            fRt.anchorMin = new Vector2(0f, 0f);
            fRt.anchorMax = new Vector2(1f, 0f);
            fRt.pivot = new Vector2(0.5f, 0f);
            fRt.anchoredPosition = new Vector2(0f, 10f);
            fRt.sizeDelta = new Vector2(-48f, 28f);

            Canvas.ForceUpdateCanvases();

            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 1;
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;

            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);

            byte[] png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);
            File.WriteAllBytes(outputPngPath, png);
            Debug.Log("[BalanceSheetPngExporter] Exported " + outputPngPath + " (" + width + "x" + height + ")");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    // =========================================================================
    // LIVE DATA & ASSET HELPERS
    // =========================================================================

    private static string ResolveGameTitle()
    {
        SceneLoaderConfig cfg = SceneLoaderConfig.Load();
        if (cfg != null && !string.IsNullOrWhiteSpace(cfg.gameTitle))
            return cfg.gameTitle.Trim().ToUpperInvariant();
        return "HERO CHRONICLES";
    }

    private static List<IslandSpatialInfo> GatherIslands()
    {
        var list = new List<IslandSpatialInfo>();
        LocationVisitedTrigger[] triggers = UnityEngine.Object.FindObjectsByType<LocationVisitedTrigger>(FindObjectsInactive.Include);
        foreach (var t in triggers)
        {
            if (t == null || t.Location == null) continue;
            Bounds b = new Bounds(t.transform.position, new Vector3(18f, 18f, 1f));
            if (t.TryGetComponent(out Collider2D col)) b = col.bounds;

            list.Add(new IslandSpatialInfo
            {
                trigger = t,
                id = string.IsNullOrWhiteSpace(t.Location.locationID) ? t.gameObject.name : t.Location.locationID,
                displayName = string.IsNullOrWhiteSpace(t.Location.displayName) ? t.gameObject.name : t.Location.displayName,
                center = b.center,
                bounds = b
            });
        }
        return list.OrderBy(i => i.id, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static string FindNearestIslandName(Vector3 worldPos, List<IslandSpatialInfo> islands)
    {
        if (islands == null || islands.Count == 0) return "World";
        Vector2 pt = worldPos;
        for (int i = 0; i < islands.Count; i++)
        {
            if (islands[i].trigger != null && islands[i].trigger.TryGetComponent(out Collider2D col) && col.OverlapPoint(pt))
                return islands[i].displayName;
        }
        string best = islands[0].displayName;
        float bestSq = float.MaxValue;
        for (int i = 0; i < islands.Count; i++)
        {
            float dSq = Vector2.SqrMagnitude(pt - islands[i].center);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                best = islands[i].displayName;
            }
        }
        return best;
    }

    private static string ResolveShopTitle(ShopInteraction s)
    {
        if (s == null) return "Shop";
        Transform signTf = s.transform.Find("Canvas/NameBacking/Name");
        if (signTf != null && signTf.TryGetComponent(out TMP_Text t) && !string.IsNullOrWhiteSpace(t.text))
            return t.text.Trim();
        return s.gameObject.name.Contains("(1)") ? "Stormridge Shop" : "Hearthvale Shop";
    }

    private static string FormatEnemyMiniSummary(int normal, int elite, int boss)
    {
        var parts = new List<string>();
        if (normal > 0) parts.Add(normal + " Normal");
        if (elite > 0) parts.Add(elite + " Elite");
        if (boss > 0) parts.Add(boss + " Boss");
        return parts.Count > 0 ? string.Join(", ", parts) : "None (Safe)";
    }

    private static List<ItemSO> LoadAllItems()
    {
        var list = new List<ItemSO>();
        foreach (string g in AssetDatabase.FindAssets("t:ItemSO"))
        {
            ItemSO it = AssetDatabase.LoadAssetAtPath<ItemSO>(AssetDatabase.GUIDToAssetPath(g));
            if (it != null && !string.IsNullOrWhiteSpace(it.itemName)) list.Add(it);
        }
        return list;
    }

    private static List<QuestSO> LoadAllQuests()
    {
        var list = new List<QuestSO>();
        foreach (string g in AssetDatabase.FindAssets("t:QuestSO"))
        {
            QuestSO q = AssetDatabase.LoadAssetAtPath<QuestSO>(AssetDatabase.GUIDToAssetPath(g));
            if (q != null && !string.IsNullOrWhiteSpace(q.questName) && q.questName != "No Quest Available")
                list.Add(q);
        }
        return list;
    }

    private static void CollectTriggeredQuestsRecursive(DialogueSO node, HashSet<DialogueSO> visited, List<QuestSO> found)
    {
        if (node == null || !visited.Add(node)) return;
        if (node.questSOToTrigger != null && !found.Contains(node.questSOToTrigger))
            found.Add(node.questSOToTrigger);
        if (node.dialogueOptions != null)
        {
            for (int i = 0; i < node.dialogueOptions.Length; i++)
                if (node.dialogueOptions[i] != null && node.dialogueOptions[i].nextDialogue != null)
                    CollectTriggeredQuestsRecursive(node.dialogueOptions[i].nextDialogue, visited, found);
        }
    }

    private static Dictionary<QuestSO, string> BuildQuestGiverMap()
    {
        var map = new Dictionary<QuestSO, string>();
        NPC[] npcs = UnityEngine.Object.FindObjectsByType<NPC>(FindObjectsInactive.Include);
        foreach (NPC npc in npcs)
        {
            if (npc == null) continue;
            NPC_Talk talk = npc.GetComponent<NPC_Talk>();
            if (talk == null || talk.Conversations == null) continue;
            string who = ResolveNpcDisplayName(npc);
            var visited = new HashSet<DialogueSO>();
            var quests = new List<QuestSO>();
            foreach (var c in talk.Conversations)
                CollectTriggeredQuestsRecursive(c, visited, quests);
            foreach (var q in quests)
                if (!map.ContainsKey(q)) map[q] = who;
        }
        return map;
    }

    private static string ResolveNpcDisplayName(NPC npc)
    {
        if (npc == null) return "NPC";
        NPC_NameTag tag = npc.GetComponent<NPC_NameTag>();
        if (tag != null)
        {
            string resolved = tag.ResolveDisplayName();
            if (!string.IsNullOrWhiteSpace(resolved)) return resolved;
        }
        return npc.gameObject.name;
    }

    private static Sprite ResolveNpcPortraitOrSprite(NPC npc)
    {
        if (npc == null) return null;
        NPC_Talk talk = npc.GetComponent<NPC_Talk>();
        if (talk != null && talk.Conversations != null)
        {
            foreach (var c in talk.Conversations)
            {
                if (c == null || c.dialogueLines == null) continue;
                foreach (var l in c.dialogueLines)
                {
                    if (l == null || l.actor == null || l.actor.portrait == null) continue;
                    string an = l.actor.actorName != null ? l.actor.actorName.Trim() : "";
                    if (!an.Equals("Warrior", StringComparison.OrdinalIgnoreCase) &&
                        !an.Equals("Player", StringComparison.OrdinalIgnoreCase) &&
                        an != "???")
                        return l.actor.portrait;
                }
            }
        }
        return ResolveGameObjectSprite(npc.gameObject);
    }

    private static Sprite ResolveGameObjectSprite(GameObject go)
    {
        if (go == null) return null;
        SpriteRenderer sr = go.GetComponentInChildren<SpriteRenderer>();
        return sr != null ? sr.sprite : null;
    }

    private static void ExtractQuestRewards(QuestSO q, out int goldAmt, out List<string> itemNames, out Sprite firstIcon)
    {
        goldAmt = 0;
        itemNames = new List<string>();
        firstIcon = null;

        if (q == null || q.rewardItems == null) return;
        foreach (var r in q.rewardItems)
        {
            if (r == null || r.item == null) continue;
            if (r.item.isGold || r.item.itemName.IndexOf("Gold", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                goldAmt += r.amount;
                if (firstIcon == null && r.item.icon != null) firstIcon = r.item.icon;
            }
            else
            {
                itemNames.Add(r.amount + "x " + r.item.itemName);
                if (r.item.icon != null) firstIcon = r.item.icon;
            }
        }
    }

    private static Dictionary<ItemSO, int> CollectShopStock(ShopInteraction shop)
    {
        var dict = new Dictionary<ItemSO, int>();
        if (shop == null) return dict;
        AddShopList(dict, shop.shopItems);
        AddShopList(dict, shop.shopWeapons);
        AddShopList(dict, shop.shopArmours);
        return dict;
    }

    private static void AddShopList(Dictionary<ItemSO, int> dict, List<ShopItems> list)
    {
        if (list == null) return;
        foreach (var entry in list)
        {
            if (entry != null && entry.itemSO != null && !dict.ContainsKey(entry.itemSO))
                dict[entry.itemSO] = entry.price;
        }
    }

    private static int MaxPriceInRegion(List<ItemSO> items, ItemCategory cat, string region)
    {
        int best = 0;
        foreach (var it in items)
        {
            if (it == null || it.category != cat) continue;
            if (string.Equals(it.regionTag, region, StringComparison.OrdinalIgnoreCase) && it.buyPrice > best)
                best = it.buyPrice;
        }
        return best;
    }

    private static int SumBestFiveGear(List<ItemSO> items, string region)
    {
        EquipmentSlotType[] slots = { EquipmentSlotType.Crest, EquipmentSlotType.Bracers, EquipmentSlotType.Boots, EquipmentSlotType.Armour, EquipmentSlotType.Crown };
        int sum = 0;
        foreach (var sl in slots)
        {
            var match = items.Where(i => i != null && i.equipSlot == sl && string.Equals(i.regionTag, region, StringComparison.OrdinalIgnoreCase))
                             .OrderByDescending(i => i.buyPrice)
                             .FirstOrDefault();
            if (match != null) sum += match.buyPrice;
        }
        return sum;
    }

    private static int SumBestWeaponsAllTypes(List<ItemSO> items, string region)
    {
        EquipmentSlotType[] slots = { EquipmentSlotType.Sword, EquipmentSlotType.Bow, EquipmentSlotType.Spear };
        int sum = 0;
        foreach (var sl in slots)
        {
            var match = items.Where(i => i != null && i.equipSlot == sl && string.Equals(i.regionTag, region, StringComparison.OrdinalIgnoreCase))
                             .OrderByDescending(i => i.buyPrice)
                             .FirstOrDefault();
            if (match != null) sum += match.buyPrice;
        }
        return sum;
    }

    private static ItemSO PickBestGear(List<ItemSO> items, EquipmentSlotType slot)
    {
        return items.Where(i => i != null && i.equipSlot == slot).OrderByDescending(i => i.buyPrice).FirstOrDefault();
    }

    private static int ComputeExpSafe(ExpManager em, int currentLvl)
    {
        if (em != null) return em.ComputeExpRequiredForLevel(currentLvl);
        int lvl = Mathf.Max(1, currentLvl);
        float d = lvl - 1;
        float baseReq = 12f + d * 6f + d * d * 1.6f;
        float mult = lvl >= 21 ? 3.2f : (lvl >= 11 ? 2.6f : (lvl >= 6 ? 2.0f : 1f));
        int raw = Mathf.Max(12, Mathf.RoundToInt(baseReq * mult));
        return raw >= 50 ? Mathf.RoundToInt(raw / 5f) * 5 : raw;
    }

    private static Sprite FindSkillIcon(SkillSlot[] slots, SkillCategory cat)
    {
        foreach (var s in slots)
            if (s != null && s.skillSO != null && s.skillSO.category == cat && s.skillSO.skillIcon != null)
                return s.skillSO.skillIcon;
        return null;
    }

    private static Sprite FindWaypointSprite(TeleportPoint[] waypoints)
    {
        WorldMapController wmc = UnityEngine.Object.FindAnyObjectByType<WorldMapController>(FindObjectsInactive.Include);
        if (wmc != null && wmc.waypointUnlockedSprite != null) return wmc.waypointUnlockedSprite;
        foreach (var w in waypoints)
            if (w != null && w.unlockedWorldSprite != null) return w.unlockedWorldSprite;
        return null;
    }

    private static Sprite FindGoldSprite()
    {
        foreach (string g in AssetDatabase.FindAssets("t:ItemSO"))
        {
            ItemSO it = AssetDatabase.LoadAssetAtPath<ItemSO>(AssetDatabase.GUIDToAssetPath(g));
            if (it != null && it.isGold && it.icon != null) return it.icon;
        }
        return null;
    }

    private static Sprite FindEnemySprite(EnemyTier tier)
    {
        EnemyTierController[] all = UnityEngine.Object.FindObjectsByType<EnemyTierController>(FindObjectsInactive.Include);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].tier == tier)
            {
                SpriteRenderer sr = all[i].GetComponentInChildren<SpriteRenderer>();
                if (sr != null && sr.sprite != null) return sr.sprite;
            }
        }
        return null;
    }

    private static Sprite FindPlayerSprite()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p == null) p = GameObject.Find("BlueWarrior");
        if (p != null)
        {
            SpriteRenderer sr = p.GetComponentInChildren<SpriteRenderer>();
            if (sr != null) return sr.sprite;
        }
        return null;
    }

    private static TMP_FontAsset FindFont(string fontName)
    {
        foreach (string g in AssetDatabase.FindAssets("t:TMP_FontAsset"))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (Path.GetFileNameWithoutExtension(p).Equals(fontName, StringComparison.OrdinalIgnoreCase))
                return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(p);
        }
        return null;
    }

    private static string Shorten(string s, int maxLen)
    {
        if (string.IsNullOrEmpty(s) || s.Length <= maxLen) return s ?? "";
        return s.Substring(0, Mathf.Max(1, maxLen - 2)).TrimEnd() + "..";
    }

    // --- UI Primitives ---

    private static Image CreatePanel(Transform parent, string name, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        go.layer = 5;
        Image img = go.GetComponent<Image>();
        img.color = color;
        return img;
    }

    private static TMP_Text CreateText(Transform parent, string text, float size, Color color, TMP_FontAsset font, TextAlignmentOptions align)
    {
        GameObject go = new GameObject("Txt", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        go.layer = 5;
        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text ?? "";
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = align;
        if (font != null) tmp.font = font;
        return tmp;
    }

    private static void Stretch(RectTransform rt, float l, float t, float r, float b)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(l, b);
        rt.offsetMax = new Vector2(-r, -t);
    }

    private static void SetTopBar(RectTransform rt, float topY, float height, float sidePad)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -topY);
        rt.sizeDelta = new Vector2(-sidePad * 2f, height);
    }

    private static void SetCellRect(RectTransform rt, float leftX, float w, float h)
    {
        rt.anchorMin = new Vector2(0f, 0.5f);
        rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(leftX, 0f);
        rt.sizeDelta = new Vector2(w, h);
    }
}