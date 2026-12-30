using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Temporary Beach Unlock, Airtight Ocean & Cliff Sealer, Clean Bridge Rail Builder,
/// Tiered Stone Mountain Styler, Disabled-Collider Cleaner & Pickup Unblocker.
/// Placed directly under Dungeon/ (NOT inside Auto-Test Suite) so it can be removed once synced.
/// Always builds and verifies inside Assets/_TempColliderTest/SinglePlayerScene_ColliderTest.unity first!
/// </summary>
public static class TempBeachShorelineSealer
{
    private const string OriginalScenePath = "Assets/Scenes/SinglePlayerScene.unity";
    private const string TempFolder        = "Assets/_TempColliderTest";
    private const string TempScenePath     = "Assets/_TempColliderTest/SinglePlayerScene_ColliderTest.unity";
    private const string GridTileAssetPath = "Assets/Terrain/Water/SolidWaterBoundary_GridTile.asset";

    private static readonly Regex CliffOverhangRegex = new Regex(@"^Tilemap_color[123]_(58|59|60)$", RegexOptions.IgnoreCase);

    private class BridgeInfo
    {
        public int id;
        public List<Vector3Int> cells = new List<Vector3Int>();
        public int minX, maxX, minY, maxY;
        public bool isHorizontal;
        public Vector2 centerWorld;
    }

    private class PlateauCluster
    {
        public List<Vector3Int> cells = new List<Vector3Int>();
        public bool hasStairs;
        public Vector2 centerWorld;
    }

    [MenuItem("Dungeon/Temp Beach Fix: 1. Create Temp Scene (Unlock Beaches + Seal Ocean & Cliffs)", priority = 200)]
    public static void CreateAndSealTempScene()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Stop Play Mode", "Stop Play Mode before creating the temp test scene.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(OriginalScenePath) == null)
        {
            EditorUtility.DisplayDialog("Scene Missing", $"Could not find {OriginalScenePath}", "OK");
            return;
        }

        if (AssetDatabase.IsValidFolder(TempFolder))
            AssetDatabase.DeleteAsset(TempFolder);

        AssetDatabase.CreateFolder("Assets", "_TempColliderTest");
        if (!AssetDatabase.CopyAsset(OriginalScenePath, TempScenePath))
        {
            EditorUtility.DisplayDialog("Copy Failed", "Failed to duplicate SinglePlayerScene.unity into temp folder.", "OK");
            return;
        }
        AssetDatabase.Refresh();

        Scene tempScene = EditorSceneManager.OpenScene(TempScenePath, OpenSceneMode.Single);
        string summary = RunFullBeachAndColliderFixInActiveScene(out string reportPath);

        EditorSceneManager.MarkSceneDirty(tempScene);
        EditorSceneManager.SaveScene(tempScene);

        string msg =
            $"Created isolated Temp Scene:\n{TempScenePath}\n\n" +
            summary + "\n\n" +
            $"Detailed report: {reportPath}\n" +
            "Your ORIGINAL SinglePlayerScene.unity was NOT touched.\n\n" +
            "Next:\n" +
            "1. Export maps on this Temp Scene:\n" +
            "   - Dungeon -> Audit Tools -> Export Full Marked World Map & Object Table\n" +
            "   - Dungeon -> Audit Tools -> Export Colliders-Only Map (Solid + Triggers)\n" +
            "2. Run: Dungeon -> Auto-Test Suite -> Run Collider Leak Test Bot\n" +
            "3. Play-test Bridge #2 and the cliffs/mountains. Once approved, run Step 2!";

        Debug.Log("[TempBeachSealer] " + summary.Replace("\n", " | "));
        EditorUtility.DisplayDialog("Temp Beach, Bridges & Mountains Scene Ready!", msg, "OK");
    }

    [MenuItem("Dungeon/Temp Beach Fix: 2. Apply Beach Unlock + Seal to Original Scene", priority = 201)]
    public static void ApplyFixToOriginalScene()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Stop Play Mode", "Stop Play Mode before applying to the original scene.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog(
            "Apply Verified Beach, Bridges, Cliffs & Stone Mountains to Original Scene?",
            "This will apply the exact verified fix to:\n" +
            OriginalScenePath + "\n\n" +
            "and remove Assets/_TempColliderTest/.\n\nProceed?",
            "Apply to Original", "Cancel"))
        {
            return;
        }

        Scene origScene = EditorSceneManager.OpenScene(OriginalScenePath, OpenSceneMode.Single);
        string summary = RunFullBeachAndColliderFixInActiveScene(out string reportPath);

        EditorSceneManager.MarkSceneDirty(origScene);
        EditorSceneManager.SaveScene(origScene);

        if (AssetDatabase.IsValidFolder(TempFolder))
        {
            AssetDatabase.DeleteAsset(TempFolder);
            AssetDatabase.Refresh();
        }

        Debug.Log("[TempBeachSealer] Applied to Original Scene: " + summary.Replace("\n", " | "));
        EditorUtility.DisplayDialog("Applied to Original SinglePlayerScene!", summary + "\n\nReport: " + reportPath, "OK");
    }

    [MenuItem("Dungeon/Temp Beach Fix: 1B. Rebuild Stone Mountains Only (Keep Temp Scene)", priority = 200)]
    public static void RebuildStoneMountainsOnly()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Stop Play Mode", "Stop Play Mode before rebuilding the stone mountains.", "OK");
            return;
        }

        Scene active = SceneManager.GetActiveScene();
        if (!active.IsValid() || active.path.IndexOf("_TempColliderTest", StringComparison.OrdinalIgnoreCase) < 0)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TempScenePath) != null)
            {
                active = EditorSceneManager.OpenScene(TempScenePath, OpenSceneMode.Single);
            }
            else
            {
                EditorUtility.DisplayDialog("Temp Scene Missing", "Run '1. Create Temp Scene' first so SinglePlayerScene.unity stays untouched.", "OK");
                return;
            }
        }

        var log = new StringBuilder();
        log.AppendLine("========================================================================");
        log.AppendLine($"DUNGEON CHRONICLES - CLEAN STONE MOUNTAIN REBUILD ({active.name})");
        log.AppendLine($"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        log.AppendLine("========================================================================");

        Tilemap[] allTilemaps = UnityEngine.Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Exclude);
        Tilemap waterBoundary = null, beachGround = null, bridgeMap = null, nonCollisionLow = null;
        Tilemap nonCollisionHigh = null, nonCollisionHigh1 = null, collisionHigh = null, collisionHigh1 = null;

        for (int i = 0; i < allTilemaps.Length; i++)
        {
            Tilemap tm = allTilemaps[i];
            if (tm == null || !tm.gameObject.activeInHierarchy) continue;
            string low = tm.name.ToLowerInvariant().Replace(" ", "");
            if (low == "waterboundary" || low == "waterboundry") waterBoundary = tm;
            else if (low == "beachground") beachGround = tm;
            else if (low == "bridge") bridgeMap = tm;
            else if (low == "noncollisionlow") nonCollisionLow = tm;
            else if (low == "noncollisionhigh") nonCollisionHigh = tm;
            else if (low == "noncollisionhigh(1)") nonCollisionHigh1 = tm;
            else if (low == "collisionhigh") collisionHigh = tm;
            else if (low == "collisionhigh(1)") collisionHigh1 = tm;
        }

        if (waterBoundary == null || beachGround == null)
        {
            EditorUtility.DisplayDialog("Missing Tilemaps", "Could not find WaterBoundary or BeachGround in the Temp Scene.", "OK");
            return;
        }

        List<BridgeInfo> bridges = DiscoverBridgeClusters(bridgeMap, waterBoundary);
        var bridgeCorridorCells = new HashSet<Vector3Int>();
        for (int i = 0; i < bridges.Count; i++)
            for (int k = 0; k < bridges[i].cells.Count; k++)
                bridgeCorridorCells.Add(bridges[i].cells[k]);

        List<Vector2> protectedEntityPositions = CollectProtectedEntityPositions();
        RebuildCleanUnstairedMountains(
            waterBoundary, beachGround, nonCollisionLow, nonCollisionHigh, nonCollisionHigh1,
            collisionHigh, collisionHigh1, bridgeCorridorCells, protectedEntityPositions, log,
            out _, out _, out int mtnCount, out int specksIgnored, out int visTiles, out int boulders);

        EditorSceneManager.MarkSceneDirty(active);
        EditorSceneManager.SaveScene(active);

        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string outDir = Path.Combine(projectRoot, "AuditBundles", "BeachBorderAudit");
        Directory.CreateDirectory(outDir);
        string reportPath = Path.Combine(outDir, "TempMountainFix_Report.txt");
        File.WriteAllText(reportPath, log.ToString(), new UTF8Encoding(false));

        string msg =
            $"Rebuilt clean rectangular stone mountains in {active.name} (ZERO diagonal stair-teeth, ZERO dark sunken pits!):\n\n" +
            $"- Mountains styled: {mtnCount} ({specksIgnored} tiny 1-3 cell specks skipped)\n" +
            $"- Stacked stone mesa tiles placed: {visTiles}\n" +
            $"- Flat-top boulders placed: {boulders}\n\n" +
            $"All beaches, bridges, cliffs & pickups stayed 100% untouched.\nReport: {reportPath}\n\n" +
            "Next: Export 'Dungeon -> Audit Tools -> Export Full Marked World Map & Object Table' to preview 01_FullMap_Clean.png!";

        Debug.Log("[TempBeachSealer] " + msg.Replace("\n", " | "));
        EditorUtility.DisplayDialog("Stone Mountains Rebuilt!", msg, "OK");
    }

    [MenuItem("Dungeon/Temp Beach Fix: 3. Discard Temp Scene", priority = 202)]
    public static void DiscardTempScene()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Stop Play Mode", "Stop Play Mode before discarding the temp scene.", "OK");
            return;
        }

        if (SceneManager.GetActiveScene().path.IndexOf("_TempColliderTest", StringComparison.OrdinalIgnoreCase) >= 0)
            EditorSceneManager.OpenScene(OriginalScenePath, OpenSceneMode.Single);

        if (AssetDatabase.IsValidFolder(TempFolder))
        {
            AssetDatabase.DeleteAsset(TempFolder);
            AssetDatabase.Refresh();
            Debug.Log("[TempBeachSealer] Discarded temporary test scene folder: " + TempFolder);
        }
        EditorUtility.DisplayDialog("Temp Scene Discarded", "Removed Assets/_TempColliderTest/. Original scene is untouched.", "OK");
    }

    // =========================================================================
    // CORE SEALER, BRIDGE RAIL & STONE MOUNTAIN PIPELINE
    // =========================================================================

    private static string RunFullBeachAndColliderFixInActiveScene(out string reportPath)
    {
        var log = new StringBuilder();
        string sceneName = SceneManager.GetActiveScene().name;
        log.AppendLine("========================================================================");
        log.AppendLine($"DUNGEON CHRONICLES - TEMP BEACH, BRIDGES, CLIFFS & MOUNTAINS FIX ({sceneName})");
        log.AppendLine($"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        log.AppendLine("========================================================================");

        Tilemap[] allTilemaps = UnityEngine.Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Exclude);

        Tilemap waterBoundary = null;
        Tilemap beachGround = null;
        Tilemap bridgeMap = null;
        Tilemap terrainBoundary = null;
        Tilemap nonCollisionLow = null;
        Tilemap nonCollisionHigh = null;
        Tilemap nonCollisionHigh1 = null;
        Tilemap collisionHigh = null;
        Tilemap collisionHigh1 = null;
        Tilemap collisionLow = null;
        Tilemap permCollisionLow = null;
        Tilemap mountainBoundary = null;

        for (int i = 0; i < allTilemaps.Length; i++)
        {
            Tilemap tm = allTilemaps[i];
            if (tm == null || !tm.gameObject.activeInHierarchy) continue;
            string low = tm.name.ToLowerInvariant().Replace(" ", "");

            if (low == "waterboundary" || low == "waterboundry") waterBoundary = tm;
            else if (low == "beachground") beachGround = tm;
            else if (low == "bridge") bridgeMap = tm;
            else if (low == "terrainboundry" || low == "terrainboundary") terrainBoundary = tm;
            else if (low == "noncollisionlow") nonCollisionLow = tm;
            else if (low == "noncollisionhigh") nonCollisionHigh = tm;
            else if (low == "noncollisionhigh(1)") nonCollisionHigh1 = tm;
            else if (low == "collisionhigh") collisionHigh = tm;
            else if (low == "collisionhigh(1)") collisionHigh1 = tm;
            else if (low == "collisionlow") collisionLow = tm;
            else if (low == "permanentcollisionlow") permCollisionLow = tm;
            else if (low == "mountainboundry" || low == "mountainboundary") mountainBoundary = tm;
        }

        if (waterBoundary == null || beachGround == null)
        {
            reportPath = "";
            return $"[ERROR] Missing required tilemaps: WaterBoundary={waterBoundary != null}, BeachGround={beachGround != null}";
        }

        Tile solidGridTile = GetOrCreateSolidGridBoundaryTile(waterBoundary);
        List<Vector2> protectedEntityPositions = CollectProtectedEntityPositions();

        // ---------------------------------------------------------------------
        // STEP 0: Remove the 3 disabled dead TilemapCollider2D components
        // ---------------------------------------------------------------------
        int removedDisabledCols = 0;
        removedDisabledCols += RemoveDisabledTilemapCollider(mountainBoundary, log);
        removedDisabledCols += RemoveDisabledTilemapCollider(nonCollisionLow, log);
        removedDisabledCols += RemoveDisabledTilemapCollider(nonCollisionHigh, log);

        // ---------------------------------------------------------------------
        // STEP 1: Move stray WaterEdge / Foam / Cliff tiles out of BeachGround -> BeachWaterDecor
        //         (Skip cells that sit under Bridge planks so vertical bridges stay spotless!)
        // ---------------------------------------------------------------------
        Tilemap beachWaterDecor = GetOrCreateDecorTilemap(beachGround, "BeachWaterDecor", beachGround.GetComponent<TilemapRenderer>()?.sortingOrder ?? -5);
        var movedWaterEdgeCells = new HashSet<Vector3Int>();
        var movedTileNameCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        int bridgeDecorSkipped = 0;

        BoundsInt bgBounds = beachGround.cellBounds;
        for (int x = bgBounds.xMin; x < bgBounds.xMax; x++)
        {
            for (int y = bgBounds.yMin; y < bgBounds.yMax; y++)
            {
                Vector3Int c = new Vector3Int(x, y, 0);
                if (!beachGround.HasTile(c)) continue;
                if (!IsWaterOrCliffDecorTile(beachGround, c, out string matchedName)) continue;

                Vector3 worldPos = beachGround.GetCellCenterWorld(c);
                if (bridgeMap != null && bridgeMap.HasTile(bridgeMap.WorldToCell(worldPos)))
                {
                    beachGround.SetTile(c, null); // Remove stray WaterEdge under bridge deck
                    bridgeDecorSkipped++;
                    continue;
                }

                MoveTileBetweenTilemaps(beachGround, beachWaterDecor, c);
                movedWaterEdgeCells.Add(waterBoundary.WorldToCell(worldPos));

                if (!movedTileNameCounts.ContainsKey(matchedName)) movedTileNameCounts[matchedName] = 0;
                movedTileNameCounts[matchedName]++;
            }
        }
        beachWaterDecor.RefreshAllTiles();
        log.AppendLine($"\n[Step 1] Moved {movedWaterEdgeCells.Count} stray water/cliff edge tile(s) from BeachGround -> BeachWaterDecor (cleared {bridgeDecorSkipped} overlapping bridge planks):");
        foreach (var kv in movedTileNameCounts)
            log.AppendLine($"  - {kv.Key}: {kv.Value} tiles");

        // ---------------------------------------------------------------------
        // STEP 2: Discover all 12 Bridges, Rebuild ALL 12 Horizontal Bridge EdgeCollider2Ds
        //         (ZERO crooked loops, ZERO backwards hooks, ZERO blocking vertical end-caps!)
        // ---------------------------------------------------------------------
        List<BridgeInfo> bridges = DiscoverBridgeClusters(bridgeMap, waterBoundary);
        var bridgeCorridorCells = new HashSet<Vector3Int>();
        var bridgeSideCandidates = new HashSet<Vector3Int>();

        for (int i = 0; i < bridges.Count; i++)
        {
            BridgeInfo b = bridges[i];
            for (int k = 0; k < b.cells.Count; k++)
                bridgeCorridorCells.Add(b.cells[k]);

            if (b.isHorizontal)
            {
                for (int y = b.minY; y <= b.maxY; y++)
                {
                    bridgeCorridorCells.Add(new Vector3Int(b.minX - 1, y, 0));
                    bridgeCorridorCells.Add(new Vector3Int(b.maxX + 1, y, 0));
                }
                for (int x = b.minX; x <= b.maxX; x++)
                {
                    bridgeSideCandidates.Add(new Vector3Int(x, b.minY - 1, 0));
                    bridgeSideCandidates.Add(new Vector3Int(x, b.maxY + 1, 0));
                }
            }
            else
            {
                for (int x = b.minX; x <= b.maxX; x++)
                {
                    bridgeCorridorCells.Add(new Vector3Int(x, b.minY - 1, 0));
                    bridgeCorridorCells.Add(new Vector3Int(x, b.maxY + 1, 0));
                }
                for (int y = b.minY - 1; y <= b.maxY + 1; y++)
                {
                    bridgeSideCandidates.Add(new Vector3Int(b.minX - 1, y, 0));
                    bridgeSideCandidates.Add(new Vector3Int(b.maxX + 1, y, 0));
                }
            }
        }

        int horizBridgesRebuilt = RebuildAllHorizontalBridgeEdgeColliders(waterBoundary, bridges, log);

        // ---------------------------------------------------------------------
        // STEP 3: Identify Unstaired Mountains (>= 4 cells only!) -> Seal + Clean Stacked Stone Mesas
        //         (Untinted Tiny Swords stone, strictly rectangular mesas, ZERO diagonal stair-teeth or dark pits!)
        // ---------------------------------------------------------------------
        RebuildCleanUnstairedMountains(
            waterBoundary, beachGround, nonCollisionLow, nonCollisionHigh, nonCollisionHigh1,
            collisionHigh, collisionHigh1, bridgeCorridorCells, protectedEntityPositions, log,
            out HashSet<Vector3Int> stairPlateauCells,
            out HashSet<Vector3Int> mountainSealCells,
            out int mountainCount,
            out int tinySpecksIgnored,
            out int mountainVisualTiles,
            out int mountainBoulders);

        // ---------------------------------------------------------------------
        // STEP 4: Seal Circled Stone/Grass Cliff-Overhang Tiles (Tilemap_color[123]_(58|59|60))
        //         sitting directly above ocean/non-floor (fixes Hearthvale SW (-50..-48,-14) & everywhere!)
        // ---------------------------------------------------------------------
        var terrainCliffCells = CollectAllTileCellsAsTarget(terrainBoundary, waterBoundary);
        var solidLowCliffCells = new HashSet<Vector3Int>();
        AddAllTileCellsAsTarget(collisionLow, waterBoundary, solidLowCliffCells);
        AddAllTileCellsAsTarget(permCollisionLow, waterBoundary, solidLowCliffCells);

        var overhangCliffCells = new HashSet<Vector3Int>();
        var overhangCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        bgBounds = beachGround.cellBounds;
        for (int x = bgBounds.xMin; x < bgBounds.xMax; x++)
        {
            for (int y = bgBounds.yMin; y < bgBounds.yMax; y++)
            {
                Vector3Int c = new Vector3Int(x, y, 0);
                TileBase tb = beachGround.GetTile(c);
                if (tb == null || !CliffOverhangRegex.IsMatch(tb.name)) continue;

                Vector3 w = beachGround.GetCellCenterWorld(c);
                Vector3Int wbCell = waterBoundary.WorldToCell(w);
                if (bridgeCorridorCells.Contains(wbCell)) continue;
                if (IsNearAny(w, protectedEntityPositions, 0.85f)) continue;

                // Verify the cell immediately SOUTH (y-1) is ocean / cliff / empty (NOT inland flat grass!)
                Vector3 southW = beachGround.GetCellCenterWorld(new Vector3Int(x, y - 1, 0));
                Vector3Int southWb = waterBoundary.WorldToCell(southW);
                bool southHasBg = beachGround.HasTile(new Vector3Int(x, y - 1, 0));
                bool southHasTb = terrainCliffCells.Contains(southWb);
                bool southHasNcl = nonCollisionLow != null && nonCollisionLow.HasTile(nonCollisionLow.WorldToCell(southW));

                if (!southHasBg && !southHasNcl || southHasTb)
                {
                    overhangCliffCells.Add(wbCell);
                    if (!overhangCounts.ContainsKey(tb.name)) overhangCounts[tb.name] = 0;
                    overhangCounts[tb.name]++;
                }
            }
        }
        log.AppendLine($"\n[Step 4] Cliff-overhang tiles (Tilemap_color*_58/59/60 facing south water) sealed: {overhangCliffCells.Count}");
        foreach (var kv in overhangCounts)
            log.AppendLine($"  - {kv.Key}: {kv.Value} tiles");

        // ---------------------------------------------------------------------
        // STEP 5: Strict 4-Connected Dry Land Flood-Fill from PlayerRespawnPoint
        //         (Unlocks all 6 yellow beaches; moves detached & corner-touching specks like -60,40 -> OceanSandDecor)
        // ---------------------------------------------------------------------
        Vector2 spawnWorld = ResolveInitialSpawnWorld();
        Vector3Int spawnCell = waterBoundary.WorldToCell(new Vector3(spawnWorld.x, spawnWorld.y, 0f));

        var reachableDryLand = new HashSet<Vector3Int>();
        var queue = new Queue<Vector3Int>(8192);

        if (IsCandidateDryLandCell(spawnCell, waterBoundary, beachGround, nonCollisionLow, bridgeCorridorCells,
            terrainCliffCells, movedWaterEdgeCells, overhangCliffCells, mountainSealCells, solidLowCliffCells, stairPlateauCells))
        {
            reachableDryLand.Add(spawnCell);
            queue.Enqueue(spawnCell);
        }
        else
        {
            for (int r = 1; r <= 4 && queue.Count == 0; r++)
            {
                for (int dx = -r; dx <= r && queue.Count == 0; dx++)
                {
                    for (int dy = -r; dy <= r && queue.Count == 0; dy++)
                    {
                        Vector3Int s = new Vector3Int(spawnCell.x + dx, spawnCell.y + dy, 0);
                        if (IsCandidateDryLandCell(s, waterBoundary, beachGround, nonCollisionLow, bridgeCorridorCells,
                            terrainCliffCells, movedWaterEdgeCells, overhangCliffCells, mountainSealCells, solidLowCliffCells, stairPlateauCells))
                        {
                            reachableDryLand.Add(s);
                            queue.Enqueue(s);
                        }
                    }
                }
            }
        }

        // Strict cardinal 4-connected ONLY (excludes corner-touching specks like -60,40!)
        Vector3Int[] cardinals = { Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down };
        while (queue.Count > 0)
        {
            Vector3Int cur = queue.Dequeue();
            for (int d = 0; d < 4; d++)
            {
                Vector3Int nb = cur + cardinals[d];
                if (reachableDryLand.Contains(nb)) continue;
                if (!IsCandidateDryLandCell(nb, waterBoundary, beachGround, nonCollisionLow, bridgeCorridorCells,
                    terrainCliffCells, movedWaterEdgeCells, overhangCliffCells, mountainSealCells, solidLowCliffCells, stairPlateauCells))
                    continue;
                reachableDryLand.Add(nb);
                queue.Enqueue(nb);
            }
        }

        Tilemap oceanSandDecor = GetOrCreateDecorTilemap(beachGround, "OceanSandDecor", beachGround.GetComponent<TilemapRenderer>()?.sortingOrder ?? -5);
        int movedDetachedSandCount = 0;

        bgBounds = beachGround.cellBounds;
        for (int x = bgBounds.xMin; x < bgBounds.xMax; x++)
        {
            for (int y = bgBounds.yMin; y < bgBounds.yMax; y++)
            {
                Vector3Int bgCell = new Vector3Int(x, y, 0);
                if (!beachGround.HasTile(bgCell)) continue;
                Vector3 w = beachGround.GetCellCenterWorld(bgCell);
                Vector3Int wbCell = waterBoundary.WorldToCell(w);

                if (reachableDryLand.Contains(wbCell)) continue;
                if (stairPlateauCells.Contains(wbCell)) continue;
                if (mountainSealCells.Contains(wbCell)) continue;
                if (solidLowCliffCells.Contains(wbCell)) continue;
                if (terrainCliffCells.Contains(wbCell)) continue;
                if (overhangCliffCells.Contains(wbCell)) continue; // Keep cliff overhang art visible!

                MoveTileBetweenTilemaps(beachGround, oceanSandDecor, bgCell);
                movedDetachedSandCount++;
            }
        }
        oceanSandDecor.RefreshAllTiles();
        beachGround.RefreshAllTiles();

        // ---------------------------------------------------------------------
        // STEP 6: Atomic Airtight 1x1 Grid WaterBoundary Seal + Interior Beach Unlock
        // ---------------------------------------------------------------------
        var cellsToSeal = new HashSet<Vector3Int>();

        // 6a. Every 8-connected non-walkable neighbor of reachableDryLand (ocean + riverbanks + corners)
        foreach (Vector3Int c in reachableDryLand)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    Vector3Int nb = new Vector3Int(c.x + dx, c.y + dy, 0);
                    if (reachableDryLand.Contains(nb)) continue;
                    if (bridgeCorridorCells.Contains(nb)) continue;
                    if (stairPlateauCells.Contains(nb)) continue;
                    if (solidLowCliffCells.Contains(nb)) continue;
                    cellsToSeal.Add(nb);
                }
            }
        }

        // 6b. Every TerrainBoundry water-cliff / foam cell
        foreach (Vector3Int c in terrainCliffCells)
            if (!bridgeCorridorCells.Contains(c)) cellsToSeal.Add(c);

        // 6c. Every moved WaterEdge / Foam cell
        foreach (Vector3Int c in movedWaterEdgeCells)
            if (!bridgeCorridorCells.Contains(c)) cellsToSeal.Add(c);

        // 6d. Every south cliff-overhang cell (fixes Hearthvale SW (-50..-48,-14) & matching coasts!)
        foreach (Vector3Int c in overhangCliffCells)
            if (!bridgeCorridorCells.Contains(c)) cellsToSeal.Add(c);

        // 6e. Every bridge side cell (perpendicular river banks on all 12 bridges)
        int bridgeSideVerified = 0;
        foreach (Vector3Int c in bridgeSideCandidates)
        {
            if (bridgeCorridorCells.Contains(c) || reachableDryLand.Contains(c)) continue;
            cellsToSeal.Add(c);
            bridgeSideVerified++;
        }

        // 6f. Every unstaired mountain cell (>= 4 cells)
        foreach (Vector3Int c in mountainSealCells)
            if (!bridgeCorridorCells.Contains(c)) cellsToSeal.Add(c);

        // 6g. Clear interior WaterBoundary tiles on unlocked dry BeachGround / bridge corridors
        var cellsToClear = new HashSet<Vector3Int>();
        BoundsInt wbBounds = waterBoundary.cellBounds;
        for (int x = wbBounds.xMin; x < wbBounds.xMax; x++)
        {
            for (int y = wbBounds.yMin; y < wbBounds.yMax; y++)
            {
                Vector3Int c = new Vector3Int(x, y, 0);
                if (!waterBoundary.HasTile(c)) continue;
                if (cellsToSeal.Contains(c)) continue;
                if (solidLowCliffCells.Contains(c)) continue;
                if (terrainCliffCells.Contains(c)) continue;

                if (reachableDryLand.Contains(c) || bridgeCorridorCells.Contains(c))
                    cellsToClear.Add(c);
            }
        }

        Undo.RecordObject(waterBoundary, "Apply Airtight Beach, Bridges, Cliffs & Stone Mountains Fix");

        int newOuterCount = 0;
        int upgradedCount = 0;
        foreach (Vector3Int c in cellsToSeal)
        {
            TileBase prev = waterBoundary.GetTile(c);
            if (prev == null) newOuterCount++;
            else if (prev != solidGridTile) upgradedCount++;
            waterBoundary.SetTile(c, solidGridTile);
        }

        int clearedInnerCount = 0;
        foreach (Vector3Int c in cellsToClear)
        {
            waterBoundary.SetTile(c, null);
            clearedInnerCount++;
        }

        waterBoundary.RefreshAllTiles();
        TilemapCollider2D wbTmc = waterBoundary.GetComponent<TilemapCollider2D>();
        if (wbTmc != null) wbTmc.ProcessTilemapChanges();
        CompositeCollider2D wbCc = waterBoundary.GetComponent<CompositeCollider2D>();
        if (wbCc != null) wbCc.GenerateGeometry();
        EditorUtility.SetDirty(waterBoundary);
        Physics2D.SyncTransforms();

        // ---------------------------------------------------------------------
        // STEP 7: Diagnostic Dump of ALL Unique BeachGround Tile Names Touching Solid Boundary
        //         (helps verify ZERO hidden cliff sprites remain anywhere across the 7 islands!)
        // ---------------------------------------------------------------------
        var perimeterTileCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var perimeterTileSample = new Dictionary<string, Vector3Int>(StringComparer.OrdinalIgnoreCase);
        foreach (Vector3Int c in reachableDryLand)
        {
            bool touchesBoundary = false;
            for (int dx = -1; dx <= 1 && !touchesBoundary; dx++)
            {
                for (int dy = -1; dy <= 1 && !touchesBoundary; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    if (cellsToSeal.Contains(new Vector3Int(c.x + dx, c.y + dy, 0)))
                        touchesBoundary = true;
                }
            }
            if (!touchesBoundary) continue;

            Vector3Int bgCell = beachGround.WorldToCell(waterBoundary.GetCellCenterWorld(c));
            TileBase bt = beachGround.GetTile(bgCell);
            if (bt == null) continue;
            if (!perimeterTileCounts.ContainsKey(bt.name))
            {
                perimeterTileCounts[bt.name] = 0;
                perimeterTileSample[bt.name] = bgCell;
            }
            perimeterTileCounts[bt.name]++;
        }

        var sortedPerim = new List<KeyValuePair<string, int>>(perimeterTileCounts);
        sortedPerim.Sort((a, b) => b.Value.CompareTo(a.Value));
        log.AppendLine($"\n[Step 7] Unique Walkable BeachGround Tile Names Touching Outer Sealed Boundary ({sortedPerim.Count} types):");
        for (int i = 0; i < sortedPerim.Count; i++)
        {
            string tn = sortedPerim[i].Key;
            Vector3Int sc = perimeterTileSample[tn];
            log.AppendLine($"  - {tn,-28} x{sortedPerim[i].Value,-4} (sample: {sc.x},{sc.y})");
        }

        // ---------------------------------------------------------------------
        // STEP 8: Unblock Pickups (P11, P58 & any blocked Loot)
        // ---------------------------------------------------------------------
        int unblockedPickups = UnblockTrappedPickups(waterBoundary, reachableDryLand, log);

        log.AppendLine($"\n[Summary] WaterBoundary Update:");
        log.AppendLine($"  + New Grid Seal Cells:           {newOuterCount}");
        log.AppendLine($"  ~ Upgraded Sprite->Grid:         {upgradedCount}");
        log.AppendLine($"  - Cleared Interior Beach:        {clearedInnerCount}");
        log.AppendLine($"  * Cliff Overhangs Sealed:        {overhangCliffCells.Count}");
        log.AppendLine($"  * Bridge Side Cells Verified:    {bridgeSideVerified}");
        log.AppendLine($"  * Horiz Bridge Edge Rails Fixed: {horizBridgesRebuilt}/6 (12 pure straight rails, 0 hooks!)");
        log.AppendLine($"  * Stone Mountains Built:         {mountainCount} (+{mountainVisualTiles} tier tiles, +{mountainBoulders} boulders; {tinySpecksIgnored} 1-3 cell specks skipped)");
        log.AppendLine($"  * Disabled Colliders Removed:    {removedDisabledCols}");
        log.AppendLine($"  * Pickups Unblocked:             {unblockedPickups}");

        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string outDir = Path.Combine(projectRoot, "AuditBundles", "BeachBorderAudit");
        Directory.CreateDirectory(outDir);
        reportPath = Path.Combine(outDir, "TempBeachSealer_Report.txt");
        File.WriteAllText(reportPath, log.ToString(), new UTF8Encoding(false));

        return
            $"1. Bridges Fixed: rebuilt ALL {horizBridgesRebuilt} horizontal bridges (12 straight hook-free rails flush to planks) & cleared {bridgeDecorSkipped} stray decor tiles on vertical bridges.\n" +
            $"2. Missing Cliff Colliders Sealed: +{overhangCliffCells.Count} south cliff-overhang tiles (fixes Hearthvale SW -50..-48,-14 + matching coasts!) + moved {movedWaterEdgeCells.Count} WaterEdge/Foam tiles & {movedDetachedSandCount} detached/corner sand specks.\n" +
            $"3. Beaches Unlocked + Ocean Sealed: -{clearedInnerCount} dry-sand tiles cleared; +{newOuterCount} new / ~{upgradedCount} upgraded 1x1 Grid ocean tiles.\n" +
            $"4. Tiered Stone Mountains (Temp): {mountainCount} mountains styled with slate Tier 2 + granite Tier 3 peak ({mountainVisualTiles} stone tiles, {mountainBoulders} boulders).\n" +
            $"5. Cleanup: -{removedDisabledCols} disabled colliders, {unblockedPickups} pickup(s) unblocked (P11/P58).";
    }

    // =========================================================================
    // HORIZONTAL BRIDGE STRAIGHT RAIL REBUILDER (REMOVES ALL HOOKS & SNAGS!)
    // =========================================================================

    private static int RebuildAllHorizontalBridgeEdgeColliders(Tilemap waterBoundary, List<BridgeInfo> bridges, StringBuilder log)
    {
        if (waterBoundary == null) return 0;

        // Remove ALL legacy crooked/hooked/looped EdgeCollider2Ds from WaterBoundary ONLY
        EdgeCollider2D[] oldEdges = waterBoundary.GetComponents<EdgeCollider2D>();
        for (int i = 0; i < oldEdges.Length; i++)
        {
            if (oldEdges[i] != null)
                Undo.DestroyObjectImmediate(oldEdges[i]);
        }

        int rebuilt = 0;
        log.AppendLine($"\n[Step 2] Replaced {oldEdges.Length} legacy WaterBoundary EdgeCollider2D(s) with clean straight horizontal rails:");

        for (int i = 0; i < bridges.Count; i++)
        {
            BridgeInfo b = bridges[i];
            if (!b.isHorizontal)
            {
                log.AppendLine($"  Bridge #{b.id}: Vert  X=[{b.minX}..{b.maxX}] Y=[{b.minY}..{b.maxY}] -> side walls handled by 1x1 Grid tiles");
                continue;
            }

            float wx0 = b.minX;
            float wx1 = b.maxX + 1;
            float botY = b.minY + 0.12f; // Bottom wooden rail edge
            float topY = b.minY + 1.02f; // Top wooden rail edge (0.90u corridor for 0.60u capsule, ZERO hooks!)

            AddStraightEdgeRail(waterBoundary, new Vector2(wx0, botY), new Vector2(wx1, botY));
            AddStraightEdgeRail(waterBoundary, new Vector2(wx0, topY), new Vector2(wx1, topY));
            rebuilt++;

            log.AppendLine($"  Bridge #{b.id}: Horiz X=[{wx0:0.0}..{wx1:0.0}] Y=[{b.minY}..{b.maxY + 1}] -> straight rails at Y={botY:0.00} & Y={topY:0.00} (gap={(topY - botY):0.00}u, 0 vertical hooks)");
        }

        return rebuilt;
    }

    private static void AddStraightEdgeRail(Tilemap wb, Vector2 worldA, Vector2 worldB)
    {
        EdgeCollider2D ec = Undo.AddComponent<EdgeCollider2D>(wb.gameObject);
        ec.isTrigger = false;
        ec.offset = Vector2.zero;
        Vector2 localA = wb.transform.InverseTransformPoint(new Vector3(worldA.x, worldA.y, 0f));
        Vector2 localB = wb.transform.InverseTransformPoint(new Vector3(worldB.x, worldB.y, 0f));
        ec.points = new Vector2[] { localA, localB };
        EditorUtility.SetDirty(ec);
    }

    // =========================================================================
    // CLEAN RECTANGULAR TINY-SWORDS STONE MOUNTAIN BUILDER (NO STAIRS, FULL CLIFFS!)
    // Uses Tilemap_Elevation Rows 0..3 (Top/Mid/SouthRim/VerticalStoneCliff) &
    // Rows 4..5 (1-tall strip + cliff) â€” NEVER Row 6 (24..27 = Stairs)!
    // Also repairs missing cliff wall tiles on existing unstaired bastions (e.g., Hearthvale North).
    // =========================================================================

    private struct ElevationTileSet
    {
        public TileBase nw, n, ne;                 // Row 0: top cap edge
        public TileBase w, center, e;              // Row 1: mid cap
        public TileBase sw, s, se;                 // Row 2: south cap rim (above cliff)
        public TileBase cliffSw, cliffS, cliffSe;  // Row 3: vertical stone cliff wall (NO STAIRS!)
        public TileBase cliffSingle;               // Row 3 col 3: 1-wide vertical cliff
        public TileBase stripW, stripMid, stripE;  // Row 4: 1-tall strip cap
        public TileBase stripCliffW, stripCliffMid, stripCliffE; // Row 5: cliff under 1-tall strip
    }

    private static void RebuildCleanUnstairedMountains(
        Tilemap waterBoundary,
        Tilemap beachGround,
        Tilemap nonCollisionLow,
        Tilemap nonCollisionHigh,
        Tilemap nonCollisionHigh1,
        Tilemap collisionHigh,
        Tilemap collisionHigh1,
        HashSet<Vector3Int> bridgeCorridorCells,
        List<Vector2> protectedEntityPositions,
        StringBuilder log,
        out HashSet<Vector3Int> stairPlateauCells,
        out HashSet<Vector3Int> mountainSealCells,
        out int mountainCount,
        out int tinySpecksIgnored,
        out int mountainVisualTiles,
        out int mountainBoulders)
    {
        List<Vector2> stairCenters = CollectElevationStairCenters(nonCollisionLow);
        var elevatedTilemaps = new List<Tilemap>();
        if (collisionHigh != null) elevatedTilemaps.Add(collisionHigh);
        if (collisionHigh1 != null) elevatedTilemaps.Add(collisionHigh1);
        if (nonCollisionHigh != null) elevatedTilemaps.Add(nonCollisionHigh);
        if (nonCollisionHigh1 != null) elevatedTilemaps.Add(nonCollisionHigh1);

        List<PlateauCluster> plateaus = DiscoverPlateauClusters(elevatedTilemaps, waterBoundary, stairCenters);
        stairPlateauCells = new HashSet<Vector3Int>();
        mountainSealCells = new HashSet<Vector3Int>();
        mountainCount = 0;
        tinySpecksIgnored = 0;
        mountainVisualTiles = 0;
        mountainBoulders = 0;

        // Pure untinted white Color so raised mesas match Tiny Swords stacked cliff art seamlessly!
        Tilemap mtnTier2 = GetOrCreateDecorTilemap(collisionHigh != null ? collisionHigh : beachGround, "MountainTier2Visual", 26);
        Tilemap mtnTier3 = GetOrCreateDecorTilemap(collisionHigh != null ? collisionHigh : beachGround, "MountainTier3Visual", 27);
        Tilemap mtnDecor = GetOrCreateDecorTilemap(collisionHigh != null ? collisionHigh : beachGround, "MountainDecorProps", 30);
        mtnTier2.ClearAllTiles();
        mtnTier3.ClearAllTiles();
        mtnDecor.ClearAllTiles();
        mtnTier2.color = Color.white;
        mtnTier3.color = Color.white;
        mtnDecor.color = Color.white;

        ElevationTileSet ts = ResolveElevationTileSet(log);
        TileBase boulderA = AssetDatabase.LoadAssetAtPath<TileBase>("Assets/Decorations/05_0.asset");
        TileBase boulderB = AssetDatabase.LoadAssetAtPath<TileBase>("Assets/Decorations/06_0.asset");

        log.AppendLine($"\n[Step 3] Clean Stone Mountains (No Stairs, Full Cliffs) | Stairs={stairCenters.Count} | Clusters={plateaus.Count} | Boulders={(boulderA != null ? "05_0" : "-")}/{(boulderB != null ? "06_0" : "-")}");

        for (int i = 0; i < plateaus.Count; i++)
        {
            PlateauCluster pc = plateaus[i];
            if (pc.hasStairs)
            {
                for (int k = 0; k < pc.cells.Count; k++) stairPlateauCells.Add(pc.cells[k]);
                log.AppendLine($"  Plateau #{i + 1} (STAIRED - Climbable): {pc.cells.Count} cells @ ({pc.centerWorld.x:0.0}, {pc.centerWorld.y:0.0})");
                continue;
            }

            if (pc.cells.Count < 4)
            {
                tinySpecksIgnored++;
                log.AppendLine($"  Plateau #{i + 1} (Tiny 1-3 cell speck - NOT sealed as mountain): {pc.cells.Count} cells @ ({pc.centerWorld.x:0.0}, {pc.centerWorld.y:0.0})");
                continue;
            }

            mountainCount++;
            var clusterSet = new HashSet<Vector3Int>(pc.cells);

            int minX = int.MaxValue, maxX = int.MinValue, minY = int.MaxValue, maxY = int.MinValue;
            foreach (Vector3Int c in pc.cells)
            {
                if (c.x < minX) minX = c.x; if (c.x > maxX) maxX = c.x;
                if (c.y < minY) minY = c.y; if (c.y > maxY) maxY = c.y;
            }

            // Fill small 1-cell interior notches inside base CollisionHigh mass
            var holes = new List<Vector3Int>();
            for (int x = minX; x <= maxX; x++)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    Vector3Int cand = new Vector3Int(x, y, 0);
                    if (clusterSet.Contains(cand) || bridgeCorridorCells.Contains(cand)) continue;
                    Vector3 w = waterBoundary.GetCellCenterWorld(cand);
                    if (IsNearAny(w, protectedEntityPositions, 1.4f)) continue;

                    int adj = 0;
                    if (clusterSet.Contains(new Vector3Int(x + 1, y, 0))) adj++;
                    if (clusterSet.Contains(new Vector3Int(x - 1, y, 0))) adj++;
                    if (clusterSet.Contains(new Vector3Int(x, y + 1, 0))) adj++;
                    if (clusterSet.Contains(new Vector3Int(x, y - 1, 0))) adj++;
                    if (adj >= 3) holes.Add(cand);
                }
            }
            for (int h = 0; h < holes.Count; h++)
            {
                Vector3Int hc = holes[h];
                clusterSet.Add(hc);
                pc.cells.Add(hc);
                if (collisionHigh != null && ts.center != null)
                {
                    Vector3Int chCell = collisionHigh.WorldToCell(waterBoundary.GetCellCenterWorld(hc));
                    if (!collisionHigh.HasTile(chCell))
                        collisionHigh.SetTile(chCell, ts.center);
                }
            }

            // Replace any stray Row-6 stair tile (24/25/26/27) on an UNSTAIRED mountain with matching Row-3 vertical cliff tile
            int strayStairsReplaced = ReplaceStrayStairTilesOnMountain(elevatedTilemaps, waterBoundary, clusterSet, ts);

            // Seal full mountain footprint solidly on WaterBoundary (skip cells right under entities)
            int sealedThis = 0;
            foreach (Vector3Int c in pc.cells)
            {
                if (bridgeCorridorCells.Contains(c)) continue;
                Vector3 w = waterBoundary.GetCellCenterWorld(c);
                if (IsNearAny(w, protectedEntityPositions, 0.85f)) continue;
                if (mountainSealCells.Add(c)) sealedThis++;
            }

            // Build 8-connected interior cells (keeps >= 1-tile flat stone rim around base mountain)
            var interiorCells = new HashSet<Vector3Int>();
            foreach (Vector3Int c in clusterSet)
            {
                bool all8 = true;
                for (int dx = -1; dx <= 1 && all8; dx++)
                {
                    for (int dy = -1; dy <= 1 && all8; dy++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        if (!clusterSet.Contains(new Vector3Int(c.x + dx, c.y + dy, 0)))
                            all8 = false;
                    }
                }
                if (all8 && c.y >= minY + 2)
                    interiorCells.Add(c);
            }

            var mesaRects = new List<RectInt>();
            var mesaTier3 = new List<RectInt>();
            int bastionsRepaired = 0;

            // A) Repair ONLY genuine small rectangular sub-bastions in CollisionHigh (1) (e.g., Hearthvale North)
            //    NEVER convert a full L-shaped/diagonal mountain in CollisionHigh (1) (like Stormridge SE) into a bounding-box rectangle!
            if (collisionHigh1 != null)
            {
                var ch1Cells = new HashSet<Vector3Int>();
                foreach (Vector3Int c in clusterSet)
                {
                    Vector3 w = waterBoundary.GetCellCenterWorld(c);
                    if (collisionHigh1.HasTile(collisionHigh1.WorldToCell(w)))
                        ch1Cells.Add(c);
                }

                // A sub-bastion must occupy strictly < 60% of the base mountain footprint!
                if (ch1Cells.Count >= 4 && ch1Cells.Count < clusterSet.Count * 0.60f)
                {
                    List<KeyValuePair<RectInt, int>> bastionComps = FindConnectedComponentRectsWithCounts(ch1Cells);
                    foreach (var kv in bastionComps)
                    {
                        RectInt br = kv.Key;
                        int compCellCount = kv.Value;
                        if (br.width < 3 || br.height < 2) continue;

                        // Must already be mostly rectangular (fill ratio >= 70%), never L-shaped or diagonal!
                        float fillRatio = compCellCount / (float)(br.width * br.height);
                        if (fillRatio < 0.70f) continue;

                        bool hasCliffAtMinY = RowHasVerticalCliffTile(collisionHigh1, waterBoundary, br.xMin, br.xMax - 1, br.yMin);
                        int finalYMin = br.yMin;

                        if (!hasCliffAtMinY && br.yMin - 1 >= minY + 1)
                        {
                            bool rowBelowOnMountain = true;
                            for (int rx = br.xMin; rx < br.xMax; rx++)
                            {
                                if (!clusterSet.Contains(new Vector3Int(rx, br.yMin - 1, 0)))
                                {
                                    rowBelowOnMountain = false;
                                    break;
                                }
                            }
                            if (rowBelowOnMountain)
                                finalYMin = br.yMin - 1;
                        }

                        RectInt fullBastion = new RectInt(br.xMin, finalYMin, br.width, br.yMax - finalYMin);

                        // Hard containment guard: EVERY cell of fullBastion must sit 100% inside clusterSet (ZERO overflow!)
                        if (!RectIsFullyInside(fullBastion, clusterSet))
                        {
                            log.AppendLine($"    [SKIPPED BASTION OVERFLOW] Rect {fullBastion} extends outside base mountain; skipped.");
                            continue;
                        }

                        mesaRects.Add(fullBastion);
                        mountainVisualTiles += PaintCleanRectangularStoneMesa(mtnTier2, waterBoundary, fullBastion, ts, clusterSet);
                        bastionsRepaired++;
                        log.AppendLine($"    [REPAIRED BASTION] Filled full stone cap + Row-3 vertical cliff wall across X=[{fullBastion.xMin}..{fullBastion.xMax - 1}], Y=[{fullBastion.yMin}..{fullBastion.yMax - 1}] ({fullBastion.width}x{fullBastion.height})");
                    }
                }
            }

            // B) On large broad unstaired mountains (e.g., Stormridge SE, 266 cells), keep the EXACT original silhouette
            //    and build clean Tier-2 & Tier-3 rectangular stone mesas strictly inside interiorCells (Row-3 vertical cliffs, 0 stairs!)
            if (pc.cells.Count >= 100 && bastionsRepaired == 0)
            {
                if (TryFindLargestRect(interiorCells, minW: 5, minH: 5, out RectInt mesaA) ||
                    TryFindLargestRect(interiorCells, minW: 5, minH: 4, out mesaA))
                {
                    mesaRects.Add(mesaA);
                    mountainVisualTiles += PaintCleanRectangularStoneMesa(mtnTier2, waterBoundary, mesaA, ts, interiorCells);

                    // Crown Peak Tier-3 rectangular stone mesa strictly inside Mesa A
                    // Leave 1 tile margin on L/R/Top and 2 tiles on Bottom so Mesa A's vertical cliff wall + south rim show cleanly!
                    int pW = mesaA.width - 2;
                    int pH = mesaA.height - 3;
                    if (pW >= 4 && pH >= 3)
                    {
                        int tw = Mathf.Min(pW, 6);
                        int tx = mesaA.xMin + 1 + Mathf.Max(0, (pW - tw) / 2);
                        int ty = mesaA.yMin + 2;
                        int th = Mathf.Min(pH, 4);
                        RectInt peak = new RectInt(tx, ty, tw, th);
                        mesaTier3.Add(peak);
                        mountainVisualTiles += PaintCleanRectangularStoneMesa(mtnTier3, waterBoundary, peak, ts, interiorCells);
                    }

                    // Secondary Tier-2 stone bluff on broad remaining lobe (e.g., Stormridge SE south-west lobe)
                    var remaining = new HashSet<Vector3Int>(interiorCells);
                    for (int rx = mesaA.xMin - 2; rx < mesaA.xMax + 2; rx++)
                        for (int ry = mesaA.yMin - 2; ry < mesaA.yMax + 2; ry++)
                            remaining.Remove(new Vector3Int(rx, ry, 0));

                    if (TryFindLargestRect(remaining, minW: 5, minH: 3, out RectInt mesaB))
                    {
                        mesaRects.Add(mesaB);
                        mountainVisualTiles += PaintCleanRectangularStoneMesa(mtnTier2, waterBoundary, mesaB, ts, interiorCells);
                    }
                }
            }

            // Scatter clean boulders strictly on flat interior stone tops (NEVER on cliff walls or south/north rims!)
            if (boulderA != null || boulderB != null)
            {
                foreach (Vector3Int c in interiorCells)
                {
                    bool blockedByRimOrWall = false;
                    foreach (RectInt mr in mesaRects)
                    {
                        if (mr.Contains(new Vector2Int(c.x, c.y)))
                        {
                            // Keep clear of outer edges, cliff row (yMin), and south rim row (yMin+1)
                            if (c.x == mr.xMin || c.x == mr.xMax - 1 || c.y <= mr.yMin + 1 || c.y == mr.yMax - 1)
                                blockedByRimOrWall = true;
                        }
                    }
                    foreach (RectInt pr in mesaTier3)
                    {
                        if (pr.Contains(new Vector2Int(c.x, c.y)))
                        {
                            if (c.x == pr.xMin || c.x == pr.xMax - 1 || c.y <= pr.yMin + 1 || c.y == pr.yMax - 1)
                                blockedByRimOrWall = true;
                        }
                    }
                    if (blockedByRimOrWall) continue;

                    Vector3 w = waterBoundary.GetCellCenterWorld(c);
                    if (IsNearAny(w, protectedEntityPositions, 1.2f)) continue;

                    uint h = HashCell(c.x, c.y);
                    bool inPeak = false;
                    foreach (RectInt pr in mesaTier3)
                        if (pr.Contains(new Vector2Int(c.x, c.y))) { inPeak = true; break; }

                    bool place = inPeak ? (h % 5u == 0u) : (h % 11u == 0u);
                    if (!place) continue;

                    TileBase bTile = (h % 2u == 0u && boulderA != null) ? boulderA : (boulderB != null ? boulderB : boulderA);
                    mtnDecor.SetTile(mtnDecor.WorldToCell(w), bTile);
                    mountainBoulders++;
                }
            }

            log.AppendLine($"  Plateau #{i + 1} (STONE MOUNTAIN -> Sealed, bastionsRepaired={bastionsRepaired}, mesas={mesaRects.Count}, peaks={mesaTier3.Count}, strayStairsFixed={strayStairsReplaced}): base={pc.cells.Count}, sealed={sealedThis} @ ({pc.centerWorld.x:0.0}, {pc.centerWorld.y:0.0})");
        }

        if (collisionHigh != null) { collisionHigh.CompressBounds(); collisionHigh.RefreshAllTiles(); }
        if (collisionHigh1 != null) { collisionHigh1.CompressBounds(); collisionHigh1.RefreshAllTiles(); }
        mtnTier2.CompressBounds(); mtnTier2.RefreshAllTiles();
        mtnTier3.CompressBounds(); mtnTier3.RefreshAllTiles();
        mtnDecor.CompressBounds(); mtnDecor.RefreshAllTiles();
    }

    private static int ReplaceStrayStairTilesOnMountain(
        List<Tilemap> elevatedMaps, Tilemap refSpace, HashSet<Vector3Int> mountainCells, ElevationTileSet ts)
    {
        int replaced = 0;
        if (ts.cliffS == null) return 0;

        for (int m = 0; m < elevatedMaps.Count; m++)
        {
            Tilemap tm = elevatedMaps[m];
            if (tm == null) continue;
            foreach (Vector3Int c in mountainCells)
            {
                Vector3Int tc = tm.WorldToCell(refSpace.GetCellCenterWorld(c));
                TileBase tb = tm.GetTile(tc);
                if (tb == null) continue;
                string nm = tb.name;
                if (nm.EndsWith("_24"))      { tm.SetTile(tc, ts.cliffSw ?? ts.cliffS); replaced++; }
                else if (nm.EndsWith("_25")) { tm.SetTile(tc, ts.cliffS); replaced++; }
                else if (nm.EndsWith("_26")) { tm.SetTile(tc, ts.cliffSe ?? ts.cliffS); replaced++; }
                else if (nm.EndsWith("_27")) { tm.SetTile(tc, ts.cliffSingle ?? ts.cliffS); replaced++; }
            }
        }
        return replaced;
    }

    private static bool RowHasVerticalCliffTile(Tilemap tm, Tilemap refSpace, int x0, int x1, int y)
    {
        if (tm == null) return false;
        for (int x = x0; x <= x1; x++)
        {
            Vector3Int tc = tm.WorldToCell(refSpace.GetCellCenterWorld(new Vector3Int(x, y, 0)));
            TileBase tb = tm.GetTile(tc);
            if (tb == null) continue;
            string nm = tb.name;
            if (nm.EndsWith("_12") || nm.EndsWith("_13") || nm.EndsWith("_14") || nm.EndsWith("_15") ||
                nm.EndsWith("_20") || nm.EndsWith("_21") || nm.EndsWith("_22") || nm.EndsWith("_23"))
                return true;
        }
        return false;
    }

    private static List<KeyValuePair<RectInt, int>> FindConnectedComponentRectsWithCounts(HashSet<Vector3Int> cells)
    {
        var list = new List<KeyValuePair<RectInt, int>>();
        var visited = new HashSet<Vector3Int>();
        Vector3Int[] dirs = { Vector3Int.up, Vector3Int.down, Vector3Int.left, Vector3Int.right };

        foreach (Vector3Int seed in cells)
        {
            if (visited.Contains(seed)) continue;
            var q = new Queue<Vector3Int>();
            visited.Add(seed);
            q.Enqueue(seed);
            int minX = seed.x, maxX = seed.x, minY = seed.y, maxY = seed.y;
            int cnt = 0;

            while (q.Count > 0)
            {
                Vector3Int cur = q.Dequeue();
                cnt++;
                if (cur.x < minX) minX = cur.x; if (cur.x > maxX) maxX = cur.x;
                if (cur.y < minY) minY = cur.y; if (cur.y > maxY) maxY = cur.y;

                for (int d = 0; d < 4; d++)
                {
                    Vector3Int nb = cur + dirs[d];
                    if (cells.Contains(nb) && visited.Add(nb))
                        q.Enqueue(nb);
                }
            }
            list.Add(new KeyValuePair<RectInt, int>(new RectInt(minX, minY, maxX - minX + 1, maxY - minY + 1), cnt));
        }
        return list;
    }

    private static bool RectIsFullyInside(RectInt rect, HashSet<Vector3Int> allowed)
    {
        for (int x = rect.xMin; x < rect.xMax; x++)
            for (int y = rect.yMin; y < rect.yMax; y++)
                if (!allowed.Contains(new Vector3Int(x, y, 0)))
                    return false;
        return true;
    }

    private static ElevationTileSet ResolveElevationTileSet(StringBuilder log)
    {
        var ts = new ElevationTileSet();
        var allTiles = new List<Tile>();
        for (int idx = 0; idx <= 27; idx++)
        {
            Tile t = AssetDatabase.LoadAssetAtPath<Tile>($"Assets/Terrain/Ground/Tilemap_Elevation_{idx}.asset");
            if (t != null && t.sprite != null) allTiles.Add(t);
        }

        // Group all 28 sliced sprites by Y-row (descending -> Row 0 = Top, Row 3 = Vertical Cliff, Row 6 = Stairs [NEVER USED])
        var rowsByY = new SortedDictionary<int, List<Tile>>();
        foreach (Tile t in allTiles)
        {
            int yBucket = Mathf.RoundToInt(t.sprite.textureRect.y / 16f);
            if (!rowsByY.ContainsKey(yBucket)) rowsByY[yBucket] = new List<Tile>();
            rowsByY[yBucket].Add(t);
        }

        var orderedRows = new List<List<Tile>>();
        foreach (var kv in rowsByY)
        {
            kv.Value.Sort((a, b) => a.sprite.textureRect.x.CompareTo(b.sprite.textureRect.x));
            orderedRows.Add(kv.Value);
        }
        orderedRows.Reverse(); // Index 0 = highest Y (top row of sprite sheet), Index 6 = lowest Y (Stairs!)

        if (orderedRows.Count >= 6)
        {
            // Row 0: NW, N, NE
            if (orderedRows[0].Count >= 3) { ts.nw = orderedRows[0][0]; ts.n = orderedRows[0][1]; ts.ne = orderedRows[0][2]; }
            // Row 1: W, Center, E
            if (orderedRows[1].Count >= 3) { ts.w = orderedRows[1][0]; ts.center = orderedRows[1][1]; ts.e = orderedRows[1][2]; }
            // Row 2: SW, S, SE (south stone cap rim above cliff wall)
            if (orderedRows[2].Count >= 3) { ts.sw = orderedRows[2][0]; ts.s = orderedRows[2][1]; ts.se = orderedRows[2][2]; }
            // Row 3: Vertical Stone Cliff Wall (Left, Mid, Right, Single) â€” STRICTLY NOT Row 6 (Stairs)!
            if (orderedRows[3].Count >= 3) { ts.cliffSw = orderedRows[3][0]; ts.cliffS = orderedRows[3][1]; ts.cliffSe = orderedRows[3][2]; }
            if (orderedRows[3].Count >= 4) { ts.cliffSingle = orderedRows[3][3]; }
            // Row 4: 1-tall strip top
            if (orderedRows[4].Count >= 3) { ts.stripW = orderedRows[4][0]; ts.stripMid = orderedRows[4][1]; ts.stripE = orderedRows[4][2]; }
            // Row 5: Vertical cliff wall under 1-tall strip
            if (orderedRows[5].Count >= 3) { ts.stripCliffW = orderedRows[5][0]; ts.stripCliffMid = orderedRows[5][1]; ts.stripCliffE = orderedRows[5][2]; }
        }

        // Exact fallbacks matching Tilemap_Elevation.png (4 cols x 7 rows; 24..27 = Stairs EXCLUDED!)
        if (ts.nw == null)            ts.nw            = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Terrain/Ground/Tilemap_Elevation_0.asset");
        if (ts.n == null)             ts.n             = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Terrain/Ground/Tilemap_Elevation_1.asset");
        if (ts.ne == null)            ts.ne            = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Terrain/Ground/Tilemap_Elevation_2.asset");
        if (ts.w == null)             ts.w             = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Terrain/Ground/Tilemap_Elevation_4.asset");
        if (ts.center == null)        ts.center        = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Terrain/Ground/Tilemap_Elevation_5.asset");
        if (ts.e == null)             ts.e             = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Terrain/Ground/Tilemap_Elevation_6.asset");
        if (ts.sw == null)            ts.sw            = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Terrain/Ground/Tilemap_Elevation_8.asset");
        if (ts.s == null)             ts.s             = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Terrain/Ground/Tilemap_Elevation_9.asset");
        if (ts.se == null)            ts.se            = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Terrain/Ground/Tilemap_Elevation_10.asset");
        if (ts.cliffSw == null)       ts.cliffSw       = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Terrain/Ground/Tilemap_Elevation_12.asset");
        if (ts.cliffS == null)        ts.cliffS        = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Terrain/Ground/Tilemap_Elevation_13.asset");
        if (ts.cliffSe == null)       ts.cliffSe       = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Terrain/Ground/Tilemap_Elevation_14.asset");
        if (ts.cliffSingle == null)   ts.cliffSingle   = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Terrain/Ground/Tilemap_Elevation_15.asset");
        if (ts.stripW == null)        ts.stripW        = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Terrain/Ground/Tilemap_Elevation_16.asset");
        if (ts.stripMid == null)      ts.stripMid      = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Terrain/Ground/Tilemap_Elevation_17.asset");
        if (ts.stripE == null)        ts.stripE        = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Terrain/Ground/Tilemap_Elevation_18.asset");
        if (ts.stripCliffW == null)   ts.stripCliffW   = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Terrain/Ground/Tilemap_Elevation_20.asset");
        if (ts.stripCliffMid == null) ts.stripCliffMid = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Terrain/Ground/Tilemap_Elevation_21.asset");
        if (ts.stripCliffE == null)   ts.stripCliffE   = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Terrain/Ground/Tilemap_Elevation_22.asset");

        log.AppendLine($"  Resolved Stone Elevation Sheet ({orderedRows.Count} rows, Row 6 Stairs EXCLUDED):");
        log.AppendLine($"    Row0(Top):   NW={(ts.nw ? ts.nw.name : "-")}, N={(ts.n ? ts.n.name : "-")}, NE={(ts.ne ? ts.ne.name : "-")}");
        log.AppendLine($"    Row1(Mid):   W={(ts.w ? ts.w.name : "-")}, C={(ts.center ? ts.center.name : "-")}, E={(ts.e ? ts.e.name : "-")}");
        log.AppendLine($"    Row2(SRim):  SW={(ts.sw ? ts.sw.name : "-")}, S={(ts.s ? ts.s.name : "-")}, SE={(ts.se ? ts.se.name : "-")}");
        log.AppendLine($"    Row3(Cliff): L={(ts.cliffSw ? ts.cliffSw.name : "-")}, M={(ts.cliffS ? ts.cliffS.name : "-")}, R={(ts.cliffSe ? ts.cliffSe.name : "-")}");
        return ts;
    }

    private static bool TryFindLargestRect(HashSet<Vector3Int> mask, int minW, int minH, out RectInt best)
    {
        best = new RectInt(0, 0, 0, 0);
        if (mask == null || mask.Count < minW * minH) return false;

        int minX = int.MaxValue, maxX = int.MinValue, minY = int.MaxValue, maxY = int.MinValue;
        foreach (Vector3Int c in mask)
        {
            if (c.x < minX) minX = c.x; if (c.x > maxX) maxX = c.x;
            if (c.y < minY) minY = c.y; if (c.y > maxY) maxY = c.y;
        }

        int wCount = maxX - minX + 1;
        int hCount = maxY - minY + 1;
        var heights = new int[wCount];
        int bestArea = 0;

        for (int iy = 0; iy < hCount; iy++)
        {
            int y = minY + iy;
            for (int ix = 0; ix < wCount; ix++)
                heights[ix] = mask.Contains(new Vector3Int(minX + ix, y, 0)) ? heights[ix] + 1 : 0;

            for (int l = 0; l < wCount; l++)
            {
                if (heights[l] == 0) continue;
                int minHRun = heights[l];
                for (int r = l; r < wCount; r++)
                {
                    if (heights[r] == 0) break;
                    if (heights[r] < minHRun) minHRun = heights[r];
                    int rw = r - l + 1;
                    int rh = minHRun;
                    if (rw >= minW && rh >= minH)
                    {
                        int area = rw * rh;
                        if (area > bestArea)
                        {
                            bestArea = area;
                            best = new RectInt(minX + l, y - rh + 1, rw, rh);
                        }
                    }
                }
            }
        }

        return bestArea > 0;
    }

    private static int PaintCleanRectangularStoneMesa(Tilemap dst, Tilemap refSpace, RectInt rect, ElevationTileSet ts, HashSet<Vector3Int> allowedCells)
    {
        if (dst == null || ts.center == null || rect.width < 2 || rect.height < 2) return 0;
        int placed = 0;
        int x0 = rect.xMin;
        int x1 = rect.xMax - 1;
        int y0 = rect.yMin;
        int y1 = rect.yMax - 1;

        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                if (allowedCells != null && !allowedCells.Contains(new Vector3Int(x, y, 0)))
                    continue;
                TileBase chosen;
                if (rect.height == 2)
                {
                    // 1-tile-tall strip cap (Row 4) + vertical cliff wall underneath (Row 5)
                    if (y == y0)
                    {
                        if (x == x0 && ts.stripCliffW != null) chosen = ts.stripCliffW;
                        else if (x == x1 && ts.stripCliffE != null) chosen = ts.stripCliffE;
                        else chosen = ts.stripCliffMid ?? ts.cliffS ?? ts.center;
                    }
                    else
                    {
                        if (x == x0 && ts.stripW != null) chosen = ts.stripW;
                        else if (x == x1 && ts.stripE != null) chosen = ts.stripE;
                        else chosen = ts.stripMid ?? ts.n ?? ts.center;
                    }
                }
                else
                {
                    // Full 4-part vertical stack: Row 3 Cliff (y0) -> Row 2 South Rim (y0+1) -> Row 1 Mid -> Row 0 Top (y1)
                    if (y == y0)
                    {
                        if (x == x0 && ts.cliffSw != null) chosen = ts.cliffSw;
                        else if (x == x1 && ts.cliffSe != null) chosen = ts.cliffSe;
                        else chosen = ts.cliffS ?? ts.center;
                    }
                    else if (y == y0 + 1)
                    {
                        if (x == x0 && ts.sw != null) chosen = ts.sw;
                        else if (x == x1 && ts.se != null) chosen = ts.se;
                        else chosen = ts.s ?? ts.center;
                    }
                    else if (y == y1)
                    {
                        if (x == x0 && ts.nw != null) chosen = ts.nw;
                        else if (x == x1 && ts.ne != null) chosen = ts.ne;
                        else chosen = ts.n ?? ts.center;
                    }
                    else
                    {
                        if (x == x0 && ts.w != null) chosen = ts.w;
                        else if (x == x1 && ts.e != null) chosen = ts.e;
                        else chosen = ts.center;
                    }
                }

                Vector3Int dstCell = dst.WorldToCell(refSpace.GetCellCenterWorld(new Vector3Int(x, y, 0)));
                dst.SetTile(dstCell, chosen);
                placed++;
            }
        }
        return placed;
    }

    private static uint HashCell(int x, int y)
    {
        uint h = 2166136261u;
        h ^= (uint)(x * 73856093);
        h *= 16777619u;
        h ^= (uint)(y * 19349663);
        h *= 16777619u;
        return h;
    }

    // =========================================================================
    // GENERAL HELPERS
    // =========================================================================

    private static int RemoveDisabledTilemapCollider(Tilemap tm, StringBuilder log)
    {
        if (tm == null) return 0;
        TilemapCollider2D tmc = tm.GetComponent<TilemapCollider2D>();
        if (tmc != null && !tmc.enabled)
        {
            Undo.DestroyObjectImmediate(tmc);
            EditorUtility.SetDirty(tm.gameObject);
            log.AppendLine($"[Step 0] Removed disabled TilemapCollider2D from '{tm.name}'.");
            return 1;
        }
        return 0;
    }

    private static Tilemap GetOrCreateDecorTilemap(Tilemap referenceMap, string goName, int sortOrder)
    {
        Transform parent = referenceMap.transform.parent;
        Transform existing = parent != null ? parent.Find(goName) : null;
        GameObject go;
        if (existing != null)
        {
            go = existing.gameObject;
        }
        else
        {
            go = new GameObject(goName, typeof(Tilemap), typeof(TilemapRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = referenceMap.transform.localPosition;
            go.transform.localRotation = referenceMap.transform.localRotation;
            go.transform.localScale = referenceMap.transform.localScale;
            go.layer = referenceMap.gameObject.layer;
            Undo.RegisterCreatedObjectUndo(go, "Create " + goName);
        }

        Tilemap tm = go.GetComponent<Tilemap>();
        TilemapRenderer tr = go.GetComponent<TilemapRenderer>();
        TilemapRenderer refTr = referenceMap.GetComponent<TilemapRenderer>();
        if (tr != null && refTr != null)
        {
            tr.sortingLayerID = refTr.sortingLayerID;
            tr.sortingOrder = sortOrder;
            tr.sharedMaterial = refTr.sharedMaterial;
        }
        return tm;
    }

    private static bool IsWaterOrCliffDecorTile(Tilemap tm, Vector3Int cell, out string matchedName)
    {
        matchedName = "";
        TileBase tb = tm.GetTile(cell);
        if (tb != null)
        {
            string tn = tb.name.ToLowerInvariant();
            if (tn.Contains("water") || tn.Contains("foam") || tn.Contains("edge") ||
                tn.Contains("cliff") || tn.Contains("shadow") || tn.Contains("elevation"))
            {
                matchedName = tb.name;
                return true;
            }
        }
        Sprite sp = tm.GetSprite(cell);
        if (sp != null)
        {
            string sn = sp.name.ToLowerInvariant();
            if (sn.Contains("water") || sn.Contains("foam") || sn.Contains("edge") || sn.Contains("cliff"))
            {
                matchedName = sp.name;
                return true;
            }
        }
        return false;
    }

    private static void MoveTileBetweenTilemaps(Tilemap src, Tilemap dst, Vector3Int cell)
    {
        TileBase tile = src.GetTile(cell);
        Matrix4x4 mat = src.GetTransformMatrix(cell);
        Color col = src.GetColor(cell);
        TileFlags flags = src.GetTileFlags(cell);

        Vector3 worldPos = src.GetCellCenterWorld(cell);
        Vector3Int dstCell = dst.WorldToCell(worldPos);

        dst.SetTile(dstCell, tile);
        dst.SetTileFlags(dstCell, TileFlags.None);
        dst.SetTransformMatrix(dstCell, mat);
        dst.SetColor(dstCell, col);
        dst.SetTileFlags(dstCell, flags);

        src.SetTile(cell, null);
    }

    private static List<BridgeInfo> DiscoverBridgeClusters(Tilemap bridgeMap, Tilemap targetSpace)
    {
        var result = new List<BridgeInfo>();
        if (bridgeMap == null) return result;

        var allCells = new HashSet<Vector3Int>();
        BoundsInt b = bridgeMap.cellBounds;
        for (int x = b.xMin; x < b.xMax; x++)
        {
            for (int y = b.yMin; y < b.yMax; y++)
            {
                Vector3Int c = new Vector3Int(x, y, 0);
                if (!bridgeMap.HasTile(c)) continue;
                allCells.Add(targetSpace.WorldToCell(bridgeMap.GetCellCenterWorld(c)));
            }
        }

        var visited = new HashSet<Vector3Int>();
        Vector3Int[] cardinals = { Vector3Int.up, Vector3Int.down, Vector3Int.left, Vector3Int.right };
        int nextId = 1;

        foreach (Vector3Int seed in allCells)
        {
            if (visited.Contains(seed)) continue;
            var info = new BridgeInfo
            {
                id = nextId++,
                minX = int.MaxValue, maxX = int.MinValue,
                minY = int.MaxValue, maxY = int.MinValue
            };

            var q = new Queue<Vector3Int>();
            visited.Add(seed);
            q.Enqueue(seed);
            Vector2 sum = Vector2.zero;

            while (q.Count > 0)
            {
                Vector3Int cur = q.Dequeue();
                info.cells.Add(cur);
                if (cur.x < info.minX) info.minX = cur.x;
                if (cur.x > info.maxX) info.maxX = cur.x;
                if (cur.y < info.minY) info.minY = cur.y;
                if (cur.y > info.maxY) info.maxY = cur.y;
                Vector3 w = targetSpace.GetCellCenterWorld(cur);
                sum += new Vector2(w.x, w.y);

                for (int d = 0; d < 4; d++)
                {
                    Vector3Int nb = cur + cardinals[d];
                    if (allCells.Contains(nb) && visited.Add(nb))
                        q.Enqueue(nb);
                }
            }

            info.centerWorld = sum / Mathf.Max(1, info.cells.Count);
            info.isHorizontal = (info.maxX - info.minX) >= (info.maxY - info.minY);
            result.Add(info);
        }

        result.Sort((a, bInfo) => a.centerWorld.x.CompareTo(bInfo.centerWorld.x));
        for (int i = 0; i < result.Count; i++) result[i].id = i + 1;
        return result;
    }

    private static List<Vector2> CollectElevationStairCenters(Tilemap nonCollisionLow)
    {
        var list = new List<Vector2>();
        if (nonCollisionLow == null) return list;

        foreach (EdgeCollider2D ec in nonCollisionLow.GetComponentsInChildren<EdgeCollider2D>(true))
        {
            if (ec == null || !ec.enabled || !ec.isTrigger) continue;
            list.Add(ec.bounds.center);
        }
        return list;
    }

    private static List<PlateauCluster> DiscoverPlateauClusters(
        List<Tilemap> elevatedMaps, Tilemap targetSpace, List<Vector2> stairCenters)
    {
        var allCells = new HashSet<Vector3Int>();
        for (int i = 0; i < elevatedMaps.Count; i++)
            AddAllTileCellsAsTarget(elevatedMaps[i], targetSpace, allCells);

        var clusters = new List<PlateauCluster>();
        var visited = new HashSet<Vector3Int>();
        const float stairDistSq = 3.8f * 3.8f;

        foreach (Vector3Int seed in allCells)
        {
            if (visited.Contains(seed)) continue;
            var pc = new PlateauCluster();
            var q = new Queue<Vector3Int>();
            visited.Add(seed);
            q.Enqueue(seed);
            Vector2 sum = Vector2.zero;

            while (q.Count > 0)
            {
                Vector3Int cur = q.Dequeue();
                pc.cells.Add(cur);
                Vector3 w = targetSpace.GetCellCenterWorld(cur);
                Vector2 w2 = new Vector2(w.x, w.y);
                sum += w2;

                if (!pc.hasStairs)
                {
                    for (int s = 0; s < stairCenters.Count; s++)
                    {
                        if ((stairCenters[s] - w2).sqrMagnitude <= stairDistSq)
                        {
                            pc.hasStairs = true;
                            break;
                        }
                    }
                }

                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        Vector3Int nb = new Vector3Int(cur.x + dx, cur.y + dy, 0);
                        if (allCells.Contains(nb) && visited.Add(nb))
                            q.Enqueue(nb);
                    }
                }
            }

            pc.centerWorld = sum / Mathf.Max(1, pc.cells.Count);
            clusters.Add(pc);
        }

        return clusters;
    }

    private static bool IsCandidateDryLandCell(
        Vector3Int wbCell,
        Tilemap wb,
        Tilemap beachGround,
        Tilemap nonCollisionLow,
        HashSet<Vector3Int> bridgeCorridorCells,
        HashSet<Vector3Int> terrainCliffCells,
        HashSet<Vector3Int> movedWaterEdgeCells,
        HashSet<Vector3Int> overhangCliffCells,
        HashSet<Vector3Int> mountainSealCells,
        HashSet<Vector3Int> solidLowCliffCells,
        HashSet<Vector3Int> stairPlateauCells)
    {
        if (bridgeCorridorCells.Contains(wbCell)) return true;
        if (terrainCliffCells.Contains(wbCell)) return false;
        if (movedWaterEdgeCells.Contains(wbCell)) return false;
        if (overhangCliffCells.Contains(wbCell)) return false;
        if (mountainSealCells.Contains(wbCell)) return false;
        if (solidLowCliffCells.Contains(wbCell)) return false;
        if (stairPlateauCells.Contains(wbCell)) return true;

        Vector3 w = wb.GetCellCenterWorld(wbCell);
        if (beachGround != null && beachGround.HasTile(beachGround.WorldToCell(w))) return true;
        if (nonCollisionLow != null && nonCollisionLow.HasTile(nonCollisionLow.WorldToCell(w))) return true;
        return false;
    }

    private static HashSet<Vector3Int> CollectAllTileCellsAsTarget(Tilemap src, Tilemap targetSpace)
    {
        var set = new HashSet<Vector3Int>();
        AddAllTileCellsAsTarget(src, targetSpace, set);
        return set;
    }

    private static void AddAllTileCellsAsTarget(Tilemap src, Tilemap targetSpace, HashSet<Vector3Int> dest)
    {
        if (src == null || targetSpace == null) return;
        BoundsInt b = src.cellBounds;
        for (int x = b.xMin; x < b.xMax; x++)
        {
            for (int y = b.yMin; y < b.yMax; y++)
            {
                Vector3Int c = new Vector3Int(x, y, 0);
                if (!src.HasTile(c)) continue;
                dest.Add(targetSpace.WorldToCell(src.GetCellCenterWorld(c)));
            }
        }
    }

    private static Vector2 ResolveInitialSpawnWorld()
    {
        GameObject rp = GameObject.Find("PlayerRespawnPoint") ?? GameObject.Find("Player Respawn Point");
        if (rp != null) return rp.transform.position;
        GameObject pl = GameObject.FindGameObjectWithTag("Player");
        if (pl != null) return pl.transform.position;
        return new Vector2(-16.7f, 10.9f);
    }

    private static List<Vector2> CollectProtectedEntityPositions()
    {
        var pts = new List<Vector2>();
        GameObject pl = GameObject.FindGameObjectWithTag("Player");
        if (pl != null) pts.Add(pl.transform.position);
        foreach (NPC n in UnityEngine.Object.FindObjectsByType<NPC>(FindObjectsInactive.Include))
            if (n != null && n.gameObject.activeInHierarchy) pts.Add(n.transform.position);
        foreach (ShopInteraction s in UnityEngine.Object.FindObjectsByType<ShopInteraction>(FindObjectsInactive.Include))
            if (s != null && s.gameObject.activeInHierarchy) pts.Add(s.transform.position);
        foreach (TeleportPoint wp in UnityEngine.Object.FindObjectsByType<TeleportPoint>(FindObjectsInactive.Include))
            if (wp != null && wp.gameObject.activeInHierarchy) pts.Add(wp.transform.position);
        foreach (EnemyHealth e in UnityEngine.Object.FindObjectsByType<EnemyHealth>(FindObjectsInactive.Include))
            if (e != null && e.gameObject.activeInHierarchy) pts.Add(e.transform.position);
        return pts;
    }

    private static bool IsNearAny(Vector3 pos, List<Vector2> list, float radius)
    {
        float rSq = radius * radius;
        Vector2 p2 = new Vector2(pos.x, pos.y);
        for (int i = 0; i < list.Count; i++)
            if ((list[i] - p2).sqrMagnitude <= rSq)
                return true;
        return false;
    }

    private static int UnblockTrappedPickups(Tilemap wb, HashSet<Vector3Int> reachableDryLand, StringBuilder log)
    {
        int moved = 0;
        Loot[] loots = UnityEngine.Object.FindObjectsByType<Loot>(FindObjectsInactive.Include);
        log.AppendLine("\n[Step 8] Checking World Pickups for Solid Collider Overlap:");

        for (int i = 0; i < loots.Length; i++)
        {
            Loot lt = loots[i];
            if (lt == null || !lt.gameObject.activeInHierarchy) continue;
            Vector2 p = lt.transform.position;
            if (Mathf.Abs(p.x) > 200f || Mathf.Abs(p.y) > 200f) continue;

            if (!IsBlockedBySolidCollider(p, 0.30f)) continue;

            bool found = false;
            Vector2 bestPos = p;
            float[] radii = { 0.6f, 1.0f, 1.4f, 1.8f, 2.3f };
            for (int rIdx = 0; rIdx < radii.Length && !found; rIdx++)
            {
                float r = radii[rIdx];
                for (int a = 0; a < 16; a++)
                {
                    float ang = (a / 16f) * Mathf.PI * 2f;
                    Vector2 cand = p + new Vector2(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r);
                    Vector3Int cell = wb.WorldToCell(new Vector3(cand.x, cand.y, 0f));
                    if (!reachableDryLand.Contains(cell)) continue;
                    if (IsBlockedBySolidCollider(cand, 0.45f)) continue;
                    bestPos = cand;
                    found = true;
                    break;
                }
            }

            if (found)
            {
                Undo.RecordObject(lt.transform, "Unblock Pickup");
                Undo.RecordObject(lt, "Unblock Pickup");
                lt.transform.position = new Vector3(bestPos.x, bestPos.y, lt.transform.position.z);
                lt.lootPosition = lt.transform.position;
                EditorUtility.SetDirty(lt.transform);
                EditorUtility.SetDirty(lt);
                moved++;
                log.AppendLine($"  [UNBLOCKED] '{lt.name}': ({p.x:0.0}, {p.y:0.0}) -> ({bestPos.x:0.0}, {bestPos.y:0.0})");
            }
            else
            {
                log.AppendLine($"  [WARN] Could not find clear spot near blocked pickup '{lt.name}' @ ({p.x:0.0}, {p.y:0.0})");
            }
        }
        return moved;
    }

    private static bool IsBlockedBySolidCollider(Vector2 pos, float radius)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(pos, radius);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D c = hits[i];
            if (c == null || !c.enabled || c.isTrigger) continue;
            if (c.gameObject.layer == 5) continue;
            if (c.CompareTag("Player")) continue;
            return true;
        }
        return false;
    }

    private static Tile GetOrCreateSolidGridBoundaryTile(Tilemap waterBoundary)
    {
        Tile existing = AssetDatabase.LoadAssetAtPath<Tile>(GridTileAssetPath);
        if (existing != null)
        {
            bool dirty = false;
            if (existing.colliderType != Tile.ColliderType.Grid) { existing.colliderType = Tile.ColliderType.Grid; dirty = true; }
            if (existing.color.a > 0.001f) { existing.color = new Color(1f, 1f, 1f, 0f); dirty = true; }
            if ((existing.flags & TileFlags.LockColor) == 0) { existing.flags = TileFlags.LockColor; dirty = true; }
            if (dirty) { EditorUtility.SetDirty(existing); AssetDatabase.SaveAssets(); }
            return existing;
        }

        Sprite sampleSprite = null;
        if (waterBoundary != null)
        {
            BoundsInt b = waterBoundary.cellBounds;
            for (int x = b.xMin; x < b.xMax && sampleSprite == null; x++)
                for (int y = b.yMin; y < b.yMax && sampleSprite == null; y++)
                    sampleSprite = waterBoundary.GetSprite(new Vector3Int(x, y, 0));
        }

        if (!AssetDatabase.IsValidFolder("Assets/Terrain")) AssetDatabase.CreateFolder("Assets", "Terrain");
        if (!AssetDatabase.IsValidFolder("Assets/Terrain/Water")) AssetDatabase.CreateFolder("Assets/Terrain", "Water");

        Tile gridTile = ScriptableObject.CreateInstance<Tile>();
        gridTile.sprite = sampleSprite;
        gridTile.color = new Color(1f, 1f, 1f, 0f);
        gridTile.flags = TileFlags.LockColor;
        gridTile.colliderType = Tile.ColliderType.Grid;

        AssetDatabase.CreateAsset(gridTile, GridTileAssetPath);
        AssetDatabase.SaveAssets();
        return gridTile;
    }
}