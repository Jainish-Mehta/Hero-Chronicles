using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// =============================================================================
// 1. FULL SCENE HIERARCHY + INSPECTOR EXPORTER
// =============================================================================
public static class SceneAuditExporter
{
    private const int MaxArrayElements = 25;

    private static readonly HashSet<string> CompactOnlyComponents = new HashSet<string>
    {
        "CanvasRenderer", "Tilemap", "TilemapRenderer", "TilemapCollider2D",
        "PolygonCollider2D", "EdgeCollider2D", "CompositeCollider2D", "TMP_SubMeshUI"
    };
    public static void ExportFullScene()
    {
        string outputDir = Path.Combine(Directory.GetCurrentDirectory(), "AuditBundles");
        Directory.CreateDirectory(outputDir);

        string modeLabel = Application.isPlaying ? "Play" : "Edit";
        var scenesToExport = CollectScenesInOrder();
        var writtenFiles = new List<string>();

        foreach (var entry in scenesToExport)
        {
            string safeName = SanitizeFileName(entry.sceneName);
            string hierarchyPath = Path.Combine(outputDir, $"Hierarchy_{safeName}_{modeLabel}.txt");
            string inspectorPath = Path.Combine(outputDir, $"Inspector_{safeName}_{modeLabel}.txt");

            var hierarchySb = new StringBuilder(65536);
            var inspectorSb = new StringBuilder(262144);

            hierarchySb.AppendLine($"===== HIERARCHY: {entry.sceneName} ({modeLabel.ToUpper()} MODE) =====\n");
            inspectorSb.AppendLine($"===== FULL INSPECTOR DUMP: {entry.sceneName} ({modeLabel.ToUpper()} MODE) =====\n");

            int objectCounter = 0;
            foreach (GameObject root in entry.roots)
            {
                if (root == null) continue;
                TraverseOrdered(root.transform, 0, "", ref objectCounter, hierarchySb, inspectorSb);
            }

            File.WriteAllText(hierarchyPath, hierarchySb.ToString(), Encoding.UTF8);
            File.WriteAllText(inspectorPath, inspectorSb.ToString(), Encoding.UTF8);
            writtenFiles.Add(hierarchyPath);
            writtenFiles.Add(inspectorPath);
        }

        Debug.Log($"[SceneAuditExporter] Exported {scenesToExport.Count} scene(s) ({writtenFiles.Count} files) to:\n" +
                  string.Join("\n", writtenFiles));
    }

    private static List<(string sceneName, GameObject[] roots)> CollectScenesInOrder()
    {
        var result = new List<(string, GameObject[])>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;
            string name = string.IsNullOrEmpty(scene.name) ? $"UntitledScene_{i}" : scene.name;
            result.Add((name, scene.GetRootGameObjects()));
        }

        if (Application.isPlaying)
        {
            GameObject probe = new GameObject("__AuditDDOLProbe__");
            probe.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(probe);
            Scene ddolScene = probe.scene;

            GameObject[] rawRoots = ddolScene.IsValid() ? ddolScene.GetRootGameObjects() : Array.Empty<GameObject>();
            var filtered = new List<GameObject>(rawRoots.Length);
            foreach (GameObject go in rawRoots)
                if (go != null && go != probe) filtered.Add(go);

            UnityEngine.Object.DestroyImmediate(probe);
            if (filtered.Count > 0) result.Add(("DontDestroyOnLoad", filtered.ToArray()));
        }

        return result;
    }

    private static void TraverseOrdered(
        Transform current, int depth, string parentPath,
        ref int objectCounter, StringBuilder hierarchySb, StringBuilder inspectorSb)
    {
        objectCounter++;
        GameObject go = current.gameObject;
        string fullPath = string.IsNullOrEmpty(parentPath) ? go.name : $"{parentPath}/{go.name}";
        string stateTag = go.activeInHierarchy ? "ON" : (go.activeSelf ? "PARENT_OFF" : "OFF");
        string layerName = LayerMask.LayerToName(go.layer);
        if (string.IsNullOrEmpty(layerName)) layerName = go.layer.ToString();

        Component[] components = go.GetComponents<Component>();
        hierarchySb.Append($"{new string(' ', depth * 2)}- [#{objectCounter:D4}] {go.name} [{stateTag}] (Tag:{go.tag}, Layer:{layerName}) | ");
        WriteComponentSummaryList(components, hierarchySb);
        hierarchySb.AppendLine();

        inspectorSb.AppendLine($"[#{objectCounter:D4}] {fullPath}");
        inspectorSb.AppendLine($"  Active: {stateTag} | Tag: {go.tag} | Layer: {layerName} | SiblingIndex: {current.GetSiblingIndex()}");

        for (int c = 0; c < components.Length; c++)
        {
            Component comp = components[c];
            if (comp == null) { inspectorSb.AppendLine($"  [{c}] <MISSING SCRIPT>"); continue; }

            string typeName = comp.GetType().Name;
            inspectorSb.AppendLine($"  [{c}] {typeName}{GetEnabledNote(comp)}");

            if (comp is RectTransform rt)
            {
                inspectorSb.AppendLine($"      AnchoredPos: {FormatVec2(rt.anchoredPosition)} | SizeDelta: {FormatVec2(rt.sizeDelta)} | Rect: ({rt.rect.width:F1}x{rt.rect.height:F1})");
                inspectorSb.AppendLine($"      AnchorMin: {FormatVec2(rt.anchorMin)} | AnchorMax: {FormatVec2(rt.anchorMax)} | Pivot: {FormatVec2(rt.pivot)}");
                inspectorSb.AppendLine($"      LocalScale: {FormatVec3(rt.localScale)} | LocalPos: {FormatVec3(rt.localPosition)}");
                continue;
            }
            if (comp is Transform tr)
            {
                inspectorSb.AppendLine($"      LocalPos: {FormatVec3(tr.localPosition)} | WorldPos: {FormatVec3(tr.position)}");
                inspectorSb.AppendLine($"      LocalRot: {FormatVec3(tr.localEulerAngles)} | LocalScale: {FormatVec3(tr.localScale)}");
                continue;
            }
            if (CompactOnlyComponents.Contains(typeName))
            {
                if (comp is Renderer rend)
                    inspectorSb.AppendLine($"      SortingLayer: {rend.sortingLayerName} | SortingOrder: {rend.sortingOrder}");
                else if (comp is Collider2D col)
                    inspectorSb.AppendLine($"      IsTrigger: {col.isTrigger} | Offset: {FormatVec2(col.offset)}");
                continue;
            }

            WriteSerializedProperties(comp, inspectorSb);
        }

        inspectorSb.AppendLine();
        for (int i = 0; i < current.childCount; i++)
            TraverseOrdered(current.GetChild(i), depth + 1, fullPath, ref objectCounter, hierarchySb, inspectorSb);
    }

    private static void WriteComponentSummaryList(Component[] components, StringBuilder sb)
    {
        bool first = true;
        foreach (Component comp in components)
        {
            if (comp == null)
            {
                if (!first) sb.Append(", ");
                sb.Append("<MISSING SCRIPT>");
                first = false;
                continue;
            }
            if (comp is Transform && !(comp is RectTransform)) continue;
            if (!first) sb.Append(", ");
            sb.Append(comp.GetType().Name);
            if ((comp is Behaviour b && !b.enabled) || (comp is Collider2D col && !col.enabled) || (comp is Renderer r && !r.enabled))
                sb.Append("[OFF]");
            first = false;
        }
    }

    private static void WriteSerializedProperties(Component comp, StringBuilder sb)
    {
        using (SerializedObject so = new SerializedObject(comp))
        {
            SerializedProperty prop = so.GetIterator();
            bool enterChildren = true;
            while (prop.NextVisible(enterChildren))
            {
                enterChildren = true;
                if (prop.name == "m_Script") continue;

                string propIndent = new string(' ', 6 + prop.depth * 2);
                if (prop.isArray && prop.propertyType != SerializedPropertyType.String)
                {
                    sb.AppendLine($"{propIndent}{prop.name}: [Array Count={prop.arraySize}]");
                    if (prop.arraySize > MaxArrayElements)
                    {
                        sb.AppendLine($"{propIndent}  (truncated: > {MaxArrayElements} elements)");
                        enterChildren = false;
                    }
                    continue;
                }
                if (prop.propertyType == SerializedPropertyType.Generic)
                {
                    sb.AppendLine($"{propIndent}{prop.name}:");
                    continue;
                }

                sb.AppendLine($"{propIndent}{prop.name}: {FormatPropertyValue(prop)}");
                enterChildren = false;
            }
        }
    }

    private static string FormatPropertyValue(SerializedProperty prop)
    {
        switch (prop.propertyType)
        {
            case SerializedPropertyType.Integer: return prop.intValue.ToString();
            case SerializedPropertyType.Boolean: return prop.boolValue ? "true" : "false";
            case SerializedPropertyType.Float: return prop.floatValue.ToString("0.###");
            case SerializedPropertyType.String:
                string cleaned = (prop.stringValue ?? "").Replace("\r", " ").Replace("\n", " ");
                if (cleaned.Length > 120) cleaned = cleaned.Substring(0, 120) + "...";
                return $"\"{cleaned}\"";
            case SerializedPropertyType.Color:
                Color c = prop.colorValue;
                return $"RGBA({c.r:0.##}, {c.g:0.##}, {c.b:0.##}, {c.a:0.##})";
            case SerializedPropertyType.ObjectReference:
                UnityEngine.Object obj = prop.objectReferenceValue;
                return obj == null ? "None" : $"{obj.name} ({obj.GetType().Name})";
            case SerializedPropertyType.LayerMask: return FormatLayerMask(prop.intValue);
            case SerializedPropertyType.Enum:
                int idx = prop.enumValueIndex;
                return (idx >= 0 && idx < prop.enumDisplayNames.Length) ? prop.enumDisplayNames[idx] : prop.intValue.ToString();
            case SerializedPropertyType.Vector2: return FormatVec2(prop.vector2Value);
            case SerializedPropertyType.Vector3: return FormatVec3(prop.vector3Value);
            case SerializedPropertyType.Vector4:
                Vector4 v4 = prop.vector4Value;
                return $"({v4.x:0.###}, {v4.y:0.###}, {v4.z:0.###}, {v4.w:0.###})";
            case SerializedPropertyType.Rect:
                Rect r = prop.rectValue;
                return $"(x:{r.x:0.##}, y:{r.y:0.##}, w:{r.width:0.##}, h:{r.height:0.##})";
            case SerializedPropertyType.Vector2Int: return prop.vector2IntValue.ToString();
            case SerializedPropertyType.Vector3Int: return prop.vector3IntValue.ToString();
            case SerializedPropertyType.Bounds: return prop.boundsValue.ToString();
            case SerializedPropertyType.Quaternion: return FormatVec3(prop.quaternionValue.eulerAngles);
            case SerializedPropertyType.ArraySize: return prop.intValue.ToString();
            default: return $"<{prop.propertyType}>";
        }
    }

    private static string FormatLayerMask(int mask)
    {
        if (mask == 0) return "Nothing (0)";
        if (mask == -1) return "Everything (-1)";
        var names = new List<string>();
        for (int i = 0; i < 32; i++)
        {
            if ((mask & (1 << i)) != 0)
            {
                string layer = LayerMask.LayerToName(i);
                names.Add(string.IsNullOrEmpty(layer) ? $"Layer{i}" : layer);
            }
        }
        return $"{string.Join(", ", names)} ({mask})";
    }

    private static string GetEnabledNote(Component comp)
    {
        if ((comp is Behaviour b && !b.enabled) || (comp is Collider2D col && !col.enabled) || (comp is Renderer r && !r.enabled))
            return " [DISABLED]";
        return "";
    }

    private static string FormatVec2(Vector2 v) => $"({v.x:0.##}, {v.y:0.##})";
    private static string FormatVec3(Vector3 v) => $"({v.x:0.##}, {v.y:0.##}, {v.z:0.##})";
    private static string SanitizeFileName(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return name;
    }
}

// =============================================================================
// 2. EMPTY FIELD SCANNER
// =============================================================================
public static class EmptyFieldScanner
{
    public static void ScanOpenScenes()
    {
        var sb = new StringBuilder(16384);
        int totalMissing = 0;
        sb.AppendLine($"===== EMPTY FIELDS SCAN ({SceneManager.GetActiveScene().name}) =====\n");

        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.IsValid() || !scene.isLoaded) continue;

            sb.AppendLine($"--- SCENE: {scene.name} ---");
            foreach (GameObject root in scene.GetRootGameObjects())
                ScanTransform(root.transform, sb, ref totalMissing);
        }

        sb.AppendLine($"\nTotal empty references / null array elements found: {totalMissing}");
        string dir = Path.Combine(Directory.GetCurrentDirectory(), "AuditBundles");
        Directory.CreateDirectory(dir);
        string outPath = Path.Combine(dir, "EmptyFields.txt");

        File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
        Debug.Log($"[EmptyFieldScanner] Found {totalMissing} empty fields. Saved to: {outPath}");
        EditorUtility.RevealInFinder(outPath);
    }

    private static void ScanTransform(Transform t, StringBuilder sb, ref int totalMissing)
    {
        GameObject go = t.gameObject;
        foreach (Component c in go.GetComponents<Component>())
        {
            if (c == null) { sb.AppendLine($"[MISSING SCRIPT] {GetPath(t)}"); totalMissing++; continue; }
            if (c is not MonoBehaviour || c.GetType().Namespace != null) continue;

            var issues = new List<string>();
            using (var so = new SerializedObject(c))
            {
                var prop = so.GetIterator();
                bool enterChildren = true;
                while (prop.NextVisible(enterChildren))
                {
                    enterChildren = false;
                    if (prop.name == "m_Script") continue;

                    if (prop.isArray && prop.propertyType != SerializedPropertyType.String)
                    {
                        if (prop.arraySize == 0) { issues.Add($"{prop.name}: EMPTY_ARRAY [0]"); totalMissing++; }
                        else
                        {
                            for (int idx = 0; idx < prop.arraySize; idx++)
                            {
                                var elem = prop.GetArrayElementAtIndex(idx);
                                if (elem.propertyType == SerializedPropertyType.ObjectReference && elem.objectReferenceValue == null)
                                {
                                    issues.Add($"{prop.name}[{idx}]: NULL");
                                    totalMissing++;
                                }
                            }
                        }
                    }
                    else if (prop.propertyType == SerializedPropertyType.ObjectReference && prop.objectReferenceValue == null)
                    {
                        issues.Add($"{prop.name}: NULL");
                        totalMissing++;
                    }
                }
            }

            if (issues.Count > 0)
            {
                sb.AppendLine($"{GetPath(t)} [{(go.activeInHierarchy ? "ON" : "OFF")}] -> {c.GetType().Name}");
                foreach (string issue in issues) sb.AppendLine($"    - {issue}");
            }
        }

        for (int i = 0; i < t.childCount; i++) ScanTransform(t.GetChild(i), sb, ref totalMissing);
    }

    private static string GetPath(Transform t)
    {
        var stack = new Stack<string>();
        while (t != null) { stack.Push(t.name); t = t.parent; }
        return string.Join("/", stack);
    }
}

// =============================================================================
// 3. UI BUG TARGETS DUMPER (COMPACT HIERARCHY + RECT + IMAGE + TMP)
// =============================================================================
public static class DumpUiBugTargetsTool
{
    private static readonly string[] TargetRoots =
    {
        "Shop Canvas", "QuestCanvas", "StatsCanvas", "SkillCanvas",
        "MenuBar", "MenuToggle", "MinimapCanvas", "WorldMapCanvas",
        "Inventory Canvas", "Character Switch", "Black (1)"
    };
    public static void DumpTargets()
    {
        var sb = new StringBuilder();

        FadeInOut fade = UnityEngine.Object.FindAnyObjectByType<FadeInOut>(FindObjectsInactive.Include);
        if (fade != null)
        {
            sb.AppendLine($"=== FADEINOUT ({GetPath(fade.transform)}) ===");
            sb.AppendLine($"screenColor={fade.screenColor} fadeIn={fade.fadeInDuration} hold={fade.whiteHoldDuration} fadeOut={fade.fadeOutDuration} tipFont={(fade.tipFont ? fade.tipFont.name : "NULL")}\n");
        }

        sb.AppendLine("=== KIT SPRITE BORDERS ===");
        foreach (string sheet in new[] { "MedievalUI_Kit", "MedievalUI_Kit_1", "BackingUI" })
        {
            foreach (string guid in AssetDatabase.FindAssets($"t:Texture2D {sheet}", new[] { "Assets/UI Elements" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (!Path.GetFileNameWithoutExtension(p).Equals(sheet, StringComparison.OrdinalIgnoreCase)) continue;
                foreach (UnityEngine.Object obj in AssetDatabase.LoadAllAssetsAtPath(p))
                    if (obj is Sprite s) sb.AppendLine($"{p} :: {s.name} rect={s.rect.size} border={s.border} ppu={s.pixelsPerUnit}");
            }
        }
        sb.AppendLine();

        foreach (string rootName in TargetRoots)
        {
            Transform root = FindByName(rootName);
            if (root == null) { sb.AppendLine($"=== {rootName}: NOT FOUND ==="); continue; }
            sb.AppendLine($"=== {GetPath(root)} ===");
            DumpRecursive(root, 0, sb);
            sb.AppendLine();
        }

        string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "AuditBundles");
        Directory.CreateDirectory(dir);
        string outPath = Path.Combine(dir, "UI_Bug_Dump.txt");
        File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);

        Debug.Log($"[DumpUiBugTargetsTool] Saved to {outPath}");
        EditorUtility.DisplayDialog("UI Bug Dump Ready", $"Exported to:\n{outPath}", "OK");
    }

    private static void DumpRecursive(Transform t, int depth, StringBuilder sb)
    {
        string line = $"{new string(' ', depth * 2)}- {t.name} [active={t.gameObject.activeSelf}]";

        if (t is RectTransform rt)
            line += $" RT(ancMin={rt.anchorMin}, ancMax={rt.anchorMax}, piv={rt.pivot}, pos={rt.anchoredPosition}, size={rt.sizeDelta}, rect={rt.rect.size}, scale={rt.localScale})";

        if (t.TryGetComponent(out Image img))
            line += $" IMG(en={img.enabled}, spr={(img.sprite ? img.sprite.name : "NULL")}, type={img.type}, ppuMul={img.pixelsPerUnitMultiplier}, col={img.color})";

        if (t.TryGetComponent(out TMP_Text tmp))
        {
            string preview = string.IsNullOrEmpty(tmp.text) ? "" : tmp.text.Replace("\n", "\\n");
            if (preview.Length > 28) preview = preview.Substring(0, 28) + "...";
            line += $" TMP(en={tmp.enabled}, txt=\"{preview}\", align={tmp.alignment}, fs={tmp.fontSize}, auto={tmp.enableAutoSizing}[{tmp.fontSizeMin}-{tmp.fontSizeMax}], margin={tmp.margin})";
        }

        if (t.TryGetComponent(out Button btn))
            line += $" BTN(int={btn.interactable}, listeners={btn.onClick.GetPersistentEventCount()})";

        if (t.TryGetComponent(out LayoutGroup lg))
            line += $" LAYOUT({lg.GetType().Name}, pad=({lg.padding.left},{lg.padding.right},{lg.padding.top},{lg.padding.bottom}), align={lg.childAlignment})";

        sb.AppendLine(line);
        for (int i = 0; i < t.childCount; i++) DumpRecursive(t.GetChild(i), depth + 1, sb);
    }

    private static Transform FindByName(string exactName)
    {
        foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            if (t != null && t.name == exactName) return t;
        return null;
    }

    private static string GetPath(Transform t)
    {
        string path = t.name;
        while (t.parent != null) { t = t.parent; path = t.name + "/" + path; }
        return path;
    }
}

// =============================================================================
// 4. UI VISUAL AUDIT EXPORTER (CONTACT SHEET + SPRITE REPORT)
// =============================================================================
public static class UISpriteAuditExporter
{
    private const string OutputRoot = "AuditBundles/UI_Visual_Audit";
    private const int Columns = 6;
    private const int Rows = 5;
    private const int CellSize = 220;
    private const int CellPadding = 18;

    private class SpriteRecord
    {
        public Sprite Sprite;
        public string Name;
        public string AssetPath;
        public string FilterModeText;
        public readonly List<string> Usages = new List<string>();
    }
    public static void ExportUIAudit()
    {
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string outDir = Path.Combine(projectRoot, OutputRoot);
        string spritesDir = Path.Combine(outDir, "Sprites");

        if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
        Directory.CreateDirectory(spritesDir);

        var records = new Dictionary<Sprite, SpriteRecord>();
        var missingSpriteImages = new List<string>();

        foreach (Image img in UnityEngine.Object.FindObjectsByType<Image>(FindObjectsInactive.Include))
        {
            if (img == null) continue;
            string path = GetHierarchyPath(img.transform);
            string activeTag = img.gameObject.activeInHierarchy ? "[ON]" : "[OFF]";
            if (img.sprite == null)
            {
                if (img.color.a > 0.02f)
                    missingSpriteImages.Add($"{path} {activeTag} (Color RGBA {img.color.r:0.##},{img.color.g:0.##},{img.color.b:0.##},{img.color.a:0.##})");
                continue;
            }
            RegisterSprite(records, img.sprite, $"{path} {activeTag} [Image]");
        }

        foreach (Button btn in UnityEngine.Object.FindObjectsByType<Button>(FindObjectsInactive.Include))
        {
            if (btn == null) continue;
            string path = GetHierarchyPath(btn.transform);
            SpriteState st = btn.spriteState;
            if (st.highlightedSprite != null) RegisterSprite(records, st.highlightedSprite, $"{path} [Button.Highlighted]");
            if (st.pressedSprite != null) RegisterSprite(records, st.pressedSprite, $"{path} [Button.Pressed]");
            if (st.selectedSprite != null) RegisterSprite(records, st.selectedSprite, $"{path} [Button.Selected]");
            if (st.disabledSprite != null) RegisterSprite(records, st.disabledSprite, $"{path} [Button.Disabled]");
        }

        UIManager uiMgr = UnityEngine.Object.FindAnyObjectByType<UIManager>(FindObjectsInactive.Include);
        if (uiMgr != null)
        {
            using (SerializedObject so = new SerializedObject(uiMgr))
            {
                Sprite openSp = so.FindProperty("openSprite")?.objectReferenceValue as Sprite;
                Sprite closeSp = so.FindProperty("closeSprite")?.objectReferenceValue as Sprite;
                if (openSp != null) RegisterSprite(records, openSp, "UIManager [openSprite]");
                if (closeSp != null) RegisterSprite(records, closeSp, "UIManager [closeSprite]");
            }
        }

        var ordered = records.Values
            .OrderBy(r => r.AssetPath, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var readableCache = new Dictionary<Texture2D, Texture2D>();
        var extractedSprites = new List<Texture2D>();
        var report = new StringBuilder();
        report.AppendLine("===== UI VISUAL AUDIT REPORT =====");
        report.AppendLine($"Unique UI Sprites Found: {ordered.Count}");
        report.AppendLine($"Solid-Color Images (Sprite = None): {missingSpriteImages.Count}\n");

        try
        {
            for (int i = 0; i < ordered.Count; i++)
            {
                SpriteRecord rec = ordered[i];
                int index = i + 1;
                Texture2D cropped = ExtractSpriteTexture(rec.Sprite, readableCache);
                extractedSprites.Add(cropped);

                string pngFile = $"{index:00}_{SanitizeFileName(rec.Name)}.png";
                if (cropped != null) File.WriteAllBytes(Path.Combine(spritesDir, pngFile), cropped.EncodeToPNG());

                Rect r = rec.Sprite.textureRect;
                report.AppendLine($"[#{index:00}] {rec.Name}");
                report.AppendLine($"  File:    Sprites/{pngFile}");
                report.AppendLine($"  Source:  {rec.AssetPath}");
                report.AppendLine($"  Size:    {Mathf.RoundToInt(r.width)}x{Mathf.RoundToInt(r.height)} px | Filter: {rec.FilterModeText}");
                report.AppendLine($"  Used On ({rec.Usages.Count}):");
                foreach (string u in rec.Usages.Distinct()) report.AppendLine($"    - {u}");
                report.AppendLine();
            }

            if (missingSpriteImages.Count > 0)
            {
                report.AppendLine("===== UI IMAGES WITH NO SPRITE (SOLID COLOR) =====");
                foreach (string m in missingSpriteImages) report.AppendLine($"  - {m}");
            }

            File.WriteAllText(Path.Combine(outDir, "UI_Sprite_Report.txt"), report.ToString(), Encoding.UTF8);

            int perSheet = Columns * Rows;
            int sheetCount = Mathf.Max(1, Mathf.CeilToInt((float)ordered.Count / perSheet));
            for (int s = 0; s < sheetCount; s++)
            {
                int start = s * perSheet;
                int count = Mathf.Min(perSheet, ordered.Count - start);
                Texture2D sheet = BuildContactSheet(extractedSprites, start, count);
                File.WriteAllBytes(Path.Combine(outDir, $"UI_ContactSheet_{s + 1}.png"), sheet.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(sheet);
            }

            Debug.Log($"[UISpriteAuditExporter] Exported {ordered.Count} unique UI sprites across {sheetCount} sheet(s) to: {outDir}");
            EditorUtility.RevealInFinder(outDir);
            EditorUtility.DisplayDialog("UI Visual Audit Exported", $"Exported {ordered.Count} unique UI sprites into:\n{OutputRoot}", "OK");
        }
        finally
        {
            foreach (Texture2D t in extractedSprites) if (t != null) UnityEngine.Object.DestroyImmediate(t);
            foreach (Texture2D t in readableCache.Values) if (t != null) UnityEngine.Object.DestroyImmediate(t);
        }
    }

    private static void RegisterSprite(Dictionary<Sprite, SpriteRecord> map, Sprite sprite, string usage)
    {
        if (!map.TryGetValue(sprite, out SpriteRecord rec))
        {
            string assetPath = AssetDatabase.GetAssetPath(sprite);
            string filterText = sprite.texture != null ? sprite.texture.filterMode.ToString() : "Unknown";
            if (string.IsNullOrEmpty(assetPath)) assetPath = "Built-in Unity Resource";
            else if (AssetImporter.GetAtPath(assetPath) is TextureImporter ti) filterText = $"{ti.filterMode} (PPU {ti.spritePixelsPerUnit})";

            rec = new SpriteRecord { Sprite = sprite, Name = sprite.name, AssetPath = assetPath, FilterModeText = filterText };
            map[sprite] = rec;
        }
        rec.Usages.Add(usage);
    }

    private static Texture2D ExtractSpriteTexture(Sprite sprite, Dictionary<Texture2D, Texture2D> cache)
    {
        if (sprite == null || sprite.texture == null) return null;
        Texture2D src = sprite.texture;
        if (!cache.TryGetValue(src, out Texture2D readable))
        {
            RenderTexture rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            RenderTexture prev = RenderTexture.active;
            try
            {
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                readable = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
                readable.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
                readable.Apply();
                cache[src] = readable;
            }
            finally { RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); }
        }

        Rect rect = sprite.textureRect;
        int x = Mathf.Clamp(Mathf.FloorToInt(rect.x), 0, readable.width - 1);
        int y = Mathf.Clamp(Mathf.FloorToInt(rect.y), 0, readable.height - 1);
        int w = Mathf.Clamp(Mathf.RoundToInt(rect.width), 1, readable.width - x);
        int h = Mathf.Clamp(Mathf.RoundToInt(rect.height), 1, readable.height - y);

        Texture2D cropped = new Texture2D(w, h, TextureFormat.RGBA32, false);
        cropped.SetPixels(readable.GetPixels(x, y, w, h));
        cropped.Apply();
        return cropped;
    }

    private static Texture2D BuildContactSheet(List<Texture2D> sprites, int startIndex, int count)
    {
        int usedRows = Mathf.Max(1, Mathf.CeilToInt((float)count / Columns));
        int sheetW = Columns * CellSize;
        int sheetH = usedRows * CellSize;
        Texture2D sheet = new Texture2D(sheetW, sheetH, TextureFormat.RGBA32, false);
        Color bgDark = new Color(0.16f, 0.17f, 0.20f, 1f);
        Color bgLight = new Color(0.22f, 0.23f, 0.27f, 1f);
        Color border = new Color(0.45f, 0.48f, 0.54f, 1f);

        for (int y = 0; y < sheetH; y++)
            for (int x = 0; x < sheetW; x++)
            {
                bool isBorder = (x % CellSize == 0) || (y % CellSize == 0) || (x == sheetW - 1) || (y == sheetH - 1);
                sheet.SetPixel(x, y, isBorder ? border : ((((x / 12) + (y / 12)) % 2 == 0) ? bgDark : bgLight));
            }

        for (int i = 0; i < count; i++)
        {
            int cellX = (i % Columns) * CellSize;
            int cellY = sheetH - (((i / Columns) + 1) * CellSize);
            Texture2D sp = sprites[startIndex + i];
            if (sp != null)
            {
                int availW = CellSize - CellPadding * 2;
                int availH = CellSize - CellPadding * 2 - 22;
                float scale = Mathf.Min((float)availW / sp.width, (float)availH / sp.height);
                int drawW = Mathf.Max(1, Mathf.RoundToInt(sp.width * scale));
                int drawH = Mathf.Max(1, Mathf.RoundToInt(sp.height * scale));
                int offsetX = cellX + (CellSize - drawW) / 2;
                int offsetY = cellY + CellPadding + (availH - drawH) / 2;

                for (int dy = 0; dy < drawH; dy++)
                {
                    int sy = Mathf.Clamp(Mathf.FloorToInt((dy / (float)drawH) * sp.height), 0, sp.height - 1);
                    for (int dx = 0; dx < drawW; dx++)
                    {
                        int sx = Mathf.Clamp(Mathf.FloorToInt((dx / (float)drawW) * sp.width), 0, sp.width - 1);
                        Color srcCol = sp.GetPixel(sx, sy);
                        if (srcCol.a <= 0.01f) continue;
                        int tx = offsetX + dx, ty = offsetY + dy;
                        sheet.SetPixel(tx, ty, Color.Lerp(sheet.GetPixel(tx, ty), new Color(srcCol.r, srcCol.g, srcCol.b, 1f), srcCol.a));
                    }
                }
            }

            int badgeX = cellX + 4, badgeY = cellY + CellSize - 30;
            FillRect(sheet, badgeX, badgeY, 64, 26, new Color(0.06f, 0.06f, 0.08f, 1f));
            DrawLabel(sheet, $"#{(startIndex + i + 1):00}", badgeX + 6, badgeY + 5, 2, new Color(1f, 0.90f, 0.30f, 1f));
        }

        sheet.Apply();
        return sheet;
    }

    private static void FillRect(Texture2D tex, int x, int y, int w, int h, Color c)
    {
        for (int dy = 0; dy < h; dy++)
            for (int dx = 0; dx < w; dx++)
                if (x + dx >= 0 && x + dx < tex.width && y + dy >= 0 && y + dy < tex.height)
                    tex.SetPixel(x + dx, y + dy, c);
    }

    private static void DrawLabel(Texture2D tex, string text, int startX, int startY, int scale, Color color)
    {
        int cursorX = startX;
        foreach (char ch in text)
        {
            string[] glyph = ch switch
            {
                '#' => new[] { " # # ", "#####", " # # ", " # # ", "#####", " # # ", "     " },
                '0' => new[] { " ### ", "#   #", "#  ##", "# # #", "##  #", "#   #", " ### " },
                '1' => new[] { "  #  ", " ##  ", "  #  ", "  #  ", "  #  ", "  #  ", " ### " },
                '2' => new[] { " ### ", "#   #", "    #", "  ## ", " #   ", "#    ", "#####" },
                '3' => new[] { " ### ", "#   #", "    #", "  ## ", "    #", "#   #", " ### " },
                '4' => new[] { "   # ", "  ## ", " # # ", "#  # ", "#####", "   # ", "   # " },
                '5' => new[] { "#####", "#    ", "#### ", "    #", "    #", "#   #", " ### " },
                '6' => new[] { " ### ", "#    ", "#### ", "#   #", "#   #", "#   #", " ### " },
                '7' => new[] { "#####", "    #", "   # ", "  #  ", " #   ", " #   ", " #   " },
                '8' => new[] { " ### ", "#   #", "#   #", " ### ", "#   #", "#   #", " ### " },
                '9' => new[] { " ### ", "#   #", "#   #", " ####", "    #", "   # ", " ##  " },
                _ => new[] { "     ", "     ", "     ", "     ", "     ", "     ", "     " }
            };
            for (int row = 0; row < glyph.Length; row++)
                for (int col = 0; col < glyph[row].Length; col++)
                    if (glyph[row][col] == '#')
                        FillRect(tex, cursorX + col * scale, startY + (glyph.Length - 1 - row) * scale, scale, scale, color);
            cursorX += 6 * scale;
        }
    }

    private static string GetHierarchyPath(Transform t)
    {
        var stack = new Stack<string>();
        while (t != null) { stack.Push(t.name); t = t.parent; }
        return string.Join("/", stack);
    }

    private static string SanitizeFileName(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return name;
    }
}

// =============================================================================
// 5. SCREEN-SPACE CANVAS STANDARDIZER (16:9 LANDSCAPE + SORTING TIERS)
// =============================================================================
public static class CanvasLandscapeFixer
{
    private static readonly Dictionary<string, int> SortOrderByName = new Dictionary<string, int>
    {
        { "Game UI", 5 }, { "ExpCanvas", 5 }, { "Character Switch", 5 },
        { "MobileControls", 10 }, { "MenuToggle", 10 }, { "MinimapCanvas", 12 },
        { "Inventory Canvas", 15 }, { "MenuBar", 20 }, { "WorldMapCanvas", 28 },
        { "StatsCanvas", 30 }, { "SkillCanvas", 30 }, { "QuestCanvas", 35 },
        { "Shop Canvas", 40 }, { "DialogueCanvas", 45 },
        { "PlayerRespanCanvas", 90 }, { "Black (1)", 100 }, { "Black", 100 }
    };
    public static void FixCanvasesInActiveScene()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        if (!activeScene.IsValid()) { Debug.LogWarning("[CanvasLandscapeFixer] No valid active scene."); return; }

        int updatedCount = 0, skippedWorldSpace = 0;
        foreach (GameObject root in activeScene.GetRootGameObjects())
        {
            foreach (Canvas canvas in root.GetComponentsInChildren<Canvas>(true))
            {
                if (canvas.renderMode == RenderMode.WorldSpace) { skippedWorldSpace++; continue; }

                CanvasScaler scaler = canvas.GetComponent<CanvasScaler>() ?? Undo.AddComponent<CanvasScaler>(canvas.gameObject);
                Undo.RecordObject(scaler, "Fix CanvasScaler 16:9 Landscape");
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
                EditorUtility.SetDirty(scaler);

                if (SortOrderByName.TryGetValue(canvas.gameObject.name, out int targetOrder))
                {
                    Undo.RecordObject(canvas, "Fix Canvas Sort Order");
                    canvas.overrideSorting = true;
                    canvas.sortingOrder = targetOrder;
                    EditorUtility.SetDirty(canvas);
                }
                updatedCount++;
            }
        }

        EditorSceneManager.MarkSceneDirty(activeScene);
        Debug.Log($"[CanvasLandscapeFixer] Updated {updatedCount} Screen-Space canvases (skipped {skippedWorldSpace} World-Space). Save (Ctrl+S).");
    }
}

// =============================================================================
// 6. AUTO 9-SLICE BORDER APPLIER FOR MEDIEVAL UI SHEETS
// =============================================================================
public static class NineSliceBorderAutoTool
{
    private struct BorderRule
    {
        public float leftRightRatio;
        public float topBottomRatio;
        public BorderRule(float lr, float tb) { leftRightRatio = lr; topBottomRatio = tb; }
    }
    public static void AutoApplyAllNineSliceBorders()
    {
        var report = new List<string>();
        ApplyBorders(new[] { "MedievalUI_Kit_1", "MedievalUI_Kit 1" }, 2, new[]
        {
            new BorderRule(0.23f, 0.27f), new BorderRule(0.13f, 0.16f), new BorderRule(0.22f, 0.28f),
            new BorderRule(0.22f, 0.28f), new BorderRule(0.22f, 0.28f), new BorderRule(0.22f, 0.28f)
        }, report);

        ApplyBorders(new[] { "MedievalUI_Kit" }, 2, new[]
        {
            new BorderRule(0.18f, 0.28f), new BorderRule(0.25f, 0.28f), new BorderRule(0.00f, 0.00f),
            new BorderRule(0.15f, 0.26f), new BorderRule(0.24f, 0.24f), new BorderRule(0.00f, 0.00f)
        }, report);

        ApplyBorders(new[] { "BackingUI" }, 2, new[]
        {
            new BorderRule(0.24f, 0.24f), new BorderRule(0.24f, 0.24f), new BorderRule(0.24f, 0.24f),
            new BorderRule(0.20f, 0.28f), new BorderRule(0.13f, 0.26f)
        }, report);

        string summary = report.Count > 0 ? string.Join("\n• ", report) : "All 9-slice borders already up to date.";
        Debug.Log($"[NineSliceBorderAutoTool]\n• {summary}");
        EditorUtility.DisplayDialog("9-Slice Borders Applied", summary, "OK");
    }

    private static void ApplyBorders(string[] names, int expectedRows, BorderRule[] rules, List<string> report)
    {
        string assetPath = FindTexturePath(names);
        if (string.IsNullOrEmpty(assetPath)) return;
        if (!(AssetImporter.GetAtPath(assetPath) is TextureImporter importer)) return;

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        if (provider == null) return;

        provider.InitSpriteEditorDataProvider();
        SpriteRect[] rects = provider.GetSpriteRects();
        if (rects == null || rects.Length == 0) return;

        float minY = rects.Min(r => r.rect.center.y), maxY = rects.Max(r => r.rect.center.y);
        float span = Mathf.Max(1f, maxY - minY);
        int[] order = Enumerable.Range(0, rects.Length)
            .OrderBy(i => Mathf.RoundToInt(((maxY - rects[i].rect.center.y) / span) * Mathf.Max(1, expectedRows - 1)))
            .ThenBy(i => rects[i].rect.x).ToArray();

        int modified = 0;
        for (int i = 0; i < order.Length && i < rules.Length; i++)
        {
            BorderRule r = rules[i];
            if (r.leftRightRatio <= 0f && r.topBottomRatio <= 0f) continue;

            SpriteRect sr = rects[order[i]];
            float lr = Mathf.Clamp(Mathf.Round(sr.rect.width * r.leftRightRatio), 4f, Mathf.Floor(sr.rect.width * 0.42f));
            float tb = Mathf.Clamp(Mathf.Round(sr.rect.height * r.topBottomRatio), 4f, Mathf.Floor(sr.rect.height * 0.42f));
            Vector4 target = new Vector4(lr, tb, lr, tb);
            if (sr.border != target) { sr.border = target; rects[order[i]] = sr; modified++; }
        }

        if (modified > 0)
        {
            provider.SetSpriteRects(rects);
            provider.Apply();
            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
            report.Add($"Updated {modified} 9-slice border(s) on '{Path.GetFileNameWithoutExtension(assetPath)}'.");
        }
    }

    private static string FindTexturePath(string[] names)
    {
        string[] folders = AssetDatabase.IsValidFolder("Assets/UI Elements") ? new[] { "Assets/UI Elements" } : new[] { "Assets" };
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", folders))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            string fn = Path.GetFileNameWithoutExtension(p);
            for (int i = 0; i < names.Length; i++)
                if (fn.Equals(names[i], StringComparison.OrdinalIgnoreCase)) return p;
        }
        return null;
    }
}
