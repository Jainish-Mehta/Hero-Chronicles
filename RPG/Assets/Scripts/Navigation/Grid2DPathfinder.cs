using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class Grid2DPathfinder : MonoBehaviour
{
    public static Grid2DPathfinder Instance { get; private set; }

    [Header("Grid Resolution")]
    [Tooltip("World units per A* cell. 0.50 balances bridge/doorway precision with sub-millisecond queries.")]
    public float cellSize = 0.50f;
    [Tooltip("Radius checked around each cell center for static obstacles.")]
    public float obstacleCheckRadius = 0.24f;
    [Tooltip("Maximum cells per axis (auto-scales cellSize if map exceeds this).")]
    public int maxGridDimension = 340;
    [Tooltip("Maximum A* node expansions per query to guarantee zero frame spikes.")]
    public int maxNodesPerQuery = 1400;

    [Header("Debug")]
    public bool drawWalkabilityGizmos = false;

    private bool isBaked;
    private Vector2 gridOrigin;
    private int width;
    private int height;
    private bool[] groundWalkable;
    private bool[] elevatedWalkable;

    private int actorExcludeLayerMask;
    private readonly HashSet<Collider2D> mountainColliders = new HashSet<Collider2D>();
    private readonly HashSet<Collider2D> upperBoundaryColliders = new HashSet<Collider2D>();
    private readonly Collider2D[] overlapBuffer = new Collider2D[24];
    private readonly RaycastHit2D[] castBuffer = new RaycastHit2D[16];

    // Reusable A* scratch buffers (zero GC per query)
    private int[] gScore;
    private int[] cameFrom;
    private int[] closedStamp;
    private int[] openStamp;
    private int currentSearchStamp;
    private int[] heapIndices;
    private int[] heapFValues;
    private int heapCount;

    private static readonly int[] DirX = { 1, -1, 0, 0, 1, 1, -1, -1 };
    private static readonly int[] DirY = { 0, 0, 1, -1, 1, -1, 1, -1 };
    private static readonly int[] DirCost = { 10, 10, 10, 10, 14, 14, 14, 14 };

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
        BuildExcludeMask();
        mountainColliders.Clear();
        upperBoundaryColliders.Clear();
        NewElevationEntry.CollectElevationColliderSets(mountainColliders, upperBoundaryColliders);

        Bounds worldBounds = ComputeWorldBounds();
        float spanX = Mathf.Max(10f, worldBounds.size.x + 4f);
        float spanY = Mathf.Max(10f, worldBounds.size.y + 4f);

        float safeCell = Mathf.Clamp(cellSize, 0.35f, 1.25f);
        int reqW = Mathf.CeilToInt(spanX / safeCell);
        int reqH = Mathf.CeilToInt(spanY / safeCell);
        if (reqW > maxGridDimension || reqH > maxGridDimension)
        {
            float scaleUp = Mathf.Max((float)reqW / maxGridDimension, (float)reqH / maxGridDimension);
            safeCell *= scaleUp;
            cellSize = safeCell;
            reqW = Mathf.CeilToInt(spanX / safeCell);
            reqH = Mathf.CeilToInt(spanY / safeCell);
        }

        width = Mathf.Max(8, reqW);
        height = Mathf.Max(8, reqH);
        gridOrigin = new Vector2(worldBounds.min.x - 2f, worldBounds.min.y - 2f);

        int total = width * height;
        groundWalkable = new bool[total];
        elevatedWalkable = new bool[total];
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

        float checkRad = Mathf.Min(obstacleCheckRadius, cellSize * 0.48f);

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

        isBaked = true;
        Debug.Log($"[Grid2DPathfinder] Baked {width}x{height} dual-elevation grid (cell={cellSize:0.00}u, mountainCols={mountainColliders.Count}, upperCols={upperBoundaryColliders.Count}).");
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
    // PUBLIC QUERIES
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

    public bool HasClearLineOfSight(Vector2 from, Vector2 to, bool isElevated, float radius = 0.22f)
    {
        if (!isBaked) BakeGrid();

        Vector2 delta = to - from;
        float dist = delta.magnitude;
        if (dist <= 0.12f) return true;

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

    public bool TryFindPath(Vector2 startWorld, Vector2 goalWorld, bool isElevated, List<Vector2> outPath)
    {
        if (outPath == null) return false;
        outPath.Clear();

        if (!isBaked) BakeGrid();
        if (width <= 0 || height <= 0) return false;

        // Fast path: unobstructed straight line needs zero A* work
        if (HasClearLineOfSight(startWorld, goalWorld, isElevated, 0.23f))
        {
            outPath.Add(goalWorld);
            return true;
        }

        WorldToGrid(startWorld, out int sx, out int sy);
        WorldToGrid(goalWorld, out int gx, out int gy);

        if (!IsCellWalkable(sx, sy, isElevated))
        {
            if (!FindNearestWalkableCell(sx, sy, isElevated, 5, out sx, out sy))
                return false;
        }

        if (!IsCellWalkable(gx, gy, isElevated))
        {
            if (!FindNearestWalkableCell(gx, gy, isElevated, 6, out gx, out gy))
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

        while (heapCount > 0 && expanded < maxNodesPerQuery)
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

                int tentativeG = curG + DirCost[d];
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

        // Reconstruct raw grid path
        List<Vector2> raw = new List<Vector2>(48);
        int trace = endIdx;
        int guard = 0;
        while (trace != -1 && trace != startIdx && guard < 1024)
        {
            int tx = trace % width;
            int ty = trace / width;
            raw.Add(GridToWorld(tx, ty));
            trace = cameFrom[trace];
            guard++;
        }

        if (raw.Count == 0) return false;
        raw.Reverse();

        if (reachedGoal)
            raw[raw.Count - 1] = goalWorld;

        // Line-of-sight string-pull smoothing so actors walk naturally instead of zig-zagging
        SmoothPath(startWorld, raw, isElevated, outPath);
        return outPath.Count > 0;
    }

    private void SmoothPath(Vector2 startWorld, List<Vector2> raw, bool isElevated, List<Vector2> output)
    {
        output.Clear();
        if (raw.Count <= 1)
        {
            if (raw.Count == 1) output.Add(raw[0]);
            return;
        }

        Vector2 anchor = startWorld;
        int idx = 0;

        while (idx < raw.Count)
        {
            int furthest = idx;
            int maxLookahead = Mathf.Min(raw.Count - 1, idx + 12);
            for (int probe = maxLookahead; probe > idx; probe--)
            {
                if (HasClearLineOfSight(anchor, raw[probe], isElevated, 0.24f))
                {
                    furthest = probe;
                    break;
                }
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

        for (int r = 1; r <= maxRadius; r++)
        {
            int bestDistSq = int.MaxValue;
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
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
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