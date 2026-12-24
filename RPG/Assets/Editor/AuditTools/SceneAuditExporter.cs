using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SceneAuditExporter
{
    private const int MaxArrayElements = 25;

    private static readonly HashSet<string> CompactOnlyComponents = new HashSet<string>
    {
        "CanvasRenderer",
        "Tilemap",
        "TilemapRenderer",
        "TilemapCollider2D",
        "PolygonCollider2D",
        "EdgeCollider2D",
        "CompositeCollider2D",
        "TMP_SubMeshUI"
    };

    [MenuItem("Dungeon/Audit/Export Full Scene (Hierarchy + Inspector)")]
    public static void ExportFullScene()
    {
        string outputDir = Path.Combine(Directory.GetCurrentDirectory(), "AuditBundles");
        Directory.CreateDirectory(outputDir);

        string modeLabel = Application.isPlaying ? "Play" : "Edit";
        List<(string sceneName, GameObject[] roots)> scenesToExport = CollectScenesInOrder();

        List<string> writtenFiles = new List<string>();

        foreach (var entry in scenesToExport)
        {
            string safeName = SanitizeFileName(entry.sceneName);
            string hierarchyPath = Path.Combine(outputDir, $"Hierarchy_{safeName}_{modeLabel}.txt");
            string inspectorPath = Path.Combine(outputDir, $"Inspector_{safeName}_{modeLabel}.txt");

            StringBuilder hierarchySb = new StringBuilder(65536);
            StringBuilder inspectorSb = new StringBuilder(262144);

            hierarchySb.AppendLine($"===== HIERARCHY: {entry.sceneName} ({modeLabel.ToUpper()} MODE) =====");
            hierarchySb.AppendLine();

            inspectorSb.AppendLine($"===== FULL INSPECTOR DUMP: {entry.sceneName} ({modeLabel.ToUpper()} MODE) =====");
            inspectorSb.AppendLine();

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
            {
                if (go != null && go != probe)
                    filtered.Add(go);
            }

            UnityEngine.Object.DestroyImmediate(probe);

            if (filtered.Count > 0)
                result.Add(("DontDestroyOnLoad", filtered.ToArray()));
        }

        return result;
    }

    private static void TraverseOrdered(
        Transform current,
        int depth,
        string parentPath,
        ref int objectCounter,
        StringBuilder hierarchySb,
        StringBuilder inspectorSb)
    {
        objectCounter++;
        GameObject go = current.gameObject;
        string fullPath = string.IsNullOrEmpty(parentPath) ? go.name : $"{parentPath}/{go.name}";
        string stateTag = GetActiveStateTag(go);
        string layerName = LayerMask.LayerToName(go.layer);
        if (string.IsNullOrEmpty(layerName)) layerName = go.layer.ToString();

        Component[] components = go.GetComponents<Component>();

        // 1. Ordered Hierarchy line
        string indent = new string(' ', depth * 2);
        hierarchySb.Append($"{indent}- [#{objectCounter:D4}] {go.name} [{stateTag}] (Tag:{go.tag}, Layer:{layerName}) | ");
        WriteComponentSummaryList(components, hierarchySb);
        hierarchySb.AppendLine();

        // 2. Ordered Inspector block (1-to-1 with Hierarchy index)
        inspectorSb.AppendLine($"[#{objectCounter:D4}] {fullPath}");
        inspectorSb.AppendLine($"  Active: {stateTag} | Tag: {go.tag} | Layer: {layerName} | SiblingIndex: {current.GetSiblingIndex()}");

        for (int c = 0; c < components.Length; c++)
        {
            Component comp = components[c];
            if (comp == null)
            {
                inspectorSb.AppendLine($"  [{c}] <MISSING SCRIPT>");
                continue;
            }

            string typeName = comp.GetType().Name;
            string enabledNote = GetEnabledNote(comp);
            inspectorSb.AppendLine($"  [{c}] {typeName}{enabledNote}");

            if (comp is RectTransform rt)
            {
                WriteRectTransform(rt, inspectorSb);
                continue;
            }

            if (comp is Transform tr)
            {
                WriteTransform(tr, inspectorSb);
                continue;
            }

            if (CompactOnlyComponents.Contains(typeName))
            {
                WriteCompactSummary(comp, inspectorSb);
                continue;
            }

            WriteSerializedProperties(comp, inspectorSb);
        }

        inspectorSb.AppendLine();

        // Recurse in exact sibling order
        int childCount = current.childCount;
        for (int i = 0; i < childCount; i++)
        {
            TraverseOrdered(current.GetChild(i), depth + 1, fullPath, ref objectCounter, hierarchySb, inspectorSb);
        }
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
            if (comp is Behaviour b && !b.enabled) sb.Append("[OFF]");
            else if (comp is Collider2D col2D && !col2D.enabled) sb.Append("[OFF]");
            else if (comp is Renderer rend && !rend.enabled) sb.Append("[OFF]");
            first = false;
        }
    }

    private static void WriteTransform(Transform tr, StringBuilder sb)
    {
        sb.AppendLine($"      LocalPos: {FormatVec3(tr.localPosition)} | WorldPos: {FormatVec3(tr.position)}");
        sb.AppendLine($"      LocalRot: {FormatVec3(tr.localEulerAngles)} | LocalScale: {FormatVec3(tr.localScale)}");
    }

    private static void WriteRectTransform(RectTransform rt, StringBuilder sb)
    {
        sb.AppendLine($"      AnchoredPos: {FormatVec2(rt.anchoredPosition)} | SizeDelta: {FormatVec2(rt.sizeDelta)} | Rect: ({rt.rect.width:F1}x{rt.rect.height:F1})");
        sb.AppendLine($"      AnchorMin: {FormatVec2(rt.anchorMin)} | AnchorMax: {FormatVec2(rt.anchorMax)} | Pivot: {FormatVec2(rt.pivot)}");
        sb.AppendLine($"      LocalScale: {FormatVec3(rt.localScale)} | LocalPos: {FormatVec3(rt.localPosition)}");
    }

    private static void WriteCompactSummary(Component comp, StringBuilder sb)
    {
        if (comp is Renderer rend)
        {
            sb.AppendLine($"      SortingLayer: {rend.sortingLayerName} | SortingOrder: {rend.sortingOrder}");
        }
        else if (comp is Collider2D col)
        {
            sb.AppendLine($"      IsTrigger: {col.isTrigger} | Offset: {FormatVec2(col.offset)}");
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

                if (prop.name == "m_Script")
                    continue;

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
            case SerializedPropertyType.Integer:
                return prop.intValue.ToString();
            case SerializedPropertyType.Boolean:
                return prop.boolValue ? "true" : "false";
            case SerializedPropertyType.Float:
                return prop.floatValue.ToString("0.###");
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
            case SerializedPropertyType.LayerMask:
                return FormatLayerMask(prop.intValue);
            case SerializedPropertyType.Enum:
                int idx = prop.enumValueIndex;
                if (idx >= 0 && idx < prop.enumDisplayNames.Length)
                    return prop.enumDisplayNames[idx];
                return prop.intValue.ToString();
            case SerializedPropertyType.Vector2:
                return FormatVec2(prop.vector2Value);
            case SerializedPropertyType.Vector3:
                return FormatVec3(prop.vector3Value);
            case SerializedPropertyType.Vector4:
                Vector4 v4 = prop.vector4Value;
                return $"({v4.x:0.###}, {v4.y:0.###}, {v4.z:0.###}, {v4.w:0.###})";
            case SerializedPropertyType.Rect:
                Rect r = prop.rectValue;
                return $"(x:{r.x:0.##}, y:{r.y:0.##}, w:{r.width:0.##}, h:{r.height:0.##})";
            case SerializedPropertyType.Vector2Int:
                return prop.vector2IntValue.ToString();
            case SerializedPropertyType.Vector3Int:
                return prop.vector3IntValue.ToString();
            case SerializedPropertyType.Bounds:
                return prop.boundsValue.ToString();
            case SerializedPropertyType.Quaternion:
                return FormatVec3(prop.quaternionValue.eulerAngles);
            case SerializedPropertyType.ArraySize:
                return prop.intValue.ToString();
            default:
                return $"<{prop.propertyType}>";
        }
    }

    private static string FormatLayerMask(int mask)
    {
        if (mask == 0) return "Nothing (0)";
        if (mask == -1) return "Everything (-1)";

        List<string> names = new List<string>();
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

    private static string GetActiveStateTag(GameObject go)
    {
        if (go.activeInHierarchy) return "ON";
        return go.activeSelf ? "PARENT_OFF" : "OFF";
    }

    private static string GetEnabledNote(Component comp)
    {
        if (comp is Behaviour b && !b.enabled) return " [DISABLED]";
        if (comp is Collider2D col && !col.enabled) return " [DISABLED]";
        if (comp is Renderer rend && !rend.enabled) return " [DISABLED]";
        return "";
    }

    private static string FormatVec2(Vector2 v) => $"({v.x:0.##}, {v.y:0.##})";
    private static string FormatVec3(Vector3 v) => $"({v.x:0.##}, {v.y:0.##}, {v.z:0.##})";

    private static string SanitizeFileName(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return name;
    }
}
