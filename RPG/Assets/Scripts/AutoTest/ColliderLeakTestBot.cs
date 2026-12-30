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
/// Full-Map Autonomous Play-Mode Boundary & Reachability Verification Bot for DUNGEON CHRONICLES.
/// - Starts BlueWarrior at the real initial PlayerRespawnPoint.
/// - Runs a fine 0.5-unit Physics2D.CircleCast BFS across the ENTIRE world (passes cleanly through all 1.4u+ bridges!).
/// - Verifies ALL 7 Islands (reachability from spawn + N/S/E/W perimeter leaks + unsealed outer edges).
/// - Auto-discovers and verifies ALL Bridge crossings in the scene (reachability + guardrail solidity).
/// - Physically walks BlueWarrior to every Island's outermost reachable shoreline AND to any leak point so you can watch live!
/// </summary>
public class ColliderLeakTestBot : MonoBehaviour
{
    public static ColliderLeakTestBot Instance { get; private set; }

    private const float WalkSpeed = 8.0f;
    private const float BfsStep = 0.5f;
    private const float PlayerProbeRadius = 0.22f;
    private static readonly Vector2 FeetOffset = new Vector2(0f, -0.35f);

    private float startTime;
    private int criticalFailCount;
    private int passCount;
    private int warnCount;

    private readonly List<string> reportLines = new List<string>(512);
    private readonly List<string> summaryRows = new List<string>(32);
    private readonly Queue<string> hudFeed = new Queue<string>(4);

    // Tilemap groups
    private readonly List<Tilemap> floorTilemaps = new List<Tilemap>();
    private readonly List<Tilemap> bridgeTilemaps = new List<Tilemap>();
    private readonly List<Tilemap> terrainCliffTilemaps = new List<Tilemap>();
    private Tilemap beachGroundMap;

    // 0.5u Reachability BFS from real PlayerRespawnPoint
    private readonly HashSet<Vector2Int> reachableCells = new HashSet<Vector2Int>();
    private readonly Dictionary<Vector2Int, Vector2Int> bfsParent = new Dictionary<Vector2Int, Vector2Int>();
    private Vector2Int spawnCell;

    // Live Player refs
    private GameObject playerObj;
    private Rigidbody2D playerRb;
    private Player_Movement playerMove;
    private readonly HashSet<Collider2D> playerColliders = new HashSet<Collider2D>();
    private readonly List<Behaviour> disabledEnemyBehaviours = new List<Behaviour>();

    // Live HUD
    private TMP_Text hudHeaderText;
    private TMP_Text hudStepText;
    private TMP_Text hudFeedText;

    private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    private static string ActiveFlagFile => Path.Combine(ProjectRoot, "Library", "AutoTestBackup", "collider_test_active.txt");
    private static string ReportsDir => Path.Combine(ProjectRoot, "AuditBundles", "ColliderLeakTest");

    private class BridgeCluster
    {
        public int id;
        public List<Vector2> tiles = new List<Vector2>();
        public Vector2 center;
        public bool isHorizontal;
    }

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

        GameObject go = new GameObject("__ColliderLeakTestBot");
        DontDestroyOnLoad(go);
        go.AddComponent<ColliderLeakTestBot>();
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
        startTime = Time.unscaledTime;
        BuildHudBanner();
        StartCoroutine(RunFullMapBoundaryVerification());
    }

    private void OnDestroy()
    {
        RestoreEnemyBehaviours();
        if (playerMove != null) playerMove.enabled = true;
        if (Instance == this) Instance = null;
    }

    // =========================================================================
    // MASTER FULL-MAP BOUNDARY VERIFICATION (ALL 7 ISLANDS + ALL BRIDGES + GLOBAL LEAKS)
    // =========================================================================

    private IEnumerator RunFullMapBoundaryVerification()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        LogInfo($"=== FULL-MAP COLLIDER & BOUNDARY VERIFICATION BOT (Scene: {sceneName}) ===");
        UpdateStep("Waiting for scene physics & PlayerRespawnPoint...");

        yield return WaitForGameplayReady();
        if (playerObj == null || playerRb == null)
        {
            LogLine("[CRITICAL FAIL] Player or Rigidbody2D not found!");
            FinishAndExit();
            yield break;
        }

        if (playerMove != null) playerMove.enabled = false;
        DisableEnemyBehaviours();
        CacheTilemaps();

        // 1. Start at REAL Initial Respawn Point
        Vector2 respawnPos = ResolveInitialRespawnPos();
        PlacePlayerAt(respawnPos);
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();

        LogInfo($"Initial Respawn Point: ({respawnPos.x:0.0}, {respawnPos.y:0.0}) | FloorMaps={floorTilemaps.Count}, BridgeMaps={bridgeTilemaps.Count}");

        // 2. Fine 0.5u Physics2D BFS across the ENTIRE world
        UpdateStep("Phase 1/4: Running 0.5u Physics2D Reachability BFS across ENTIRE world...");
        yield return RunPhysicsReachabilityBfs(respawnPos);

        // Classify EVERY reachable cell globally
        int reachFloor = 0, reachBridge = 0, reachOceanLeaks = 0;
        var globalLeakCells = new List<Vector2>();
        foreach (Vector2Int cell in reachableCells)
        {
            Vector2 w = CellToWorld(cell);
            if (IsFloorAtPlayerPos(w))
            {
                if (HasBridgeAt(w)) reachBridge++;
                else reachFloor++;
            }
            else
            {
                reachOceanLeaks++;
                globalLeakCells.Add(w);
            }
        }

        LogInfo($"Global 0.5u BFS Complete -> TotalReachable={reachableCells.Count} | Floor={reachFloor} | Bridge={reachBridge} | OCEAN/VOID LEAKS={reachOceanLeaks}");

        if (reachOceanLeaks > 0)
        {
            criticalFailCount++;
            var samplePts = PickSpacedSamples(globalLeakCells, 8, 4f);
            string msg = $"[CRITICAL LEAK]  GLOBAL WALKABLE MAP                  | {reachOceanLeaks} off-floor/ocean cell(s) reachable from Spawn! Breach coords: {FormatVecList(samplePts)}";
            summaryRows.Add(msg);
            LogLine("  " + msg);
            PushFeed($"<color=#FF5555>GLOBAL LEAK</color> {reachOceanLeaks} ocean cells reachable!");

            // Physically walk BlueWarrior to the first detected breach so you can see it live!
            Vector2Int leakCell = WorldToCell(samplePts[0]);
            if (reachableCells.Contains(leakCell))
                yield return WalkPlayerAlongReachableTail(leakCell, Vector2.zero, null);
        }
        else
        {
            passCount++;
            string msg = $"[100% SEALED]    GLOBAL WALKABLE MAP                  | 0 off-floor/ocean leaks across {reachableCells.Count} reachable cells!";
            summaryRows.Add(msg);
            LogLine("  " + msg);
            PushFeed($"<color=#6EFF9A>GLOBAL 0 LEAKS</color> ({reachableCells.Count} cells)");
        }
        RefreshHeader();

        // 3. Global Static Outer-Perimeter Audit (every single BeachGround tile bordering non-floor across ALL 7 islands!)
        UpdateStep("Phase 2/4: Checking ALL Outer Ocean Edges across entire BeachGround...");
        int totalOuterEdges = 0;
        int unsealedOuterEdges = 0;
        var unsealedOuterPts = new List<Vector2>();
        if (beachGroundMap != null)
        {
            BoundsInt cb = beachGroundMap.cellBounds;
            Vector2[] cardinals = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };
            int checkedTiles = 0;
            for (int x = cb.xMin; x < cb.xMax; x++)
            {
                for (int y = cb.yMin; y < cb.yMax; y++)
                {
                    Vector3Int c = new Vector3Int(x, y, 0);
                    if (!beachGroundMap.HasTile(c)) continue;
                    Vector2 w = beachGroundMap.GetCellCenterWorld(c);

                    for (int d = 0; d < 4; d++)
                    {
                        Vector2 nbW = w + cardinals[d];
                        if (HasAnyFloorTileAt(nbW)) continue;
                        totalOuterEdges++;
                        if (CanPhysicallyStep(w, nbW))
                        {
                            unsealedOuterEdges++;
                            unsealedOuterPts.Add(w);
                        }
                    }

                    checkedTiles++;
                    if (checkedTiles % 800 == 0) yield return null;
                }
            }
        }

        if (unsealedOuterEdges > 0)
        {
            criticalFailCount++;
            var samples = PickSpacedSamples(unsealedOuterPts, 10, 4f);
            string msg = $"[UNSEALED COAST] ALL OUTER SHORELINES                 | {unsealedOuterEdges}/{totalOuterEdges} outer floor edges unsealed! Samples: {FormatVecList(samples)}";
            summaryRows.Add(msg);
            LogLine("  " + msg);
            PushFeed($"<color=#FF5555>UNSEALED EDGES</color> {unsealedOuterEdges} outer coast holes");
        }
        else
        {
            passCount++;
            string msg = $"[100% SEALED]    ALL OUTER SHORELINES                 | 0/{totalOuterEdges} outer floor edges unsealed across entire world!";
            summaryRows.Add(msg);
            LogLine("  " + msg);
            PushFeed($"<color=#6EFF9A>SHORELINES 100%</color> (0/{totalOuterEdges} holes)");
        }
        RefreshHeader();

        // 4. Per-Island Reachability + Live Shoreline Walk Check across ALL 7 Islands!
        UpdateStep("Phase 3/4: Auditing ALL 7 Islands (Reachability + Live Shoreline Push Tests)...");
        yield return AuditAllIslands();

        // 5. Auto-Discover & Audit ALL Bridges (Reachability + Guardrails!)
        UpdateStep("Phase 4/4: Auditing ALL Bridges (Reachability + Side Guardrails)...");
        yield return AuditAllBridges();

        string reportPath = ExportReport(sceneName, reachFloor, reachBridge, reachOceanLeaks, totalOuterEdges, unsealedOuterEdges);
        UpdateStep($"COMPLETE! PASS={passCount} | CRITICAL FAILS={criticalFailCount} | WARNS={warnCount}");
        LogInfo($"Report saved -> {reportPath}");

        yield return new WaitForSecondsRealtime(2.2f);
        FinishAndExit();
    }

    // =========================================================================
    // PHASE 3: ALL 7 ISLANDS AUDIT
    // =========================================================================

    private IEnumerator AuditAllIslands()
    {
        LocationVisitedTrigger[] triggers = FindObjectsByType<LocationVisitedTrigger>(FindObjectsInactive.Exclude);
        Array.Sort(triggers, (a, b) => string.Compare(
            a != null && a.Location != null ? a.Location.displayName : "",
            b != null && b.Location != null ? b.Location.displayName : "",
            StringComparison.OrdinalIgnoreCase));

        for (int i = 0; i < triggers.Length; i++)
        {
            LocationVisitedTrigger tr = triggers[i];
            if (tr == null || tr.Location == null) continue;
            Collider2D islCol = tr.GetComponent<Collider2D>();
            if (islCol == null) continue;

            string islName = tr.Location.displayName;
            Bounds b = islCol.bounds;
            LogLine("");
            LogLine($"--- ISLAND: {islName} (Bounds X=[{b.min.x:0.0},{b.max.x:0.0}], Y=[{b.min.y:0.0},{b.max.y:0.0}]) ---");

            int islandReachableFloor = 0;
            int islandReachableLeaks = 0;
            int islandTotalFloor = 0;
            var leakSamples = new List<Vector2>();

            // Track outermost reachable points in N, S, W, E to do a live physical push test!
            bool hasOutermost = false;
            Vector2Int outermostCell = spawnCell;
            Vector2 outermostPushDir = Vector2.up;
            float bestDistFromCenter = -1f;
            Vector2 center = b.center;

            int gxMin = Mathf.FloorToInt(b.min.x / BfsStep);
            int gxMax = Mathf.CeilToInt(b.max.x / BfsStep);
            int gyMin = Mathf.FloorToInt(b.min.y / BfsStep);
            int gyMax = Mathf.CeilToInt(b.max.y / BfsStep);

            for (int gx = gxMin; gx <= gxMax; gx++)
            {
                for (int gy = gyMin; gy <= gyMax; gy++)
                {
                    Vector2Int cell = new Vector2Int(gx, gy);
                    Vector2 w = CellToWorld(cell);
                    if (!islCol.OverlapPoint(w)) continue;

                    bool isFloor = IsFloorAtPlayerPos(w);
                    if (isFloor) islandTotalFloor++;

                    if (reachableCells.Contains(cell))
                    {
                        if (isFloor)
                        {
                            islandReachableFloor++;
                            // Check if adjacent to ocean (true coastline tile!)
                            Vector2[] dirs = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };
                            for (int d = 0; d < 4; d++)
                            {
                                if (!HasAnyFloorTileAt(w + dirs[d] * 1.0f))
                                {
                                    float dist = Vector2.Distance(w, center);
                                    if (dist > bestDistFromCenter)
                                    {
                                        bestDistFromCenter = dist;
                                        outermostCell = cell;
                                        outermostPushDir = dirs[d];
                                        hasOutermost = true;
                                    }
                                    break;
                                }
                            }
                        }
                        else
                        {
                            islandReachableLeaks++;
                            leakSamples.Add(w);
                        }
                    }
                }
            }

            float pctReach = islandTotalFloor > 0 ? (100f * islandReachableFloor / islandTotalFloor) : 0f;
            string liveWalkResult = "Skipped (unreachable)";

            if (hasOutermost)
            {
                yield return WalkPlayerAlongReachableTail(outermostCell, outermostPushDir, (endPos, blocker, leaked) =>
                {
                    liveWalkResult = leaked
                        ? $"LEAKED off floor at ({endPos.x:0.0},{endPos.y:0.0})!"
                        : $"Stopped at ({endPos.x:0.0},{endPos.y:0.0}) by {blocker}";
                });
            }

            LogLine($"  Reachable Floor: {islandReachableFloor}/{islandTotalFloor} ({pctReach:0.0}%) | Reachable Leaks: {islandReachableLeaks}");
            LogLine($"  Live Edge Push ({DirLabel(outermostPushDir)}): {liveWalkResult}");

            if (islandReachableFloor == 0)
            {
                criticalFailCount++;
                string row = $"[UNREACHABLE!]   Island: {islName,-28} | 0/{islandTotalFloor} floor cells reachable from Spawn (bridge blocked!)";
                summaryRows.Add(row);
                LogLine("  VERDICT: " + row);
                PushFeed($"<color=#FF5555>BLOCKED</color> {islName}");
            }
            else if (islandReachableLeaks > 0)
            {
                criticalFailCount++;
                var pts = PickSpacedSamples(leakSamples, 4, 3f);
                string row = $"[CRITICAL LEAK]  Island: {islName,-28} | {islandReachableLeaks} ocean leak cells ({FormatVecList(pts)}) | Reach={pctReach:0}%";
                summaryRows.Add(row);
                LogLine("  VERDICT: " + row);
                PushFeed($"<color=#FF5555>LEAK</color> {islName}");
            }
            else
            {
                passCount++;
                string row = $"[PASS - SEALED]  Island: {islName,-28} | Reachable={pctReach:0}% ({islandReachableFloor} cells) | 0 leaks!";
                summaryRows.Add(row);
                LogLine("  VERDICT: " + row);
                PushFeed($"<color=#6EFF9A>PASS</color> {islName} ({pctReach:0}%)");
            }
            RefreshHeader();
        }
    }

    // =========================================================================
    // PHASE 4: AUTO-DISCOVER & AUDIT ALL BRIDGES IN SCENE
    // =========================================================================

    private IEnumerator AuditAllBridges()
    {
        List<BridgeCluster> bridges = DiscoverAllBridgeClusters();
        LogLine("");
        LogLine($"--- DISCOVERED {bridges.Count} BRIDGE CLUSTER(S) ---");

        for (int i = 0; i < bridges.Count; i++)
        {
            BridgeCluster bc = bridges[i];
            string bLabel = $"Bridge #{bc.id} ({(bc.isHorizontal ? "Horiz" : "Vert")} @ {bc.center.x:0.0},{bc.center.y:0.0})";

            // Find closest reachable cell on this bridge
            bool reachable = false;
            Vector2Int bestCell = spawnCell;
            float bestSq = 9f;
            foreach (Vector2Int cell in reachableCells)
            {
                Vector2 w = CellToWorld(cell);
                if (!HasBridgeAt(w)) continue;
                float sq = (w - bc.center).sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    bestCell = cell;
                    reachable = true;
                }
            }

            if (!reachable)
            {
                criticalFailCount++;
                string row = $"[BRIDGE BLOCKED] {bLabel,-36} | NOT reachable from Initial Spawn (entrance sealed!)";
                summaryRows.Add(row);
                LogLine("  " + row);
                PushFeed($"<color=#FF5555>BLOCKED</color> {bLabel}");
                RefreshHeader();
                continue;
            }

            // Push sideways against both bridge guardrails at multiple points along the bridge (ends + center)
            Vector2 sideA = bc.isHorizontal ? Vector2.up : Vector2.left;
            Vector2 sideB = bc.isHorizontal ? Vector2.down : Vector2.right;

            var probePts = new List<Vector2>();
            probePts.Add(CellToWorld(bestCell));
            if (bc.tiles.Count >= 2)
            {
                Vector2 minPt = bc.tiles[0], maxPt = bc.tiles[0];
                for (int t = 1; t < bc.tiles.Count; t++)
                {
                    if (bc.isHorizontal)
                    {
                        if (bc.tiles[t].x < minPt.x) minPt = bc.tiles[t];
                        if (bc.tiles[t].x > maxPt.x) maxPt = bc.tiles[t];
                    }
                    else
                    {
                        if (bc.tiles[t].y < minPt.y) minPt = bc.tiles[t];
                        if (bc.tiles[t].y > maxPt.y) maxPt = bc.tiles[t];
                    }
                }
                if (Vector2.Distance(minPt, probePts[0]) > 0.6f) probePts.Add(minPt);
                if (Vector2.Distance(maxPt, probePts[0]) > 0.6f) probePts.Add(maxPt);
            }

            bool leakA = false, leakB = false;
            string blkA = "", blkB = "";
            for (int pIdx = 0; pIdx < probePts.Count; pIdx++)
            {
                Vector2 sp = probePts[pIdx];
                if (!leakA) yield return PushAndCheckLeak(sp, sideA, (lk, blk) => { if (lk) leakA = true; if (string.IsNullOrEmpty(blkA) || lk) blkA = blk; });
                if (!leakB) yield return PushAndCheckLeak(sp, sideB, (lk, blk) => { if (lk) leakB = true; if (string.IsNullOrEmpty(blkB) || lk) blkB = blk; });
            }

            if (leakA || leakB)
            {
                criticalFailCount++;
                string row = $"[BRIDGE LEAK]    {bLabel,-36} | {DirLabel(sideA)}:{(leakA ? "LEAK" : "OK")} | {DirLabel(sideB)}:{(leakB ? "LEAK" : "OK")}";
                summaryRows.Add(row);
                LogLine("  " + row);
                PushFeed($"<color=#FF5555>BRIDGE LEAK</color> #{bc.id}");
            }
            else
            {
                passCount++;
                string row = $"[PASS - SEALED]  {bLabel,-36} | Reachable & both guardrails solid ({blkA} / {blkB})";
                summaryRows.Add(row);
                LogLine("  " + row);
                PushFeed($"<color=#6EFF9A>BRIDGE #{bc.id} OK</color>");
            }
            RefreshHeader();
        }
    }

    private List<BridgeCluster> DiscoverAllBridgeClusters()
    {
        var allTiles = new List<Vector2>();
        for (int i = 0; i < bridgeTilemaps.Count; i++)
        {
            Tilemap tm = bridgeTilemaps[i];
            if (tm == null) continue;
            BoundsInt cb = tm.cellBounds;
            for (int x = cb.xMin; x < cb.xMax; x++)
                for (int y = cb.yMin; y < cb.yMax; y++)
                    if (tm.HasTile(new Vector3Int(x, y, 0)))
                        allTiles.Add(tm.GetCellCenterWorld(new Vector3Int(x, y, 0)));
        }

        var clusters = new List<BridgeCluster>();
        var visited = new bool[allTiles.Count];
        int nextId = 1;

        for (int i = 0; i < allTiles.Count; i++)
        {
            if (visited[i]) continue;
            var cl = new BridgeCluster { id = nextId++ };
            var q = new Queue<int>();
            visited[i] = true;
            q.Enqueue(i);

            Vector2 sum = Vector2.zero;
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;

            while (q.Count > 0)
            {
                int idx = q.Dequeue();
                Vector2 p = allTiles[idx];
                cl.tiles.Add(p);
                sum += p;
                if (p.x < minX) minX = p.x; if (p.x > maxX) maxX = p.x;
                if (p.y < minY) minY = p.y; if (p.y > maxY) maxY = p.y;

                for (int j = 0; j < allTiles.Count; j++)
                {
                    if (!visited[j] && (allTiles[j] - p).sqrMagnitude <= 2.3f)
                    {
                        visited[j] = true;
                        q.Enqueue(j);
                    }
                }
            }

            cl.center = sum / Mathf.Max(1, cl.tiles.Count);
            cl.isHorizontal = (maxX - minX) >= (maxY - minY);
            clusters.Add(cl);
        }

        return clusters;
    }

    // =========================================================================
    // PHYSICS2D 0.5u BFS & LIVE MOVEMENT HELPERS
    // =========================================================================

    private IEnumerator RunPhysicsReachabilityBfs(Vector2 startWorld)
    {
        reachableCells.Clear();
        bfsParent.Clear();

        spawnCell = WorldToCell(startWorld);
        var queue = new Queue<Vector2Int>(16384);
        reachableCells.Add(spawnCell);
        queue.Enqueue(spawnCell);

        Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        int processed = 0;

        // World bounds clamp (in 0.5u grid coords -> X=[-75..+62], Y=[-56..+52])
        const int minGX = -150, maxGX = 124, minGY = -112, maxGY = 104;

        while (queue.Count > 0)
        {
            Vector2Int cur = queue.Dequeue();
            Vector2 curW = CellToWorld(cur);

            for (int d = 0; d < 4; d++)
            {
                Vector2Int nxt = cur + dirs[d];
                if (nxt.x < minGX || nxt.x > maxGX || nxt.y < minGY || nxt.y > maxGY) continue;
                if (reachableCells.Contains(nxt)) continue;

                Vector2 nxtW = CellToWorld(nxt);
                if (!CanPhysicallyStep(curW, nxtW)) continue;

                reachableCells.Add(nxt);
                bfsParent[nxt] = cur;
                queue.Enqueue(nxt);
            }

            processed++;
            if (processed % 1400 == 0)
                yield return null;
        }
    }

    private bool CanPhysicallyStep(Vector2 from, Vector2 to)
    {
        if (HasSolidColliderAt(to, PlayerProbeRadius)) return false;

        Vector2 delta = to - from;
        float dist = delta.magnitude;
        if (dist < 0.001f) return true;

        RaycastHit2D[] hits = Physics2D.CircleCastAll(from, PlayerProbeRadius * 0.92f, delta / dist, dist);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D c = hits[i].collider;
            if (c == null || !c.enabled || c.isTrigger || playerColliders.Contains(c)) continue;
            if (IsIgnoredByPlayer(c)) continue;
            return false;
        }
        return true;
    }

    private IEnumerator WalkPlayerAlongReachableTail(Vector2Int targetCell, Vector2 pushDir, Action<Vector2, string, bool> onDone)
    {
        var path = new List<Vector2Int>();
        Vector2Int cur = targetCell;
        int guard = 0;
        while (cur != spawnCell && bfsParent.TryGetValue(cur, out Vector2Int prev) && guard < 4000)
        {
            path.Add(cur);
            cur = prev;
            guard++;
        }
        path.Add(spawnCell);
        path.Reverse();

        int startIdx = Mathf.Max(0, path.Count - 10);
        PlacePlayerAt(CellToWorld(path[startIdx]));
        yield return new WaitForFixedUpdate();

        for (int i = startIdx + 1; i < path.Count; i++)
        {
            Vector2 wp = CellToWorld(path[i]);
            float segT = 0f;
            while (segT < 0.20f && Vector2.Distance(playerRb.position, wp) > 0.16f)
            {
                playerRb.linearVelocity = (wp - playerRb.position).normalized * WalkSpeed;
                yield return new WaitForFixedUpdate();
                segT += Time.fixedDeltaTime;
            }
        }

        if (pushDir.sqrMagnitude > 0.1f)
        {
            bool leaked = false;
            string blocker = "";
            yield return PushAndCheckLeak(playerRb.position, pushDir, (lk, blk) => { leaked = lk; blocker = blk; });
            onDone?.Invoke(playerRb.position, blocker, leaked);
        }
        else
        {
            playerRb.linearVelocity = Vector2.zero;
            yield return new WaitForSecondsRealtime(0.45f);
            onDone?.Invoke(playerRb.position, "Leak Point", true);
        }
    }

    private IEnumerator PushAndCheckLeak(Vector2 startPos, Vector2 dir, Action<bool, string> onDone)
    {
        PlacePlayerAt(startPos);
        yield return new WaitForFixedUpdate();

        float t = 0f;
        float stall = 0f;
        Vector2 lastPos = playerRb.position;
        bool breached = false;
        Vector2 breachStart = startPos;
        float maxOff = 0f;

        while (t < 1.0f)
        {
            playerRb.linearVelocity = dir * WalkSpeed;
            yield return new WaitForFixedUpdate();
            t += Time.fixedDeltaTime;

            Vector2 cur = playerRb.position;
            if (!IsFloorAtPlayerPos(cur))
            {
                if (!breached) { breached = true; breachStart = cur; }
                maxOff = Mathf.Max(maxOff, Vector2.Distance(cur, breachStart));
                if (maxOff >= 1.0f) break;
            }
            else if (breached)
            {
                breached = false;
            }

            if (Vector2.Distance(cur, lastPos) < 0.02f)
            {
                stall += Time.fixedDeltaTime;
                if (stall >= 0.25f) break;
            }
            else
            {
                stall = 0f;
                lastPos = cur;
            }
        }
        playerRb.linearVelocity = Vector2.zero;

        bool leaked = maxOff >= 0.65f;
        onDone?.Invoke(leaked, leaked ? "NONE (LEAKED)" : FindNearestBlockerName(playerRb.position, dir));
    }

    // =========================================================================
    // TILEMAP & COLLIDER UTILITIES
    // =========================================================================

    private Vector2 ResolveInitialRespawnPos()
    {
        GameObject rp = GameObject.Find("PlayerRespawnPoint") ?? GameObject.Find("Player Respawn Point");
        if (rp != null) return rp.transform.position;
        PlayerHealth ph = playerObj != null ? playerObj.GetComponent<PlayerHealth>() : null;
        if (ph != null && ph.respawnPoint != null) return ph.respawnPoint.position;
        return playerObj != null ? (Vector2)playerObj.transform.position : Vector2.zero;
    }

    private static Vector2Int WorldToCell(Vector2 w) => new Vector2Int(Mathf.RoundToInt(w.x / BfsStep), Mathf.RoundToInt(w.y / BfsStep));
    private static Vector2 CellToWorld(Vector2Int c) => new Vector2(c.x * BfsStep, c.y * BfsStep);

    private void CacheTilemaps()
    {
        floorTilemaps.Clear();
        bridgeTilemaps.Clear();
        terrainCliffTilemaps.Clear();
        beachGroundMap = null;

        Tilemap[] all = FindObjectsByType<Tilemap>(FindObjectsInactive.Exclude);
        for (int i = 0; i < all.Length; i++)
        {
            Tilemap tm = all[i];
            if (tm == null || !tm.gameObject.activeInHierarchy) continue;
            string low = tm.name.ToLowerInvariant().Replace(" ", "");

            if (low.Contains("terrainboundry") || low.Contains("terrainboundary"))
            {
                terrainCliffTilemaps.Add(tm);
                continue;
            }
            if (low.Contains("boundry") || low.Contains("boundary") || low.Contains("water") ||
                low.Contains("ocean") || low.Contains("decor") || low.Contains("tree") || low.Contains("permanentcollision"))
                continue;
            if (low.Contains("collision") && !low.Contains("noncollision"))
                continue;

            if (low.Contains("bridge"))
            {
                bridgeTilemaps.Add(tm);
                floorTilemaps.Add(tm);
            }
            else if (low.Contains("beachground"))
            {
                beachGroundMap = tm;
                floorTilemaps.Add(tm);
            }
            else if (low.Contains("noncollisionlow") || low.Contains("noncollisionhigh") || low.Contains("path"))
            {
                floorTilemaps.Add(tm);
            }
        }
    }

    private static bool IsWaterOrCliffTile(Tilemap tm, Vector3Int cell)
    {
        TileBase tb = tm.GetTile(cell);
        if (tb != null)
        {
            string tn = tb.name.ToLowerInvariant();
            if (tn.Contains("water") || tn.Contains("foam") || tn.Contains("edge") || tn.Contains("cliff") || tn.Contains("shadow"))
                return true;
        }
        Sprite sp = tm.GetSprite(cell);
        if (sp != null)
        {
            string sn = sp.name.ToLowerInvariant();
            if (sn.Contains("water") || sn.Contains("foam") || sn.Contains("edge") || sn.Contains("cliff"))
                return true;
        }
        return false;
    }

    private bool HasTerrainCliffTileAt(Vector2 worldPos)
    {
        Vector3 v = new Vector3(worldPos.x, worldPos.y, 0f);
        for (int i = 0; i < terrainCliffTilemaps.Count; i++)
        {
            Tilemap tm = terrainCliffTilemaps[i];
            if (tm != null && tm.HasTile(tm.WorldToCell(v)))
                return true;
        }
        return false;
    }

    private bool HasAnyFloorTileAt(Vector2 worldPos)
    {
        Vector3 v = new Vector3(worldPos.x, worldPos.y, 0f);
        // Bridges are always valid floor even if a cliff bank touches under the plank
        for (int i = 0; i < bridgeTilemaps.Count; i++)
            if (bridgeTilemaps[i] != null && bridgeTilemaps[i].HasTile(bridgeTilemaps[i].WorldToCell(v)))
                return true;

        // Water-cliff / foam TerrainBoundry cells are NEVER valid walkable floor!
        if (HasTerrainCliffTileAt(worldPos))
            return false;

        for (int i = 0; i < floorTilemaps.Count; i++)
        {
            Tilemap tm = floorTilemaps[i];
            if (tm == null) continue;
            Vector3Int c = tm.WorldToCell(v);
            if (!tm.HasTile(c)) continue;
            if (tm == beachGroundMap && IsWaterOrCliffTile(tm, c)) continue;
            return true;
        }
        return false;
    }

    // Player is considered standing on valid floor if either body center OR feet are on a floor tile
    private bool IsFloorAtPlayerPos(Vector2 playerPos)
    {
        return HasAnyFloorTileAt(playerPos) || HasAnyFloorTileAt(playerPos + FeetOffset);
    }

    private bool HasBridgeAt(Vector2 p)
    {
        Vector3 v1 = new Vector3(p.x, p.y, 0f);
        Vector3 v2 = new Vector3(p.x + FeetOffset.x, p.y + FeetOffset.y, 0f);
        for (int i = 0; i < bridgeTilemaps.Count; i++)
        {
            Tilemap tm = bridgeTilemaps[i];
            if (tm != null && (tm.HasTile(tm.WorldToCell(v1)) || tm.HasTile(tm.WorldToCell(v2))))
                return true;
        }
        return false;
    }

    private bool HasSolidColliderAt(Vector2 p, float r)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(p, r);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D c = hits[i];
            if (c == null || !c.enabled || c.isTrigger || playerColliders.Contains(c)) continue;
            if (IsIgnoredByPlayer(c)) continue;
            return true;
        }
        return false;
    }

    private string FindNearestBlockerName(Vector2 p, Vector2 dir)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(p + dir * 0.42f, 0.55f);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D c = hits[i];
            if (c == null || !c.enabled || c.isTrigger || playerColliders.Contains(c)) continue;
            if (IsIgnoredByPlayer(c)) continue;
            return $"{GetHierarchyPath(c.transform)} ({c.GetType().Name})";
        }
        return "Solid Boundary";
    }

    private bool IsIgnoredByPlayer(Collider2D other)
    {
        foreach (Collider2D pc in playerColliders)
            if (pc != null && !pc.isTrigger && Physics2D.GetIgnoreCollision(pc, other))
                return true;
        return false;
    }

    private void PlacePlayerAt(Vector2 pos)
    {
        if (playerObj == null) return;
        NewElevationEntry.RestorePlayerElevation(playerObj, isElevated: false, sortingOrder: 9);

        Vector3 oldPos = playerObj.transform.position;
        Vector3 newPos = new Vector3(pos.x, pos.y, oldPos.z);
        Vector3 delta = newPos - oldPos;

        if (playerRb != null)
        {
            playerRb.linearVelocity = Vector2.zero;
            playerRb.angularVelocity = 0f;
            playerRb.position = pos;
        }
        playerObj.transform.position = newPos;

        MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude);
        for (int i = 0; i < behaviours.Length; i++)
        {
            MonoBehaviour mb = behaviours[i];
            if (mb == null) continue;
            MethodInfo warp = mb.GetType().GetMethod("OnTargetObjectWarped", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(Transform), typeof(Vector3) }, null);
            if (warp != null) warp.Invoke(mb, new object[] { playerObj.transform, delta });
        }
    }

    private void DisableEnemyBehaviours()
    {
        disabledEnemyBehaviours.Clear();
        foreach (Enemy_Movement em in FindObjectsByType<Enemy_Movement>(FindObjectsInactive.Exclude))
            if (em != null && em.enabled) { em.enabled = false; disabledEnemyBehaviours.Add(em); }
        foreach (Enemy_Combat ec in FindObjectsByType<Enemy_Combat>(FindObjectsInactive.Exclude))
            if (ec != null && ec.enabled) { ec.enabled = false; disabledEnemyBehaviours.Add(ec); }
    }

    private void RestoreEnemyBehaviours()
    {
        for (int i = 0; i < disabledEnemyBehaviours.Count; i++)
            if (disabledEnemyBehaviours[i] != null) disabledEnemyBehaviours[i].enabled = true;
        disabledEnemyBehaviours.Clear();
    }

    private IEnumerator WaitForGameplayReady()
    {
        float t = 0f;
        while (t < 10f && SceneLoaderOverlay.Instance != null && SceneLoaderOverlay.Instance.IsTransitioning)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        yield return new WaitForSecondsRealtime(0.45f);

        playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            playerRb = playerObj.GetComponent<Rigidbody2D>();
            playerMove = playerObj.GetComponent<Player_Movement>();
            playerColliders.Clear();
            foreach (Collider2D c in playerObj.GetComponentsInChildren<Collider2D>(true))
                if (c != null) playerColliders.Add(c);
        }
    }

    private void FinishAndExit()
    {
        RestoreEnemyBehaviours();
        try { if (File.Exists(ActiveFlagFile)) File.Delete(ActiveFlagFile); } catch { }
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    private string ExportReport(string sceneName, int reachFloor, int reachBridge, int reachOceanLeaks, int totalOuter, int unsealedOuter)
    {
        Directory.CreateDirectory(ReportsDir);
        string path = Path.Combine(ReportsDir, "ColliderLeakTest_Report.txt");

        var sb = new StringBuilder();
        sb.AppendLine("======================================================================");
        sb.AppendLine($"DUNGEON CHRONICLES - FULL-MAP BOUNDARY & REACHABILITY REPORT ({sceneName})");
        sb.AppendLine($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"0.5u BFS Reachable: Floor={reachFloor} | Bridge={reachBridge} | OCEAN LEAKS={reachOceanLeaks} | Outer Edges Unsealed={unsealedOuter}/{totalOuter}");
        sb.AppendLine($"Verdict:   PASS={passCount} | CRITICAL FAILS={criticalFailCount} | WARNS={warnCount}");
        sb.AppendLine("======================================================================");
        sb.AppendLine();
        sb.AppendLine("--- EXECUTIVE VERDICT SUMMARY (ALL 7 ISLANDS + ALL BRIDGES + ALL BOUNDARIES) ---");
        for (int i = 0; i < summaryRows.Count; i++) sb.AppendLine("  " + summaryRows[i]);
        sb.AppendLine();
        sb.AppendLine("--- DETAILED AUDIT LOG ---");
        for (int i = 0; i < reportLines.Count; i++) sb.AppendLine(reportLines[i]);

        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        return path;
    }

    private static List<Vector2> PickSpacedSamples(List<Vector2> source, int maxCount, float minSpacing)
    {
        var result = new List<Vector2>(maxCount);
        float minSq = minSpacing * minSpacing;
        for (int i = 0; i < source.Count && result.Count < maxCount; i++)
        {
            bool tooClose = false;
            for (int j = 0; j < result.Count; j++)
            {
                if ((source[i] - result[j]).sqrMagnitude < minSq) { tooClose = true; break; }
            }
            if (!tooClose) result.Add(source[i]);
        }
        return result;
    }

    private static string FormatVecList(List<Vector2> pts)
    {
        if (pts == null || pts.Count == 0) return "none";
        var parts = new List<string>(pts.Count);
        for (int i = 0; i < pts.Count; i++) parts.Add($"({pts[i].x:0.0},{pts[i].y:0.0})");
        return string.Join(", ", parts);
    }

    private static string DirLabel(Vector2 d)
    {
        if (d.x < -0.5f) return "WEST";
        if (d.x > 0.5f)  return "EAST";
        if (d.y > 0.5f)  return "NORTH";
        return "SOUTH";
    }

    private void LogInfo(string msg)
    {
        reportLines.Add($"[{ElapsedStr()}] [INFO] {msg}");
        Debug.Log("[ColliderLeakBot] " + msg);
    }

    private void LogLine(string line)
    {
        reportLines.Add(line);
        if (line.Contains("[CRITICAL") || line.Contains("[UNREACHABLE") || line.Contains("[BRIDGE BLOCKED") || line.Contains("[UNSEALED"))
            Debug.LogError("[ColliderLeakBot] " + line.Trim());
        else if (!string.IsNullOrWhiteSpace(line))
            Debug.Log("[ColliderLeakBot] " + line.Trim());
    }

    private string ElapsedStr()
    {
        float dt = Mathf.Max(0f, Time.unscaledTime - startTime);
        return $"{Mathf.FloorToInt(dt / 60f):00}:{Mathf.FloorToInt(dt % 60f):00}";
    }

    private static string GetHierarchyPath(Transform t)
    {
        if (t == null) return "";
        var stack = new Stack<string>();
        while (t != null) { stack.Push(t.name); t = t.parent; }
        return string.Join("/", stack);
    }

    private void BuildHudBanner()
    {
        GameObject cGo = new GameObject("__ColliderLeakBotHud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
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
        rt.sizeDelta = new Vector2(1180f, 94f);
        Image bg = banner.GetComponent<Image>();
        bg.color = new Color(0.06f, 0.08f, 0.13f, 0.90f);
        bg.raycastTarget = false;

        TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        hudHeaderText = CreateHudLabel(banner.transform, "Header", new Vector2(16f, -34f), new Vector2(-16f, -4f), 22f, new Color(1.00f, 0.86f, 0.36f, 1f), font);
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
            hudHeaderText.text = $"FULL-MAP BOUNDARY BOT  |  PASS: {passCount}   CRITICAL FAILS: {criticalFailCount}   WARNS: {warnCount}   [{ElapsedStr()}]";
    }

    private void PushFeed(string line)
    {
        hudFeed.Enqueue(line);
        while (hudFeed.Count > 2) hudFeed.Dequeue();
        if (hudFeedText != null) hudFeedText.text = string.Join("   |   ", hudFeed);
    }
}