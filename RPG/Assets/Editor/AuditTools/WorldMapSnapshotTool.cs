using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

public static class WorldMapSnapshotTool
{
    private const string SinglePlayerScenePath = "Assets/Scenes/SinglePlayerScene.unity";

    private class MarkedEntity
    {
        public string code;
        public string category;
        public string hierarchyPath;
        public string details;
        public Vector2 worldPos;
        public int sortingOrder;
        public bool isElevated;
        public string islandName;
        public bool isWalkable;
        public Color color;
        public Vector2Int pixelPos;
        public RectInt labelRect;
    }

    [MenuItem("Dungeon/Audit Tools/Export Full Marked World Map & Object Table", priority = 20)]
    public static void ExportFullWorldMapAndTable()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        if (!File.Exists(SinglePlayerScenePath))
        {
            EditorUtility.DisplayDialog("Scene Not Found", "Expected " + SinglePlayerScenePath, "OK");
            return;
        }

        Scene spScene = EditorSceneManager.OpenScene(SinglePlayerScenePath, OpenSceneMode.Single);
        Physics2D.SyncTransforms();

        Grid2DPathfinder pf = UnityEngine.Object.FindAnyObjectByType<Grid2DPathfinder>(FindObjectsInactive.Include);
        if (pf != null) pf.BakeGrid();

        // 1. Collect all movable world entities & island bounds
        LocationVisitedTrigger[] islandTriggers = UnityEngine.Object.FindObjectsByType<LocationVisitedTrigger>(
            FindObjectsInactive.Include);

        List<MarkedEntity> entities = CollectEntities(pf, islandTriggers);

        // 2. Compute tight world framing bounds around all tilemaps + islands + entities (ignore off-map > 250u)
        Bounds worldBounds = ComputePlayableWorldBounds(entities, islandTriggers);
        worldBounds.Expand(new Vector3(14f, 14f, 0f));

        // Ensure clean aspect ratio up to 2400px on longest side
        float aspect = Mathf.Max(0.25f, worldBounds.size.x / Mathf.Max(1f, worldBounds.size.y));
        int texW, texH;
        if (aspect >= 1f)
        {
            texW = 2400;
            texH = Mathf.Clamp(Mathf.RoundToInt(2400f / aspect), 800, 2400);
        }
        else
        {
            texH = 2400;
            texW = Mathf.Clamp(Mathf.RoundToInt(2400f * aspect), 800, 2400);
        }

        // Exact orthographic camera half-extents matching rendered texture
        float orthoSize = Mathf.Max(worldBounds.extents.y, worldBounds.extents.x / ((float)texW / texH));
        float camHalfH = orthoSize;
        float camHalfW = orthoSize * ((float)texW / texH);
        Vector2 camCenter = new Vector2(worldBounds.center.x, worldBounds.center.y);

        // 3. Render Clean Full-World Map (all obstacles, tilemaps, houses, trees, bridges, NPCs, enemies visible; UI hidden)
        Texture2D cleanTex = RenderWorldCamera(camCenter, orthoSize, texW, texH);
        if (cleanTex == null)
        {
            EditorUtility.DisplayDialog("Render Failed", "Could not capture orthographic map render.", "OK");
            return;
        }

        // Clone texture for annotated version
        Texture2D markedTex = new Texture2D(texW, texH, TextureFormat.RGBA32, false);
        markedTex.SetPixels32(cleanTex.GetPixels32());

        // 4. Draw subtle 10-unit world coordinate grid on both Clean & Marked maps
        DrawCoordinateGrid(cleanTex, camCenter, camHalfW, camHalfH, new Color32(255, 255, 255, 42));
        DrawCoordinateGrid(markedTex, camCenter, camHalfW, camHalfH, new Color32(255, 255, 255, 52));

        // 5. Draw island labels + escort route lines + non-overlapping entity markers + legend on Marked map
        DrawIslandLabels(markedTex, islandTriggers, camCenter, camHalfW, camHalfH);
        DrawEscortRouteOverlays(markedTex, camCenter, camHalfW, camHalfH);
        DrawEntityMarkers(markedTex, entities, camCenter, camHalfW, camHalfH);
        DrawLegend(markedTex, entities.Count);

        cleanTex.Apply(false);
        markedTex.Apply(false);

        // 6. Export PNGs & Hierarchy Audit Table
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string outDir = Path.Combine(projectRoot, "AuditBundles", "WorldMapSnapshot");
        Directory.CreateDirectory(outDir);

        string cleanPath = Path.Combine(outDir, "01_FullMap_Clean.png");
        string markedPath = Path.Combine(outDir, "02_FullMap_Marked.png");
        string tablePath = Path.Combine(outDir, "03_WorldObjects_Audit.txt");

        File.WriteAllBytes(cleanPath, cleanTex.EncodeToPNG());
        File.WriteAllBytes(markedPath, markedTex.EncodeToPNG());
        File.WriteAllText(tablePath, BuildAuditReport(entities, islandTriggers, camCenter, camHalfW, camHalfH), new UTF8Encoding(false));

        UnityEngine.Object.DestroyImmediate(cleanTex);
        UnityEngine.Object.DestroyImmediate(markedTex);

        Debug.Log("[WorldMapSnapshotTool] Exported " + entities.Count + " marked world objects to: " + outDir);
        EditorUtility.RevealInFinder(markedPath);
        EditorUtility.DisplayDialog(
            "Full World Map & Object Table Exported",
            "Exported " + entities.Count + " movable world objects:\n\n" +
            "- 01_FullMap_Clean.png (clean world + 10u grid)\n" +
            "- 02_FullMap_Marked.png (all NPCs, Merchants, Shops, Enemies, Pickups, Waypoints marked)\n" +
            "- 03_WorldObjects_Audit.txt (exact Hierarchy paths, coords, islands & walkability)\n\n" +
            "Upload 02_FullMap_Marked.png + 03_WorldObjects_Audit.txt so we can plan every move cleanly!",
            "OK");
    }

    // =========================================================================
    // ENTITY COLLECTION
    // =========================================================================

    private static List<MarkedEntity> CollectEntities(Grid2DPathfinder pf, LocationVisitedTrigger[] islands)
    {
        var list = new List<MarkedEntity>();
        var seen = new HashSet<GameObject>();

        // 1. Player
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null && IsInsidePlayableRange(player.transform.position))
        {
            seen.Add(player);
            list.Add(MakeEntity("PL", "Player", player, "Player Spawn", new Color(1.0f, 1.0f, 1.0f, 1f), pf, islands));
        }

        // 2. Merchants & Buy-Only Shops
        ShopInteraction[] shops = UnityEngine.Object.FindObjectsByType<ShopInteraction>(FindObjectsInactive.Include);
        Array.Sort(shops, (a, b) => string.CompareOrdinal(GetHierarchyPath(a.transform), GetHierarchyPath(b.transform)));
        int mIdx = 0, sIdx = 0;
        for (int i = 0; i < shops.Length; i++)
        {
            ShopInteraction si = shops[i];
            if (si == null || !si.gameObject.activeInHierarchy || !IsInsidePlayableRange(si.transform.position)) continue;
            seen.Add(si.gameObject);
            if (si.shopMode == ShopMode.MaterialMerchant)
            {
                mIdx++;
                string label = string.IsNullOrWhiteSpace(si.merchantDisplayName) ? si.gameObject.name : si.merchantDisplayName;
                list.Add(MakeEntity("M" + mIdx, "Merchant", si.gameObject, label + " (Merchant)", new Color(1.00f, 0.84f, 0.16f, 1f), pf, islands));
            }
            else
            {
                sIdx++;
                list.Add(MakeEntity("S" + sIdx, "Shop", si.gameObject, "Buy-Only Shop", new Color(0.24f, 0.62f, 1.00f, 1f), pf, islands));
            }
        }

        // 3. NPCs (excluding Merchants already logged)
        NPC[] npcs = UnityEngine.Object.FindObjectsByType<NPC>(FindObjectsInactive.Include);
        Array.Sort(npcs, (a, b) => string.CompareOrdinal(GetHierarchyPath(a.transform), GetHierarchyPath(b.transform)));
        int nIdx = 0;
        for (int i = 0; i < npcs.Length; i++)
        {
            NPC npc = npcs[i];
            if (npc == null || !npc.gameObject.activeInHierarchy || seen.Contains(npc.gameObject)) continue;
            if (!IsInsidePlayableRange(npc.transform.position)) continue;
            seen.Add(npc.gameObject);
            nIdx++;

            NPC_NameTag tag = npc.GetComponent<NPC_NameTag>();
            string disp = tag != null ? tag.ResolveDisplayName() : npc.gameObject.name;
            string detail = disp + " [" + npc.currentState + "]";
            list.Add(MakeEntity("N" + nIdx, "NPC", npc.gameObject, detail, new Color(0.18f, 0.94f, 0.96f, 1f), pf, islands));
        }

        // 4. Waypoints
        TeleportPoint[] wps = UnityEngine.Object.FindObjectsByType<TeleportPoint>(FindObjectsInactive.Include);
        Array.Sort(wps, (a, b) => string.CompareOrdinal(GetHierarchyPath(a.transform), GetHierarchyPath(b.transform)));
        int wIdx = 0;
        for (int i = 0; i < wps.Length; i++)
        {
            TeleportPoint wp = wps[i];
            if (wp == null || !wp.gameObject.activeInHierarchy || seen.Contains(wp.gameObject)) continue;
            if (!IsInsidePlayableRange(wp.transform.position)) continue;
            seen.Add(wp.gameObject);
            wIdx++;
            string wpLabel = string.IsNullOrWhiteSpace(wp.waypointName) ? wp.gameObject.name : wp.waypointName;
            list.Add(MakeEntity("W" + wIdx, "Waypoint", wp.gameObject, wpLabel, new Color(0.95f, 0.36f, 0.96f, 1f), pf, islands));
        }

        // 5. World Pickups (Loot / PersistentPickup)
        Loot[] loots = UnityEngine.Object.FindObjectsByType<Loot>(FindObjectsInactive.Include);
        Array.Sort(loots, (a, b) => string.CompareOrdinal(GetHierarchyPath(a.transform), GetHierarchyPath(b.transform)));
        int pIdx = 0;
        for (int i = 0; i < loots.Length; i++)
        {
            Loot lt = loots[i];
            if (lt == null || !lt.gameObject.activeInHierarchy || seen.Contains(lt.gameObject)) continue;
            if (!IsInsidePlayableRange(lt.transform.position)) continue;
            seen.Add(lt.gameObject);
            pIdx++;
            string itemLabel = lt.itemSO != null ? (lt.itemSO.itemName + " x" + lt.quantity) : lt.gameObject.name;
            list.Add(MakeEntity("P" + pIdx, "Pickup", lt.gameObject, itemLabel, new Color(0.28f, 0.96f, 0.42f, 1f), pf, islands));
        }

        PersistentPickup[] ppups = UnityEngine.Object.FindObjectsByType<PersistentPickup>(FindObjectsInactive.Include);
        for (int i = 0; i < ppups.Length; i++)
        {
            PersistentPickup pp = ppups[i];
            if (pp == null || !pp.gameObject.activeInHierarchy || seen.Contains(pp.gameObject)) continue;
            if (!IsInsidePlayableRange(pp.transform.position)) continue;
            seen.Add(pp.gameObject);
            pIdx++;
            list.Add(MakeEntity("P" + pIdx, "Pickup", pp.gameObject, "Pickup(" + pp.pickupId + ")", new Color(0.28f, 0.96f, 0.42f, 1f), pf, islands));
        }

        // 6. Enemies (Normal, Elite, Boss)
        EnemyHealth[] enemies = UnityEngine.Object.FindObjectsByType<EnemyHealth>(FindObjectsInactive.Include);
        Array.Sort(enemies, (a, b) => string.CompareOrdinal(GetHierarchyPath(a.transform), GetHierarchyPath(b.transform)));
        int eIdx = 0, elIdx = 0, bsIdx = 0;
        for (int i = 0; i < enemies.Length; i++)
        {
            EnemyHealth eh = enemies[i];
            if (eh == null || !eh.gameObject.activeInHierarchy || seen.Contains(eh.gameObject)) continue;
            if (!IsInsidePlayableRange(eh.transform.position)) continue;
            seen.Add(eh.gameObject);

            EnemyTierController etc = eh.GetComponent<EnemyTierController>();
            EnemyTier tier = etc != null ? etc.tier : EnemyTier.Normal;

            if (tier == EnemyTier.Boss)
            {
                bsIdx++;
                list.Add(MakeEntity("B" + bsIdx, "Boss", eh.gameObject, eh.monsterId + " [Boss]", new Color(0.92f, 0.14f, 0.48f, 1f), pf, islands));
            }
            else if (tier == EnemyTier.Elite)
            {
                elIdx++;
                list.Add(MakeEntity("L" + elIdx, "Elite", eh.gameObject, eh.monsterId + " [Elite]", new Color(1.00f, 0.50f, 0.12f, 1f), pf, islands));
            }
            else
            {
                eIdx++;
                list.Add(MakeEntity("E" + eIdx, "Enemy", eh.gameObject, eh.monsterId + " [Normal]", new Color(0.96f, 0.22f, 0.22f, 1f), pf, islands));
            }
        }

        return list;
    }

    private static MarkedEntity MakeEntity(
        string code, string category, GameObject go, string details, Color color,
        Grid2DPathfinder pf, LocationVisitedTrigger[] islands)
    {
        Vector2 pos = go.transform.position;
        SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
        if (sr == null) sr = go.GetComponentInChildren<SpriteRenderer>();
        int sortOrd = sr != null ? sr.sortingOrder : 9;
        bool elev = sortOrd >= 15;
        bool walkable = pf == null || pf.IsWalkableWorld(pos, elev);

        return new MarkedEntity
        {
            code = code,
            category = category,
            hierarchyPath = GetHierarchyPath(go.transform),
            details = details,
            worldPos = pos,
            sortingOrder = sortOrd,
            isElevated = elev,
            islandName = ResolveIslandName(pos, islands),
            isWalkable = walkable,
            color = color
        };
    }

    private static string ResolveIslandName(Vector2 pos, LocationVisitedTrigger[] islands)
    {
        if (islands == null) return "Unknown";
        string bestNear = "Water/Bridge";
        float bestDist = float.MaxValue;

        for (int i = 0; i < islands.Length; i++)
        {
            LocationVisitedTrigger tr = islands[i];
            if (tr == null) continue;
            string name = tr.Location != null && !string.IsNullOrWhiteSpace(tr.Location.displayName)
                ? tr.Location.displayName
                : tr.gameObject.name;

            Collider2D col = tr.GetComponent<Collider2D>();
            if (col != null)
            {
                if (col.OverlapPoint(pos))
                    return name;
                float d = Vector2.Distance(pos, col.ClosestPoint(pos));
                if (d < bestDist && d <= 8f)
                {
                    bestDist = d;
                    bestNear = "Near " + name;
                }
            }
        }
        return bestNear;
    }

    private static bool IsInsidePlayableRange(Vector3 p)
    {
        return Mathf.Abs(p.x) < 220f && Mathf.Abs(p.y) < 220f;
    }

    private static Bounds ComputePlayableWorldBounds(List<MarkedEntity> entities, LocationVisitedTrigger[] islands)
    {
        bool initialized = false;
        Bounds b = new Bounds(Vector3.zero, Vector3.zero);

        for (int i = 0; i < islands.Length; i++)
        {
            if (islands[i] == null) continue;
            Collider2D col = islands[i].GetComponent<Collider2D>();
            if (col == null || !IsInsidePlayableRange(col.bounds.center)) continue;
            if (!initialized) { b = col.bounds; initialized = true; }
            else b.Encapsulate(col.bounds);
        }

        for (int i = 0; i < entities.Count; i++)
        {
            Vector3 p = new Vector3(entities[i].worldPos.x, entities[i].worldPos.y, 0f);
            if (!initialized) { b = new Bounds(p, Vector3.one * 4f); initialized = true; }
            else b.Encapsulate(p);
        }

        TilemapRenderer[] tilemaps = UnityEngine.Object.FindObjectsByType<TilemapRenderer>(FindObjectsInactive.Exclude);
        for (int i = 0; i < tilemaps.Length; i++)
        {
            TilemapRenderer tr = tilemaps[i];
            if (tr == null || !tr.enabled) continue;
            Bounds tb = tr.bounds;
            if (tb.size.x > 1f && tb.size.x < 300f && tb.size.y < 300f && IsInsidePlayableRange(tb.center))
            {
                if (!initialized) { b = tb; initialized = true; }
                else b.Encapsulate(tb);
            }
        }

        if (!initialized)
            b = new Bounds(Vector3.zero, new Vector3(140f, 120f, 1f));

        return b;
    }

    // =========================================================================
    // FULL-WORLD ORTHOGRAPHIC CAMERA CAPTURE
    // =========================================================================

    private static Texture2D RenderWorldCamera(Vector2 center, float orthoSize, int width, int height)
    {
        // Temporarily disable world-space Canvases (nameplates/markers/HP sliders) so the terrain & sprites render cleanly
        Canvas[] allCanvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude);
        var disabledCanvases = new List<Canvas>(allCanvases.Length);
        for (int i = 0; i < allCanvases.Length; i++)
        {
            if (allCanvases[i] != null && allCanvases[i].enabled)
            {
                allCanvases[i].enabled = false;
                disabledCanvases.Add(allCanvases[i]);
            }
        }

        GameObject camGo = new GameObject("__TempWorldMapSnapshotCam");
        Camera cam = null;
        RenderTexture rt = null;
        RenderTexture prevRt = RenderTexture.active;
        Texture2D tex = null;

        try
        {
            cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = orthoSize;
            cam.aspect = (float)width / height;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.14f, 0.42f, 0.56f, 1f);
            cam.cullingMask = ~(1 << 5); // Everything except UI layer 5 (includes Default + MapHidden!)
            cam.nearClipPlane = -50f;
            cam.farClipPlane = 50f;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cam.transform.position = new Vector3(center.x, center.y, -10f);
            cam.transform.rotation = Quaternion.identity;

            rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 1;
            rt.Create();

            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply(false);
        }
        finally
        {
            RenderTexture.active = prevRt;
            if (cam != null) cam.targetTexture = null;
            if (rt != null)
            {
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
            UnityEngine.Object.DestroyImmediate(camGo);

            for (int i = 0; i < disabledCanvases.Count; i++)
            {
                if (disabledCanvases[i] != null) disabledCanvases[i].enabled = true;
            }
        }

        return tex;
    }

    // =========================================================================
    // PIXEL-SHARP ANNOTATION RENDERING (GRID, ISLAND NAMES, MARKERS & LEGEND)
    // =========================================================================

    private static Vector2Int WorldToPixel(Vector2 worldPos, Vector2 camCenter, float halfW, float halfH, int texW, int texH)
    {
        float u = (worldPos.x - (camCenter.x - halfW)) / (halfW * 2f);
        float v = (worldPos.y - (camCenter.y - halfH)) / (halfH * 2f);
        int px = Mathf.Clamp(Mathf.RoundToInt(u * (texW - 1)), 0, texW - 1);
        int py = Mathf.Clamp(Mathf.RoundToInt(v * (texH - 1)), 0, texH - 1);
        return new Vector2Int(px, py);
    }

    private static void DrawCoordinateGrid(Texture2D tex, Vector2 camCenter, float halfW, float halfH, Color32 lineCol)
    {
        int w = tex.width;
        int h = tex.height;
        int minX = Mathf.FloorToInt((camCenter.x - halfW) / 10f) * 10;
        int maxX = Mathf.CeilToInt((camCenter.x + halfW) / 10f) * 10;
        int minY = Mathf.FloorToInt((camCenter.y - halfH) / 10f) * 10;
        int maxY = Mathf.CeilToInt((camCenter.y + halfH) / 10f) * 10;

        for (int wx = minX; wx <= maxX; wx += 10)
        {
            Vector2Int p = WorldToPixel(new Vector2(wx, camCenter.y), camCenter, halfW, halfH, w, h);
            Color32 c = (wx == 0) ? new Color32(255, 255, 160, 100) : lineCol;
            DrawVLine(tex, p.x, 0, h - 1, c);
            DrawLabelBox(tex, p.x + 3, h - 22, "X" + wx, new Color32(240, 245, 255, 230), new Color32(15, 22, 32, 170), 2);
        }

        for (int wy = minY; wy <= maxY; wy += 10)
        {
            Vector2Int p = WorldToPixel(new Vector2(camCenter.x, wy), camCenter, halfW, halfH, w, h);
            Color32 c = (wy == 0) ? new Color32(255, 255, 160, 100) : lineCol;
            DrawHLine(tex, 0, w - 1, p.y, c);
            DrawLabelBox(tex, 8, p.y + 3, "Y" + wy, new Color32(240, 245, 255, 230), new Color32(15, 22, 32, 170), 2);
        }
    }

    private static void DrawIslandLabels(Texture2D tex, LocationVisitedTrigger[] islands, Vector2 camCenter, float halfW, float halfH)
    {
        if (islands == null) return;
        for (int i = 0; i < islands.Length; i++)
        {
            LocationVisitedTrigger tr = islands[i];
            if (tr == null) continue;
            Collider2D col = tr.GetComponent<Collider2D>();
            if (col == null) continue;

            string title = tr.Location != null && !string.IsNullOrWhiteSpace(tr.Location.displayName)
                ? tr.Location.displayName.ToUpperInvariant()
                : tr.gameObject.name.ToUpperInvariant();

            Vector2 topCenter = new Vector2(col.bounds.center.x, col.bounds.max.y - 2f);
            Vector2Int px = WorldToPixel(topCenter, camCenter, halfW, halfH, tex.width, tex.height);
            int boxW = MeasureTextWidth(title, 3) + 14;
            DrawLabelBox(tex, px.x - boxW / 2, px.y - 14, title, new Color32(255, 242, 178, 255), new Color32(14, 18, 28, 210), 3);
        }
    }

    private static void DrawEscortRouteOverlays(Texture2D tex, Vector2 camCenter, float halfW, float halfH)
    {
        SaveAssetRegistry reg = SaveAssetRegistry.Load();
        if (reg == null || reg.quests == null) return;

        for (int i = 0; i < reg.quests.Count; i++)
        {
            QuestSO q = reg.quests[i];
            if (q == null || !q.isEscortQuest || q.escortCheckpoints == null || q.escortCheckpoints.Count == 0) continue;

            for (int c = 0; c < q.escortCheckpoints.Count; c++)
            {
                Vector2Int cur = WorldToPixel(q.escortCheckpoints[c], camCenter, halfW, halfH, tex.width, tex.height);
                if (c > 0)
                {
                    Vector2Int prev = WorldToPixel(q.escortCheckpoints[c - 1], camCenter, halfW, halfH, tex.width, tex.height);
                    DrawThickLine(tex, prev.x, prev.y, cur.x, cur.y, 2, new Color32(90, 235, 255, 200));
                }
                DrawCircleFilled(tex, cur.x, cur.y, 7, new Color32(0, 0, 0, 220));
                DrawCircleFilled(tex, cur.x, cur.y, 5, new Color32(80, 255, 190, 255));
            }
        }
    }

    private static void DrawEntityMarkers(Texture2D tex, List<MarkedEntity> entities, Vector2 camCenter, float halfW, float halfH)
    {
        var placedBoxes = new List<RectInt>(entities.Count);
        int scale = 2;
        int boxH = (7 * scale) + 8;

        // First compute exact pixel positions
        for (int i = 0; i < entities.Count; i++)
        {
            entities[i].pixelPos = WorldToPixel(entities[i].worldPos, camCenter, halfW, halfH, tex.width, tex.height);
        }

        // Place non-overlapping label boxes with spiral offset if two markers are close
        Vector2Int[] offsets = new[]
        {
            new Vector2Int(10, 6),
            new Vector2Int(10, -boxH - 6),
            new Vector2Int(-64, 6),
            new Vector2Int(-64, -boxH - 6),
            new Vector2Int(26, 26),
            new Vector2Int(26, -boxH - 26),
            new Vector2Int(-80, 26),
            new Vector2Int(-80, -boxH - 26),
            new Vector2Int(0, 38),
            new Vector2Int(0, -boxH - 38),
            new Vector2Int(52, 0),
            new Vector2Int(-104, 0)
        };

        for (int i = 0; i < entities.Count; i++)
        {
            MarkedEntity ent = entities[i];
            int boxW = MeasureTextWidth(ent.code, scale) + 10;
            RectInt chosen = new RectInt(ent.pixelPos.x + 10, ent.pixelPos.y + 6, boxW, boxH);

            for (int o = 0; o < offsets.Length; o++)
            {
                int lx = Mathf.Clamp(ent.pixelPos.x + offsets[o].x, 4, tex.width - boxW - 4);
                int ly = Mathf.Clamp(ent.pixelPos.y + offsets[o].y, 4, tex.height - boxH - 4);
                RectInt cand = new RectInt(lx, ly, boxW, boxH);

                bool overlaps = false;
                for (int p = 0; p < placedBoxes.Count; p++)
                {
                    if (RectsOverlap(cand, placedBoxes[p])) { overlaps = true; break; }
                }
                if (!overlaps)
                {
                    chosen = cand;
                    break;
                }
            }

            ent.labelRect = chosen;
            placedBoxes.Add(chosen);
        }

        // Draw leader lines, dots, and crisp code tags
        for (int i = 0; i < entities.Count; i++)
        {
            MarkedEntity ent = entities[i];
            Color32 c = ent.color;
            int boxCx = ent.labelRect.x + ent.labelRect.width / 2;
            int boxCy = ent.labelRect.y + ent.labelRect.height / 2;

            DrawThickLine(tex, ent.pixelPos.x, ent.pixelPos.y, boxCx, boxCy, 2, new Color32(15, 18, 24, 210));
            DrawThickLine(tex, ent.pixelPos.x, ent.pixelPos.y, boxCx, boxCy, 1, c);

            // Exact world pin dot (black outline + color center)
            DrawCircleFilled(tex, ent.pixelPos.x, ent.pixelPos.y, 8, new Color32(0, 0, 0, 255));
            DrawCircleFilled(tex, ent.pixelPos.x, ent.pixelPos.y, 5, c);

            // Code badge
            DrawLabelBox(tex, ent.labelRect.x, ent.labelRect.y, ent.code, new Color32(255, 255, 255, 255), new Color32(14, 18, 26, 235), scale, c);
        }
    }

    private static void DrawLegend(Texture2D tex, int totalCount)
    {
        int x = 18;
        int y = 18;
        int w = 440;
        int h = 212;
        DrawFilledRect(tex, x, y, w, h, new Color32(12, 16, 24, 225));
        DrawRectOutline(tex, x, y, w, h, new Color32(220, 190, 100, 255));

        DrawText(tex, x + 12, y + h - 26, "MAP LEGEND (" + totalCount + " MOVABLE OBJECTS)", new Color32(255, 230, 120, 255), 2);
        DrawLegendRow(tex, x + 14, y + h - 52,  new Color32(255, 255, 255, 255), "PL  = PLAYER SPAWN");
        DrawLegendRow(tex, x + 14, y + h - 74,  new Color32(46, 240, 245, 255),  "N#  = QUEST / VILLAGE NPC");
        DrawLegendRow(tex, x + 14, y + h - 96,  new Color32(255, 214, 41, 255),  "M#  = MERCHANT (TOLAN / CORIN)");
        DrawLegendRow(tex, x + 14, y + h - 118, new Color32(61, 158, 255, 255),  "S#  = BUY-ONLY SHOP");
        DrawLegendRow(tex, x + 14, y + h - 140, new Color32(242, 92, 245, 255),  "W#  = TELEPORT WAYPOINT");
        DrawLegendRow(tex, x + 14, y + h - 162, new Color32(71, 245, 107, 255),  "P#  = WORLD PICKUP / LOOT");
        DrawLegendRow(tex, x + 14, y + h - 184, new Color32(245, 56, 56, 255),   "E# / L# / B# = GOBLIN / ELITE / BOSS");
    }

    private static void DrawLegendRow(Texture2D tex, int x, int y, Color32 dotCol, string text)
    {
        DrawCircleFilled(tex, x + 6, y + 7, 6, dotCol);
        DrawText(tex, x + 20, y, text, new Color32(240, 245, 255, 255), 2);
    }

    private static bool RectsOverlap(RectInt a, RectInt b)
    {
        return a.xMin < b.xMax + 3 && a.xMax + 3 > b.xMin && a.yMin < b.yMax + 3 && a.yMax + 3 > b.yMin;
    }

    // =========================================================================
    // AUDIT TABLE REPORT
    // =========================================================================

    private static string BuildAuditReport(
        List<MarkedEntity> entities, LocationVisitedTrigger[] islands,
        Vector2 camCenter, float halfW, float halfH)
    {
        var sb = new StringBuilder();
        sb.AppendLine("====================================================================================");
        sb.AppendLine("DUNGEON RPG - FULL WORLD MAP OBJECT AUDIT (OLD + NEW MOVABLE OBJECTS)");
        sb.AppendLine("Map Frame: X=[" + (camCenter.x - halfW).ToString("0.0") + " .. " + (camCenter.x + halfW).ToString("0.0") + "], Y=[" + (camCenter.y - halfH).ToString("0.0") + " .. " + (camCenter.y + halfH).ToString("0.0") + "]");
        sb.AppendLine("Total Marked Movable Objects: " + entities.Count);
        sb.AppendLine("====================================================================================");
        sb.AppendLine("");
        sb.AppendLine("CODE | CATEGORY | POS (X, Y)        | ELEV      | WALKABLE | ISLAND                 | HIERARCHY PATH | DETAILS");
        sb.AppendLine("-----+----------+-------------------+-----------+----------+------------------------+----------------+-------------------");

        for (int i = 0; i < entities.Count; i++)
        {
            MarkedEntity e = entities[i];
            string posStr = "(" + e.worldPos.x.ToString("0.0") + ", " + e.worldPos.y.ToString("0.0") + ")";
            string elevStr = (e.isElevated ? "High" : "Gnd") + "(s" + e.sortingOrder + ")";
            string walkStr = e.isWalkable ? "OK" : "BLOCKED!";
            sb.AppendLine(
                e.code.PadRight(4) + " | " +
                e.category.PadRight(8) + " | " +
                posStr.PadRight(17) + " | " +
                elevStr.PadRight(9) + " | " +
                walkStr.PadRight(8) + " | " +
                e.islandName.PadRight(22) + " | " +
                e.hierarchyPath + " | " +
                e.details);
        }

        // Flag cramped pairs (< 2.8u apart)
        sb.AppendLine("");
        sb.AppendLine("===== PROXIMITY / OVERLAP FLAGS (OBJECTS < 2.8u APART) =====");
        int flagCount = 0;
        for (int i = 0; i < entities.Count; i++)
        {
            for (int j = i + 1; j < entities.Count; j++)
            {
                float d = Vector2.Distance(entities[i].worldPos, entities[j].worldPos);
                if (d < 2.8f)
                {
                    sb.AppendLine("  [CROWDED " + d.ToString("0.00") + "u] " +
                        entities[i].code + " (" + entities[i].hierarchyPath + ") <-> " +
                        entities[j].code + " (" + entities[j].hierarchyPath + ")");
                    flagCount++;
                }
            }
        }
        if (flagCount == 0) sb.AppendLine("  None.");

        // Also dump Escort Checkpoints & 2-Zone Ambushes for review
        sb.AppendLine("");
        sb.AppendLine("===== ESCORT ROUTES & TWO-ZONE AMBUSHES =====");
        SaveAssetRegistry reg = SaveAssetRegistry.Load();
        if (reg != null && reg.quests != null)
        {
            for (int i = 0; i < reg.quests.Count; i++)
            {
                QuestSO q = reg.quests[i];
                if (q == null || !q.isEscortQuest) continue;
                sb.AppendLine("  Escort Quest: " + q.questName + " (" + q.questId + ")");
                sb.AppendLine("    Destination: (" + q.escortDestinationPoint.x.ToString("0.0") + ", " + q.escortDestinationPoint.y.ToString("0.0") + ")");
                if (q.escortCheckpoints != null)
                {
                    for (int c = 0; c < q.escortCheckpoints.Count; c++)
                        sb.AppendLine("    Checkpoint " + (c + 1) + ": (" + q.escortCheckpoints[c].x.ToString("0.0") + ", " + q.escortCheckpoints[c].y.ToString("0.0") + ")");
                }
                if (q.escortAmbushZones != null)
                {
                    for (int z = 0; z < q.escortAmbushZones.Count; z++)
                    {
                        EscortAmbushZone az = q.escortAmbushZones[z];
                        sb.AppendLine("    Ambush " + (z + 1) + ": Big=(" + az.bigTriggerCenter.x.ToString("0.0") + "," + az.bigTriggerCenter.y.ToString("0.0") + " r=" + az.bigTriggerRadius + ") -> Drop=(" + az.dropZoneCenter.x.ToString("0.0") + "," + az.dropZoneCenter.y.ToString("0.0") + " r=" + az.dropZoneRadius + ", cnt=" + az.enemyCount + ")");
                    }
                }
            }
        }

        return sb.ToString();
    }

    private static string GetHierarchyPath(Transform t)
    {
        if (t == null) return "";
        var parts = new List<string>();
        while (t != null)
        {
            parts.Add(t.name);
            t = t.parent;
        }
        parts.Reverse();
        return string.Join("/", parts);
    }

    // =========================================================================
    // TINY BUILT-IN 5x7 PIXEL FONT & DRAWING PRIMITIVES (ZERO DEPENDENCIES)
    // =========================================================================

    private static void BlendPixel(Texture2D tex, int x, int y, Color32 src)
    {
        if (x < 0 || x >= tex.width || y < 0 || y >= tex.height) return;
        if (src.a == 255)
        {
            tex.SetPixel(x, y, src);
            return;
        }
        Color32 dst = tex.GetPixel(x, y);
        float a = src.a / 255f;
        float inv = 1f - a;
        tex.SetPixel(x, y, new Color32(
            (byte)(src.r * a + dst.r * inv),
            (byte)(src.g * a + dst.g * inv),
            (byte)(src.b * a + dst.b * inv),
            255));
    }

    private static void DrawHLine(Texture2D tex, int x0, int x1, int y, Color32 c)
    {
        if (y < 0 || y >= tex.height) return;
        int s = Mathf.Max(0, Mathf.Min(x0, x1));
        int e = Mathf.Min(tex.width - 1, Mathf.Max(x0, x1));
        for (int x = s; x <= e; x++) BlendPixel(tex, x, y, c);
    }

    private static void DrawVLine(Texture2D tex, int x, int y0, int y1, Color32 c)
    {
        if (x < 0 || x >= tex.width) return;
        int s = Mathf.Max(0, Mathf.Min(y0, y1));
        int e = Mathf.Min(tex.height - 1, Mathf.Max(y0, y1));
        for (int y = s; y <= e; y++) BlendPixel(tex, x, y, c);
    }

    private static void DrawFilledRect(Texture2D tex, int x, int y, int w, int h, Color32 c)
    {
        int x0 = Mathf.Max(0, x);
        int y0 = Mathf.Max(0, y);
        int x1 = Mathf.Min(tex.width - 1, x + w - 1);
        int y1 = Mathf.Min(tex.height - 1, y + h - 1);
        for (int py = y0; py <= y1; py++)
            for (int px = x0; px <= x1; px++)
                BlendPixel(tex, px, py, c);
    }

    private static void DrawRectOutline(Texture2D tex, int x, int y, int w, int h, Color32 c)
    {
        DrawHLine(tex, x, x + w - 1, y, c);
        DrawHLine(tex, x, x + w - 1, y + h - 1, c);
        DrawVLine(tex, x, y, y + h - 1, c);
        DrawVLine(tex, x + w - 1, y, y + h - 1, c);
    }

    private static void DrawCircleFilled(Texture2D tex, int cx, int cy, int r, Color32 c)
    {
        int r2 = r * r;
        for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
                if (dx * dx + dy * dy <= r2)
                    BlendPixel(tex, cx + dx, cy + dy, c);
    }

    private static void DrawThickLine(Texture2D tex, int x0, int y0, int x1, int y1, int radius, Color32 c)
    {
        int dx = Mathf.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
        int dy = -Mathf.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
        int err = dx + dy;
        while (true)
        {
            if (radius <= 1) BlendPixel(tex, x0, y0, c);
            else DrawCircleFilled(tex, x0, y0, radius - 1, c);
            if (x0 == x1 && y0 == y1) break;
            int e2 = 2 * err;
            if (e2 >= dy) { err += dy; x0 += sx; }
            if (e2 <= dx) { err += dx; y0 += sy; }
        }
    }

    private static void DrawLabelBox(Texture2D tex, int x, int y, string text, Color32 fg, Color32 bg, int scale, Color32? border = null)
    {
        int bw = MeasureTextWidth(text, scale) + 10;
        int bh = (7 * scale) + 8;
        DrawFilledRect(tex, x, y, bw, bh, bg);
        if (border.HasValue) DrawRectOutline(tex, x, y, bw, bh, border.Value);
        DrawText(tex, x + 5, y + 4, text, fg, scale);
    }

    private static int MeasureTextWidth(string text, int scale)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        return text.Length * (6 * scale) - scale;
    }

    private static void DrawText(Texture2D tex, int x, int y, string text, Color32 color, int scale)
    {
        if (string.IsNullOrEmpty(text)) return;
        string upper = text.ToUpperInvariant();
        int cursorX = x;
        for (int i = 0; i < upper.Length; i++)
        {
            byte[] glyph = GetGlyph5x7(upper[i]);
            for (int row = 0; row < 7; row++)
            {
                byte bits = glyph[row];
                int pyBase = y + (6 - row) * scale;
                for (int col = 0; col < 5; col++)
                {
                    if ((bits & (1 << (4 - col))) != 0)
                    {
                        for (int sy = 0; sy < scale; sy++)
                            for (int sx = 0; sx < scale; sx++)
                                BlendPixel(tex, cursorX + col * scale + sx, pyBase + sy, color);
                    }
                }
            }
            cursorX += 6 * scale;
        }
    }

    private static byte[] GetGlyph5x7(char c)
    {
        switch (c)
        {
            case '0': return new byte[] { 0x0E, 0x11, 0x13, 0x15, 0x19, 0x11, 0x0E };
            case '1': return new byte[] { 0x04, 0x0C, 0x04, 0x04, 0x04, 0x04, 0x0E };
            case '2': return new byte[] { 0x0E, 0x11, 0x01, 0x06, 0x08, 0x10, 0x1F };
            case '3': return new byte[] { 0x1E, 0x01, 0x01, 0x0E, 0x01, 0x01, 0x1E };
            case '4': return new byte[] { 0x02, 0x06, 0x0A, 0x12, 0x1F, 0x02, 0x02 };
            case '5': return new byte[] { 0x1F, 0x10, 0x1E, 0x01, 0x01, 0x11, 0x0E };
            case '6': return new byte[] { 0x0E, 0x10, 0x1E, 0x11, 0x11, 0x11, 0x0E };
            case '7': return new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x08, 0x08 };
            case '8': return new byte[] { 0x0E, 0x11, 0x11, 0x0E, 0x11, 0x11, 0x0E };
            case '9': return new byte[] { 0x0E, 0x11, 0x11, 0x0F, 0x01, 0x02, 0x0C };
            case 'A': return new byte[] { 0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 };
            case 'B': return new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x11, 0x11, 0x1E };
            case 'C': return new byte[] { 0x0E, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0E };
            case 'D': return new byte[] { 0x1C, 0x12, 0x11, 0x11, 0x11, 0x12, 0x1C };
            case 'E': return new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F };
            case 'F': return new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x10 };
            case 'G': return new byte[] { 0x0E, 0x11, 0x10, 0x17, 0x11, 0x11, 0x0F };
            case 'H': return new byte[] { 0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 };
            case 'I': return new byte[] { 0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E };
            case 'J': return new byte[] { 0x07, 0x02, 0x02, 0x02, 0x12, 0x12, 0x0C };
            case 'K': return new byte[] { 0x11, 0x12, 0x14, 0x18, 0x14, 0x12, 0x11 };
            case 'L': return new byte[] { 0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x1F };
            case 'M': return new byte[] { 0x11, 0x1B, 0x15, 0x15, 0x11, 0x11, 0x11 };
            case 'N': return new byte[] { 0x11, 0x19, 0x15, 0x13, 0x11, 0x11, 0x11 };
            case 'O': return new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E };
            case 'P': return new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x10, 0x10, 0x10 };
            case 'Q': return new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x15, 0x12, 0x0D };
            case 'R': return new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11 };
            case 'S': return new byte[] { 0x0F, 0x10, 0x10, 0x0E, 0x01, 0x01, 0x1E };
            case 'T': return new byte[] { 0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 };
            case 'U': return new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E };
            case 'V': return new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x0A, 0x04 };
            case 'W': return new byte[] { 0x11, 0x11, 0x11, 0x15, 0x15, 0x1B, 0x11 };
            case 'X': return new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x0A, 0x11, 0x11 };
            case 'Y': return new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x04, 0x04, 0x04 };
            case 'Z': return new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x10, 0x1F };
            case '-': return new byte[] { 0x00, 0x00, 0x00, 0x1F, 0x00, 0x00, 0x00 };
            case '=': return new byte[] { 0x00, 0x00, 0x1F, 0x00, 0x1F, 0x00, 0x00 };
            case '/': return new byte[] { 0x01, 0x01, 0x02, 0x04, 0x08, 0x10, 0x10 };
            case '(': return new byte[] { 0x02, 0x04, 0x08, 0x08, 0x08, 0x04, 0x02 };
            case ')': return new byte[] { 0x08, 0x04, 0x02, 0x02, 0x02, 0x04, 0x08 };
            case '#': return new byte[] { 0x0A, 0x1F, 0x0A, 0x0A, 0x1F, 0x0A, 0x00 };
            case '.': return new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x0C, 0x0C };
            default:  return new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 };
        }
    }
}
