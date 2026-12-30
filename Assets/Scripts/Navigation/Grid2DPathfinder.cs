using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class Grid2DPathfinder : MonoBehaviour
{
    public static Grid2DPathfinder Instance { get; private set; }

    [Header("Grid Resolution")]
    [Tooltip("0.35u guarantees at least 1-2 centered walkable cells through every 1-tile bridge regardless of alignment.")]
    public float cellSize = 0.35f;
    [Tooltip("Radius checked around each cell center for static obstacles.")]
    public float obstacleCheckRadius = 0.18f;
    [Tooltip("Maximum cells per axis (380 easily covers the full archipelago at 0.35u).")]
    public int maxGridDimension = 380;
    [Tooltip("Maximum A* node expansions per query (35000 covers full cross-island bridge routes).")]
    public int maxNodesPerQuery = 35000;

    [Header("Bridge & Wall Clearance Bias")]
    [Tooltip("Soft A* cost added to cells hugging a wall/rail so actors walk down bridge centers & avoid corner snags.")]
    public int cardinalWallPenalty = 65;
    public int diagonalWallPenalty = 28;

    [Header("Debug")]
    public bool drawWalkabilityGizmos = false;

    private struct TempObstacle
    {
        public Vector2 pos;
        public float radiusSq;
        public float expireTime;
        public int penalty;
    }

    private bool isBaked;
    private Vector2 gridOrigin;
    private int width;
    private int height;
    private bool[] groundWalkable;
    private bool[] elevatedWalkable;
    private byte[] groundWallPenalty;
    private byte[] elevatedWallPenalty;

    private int actorExcludeLayerMask;
    private readonly HashSet<Collider2D> mountainColliders = new HashSet<Collider2D>();
    private readonly HashSet<Collider2D> upperBoundaryColliders = new HashSet<Collider2D>();
    private readonly Collider2D[] overlapBuffer = new Collider2D[24];
    private readonly RaycastHit2D[] castBuffer = new RaycastHit2D[16];

    // Dynamic temporary obstacles reported when an actor hits an unexpected snag ahead
    private readonly List<TempObstacle> tempObstacles = new List<TempObstacle>(24);

    // Reusable A* scratch buffers (zero GC per query)
    private int[] gScore;
    private int[] cameFrom;
    private int[] closedStamp;
    private int[] openStamp;
    private int currentSearchStamp;
    private int[] heapIndices;
    private int[] heapFValues;
    private int heapCount;
    private readonly List<Vector2> rawPathScratch = new List<Vector2>(512);
    private readonly List<int> rawCellScratch = new List<int>(512);

    private static readonly int[] DirX = { 1, -1, 0, 0, 1, 1, -1, -1 };
    private static readonly int[] DirY = { 0, 0, 1, -1, 1, -1, 1, -1 };
    private static readonly int[] DirCost = { 10, 10, 10, 10, 14, 14, 14, 14 };
    private static readonly float[] FeelerAngles = { 25f, -25f, 50f, -50f, 75f, -75f, 105f, -105f, 135f, -135f };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    public static Grid2DPathfinder EnsureInstance()
    {
        if (Instance != null) return Instance;
        Grid2DPathfinder existing = FindAnyObjectByType<Grid2DPathfinder>(FindObjectsInactive.Include);
        if (existing != null)
        {
            Instance = existing;
            if (!existing.isBaked) existing.BakeGrid();
            return existing;
        }

        GameObject go = new GameObject("Grid2DPathfinder");
        Grid2DPathfinder pf = go.AddComponent<Grid2DPathfinder>();
        pf.BakeGrid();
        return pf;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        EnforceSmartGridDefaults();
        BuildExcludeMask();
    }

    private void Start()
    {
        if (!isBaked)
            BakeGrid();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void EnforceSmartGridDefaults()
    {
        if (maxGridDimension < 380) maxGridDimension = 380;
        if (maxNodesPerQuery < 35000) maxNodesPerQuery = 35000;
        if (cellSize > 0.40f) cellSize = 0.35f;
        if (obstacleCheckRadius > 0.21f) obstacleCheckRadius = 0.18f;
    }

    private void BuildExcludeMask()
    {
        int mask = 0;
        AddLayerToMask(ref mask, "Player");
        AddLayerToMask(ref mask, "Enemy");
        AddLayerToMask(ref mask, "NPC");
        AddLayerToMask(ref mask, "UI");
        AddLayerToMask(ref mask, "Ignore Raycast");
        AddLayerToMask(ref mask, "MapHidden");
        actorExcludeLayerMask = mask;
    }

    private static void AddLayerToMask(ref int mask, string layerName)
    {
        int idx = LayerMask.NameToLayer(layerName);
        if (idx >= 0) mask |= (1 << idx);
    }

    public static bool IsTransformElevated(Transform t, int threshold = 15)
    {
        if (t == null) return false;
        SpriteRenderer sr = t.GetComponent<SpriteRenderer>();
        if (sr == null) sr = t.GetComponentInChildren<SpriteRenderer>();
        return sr != null && sr.sortingOrder >= threshold;
    }

    public void BakeGrid()
    {
        EnforceSmartGridDefaults();
        BuildExcludeMask();
        mountainColliders.Clear();
        upperBoundaryColliders.Clear();
        tempObstacles.Clear();
        NewElevationEntry.CollectElevationColliderSets(mountainColliders, upperBoundaryColliders);

        Bounds worldBounds = ComputeWorldBounds();
        float snappedMinX = Mathf.Floor(worldBounds.min.x) - 2f;
        float snappedMinY = Mathf.Floor(worldBounds.min.y) - 2f;
        float spanX = Mathf.Max(10f, (worldBounds.max.x + 2.5f) - snappedMinX);
        float spanY = Mathf.Max(10f, (worldBounds.max.y + 2.5f) - snappedMinY);

        float safeCell = Mathf.Clamp(cellSize, 0.25f, 1.00f);
        int reqW = Mathf.CeilToInt(spanX / safeCell) + 1;
        int reqH = Mathf.CeilToInt(spanY / safeCell) + 1;
        if (reqW > maxGridDimension || reqH > maxGridDimension)
        {
            float scaleUp = Mathf.Max((float)reqW / maxGridDimension, (float)reqH / maxGridDimension);
            safeCell *= scaleUp;
            cellSize = safeCell;
            reqW = Mathf.CeilToInt(spanX / safeCell) + 1;
            reqH = Mathf.CeilToInt(spanY / safeCell) + 1;
        }

        width = Mathf.Max(8, reqW);
        height = Mathf.Max(8, reqH);
        gridOrigin = new Vector2(snappedMinX - 0.5f * safeCell, snappedMinY - 0.5f * safeCell);

        int total = width * height;
        groundWalkable = new bool[total];
        elevatedWalkable = new bool[total];
        groundWallPenalty = new byte[total];
        elevatedWallPenalty = new byte[total];
        gScore = new int[total];
        cameFrom = new int[total];
        closedStamp = new int[total];
        openStamp = new int[total];
        heapIndices = new int[total + 4];
        heapFValues = new int[total + 4];
        currentSearchStamp = 0;

        ContactFilter2D filter = new ContactFilter2D
        {
            useTriggers = false,
            useLayerMask = true,
            layerMask = ~actorExcludeLayerMask
        };

        float checkRad = Mathf.Min(Mathf.Max(0.14f, obstacleCheckRadius), cellSize * 0.52f);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int idx = y * width + x;
                Vector2 center = GridToWorld(x, y);
                int hitCount = Physics2D.OverlapCircle(center, checkRad, filter, overlapBuffer);

                bool blockedGround = false;
                bool blockedElevated = false;

                for (int h = 0; h < hitCount; h++)
                {
                    Collider2D col = overlapBuffer[h];
                    if (col == null || col.isTrigger) continue;
                    if (IsDynamicActorCollider(col)) continue;

                    bool isMountain = mountainColliders.Contains(col);
                    bool isUpperBound = upperBoundaryColliders.Contains(col);

                    if (isMountain && !isUpperBound)
                    {
                        blockedGround = true;
                    }
                    else if (isUpperBound && !isMountain)
                    {
                        blockedElevated = true;
                    }
                    else
                    {
                        blockedGround = true;
                        blockedElevated = true;
                    }

                    if (blockedGround && blockedElevated) break;
                }

                groundWalkable[idx] = !blockedGround;
                elevatedWalkable[idx] = !blockedElevated;
            }
        }

        BakeClearancePenalties(groundWalkable, groundWallPenalty);
        BakeClearancePenalties(elevatedWalkable, elevatedWallPenalty);

        isBaked = true;
        Debug.Log($"[Grid2DPathfinder] Baked {width}x{height} smart grid (cell={cellSize:0.00}u, checkRad={checkRad:0.00}u, maxNodes={maxNodesPerQuery}).");
    }

    private void BakeClearancePenalties(bool[] walkable, byte[] penalties)
    {
        int cardPen = Mathf.Clamp(cardinalWallPenalty, 0, 100);
        int diagPen = Mathf.Clamp(diagonalWallPenalty, 0, 100);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int idx = y * width + x;
                if (!walkable[idx])
                {
                    penalties[idx] = 0;
                    continue;
                }

                bool bRight = (x + 1 >= width) || !walkable[y * width + (x + 1)];
                bool bLeft  = (x - 1 < 0)      || !walkable[y * width + (x - 1)];
                bool bUp    = (y + 1 >= height)|| !walkable[(y + 1) * width + x];
                bool bDown  = (y - 1 < 0)      || !walkable[(y - 1) * width + x];
                bool isBridgeCorridor = (bLeft && bRight && !bUp && !bDown) || (bUp && bDown && !bLeft && !bRight);

                int pen = 0;
                if (isBridgeCorridor)
                {
                    // Narrow bridge center lane: light penalty so A* always takes the nearest bridge!
                    pen = 12;
                }
                else
                {
                    for (int d = 0; d < 8; d++)
                    {
                        int nx = x + DirX[d];
                        int ny = y + DirY[d];
                        bool blocked = nx < 0 || nx >= width || ny < 0 || ny >= height || !walkable[ny * width + nx];
                        if (blocked)
                            pen += (d < 4) ? cardPen : diagPen;
                    }
                }

                // Ring-2 gentle bias so actors naturally prefer bridge centers & open ground
                if (pen == 0)
                {
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = x + DirX[d] * 2;
                        int ny = y + DirY[d] * 2;
                        if (nx >= 0 && nx < width && ny >= 0 && ny < height && !walkable[ny * width + nx])
                            pen += 16;
                    }
                }

                penalties[idx] = (byte)Mathf.Min(250, pen);
            }
        }
    }

    private static bool IsDynamicActorCollider(Collider2D col)
    {
        if (col.CompareTag("Player") || col.CompareTag("Enemy") || col.CompareTag("NPC"))
            return true;
        if (col.attachedRigidbody != null &&
            (col.attachedRigidbody.CompareTag("Player") ||
             col.attachedRigidbody.CompareTag("Enemy") ||
             col.attachedRigidbody.CompareTag("NPC")))
            return true;
        return col.GetComponentInParent<Enemy_Movement>() != null ||
               col.GetComponentInParent<NPC>() != null ||
               col.GetComponentInParent<Player_Movement>() != null ||
               col.GetComponentInParent<Loot>() != null;
    }

    private Bounds ComputeWorldBounds()
    {
        bool hasBounds = false;
        Bounds b = new Bounds(Vector3.zero, Vector3.one * 40f);

        TilemapRenderer[] tilemaps = FindObjectsByType<TilemapRenderer>(FindObjectsInactive.Exclude);
        for (int i = 0; i < tilemaps.Length; i++)
        {
            TilemapRenderer tr = tilemaps[i];
            if (tr == null) continue;
            Bounds tb = tr.bounds;
            if (tb.size.sqrMagnitude < 0.01f) continue;

            if (!hasBounds)
            {
                b = tb;
                hasBounds = true;
            }
            else
            {
                b.Encapsulate(tb);
            }
        }

        if (!hasBounds)
            b = new Bounds(Vector3.zero, new Vector3(120f, 120f, 1f));

        return b;
    }

    // =========================================================================
    // SMART ALTERNATE-ROUTE OBSTACLE REGISTRY
    // =========================================================================

    /// <summary>
    /// Temporarily penalizes cells around a spot where an actor hit an obstacle ahead so A*
    /// immediately chooses an alternate route around it instead of repeatedly pushing into it.
    /// </summary>
    public void ReportTemporaryObstacle(Vector2 worldPos, float radius = 0.60f, float duration = 3.5f, int penalty = 280)
    {
        PruneExpiredTempObstacles();

        float rad = Mathf.Clamp(radius, 0.25f, 2.5f);
        float now = Application.isPlaying ? Time.time : 0f;
        float exp = now + Mathf.Clamp(duration, 0.5f, 12f);

        // Refresh existing nearby temp obstacle instead of stacking duplicates
        for (int i = 0; i < tempObstacles.Count; i++)
        {
            if (Vector2.SqrMagnitude(tempObstacles[i].pos - worldPos) <= 0.16f)
            {
                TempObstacle updated = tempObstacles[i];
                updated.pos = (updated.pos + worldPos) * 0.5f;
                updated.radiusSq = Mathf.Max(updated.radiusSq, rad * rad);
                updated.expireTime = exp;
                updated.penalty = Mathf.Max(updated.penalty, penalty);
                tempObstacles[i] = updated;
                return;
            }
        }

        if (tempObstacles.Count >= 20)
            tempObstacles.RemoveAt(0);

        tempObstacles.Add(new TempObstacle
        {
            pos = worldPos,
            radiusSq = rad * rad,
            expireTime = exp,
            penalty = penalty
        });
    }

    private void PruneExpiredTempObstacles()
    {
        if (tempObstacles.Count == 0) return;
        if (!Application.isPlaying) { tempObstacles.Clear(); return; }
        float now = Time.time;
        for (int i = tempObstacles.Count - 1; i >= 0; i--)
        {
            if (now >= tempObstacles[i].expireTime)
                tempObstacles.RemoveAt(i);
        }
    }

    private int GetTempObstaclePenalty(Vector2 worldPos)
    {
        if (tempObstacles.Count == 0) return 0;
        int total = 0;
        for (int i = 0; i < tempObstacles.Count; i++)
        {
            if (Vector2.SqrMagnitude(worldPos - tempObstacles[i].pos) <= tempObstacles[i].radiusSq)
                total += tempObstacles[i].penalty;
        }
        return total;
    }

    /// <summary>
    /// Smart obstacle-ahead replanner: records the blocked spot ahead and runs A* to find
    /// a clean alternate detour around it.
    /// </summary>
    public bool TryFindSmartAlternatePath(Vector2 startWorld, Vector2 goalWorld, Vector2 blockedAheadWorld, bool isElevated, List<Vector2> outPath)
    {
        ReportTemporaryObstacle(blockedAheadWorld, 0.62f, 3.8f, 320);
        return TryFindPathInternal(startWorld, goalWorld, isElevated, outPath, allowFastStraightLine: false);
    }

    // =========================================================================
    // PUBLIC QUERIES & SHARED SMART STEERING
    // =========================================================================

    public bool IsWalkableWorld(Vector2 worldPos, bool isElevated)
    {
        if (!isBaked) BakeGrid();
        WorldToGrid(worldPos, out int gx, out int gy);
        return IsCellWalkable(gx, gy, isElevated);
    }

    public bool TryFindNearestWalkablePoint(Vector2 origin, bool isElevated, int searchRadiusCells, out Vector2 result)
    {
        if (!isBaked) BakeGrid();
        WorldToGrid(origin, out int sx, out int sy);
        if (FindNearestWalkableCell(sx, sy, isElevated, Mathf.Max(1, searchRadiusCells), out int fx, out int fy))
        {
            result = GridToWorld(fx, fy);
            return true;
        }
        result = origin;
        return false;
    }

    public bool HasClearLineOfSight(Vector2 from, Vector2 to, bool isElevated, float radius = 0.24f)
    {
        if (!isBaked) BakeGrid();

        Vector2 delta = to - from;
        float dist = delta.magnitude;
        if (dist <= 0.10f) return true;

        ContactFilter2D filter = new ContactFilter2D
        {
            useTriggers = false,
            useLayerMask = true,
            layerMask = ~actorExcludeLayerMask
        };

        int hits = Physics2D.CircleCast(from, radius, delta / dist, filter, castBuffer, dist);
        for (int i = 0; i < hits; i++)
        {
            Collider2D col = castBuffer[i].collider;
            if (col == null || col.isTrigger) continue;
            if (IsDynamicActorCollider(col)) continue;

            if (isElevated && mountainColliders.Contains(col) && !upperBoundaryColliders.Contains(col))
                continue;
            if (!isElevated && upperBoundaryColliders.Contains(col) && !mountainColliders.Contains(col))
                continue;

            return false;
        }

        return true;
    }

    /// <summary>
    /// Shared obstacle-aware feeler adjustment used by ALL auto-moving actors (Escorts, Patrols,
    /// Wanderers, Enemies, and AutoTestBot) so narrow bridge lips and cliff corners never snag.
    /// </summary>
    public Vector2 ApplyCornerSlideFeelers(Vector2 currentPos, Vector2 desiredDir, bool isElevated, float probeDist = 0.65f, float feelerRadius = 0.24f)
    {
        if (desiredDir.sqrMagnitude <= 0.0001f) return Vector2.zero;
        desiredDir.Normalize();

        if (HasClearLineOfSight(currentPos, currentPos + desiredDir * probeDist, isElevated, feelerRadius))
            return desiredDir;

        Vector2 bestDir = desiredDir;
        float bestScore = -999f;
        bool foundClear = false;

        for (int i = 0; i < FeelerAngles.Length; i++)
        {
            Vector2 cand = RotateVector(desiredDir, FeelerAngles[i]);
            if (HasClearLineOfSight(currentPos, currentPos + cand * probeDist, isElevated, feelerRadius * 0.88f))
            {
                float score = Vector2.Dot(cand, desiredDir);
                Vector2 probePt = currentPos + cand * probeDist;
                if (IsWalkableWorld(probePt, isElevated))
                    score += 0.45f;
                if (GetTempObstaclePenalty(probePt) > 0)
                    score -= 0.60f;

                if (!foundClear || score > bestScore)
                {
                    foundClear = true;
                    bestScore = score;
                    bestDir = cand;
                }
            }
        }

        return bestDir;
    }

    private static Vector2 RotateVector(Vector2 v, float degrees)
    {
        float rad = degrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(rad);
        float sin = Mathf.Sin(rad);
        return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos).normalized;
    }

    public bool TryFindPath(Vector2 startWorld, Vector2 goalWorld, bool isElevated, List<Vector2> outPath)
    {
        return TryFindPathInternal(startWorld, goalWorld, isElevated, outPath, allowFastStraightLine: true);
    }

    private bool TryFindPathInternal(Vector2 startWorld, Vector2 goalWorld, bool isElevated, List<Vector2> outPath, bool allowFastStraightLine)
    {
        if (outPath == null) return false;
        outPath.Clear();

        if (!isBaked) BakeGrid();
        if (width <= 0 || height <= 0) return false;

        PruneExpiredTempObstacles();

        // Fast path: genuinely unobstructed straight line with full actor clearance (and no temp detour active)
        if (allowFastStraightLine &&
            tempObstacles.Count == 0 &&
            HasClearLineOfSight(startWorld, goalWorld, isElevated, 0.30f))
        {
            outPath.Add(goalWorld);
            return true;
        }

        WorldToGrid(startWorld, out int sx, out int sy);
        WorldToGrid(goalWorld, out int gx, out int gy);

        if (!IsCellWalkable(sx, sy, isElevated))
        {
            if (!FindNearestWalkableCell(sx, sy, isElevated, 8, out sx, out sy))
                return false;
        }

        if (!IsCellWalkable(gx, gy, isElevated))
        {
            if (!FindNearestWalkableCell(gx, gy, isElevated, 10, out gx, out gy))
                return false;
        }

        int startIdx = sy * width + sx;
        int goalIdx = gy * width + gx;
        if (startIdx == goalIdx)
        {
            outPath.Add(goalWorld);
            return true;
        }

        bool[] walkable = isElevated ? elevatedWalkable : groundWalkable;
        byte[] penalties = isElevated ? elevatedWallPenalty : groundWallPenalty;
        int nodeBudget = Mathf.Max(maxNodesPerQuery, 35000);
        bool hasTempObs = tempObstacles.Count > 0;

        currentSearchStamp++;
        if (currentSearchStamp >= int.MaxValue - 2)
        {
            Array.Clear(closedStamp, 0, closedStamp.Length);
            Array.Clear(openStamp, 0, openStamp.Length);
            currentSearchStamp = 1;
        }
        int stamp = currentSearchStamp;

        heapCount = 0;
        gScore[startIdx] = 0;
        cameFrom[startIdx] = -1;
        openStamp[startIdx] = stamp;
        HeapPush(startIdx, OctileHeuristic(sx, sy, gx, gy));

        int expanded = 0;
        int bestFallbackIdx = startIdx;
        int bestFallbackH = OctileHeuristic(sx, sy, gx, gy);
        bool reachedGoal = false;

        while (heapCount > 0 && expanded < nodeBudget)
        {
            int cur = HeapPop();
            if (closedStamp[cur] == stamp) continue;
            closedStamp[cur] = stamp;
            expanded++;

            if (cur == goalIdx)
            {
                reachedGoal = true;
                break;
            }

            int cx = cur % width;
            int cy = cur / width;

            int hNow = OctileHeuristic(cx, cy, gx, gy);
            if (hNow < bestFallbackH)
            {
                bestFallbackH = hNow;
                bestFallbackIdx = cur;
            }

            int curG = gScore[cur];

            for (int d = 0; d < 8; d++)
            {
                int nx = cx + DirX[d];
                int ny = cy + DirY[d];
                if (nx < 0 || nx >= width || ny < 0 || ny >= height) continue;

                int nIdx = ny * width + nx;
                if (!walkable[nIdx] || closedStamp[nIdx] == stamp) continue;

                // Prevent diagonal corner cutting through solid wall corners
                if (d >= 4)
                {
                    if (!walkable[cy * width + nx] || !walkable[ny * width + cx])
                        continue;
                }

                // Soft wall-proximity penalty + dynamic temp obstacle penalty steer actors around obstacles & down bridge centers
                int stepCost = DirCost[d] + penalties[nIdx];
                if (hasTempObs && nIdx != goalIdx)
                    stepCost += GetTempObstaclePenalty(GridToWorld(nx, ny));

                int tentativeG = curG + stepCost;
                if (openStamp[nIdx] != stamp || tentativeG < gScore[nIdx])
                {
                    cameFrom[nIdx] = cur;
                    gScore[nIdx] = tentativeG;
                    openStamp[nIdx] = stamp;
                    int f = tentativeG + OctileHeuristic(nx, ny, gx, gy);
                    HeapPush(nIdx, f);
                }
            }
        }

        int endIdx = reachedGoal ? goalIdx : bestFallbackIdx;
        if (endIdx == startIdx) return false;

        rawPathScratch.Clear();
        rawCellScratch.Clear();
        int trace = endIdx;
        int guard = 0;
        while (trace != -1 && trace != startIdx && guard < 3072)
        {
            int tx = trace % width;
            int ty = trace / width;
            rawPathScratch.Add(GridToWorld(tx, ty));
            rawCellScratch.Add(trace);
            trace = cameFrom[trace];
            guard++;
        }

        if (rawPathScratch.Count == 0) return false;
        rawPathScratch.Reverse();
        rawCellScratch.Reverse();

        if (reachedGoal && HasClearLineOfSight(rawPathScratch[rawPathScratch.Count - 1], goalWorld, isElevated, 0.24f))
            rawPathScratch[rawPathScratch.Count - 1] = goalWorld;

        // Bridge-safe string-pull smoothing: preserves exact centerline waypoints through narrow bridges/doorways!
        SmoothPath(startWorld, rawPathScratch, rawCellScratch, penalties, isElevated, outPath);
        return outPath.Count > 0;
    }

    private void SmoothPath(
        Vector2 startWorld,
        List<Vector2> raw,
        List<int> rawCells,
        byte[] penalties,
        bool isElevated,
        List<Vector2> output)
    {
        output.Clear();
        if (raw.Count <= 1)
        {
            if (raw.Count == 1) output.Add(raw[0]);
            return;
        }

        int narrowThreshold = Mathf.Max(20, cardinalWallPenalty);
        Vector2 anchor = startWorld;
        int idx = 0;

        while (idx < raw.Count)
        {
            // Never string-pull diagonally across narrow bridge mouths or tight corridors!
            bool inTightCorridor = penalties[rawCells[idx]] >= narrowThreshold;
            if (inTightCorridor)
            {
                output.Add(raw[idx]);
                anchor = raw[idx];
                idx++;
                continue;
            }

            int furthest = idx;
            int maxLookahead = Mathf.Min(raw.Count - 1, idx + 8);
            for (int probe = idx + 1; probe <= maxLookahead; probe++)
            {
                // Stop lookahead as soon as we approach a narrow bridge entrance so we enter straight!
                if (penalties[rawCells[probe]] >= narrowThreshold)
                    break;

                if (HasClearLineOfSight(anchor, raw[probe], isElevated, 0.36f))
                    furthest = probe;
                else
                    break;
            }

            output.Add(raw[furthest]);
            anchor = raw[furthest];
            idx = furthest + 1;
        }
    }

    // --- Grid & Heap Internals ---

    private bool IsCellWalkable(int gx, int gy, bool isElevated)
    {
        if (gx < 0 || gx >= width || gy < 0 || gy >= height) return false;
        bool[] arr = isElevated ? elevatedWalkable : groundWalkable;
        return arr[gy * width + gx];
    }

    private bool FindNearestWalkableCell(int cx, int cy, bool isElevated, int maxRadius, out int outX, out int outY)
    {
        if (IsCellWalkable(cx, cy, isElevated))
        {
            outX = cx;
            outY = cy;
            return true;
        }

        byte[] penalties = isElevated ? elevatedWallPenalty : groundWallPenalty;

        for (int r = 1; r <= maxRadius; r++)
        {
            int bestScore = int.MaxValue;
            int bx = -1, by = -1;

            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                    int nx = cx + dx;
                    int ny = cy + dy;
                    if (!IsCellWalkable(nx, ny, isElevated)) continue;

                    int dSq = dx * dx + dy * dy;
                    int pen = penalties != null ? penalties[ny * width + nx] : 0;
                    int score = dSq * 100 + pen;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bx = nx;
                        by = ny;
                    }
                }
            }

            if (bx >= 0)
            {
                outX = bx;
                outY = by;
                return true;
            }
        }

        outX = cx;
        outY = cy;
        return false;
    }

    private void WorldToGrid(Vector2 worldPos, out int gx, out int gy)
    {
        gx = Mathf.Clamp(Mathf.FloorToInt((worldPos.x - gridOrigin.x) / cellSize), 0, width - 1);
        gy = Mathf.Clamp(Mathf.FloorToInt((worldPos.y - gridOrigin.y) / cellSize), 0, height - 1);
    }

    private Vector2 GridToWorld(int gx, int gy)
    {
        return new Vector2(
            gridOrigin.x + (gx + 0.5f) * cellSize,
            gridOrigin.y + (gy + 0.5f) * cellSize);
    }

    private static int OctileHeuristic(int x1, int y1, int x2, int y2)
    {
        int dx = Mathf.Abs(x1 - x2);
        int dy = Mathf.Abs(y1 - y2);
        return dx > dy ? 14 * dy + 10 * (dx - dy) : 14 * dx + 10 * (dy - dx);
    }

    private void HeapPush(int nodeIdx, int fVal)
    {
        if (heapCount >= heapIndices.Length - 1) return;
        int i = heapCount++;
        heapIndices[i] = nodeIdx;
        heapFValues[i] = fVal;

        while (i > 0)
        {
            int parent = (i - 1) >> 1;
            if (heapFValues[parent] <= heapFValues[i]) break;
            SwapHeap(i, parent);
            i = parent;
        }
    }

    private int HeapPop()
    {
        int root = heapIndices[0];
        heapCount--;
        if (heapCount > 0)
        {
            heapIndices[0] = heapIndices[heapCount];
            heapFValues[0] = heapFValues[heapCount];
            int i = 0;
            while (true)
            {
                int left = (i << 1) + 1;
                int right = left + 1;
                int smallest = i;

                if (left < heapCount && heapFValues[left] < heapFValues[smallest]) smallest = left;
                if (right < heapCount && heapFValues[right] < heapFValues[smallest]) smallest = right;
                if (smallest == i) break;

                SwapHeap(i, smallest);
                i = smallest;
            }
        }
        return root;
    }

    private void SwapHeap(int a, int b)
    {
        int ti = heapIndices[a];
        heapIndices[a] = heapIndices[b];
        heapIndices[b] = ti;

        int tf = heapFValues[a];
        heapFValues[a] = heapFValues[b];
        heapFValues[b] = tf;
    }

    private void OnDrawGizmosSelected()
    {
        if (!drawWalkabilityGizmos || !isBaked || groundWalkable == null) return;

        Vector3 camPos = Camera.current != null ? Camera.current.transform.position : Vector3.zero;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Vector2 wp = GridToWorld(x, y);
                if (Mathf.Abs(wp.x - camPos.x) > 16f || Mathf.Abs(wp.y - camPos.y) > 12f) continue;

                int idx = y * width + x;
                Gizmos.color = groundWalkable[idx]
                    ? new Color(0.2f, 0.9f, 0.4f, 0.20f)
                    : new Color(0.95f, 0.2f, 0.2f, 0.35f);
                Gizmos.DrawCube(wp, Vector3.one * (cellSize * 0.8f));
            }
        }
    }
}
