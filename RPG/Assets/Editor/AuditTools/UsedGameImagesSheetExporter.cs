using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Permanent Asset Visual Catalog Tool for DUNGEON CHRONICLES.
/// Collects EVERY Texture2D & Sprite actually referenced by enabled Build scenes,
/// Resources/ (including SaveAssetRegistry), ScriptableObjects, Prefabs, Tiles, and Animations,
/// then exports readable categorized PNG contact sheets + Manifest + HTML Index into
/// AuditBundles/AllUsedImagesSheets/ (outside Assets/, zero .meta bloat, zero texture reimports).
/// </summary>
public static class UsedGameImagesSheetExporter
{
    private const int SheetWidth = 1920;
    private const int Cols = 5;
    private const int RowsPerSheet = 4;
    private const int ItemsPerSheet = Cols * RowsPerSheet;
    private const int HeaderHeight = 76;
    private const int OuterPadX = 24;
    private const int OuterPadY = 20;
    private const int CellGapX = 18;
    private const int CellGapY = 18;
    private const int CellW = 360;
    private const int CellH = 278;
    private const int PreviewPad = 10;
    private const int PreviewW = CellW - PreviewPad * 2;
    private const int PreviewH = 198;

    private class ImageEntry
    {
        public string categoryKey;
        public string categoryTitle;
        public string displayName;
        public string assetPath;
        public Texture2D texture;
        public Rect pixelRect;
        public bool isSubSprite;
    }

    [MenuItem("Dungeon/Audit Tools/Export All Used Game Images (Categorized Sheets)", priority = 22)]
    public static void ExportAllUsedGameImages()
    {
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string outDir = Path.Combine(projectRoot, "AuditBundles", "AllUsedImagesSheets");
        Directory.CreateDirectory(outDir);

        // Clean old generated PNGs in this output folder so it always matches current game state
        try
        {
            foreach (string oldPng in Directory.GetFiles(outDir, "*.png"))
                File.Delete(oldPng);
        }
        catch { }

        EditorUtility.DisplayProgressBar("Export All Used Game Images", "Scanning game dependencies...", 0.08f);

        try
        {
            HashSet<string> usedTexturePaths = CollectAllUsedTexturePaths();
            List<ImageEntry> entries = BuildCategorizedEntries(usedTexturePaths);

            if (entries.Count == 0)
            {
                EditorUtility.ClearProgressBar();
                EditorUtility.DisplayDialog("No Used Images Found", "Could not locate any referenced Texture2D assets in project scenes/Resources.", "OK");
                return;
            }

            // Group entries by category key (preserving category order)
            var categoryOrder = new List<string>();
            var grouped = new Dictionary<string, List<ImageEntry>>();
            for (int i = 0; i < entries.Count; i++)
            {
                ImageEntry e = entries[i];
                if (!grouped.ContainsKey(e.categoryKey))
                {
                    grouped[e.categoryKey] = new List<ImageEntry>();
                    categoryOrder.Add(e.categoryKey);
                }
                grouped[e.categoryKey].Add(e);
            }
            categoryOrder.Sort(StringComparer.Ordinal);

            var exportedSheets = new List<(string fileName, string catTitle, int pageNum, int totalPages, int count)>();
            int totalSheetsToBuild = 0;
            for (int c = 0; c < categoryOrder.Count; c++)
                totalSheetsToBuild += Mathf.CeilToInt(grouped[categoryOrder[c]].Count / (float)ItemsPerSheet);

            int builtCount = 0;
            for (int c = 0; c < categoryOrder.Count; c++)
            {
                string catKey = categoryOrder[c];
                List<ImageEntry> list = grouped[catKey];
                list.Sort((a, b) =>
                {
                    int cmp = string.Compare(a.assetPath, b.assetPath, StringComparison.OrdinalIgnoreCase);
                    if (cmp != 0) return cmp;
                    return string.Compare(a.displayName, b.displayName, StringComparison.OrdinalIgnoreCase);
                });

                string catTitle = list[0].categoryTitle;
                int pages = Mathf.CeilToInt(list.Count / (float)ItemsPerSheet);

                for (int p = 0; p < pages; p++)
                {
                    builtCount++;
                    EditorUtility.DisplayProgressBar(
                        "Export All Used Game Images",
                        $"Rendering sheet {builtCount}/{totalSheetsToBuild}: {catTitle} ({p + 1}/{pages})...",
                        0.15f + 0.80f * (builtCount / (float)Mathf.Max(1, totalSheetsToBuild)));

                    int start = p * ItemsPerSheet;
                    int count = Mathf.Min(ItemsPerSheet, list.Count - start);
                    List<ImageEntry> slice = list.GetRange(start, count);

                    string fileName = pages > 1 ? $"{catKey}_p{p + 1:00}.png" : $"{catKey}.png";
                    string fullPath = Path.Combine(outDir, fileName);

                    Texture2D sheetTex = RenderContactSheet(catTitle, p + 1, pages, slice, list.Count);
                    File.WriteAllBytes(fullPath, sheetTex.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(sheetTex);

                    exportedSheets.Add((fileName, catTitle, p + 1, pages, count));
                }
            }

            string manifestPath = Path.Combine(outDir, "00_UsedImages_Manifest.txt");
            File.WriteAllText(manifestPath, BuildManifest(usedTexturePaths.Count, entries, exportedSheets), new UTF8Encoding(false));

            string htmlPath = Path.Combine(outDir, "INDEX_AllUsedImages.html");
            File.WriteAllText(htmlPath, BuildHtmlIndex(usedTexturePaths.Count, entries.Count, exportedSheets), new UTF8Encoding(false));

            EditorUtility.ClearProgressBar();
            Debug.Log($"[UsedGameImagesSheetExporter] Exported {entries.Count} used images from {usedTexturePaths.Count} textures across {exportedSheets.Count} PNG sheets -> {outDir}");
            EditorUtility.RevealInFinder(htmlPath);
            EditorUtility.DisplayDialog(
                "All Used Game Images Exported!",
                $"Scanned entire game ({usedTexturePaths.Count} unique used textures -> {entries.Count} readable image cards).\n\n" +
                $"Generated {exportedSheets.Count} categorized HD contact sheets + INDEX_AllUsedImages.html + 00_UsedImages_Manifest.txt in:\n{outDir}",
                "OK");
        }
        catch (Exception ex)
        {
            EditorUtility.ClearProgressBar();
            Debug.LogError("[UsedGameImagesSheetExporter] Export failed: " + ex);
            EditorUtility.DisplayDialog("Export Failed", ex.Message, "OK");
        }
    }

    // =========================================================================
    // 1. DEPENDENCY DISCOVERY (ONLY IMAGES ACTUALLY USED BY THE GAME)
    // =========================================================================

    private static HashSet<string> CollectAllUsedTexturePaths()
    {
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // 1. All enabled Build Settings scenes (plus explicit Home Scene & SinglePlayerScene fallback)
        foreach (EditorBuildSettingsScene bs in EditorBuildSettings.scenes)
        {
            if (bs != null && bs.enabled && !string.IsNullOrEmpty(bs.path) && File.Exists(bs.path))
                roots.Add(bs.path);
        }
        string[] coreScenes = { "Assets/Scenes/Home Scene.unity", "Assets/Scenes/SinglePlayerScene.unity" };
        foreach (string s in coreScenes)
            if (File.Exists(s)) roots.Add(s);

        // 2. All assets under Assets/Resources (SaveAssetRegistry, icons, UI configs, etc.)
        if (AssetDatabase.IsValidFolder("Assets/Resources"))
        {
            string[] resGuids = AssetDatabase.FindAssets("", new[] { "Assets/Resources" });
            for (int i = 0; i < resGuids.Length; i++)
            {
                string p = AssetDatabase.GUIDToAssetPath(resGuids[i]);
                if (!string.IsNullOrEmpty(p) && !AssetDatabase.IsValidFolder(p))
                    roots.Add(p);
            }
        }

        // 3. Also include all Quest / Item / Skill / Actor ScriptableObjects registered in SaveAssetRegistry
        SaveAssetRegistry reg = SaveAssetRegistry.Load();
        if (reg != null)
        {
            string regPath = AssetDatabase.GetAssetPath(reg);
            if (!string.IsNullOrEmpty(regPath)) roots.Add(regPath);
        }

        string[] rootArr = new string[roots.Count];
        roots.CopyTo(rootArr);

        string[] deps = AssetDatabase.GetDependencies(rootArr, recursive: true);
        var textures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < deps.Length; i++)
        {
            string p = deps[i];
            if (string.IsNullOrEmpty(p)) continue;
            if (!p.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)) continue;
            if (p.IndexOf("/_TempColliderTest/", StringComparison.OrdinalIgnoreCase) >= 0) continue;
            if (p.IndexOf("/TextMesh Pro/", StringComparison.OrdinalIgnoreCase) >= 0) continue;
            if (p.IndexOf("/Samples/", StringComparison.OrdinalIgnoreCase) >= 0) continue;
            if (p.IndexOf("/Editor/", StringComparison.OrdinalIgnoreCase) >= 0) continue;

            string ext = Path.GetExtension(p).ToLowerInvariant();
            if (ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".tga" && ext != ".psd")
                continue;

            string lower = p.ToLowerInvariant();
            if (lower.Contains("sdf") || lower.Contains("font") || lower.Contains("lightingdata") || lower.Contains("reflectionprobe"))
                continue;

            textures.Add(p);
        }

        return textures;
    }

    private static List<ImageEntry> BuildCategorizedEntries(HashSet<string> texturePaths)
    {
        var entries = new List<ImageEntry>(256);

        foreach (string path in texturePaths)
        {
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null) continue;

            ClassifyAsset(path, out string catKey, out string catTitle);

            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(path);
            var sprites = new List<Sprite>();
            for (int i = 0; i < subAssets.Length; i++)
            {
                if (subAssets[i] is Sprite sp && sp != null && sp.rect.width >= 4f && sp.rect.height >= 4f)
                    sprites.Add(sp);
            }

            // Expand individual sub-sprites for clean UI, Icon, Item, Weapon, Gear & small Decoration sheets (<= 36 sprites).
            // Keep huge tilemaps / multi-frame character animation sheets as crisp full-sheet previews so sheets stay concise!
            string fileLower = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            bool isAnimStrip = fileLower.EndsWith("_spawn") || fileLower.Contains("_spawn ") || fileLower.Contains("frames");
            bool isExpandableCategory =
                catKey.StartsWith("01_") || catKey.StartsWith("02_") || catKey.StartsWith("03_");
            bool expandSubSprites = !isAnimStrip && sprites.Count >= 2 && sprites.Count <= 36 &&
                (isExpandableCategory || sprites.Count <= 12);

            if (expandSubSprites)
            {
                sprites.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));
                for (int s = 0; s < sprites.Count; s++)
                {
                    Sprite sp = sprites[s];
                    entries.Add(new ImageEntry
                    {
                        categoryKey = catKey,
                        categoryTitle = catTitle,
                        displayName = sp.name,
                        assetPath = path,
                        texture = tex,
                        pixelRect = sp.textureRect,
                        isSubSprite = true
                    });
                }
            }
            else
            {
                entries.Add(new ImageEntry
                {
                    categoryKey = catKey,
                    categoryTitle = catTitle,
                    displayName = Path.GetFileNameWithoutExtension(path),
                    assetPath = path,
                    texture = tex,
                    pixelRect = new Rect(0f, 0f, tex.width, tex.height),
                    isSubSprite = false
                });
            }
        }

        return entries;
    }

    private static void ClassifyAsset(string path, out string catKey, out string catTitle)
    {
        string low = path.ToLowerInvariant().Replace("\\", "/");

        if (low.Contains("/items/") || low.Contains("weapon") || low.Contains("consumable") ||
            low.Contains("loot") || low.Contains("crown_stormglass") || low.Contains("sheet_gear") ||
            low.Contains("sheet_weapons") || low.Contains("sheet_consumables"))
        {
            catKey = "03_Items_Weapons_Gear_Consumables";
            catTitle = "ITEMS, WEAPONS, GEAR & CONSUMABLES";
            return;
        }
        if (low.Contains("/skillicons/") || low.Contains("/clean vector icons/") ||
            low.Contains("/minimap/") || low.Contains("silhouette") || low.Contains("icon") ||
            low.Contains("joy stick") || low.Contains("joystick"))
        {
            catKey = "02_UI_Icons_HUD_And_Skills";
            catTitle = "UI ICONS, SKILLS, HUD & MINIMAP";
            return;
        }
        if (low.Contains("/ui elements/") || low.Contains("/ui/") || low.Contains("/buttons/") ||
            low.Contains("/ribbon/") || low.Contains("/hp bars/") || low.Contains("/homescreen/") ||
            low.Contains("backingui") || low.Contains("medievalui") || low.Contains("carved_") || low.Contains("banner_"))
        {
            catKey = "01_UI_Panels_Frames_Buttons";
            catTitle = "UI PANELS, FRAMES, RIBBONS & BUTTONS";
            return;
        }
        if (low.Contains("/vfx/") || low.Contains("/magic/") || low.Contains("/effects/") ||
            low.Contains("fireball") || low.Contains("thunder") || low.Contains("poison") ||
            low.Contains("ice") || low.Contains("particle") || low.Contains("spark") || low.Contains("slash"))
        {
            catKey = "06_VFX_Magic_And_Misc";
            catTitle = "MAGIC VFX, PARTICLES & MISC";
            return;
        }
        if (low.Contains("/enemy") || low.Contains("/enemies") || low.Contains("/player") ||
            low.Contains("/npc") || low.Contains("/character") || low.Contains("/goblin") ||
            low.Contains("/warrior") || low.Contains("/archer") || low.Contains("/lancer") ||
            low.Contains("/pawn") || low.Contains("/factions") || low.Contains("boss_sheet") || low.Contains("elite_sheet"))
        {
            catKey = "04_Characters_NPCs_And_Enemies";
            catTitle = "CHARACTERS, NPCS, ENEMIES & BOSSES";
            return;
        }
        if (low.Contains("/terrain/") || low.Contains("/buildings/") || low.Contains("/grass tiles/") ||
            low.Contains("/decorations/") || low.Contains("tilemap") || low.Contains("bridge") ||
            low.Contains("tree") || low.Contains("water") || low.Contains("house") || low.Contains("tower") || low.Contains("teleport"))
        {
            catKey = "05_Terrain_Buildings_And_Decor";
            catTitle = "TERRAIN, TILEMAPS, BUILDINGS & DECOR";
            return;
        }

        catKey = "06_VFX_Magic_And_Misc";
        catTitle = "MAGIC VFX, PARTICLES & MISC";
    }

    // =========================================================================
    // 2. HIGH-CLARITY CONTACT SHEET RENDERING (GPU BLIT -> ZERO REIMPORT NEEDED)
    // =========================================================================

    private static Texture2D RenderContactSheet(
        string catTitle, int pageNum, int totalPages, List<ImageEntry> slice, int totalCatItems)
    {
        int rowsUsed = Mathf.CeilToInt(slice.Count / (float)Cols);
        int sheetH = HeaderHeight + OuterPadY * 2 + rowsUsed * CellH + Mathf.Max(0, rowsUsed - 1) * CellGapY;

        Color32[] pixels = new Color32[SheetWidth * sheetH];
        FillRectBuf(pixels, SheetWidth, sheetH, 0, 0, SheetWidth, sheetH, new Color32(14, 18, 26, 255));

        // Top Header Bar
        FillRectBuf(pixels, SheetWidth, sheetH, 0, sheetH - HeaderHeight, SheetWidth, HeaderHeight, new Color32(22, 29, 42, 255));
        FillRectBuf(pixels, SheetWidth, sheetH, 0, sheetH - HeaderHeight, SheetWidth, 3, new Color32(218, 178, 84, 255));

        string titleLine = $"{catTitle}   (PAGE {pageNum}/{totalPages}  |  {slice.Count} OF {totalCatItems} IMAGES)";
        DrawTextBuf(pixels, SheetWidth, sheetH, OuterPadX, sheetH - 48, titleLine, new Color32(255, 224, 118, 255), 3);

        // Draw each image card
        for (int i = 0; i < slice.Count; i++)
        {
            int col = i % Cols;
            int row = i / Cols;

            int cx = OuterPadX + col * (CellW + CellGapX);
            int cyTop = sheetH - HeaderHeight - OuterPadY - row * (CellH + CellGapY);
            int cy = cyTop - CellH;

            // Card background & crisp border
            FillRectBuf(pixels, SheetWidth, sheetH, cx, cy, CellW, CellH, new Color32(24, 30, 42, 255));
            RectOutlineBuf(pixels, SheetWidth, sheetH, cx, cy, CellW, CellH, new Color32(64, 78, 102, 255));

            // Preview box with subtle dark checkerboard behind transparent sprites
            int px = cx + PreviewPad;
            int py = cy + CellH - PreviewPad - PreviewH;
            DrawCheckerboardBuf(pixels, SheetWidth, sheetH, px, py, PreviewW, PreviewH);
            RectOutlineBuf(pixels, SheetWidth, sheetH, px, py, PreviewW, PreviewH, new Color32(48, 58, 76, 255));

            ImageEntry entry = slice[i];
            BlitEntryIntoBox(pixels, SheetWidth, sheetH, entry, px + 6, py + 6, PreviewW - 12, PreviewH - 12);

            // Crisp 2-line readable label below preview
            string line1 = TruncateLabel(entry.displayName, 28);
            string fileShort = Path.GetFileName(entry.assetPath);
            string dimTag = $"{Mathf.RoundToInt(entry.pixelRect.width)}x{Mathf.RoundToInt(entry.pixelRect.height)}";
            string line2 = TruncateLabel($"{dimTag}  {fileShort}", 46);

            DrawTextBuf(pixels, SheetWidth, sheetH, cx + 10, cy + 36, line1, new Color32(244, 248, 255, 255), 2);
            DrawTextBuf(pixels, SheetWidth, sheetH, cx + 10, cy + 14, line2, new Color32(150, 178, 214, 255), 1);
        }

        Texture2D tex = new Texture2D(SheetWidth, sheetH, TextureFormat.RGBA32, false);
        tex.SetPixels32(pixels);
        tex.Apply(false);
        return tex;
    }

    private static void BlitEntryIntoBox(
        Color32[] dstBuf, int dstW, int dstH, ImageEntry entry, int boxX, int boxY, int boxW, int boxH)
    {
        if (entry == null || entry.texture == null) return;

        int srcW = Mathf.Max(1, Mathf.RoundToInt(entry.pixelRect.width));
        int srcH = Mathf.Max(1, Mathf.RoundToInt(entry.pixelRect.height));

        // Compute readable target size (preserve aspect ratio, crisp integer zoom for small pixel art!)
        float scaleX = boxW / (float)srcW;
        float scaleY = boxH / (float)srcH;
        float scale = Mathf.Min(scaleX, scaleY);

        // Cap extreme upscaling on tiny 8px/16px dots so they stay nicely proportioned, use integer zoom for crisp pixel art
        if (srcW <= 96 && srcH <= 96 && scale >= 1f)
            scale = Mathf.Clamp(Mathf.Floor(scale), 1f, 6f);

        int drawW = Mathf.Clamp(Mathf.RoundToInt(srcW * scale), 1, boxW);
        int drawH = Mathf.Clamp(Mathf.RoundToInt(srcH * scale), 1, boxH);
        int drawX = boxX + (boxW - drawW) / 2;
        int drawY = boxY + (boxH - drawH) / 2;

        // Read cropped sprite/texture via GPU RenderTexture (works on non-readable textures without reimporting!)
        Color32[] srcPixels = ExtractSubRectViaGpu(entry.texture, entry.pixelRect, drawW, drawH, isPixelArt: (srcW <= 96 && srcH <= 96));
        if (srcPixels == null || srcPixels.Length != drawW * drawH) return;

        for (int y = 0; y < drawH; y++)
        {
            int dy = drawY + y;
            if (dy < 0 || dy >= dstH) continue;
            int srcRow = y * drawW;
            int dstRow = dy * dstW;

            for (int x = 0; x < drawW; x++)
            {
                int dx = drawX + x;
                if (dx < 0 || dx >= dstW) continue;

                Color32 s = srcPixels[srcRow + x];
                if (s.a == 0) continue;
                if (s.a == 255)
                {
                    dstBuf[dstRow + dx] = s;
                }
                else
                {
                    Color32 d = dstBuf[dstRow + dx];
                    int a = s.a;
                    int inv = 255 - a;
                    dstBuf[dstRow + dx] = new Color32(
                        (byte)((s.r * a + d.r * inv) >> 8),
                        (byte)((s.g * a + d.g * inv) >> 8),
                        (byte)((s.b * a + d.b * inv) >> 8),
                        255);
                }
            }
        }
    }

    private static Color32[] ExtractSubRectViaGpu(Texture2D source, Rect pixelRect, int targetW, int targetH, bool isPixelArt)
    {
        RenderTexture prev = RenderTexture.active;
        RenderTexture rt = RenderTexture.GetTemporary(targetW, targetH, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        FilterMode prevFilter = source.filterMode;

        try
        {
            rt.filterMode = isPixelArt ? FilterMode.Point : FilterMode.Bilinear;
            RenderTexture.active = rt;

            GL.PushMatrix();
            GL.LoadPixelMatrix(0, targetW, targetH, 0);
            GL.Clear(true, true, new Color(0f, 0f, 0f, 0f));

            // Source UVs in normalized [0..1] (Unity Graphics.DrawTexture expects bottom-left UVs)
            float u = pixelRect.x / Mathf.Max(1f, source.width);
            float v = pixelRect.y / Mathf.Max(1f, source.height);
            float uw = pixelRect.width / Mathf.Max(1f, source.width);
            float vh = pixelRect.height / Mathf.Max(1f, source.height);

            source.filterMode = isPixelArt ? FilterMode.Point : FilterMode.Bilinear;
            Graphics.DrawTexture(new Rect(0, 0, targetW, targetH), source, new Rect(u, v, uw, vh), 0, 0, 0, 0);
            GL.PopMatrix();

            Texture2D readTex = new Texture2D(targetW, targetH, TextureFormat.RGBA32, false);
            readTex.ReadPixels(new Rect(0, 0, targetW, targetH), 0, 0);
            readTex.Apply(false);
            Color32[] cols = readTex.GetPixels32();
            UnityEngine.Object.DestroyImmediate(readTex);
            return cols;
        }
        finally
        {
            source.filterMode = prevFilter;
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
        }
    }

    // =========================================================================
    // 3. MANIFEST & VISUAL HTML GALLERY EXPORT
    // =========================================================================

    private static string BuildManifest(
        int uniqueTexCount,
        List<ImageEntry> entries,
        List<(string fileName, string catTitle, int pageNum, int totalPages, int count)> sheets)
    {
        var sb = new StringBuilder();
        sb.AppendLine("========================================================================");
        sb.AppendLine("DUNGEON CHRONICLES - ALL USED GAME IMAGES MANIFEST");
        sb.AppendLine($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Unique Used Textures: {uniqueTexCount} | Rendered Cards: {entries.Count} | Contact Sheets: {sheets.Count}");
        sb.AppendLine("========================================================================");
        sb.AppendLine();
        sb.AppendLine("--- GENERATED SHEETS ---");
        for (int i = 0; i < sheets.Count; i++)
            sb.AppendLine($"  {sheets[i].fileName,-42} | {sheets[i].catTitle} (Page {sheets[i].pageNum}/{sheets[i].totalPages}, {sheets[i].count} imgs)");

        sb.AppendLine();
        sb.AppendLine("--- ALL USED IMAGES ---");
        string curCat = "";
        for (int i = 0; i < entries.Count; i++)
        {
            ImageEntry e = entries[i];
            if (e.categoryTitle != curCat)
            {
                curCat = e.categoryTitle;
                sb.AppendLine();
                sb.AppendLine($"[{curCat}]");
            }
            string kind = e.isSubSprite ? "Sprite " : "Texture";
            string sz = $"{Mathf.RoundToInt(e.pixelRect.width)}x{Mathf.RoundToInt(e.pixelRect.height)}";
            sb.AppendLine($"  {kind} | {sz,-10} | {e.displayName,-34} | {e.assetPath}");
        }
        return sb.ToString();
    }

    private static string BuildHtmlIndex(
        int uniqueTexCount,
        int totalCards,
        List<(string fileName, string catTitle, int pageNum, int totalPages, int count)> sheets)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'><title>DUNGEON CHRONICLES - All Used Game Images</title>");
        sb.AppendLine("<style>");
        sb.AppendLine("body{margin:0;padding:24px;background:#0e121a;color:#eef2f8;font-family:'Segoe UI',Arial,sans-serif;}");
        sb.AppendLine("h1{color:#ffd966;margin:0 0 6px 0;} .sub{color:#9fb0cc;margin-bottom:20px;font-size:14px;}");
        sb.AppendLine(".nav{display:flex;flex-wrap:wrap;gap:10px;margin-bottom:24px;}");
        sb.AppendLine(".nav a{background:#1b2333;color:#8ce6ff;padding:8px 14px;border-radius:6px;text-decoration:none;border:1px solid #2e3b52;font-size:13px;font-weight:600;}");
        sb.AppendLine(".nav a:hover{border-color:#ffd966;color:#ffd966;}");
        sb.AppendLine("h2{color:#7ce8ff;border-bottom:1px solid #2b3446;padding-bottom:6px;margin-top:30px;}");
        sb.AppendLine(".sheet{background:#171c28;border:1px solid #2e384d;border-radius:10px;overflow:hidden;margin-bottom:22px;}");
        sb.AppendLine(".sheet img{width:100%;display:block;background:#0e121a;}");
        sb.AppendLine(".cap{padding:10px 14px;font-size:13px;display:flex;justify-content:space-between;color:#cdd8ea;}");
        sb.AppendLine("</style></head><body>");
        sb.AppendLine($"<h1>DUNGEON CHRONICLES - All Used Game Images ({totalCards} Images / {sheets.Count} Sheets)</h1>");
        sb.AppendLine($"<div class='sub'>Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss} &nbsp;|&nbsp; {uniqueTexCount} unique textures referenced by active scenes & Resources &nbsp;|&nbsp; Click any sheet to open full 1920px PNG.</div>");

        sb.AppendLine("<div class='nav'>");
        var seenNav = new HashSet<string>();
        for (int i = 0; i < sheets.Count; i++)
        {
            if (seenNav.Add(sheets[i].catTitle))
                sb.AppendLine($"<a href='#cat_{seenNav.Count}'>{EscapeHtml(sheets[i].catTitle)}</a>");
        }
        sb.AppendLine("</div>");

        string curCat = null;
        int catIdx = 0;
        for (int i = 0; i < sheets.Count; i++)
        {
            var sh = sheets[i];
            if (sh.catTitle != curCat)
            {
                curCat = sh.catTitle;
                catIdx++;
                sb.AppendLine($"<h2 id='cat_{catIdx}'>{EscapeHtml(curCat)}</h2>");
            }
            sb.AppendLine("<div class='sheet'>");
            sb.AppendLine($"<a href='{EscapeHtml(sh.fileName)}' target='_blank'><img src='{EscapeHtml(sh.fileName)}' loading='lazy'/></a>");
            sb.AppendLine($"<div class='cap'><b>{EscapeHtml(sh.fileName)}</b><span>Page {sh.pageNum}/{sh.totalPages} ({sh.count} images)</span></div>");
            sb.AppendLine("</div>");
        }
        sb.AppendLine("</body></html>");
        return sb.ToString();
    }

    private static string EscapeHtml(string s) => (s ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("'", "&#39;");

    private static string TruncateLabel(string s, int maxChars)
    {
        if (string.IsNullOrEmpty(s)) return "";
        if (s.Length <= maxChars) return s;
        return s.Substring(0, Mathf.Max(1, maxChars - 2)) + "..";
    }

    // =========================================================================
    // 4. FAST BUFFER DRAWING PRIMITIVES & BUILT-IN 5x7 PIXEL FONT
    // =========================================================================

    private static void FillRectBuf(Color32[] buf, int w, int h, int x, int y, int rw, int rh, Color32 c)
    {
        int x0 = Mathf.Max(0, x), y0 = Mathf.Max(0, y);
        int x1 = Mathf.Min(w - 1, x + rw - 1), y1 = Mathf.Min(h - 1, y + rh - 1);
        for (int py = y0; py <= y1; py++)
        {
            int row = py * w;
            for (int px = x0; px <= x1; px++) buf[row + px] = c;
        }
    }

    private static void RectOutlineBuf(Color32[] buf, int w, int h, int x, int y, int rw, int rh, Color32 c)
    {
        FillRectBuf(buf, w, h, x, y, rw, 1, c);
        FillRectBuf(buf, w, h, x, y + rh - 1, rw, 1, c);
        FillRectBuf(buf, w, h, x, y, 1, rh, c);
        FillRectBuf(buf, w, h, x + rw - 1, y, 1, rh, c);
    }

    private static void DrawCheckerboardBuf(Color32[] buf, int w, int h, int x, int y, int rw, int rh)
    {
        Color32 cA = new Color32(28, 34, 46, 255);
        Color32 cB = new Color32(36, 44, 58, 255);
        int x0 = Mathf.Max(0, x), y0 = Mathf.Max(0, y);
        int x1 = Mathf.Min(w - 1, x + rw - 1), y1 = Mathf.Min(h - 1, y + rh - 1);
        for (int py = y0; py <= y1; py++)
        {
            int row = py * w;
            int ty = (py - y) >> 4;
            for (int px = x0; px <= x1; px++)
            {
                int tx = (px - x) >> 4;
                buf[row + px] = ((tx + ty) & 1) == 0 ? cA : cB;
            }
        }
    }

    private static void DrawTextBuf(Color32[] buf, int w, int h, int x, int y, string text, Color32 color, int scale)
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
                        {
                            int py = pyBase + sy;
                            if (py < 0 || py >= h) continue;
                            int rIdx = py * w;
                            for (int sx = 0; sx < scale; sx++)
                            {
                                int px = cursorX + col * scale + sx;
                                if (px >= 0 && px < w) buf[rIdx + px] = color;
                            }
                        }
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
            case '_': return new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x1F };
            case '/': return new byte[] { 0x01, 0x01, 0x02, 0x04, 0x08, 0x10, 0x10 };
            case '|': return new byte[] { 0x04, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 };
            case '(': return new byte[] { 0x02, 0x04, 0x08, 0x08, 0x08, 0x04, 0x02 };
            case ')': return new byte[] { 0x08, 0x04, 0x02, 0x02, 0x02, 0x04, 0x08 };
            case '.': return new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x0C, 0x0C };
            case ',': return new byte[] { 0x00, 0x00, 0x00, 0x00, 0x04, 0x04, 0x08 };
            case '&': return new byte[] { 0x0C, 0x12, 0x14, 0x08, 0x15, 0x12, 0x0D };
            case '#': return new byte[] { 0x0A, 0x1F, 0x0A, 0x0A, 0x1F, 0x0A, 0x00 };
            case '+': return new byte[] { 0x00, 0x04, 0x04, 0x1F, 0x04, 0x04, 0x00 };
            case ':': return new byte[] { 0x00, 0x04, 0x00, 0x00, 0x00, 0x04, 0x00 };
            default:  return new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 };
        }
    }
}