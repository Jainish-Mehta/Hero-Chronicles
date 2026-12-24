using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public class SOAuditExporterWindow : EditorWindow
{
    private class SOEntry
    {
        public string path;
        public string typeName;
        public ScriptableObject asset;
        public bool selected;
    }

    private static readonly string[] ExcludedFolders =
    {
        "/TextMesh Pro/",
        "/ParrelSync/",
        "/Samples/",
        "/Photon/",
        "/Plugins/",
        "/_Recovery/",
        "/Grass Tiles/",
        "/Terrain/",
        "/Buildings/",
        "/Decorations/",
        "/AnimatedTiles/",
        "/UI Elements/"
    };

    private readonly SortedDictionary<string, List<SOEntry>> groupedEntries =
        new SortedDictionary<string, List<SOEntry>>(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, bool> groupFoldouts =
        new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

    private Vector2 scrollPos;
    private string searchFilter = "";
    private string outputFileName = "SO_Audit_Dump.txt";
    private bool splitByType = false;
    private bool includeNonCustomAssemblies = false;

    [MenuItem("Dungeon/Audit/Export ScriptableObjects (Window)...")]
    public static void ShowWindow()
    {
        var window = GetWindow<SOAuditExporterWindow>("SO Exporter");
        window.minSize = new Vector2(520, 440);
        window.RefreshList();
        window.Show();
    }

    private void OnEnable()
    {
        RefreshList();
    }

    private void RefreshList()
    {
        var previousSelection = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in groupedEntries)
        {
            foreach (var entry in kvp.Value)
                previousSelection[entry.path] = entry.selected;
        }

        groupedEntries.Clear();

        string[] guids = AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets" });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (IsExcludedPath(path)) continue;

            ScriptableObject asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
            if (asset == null) continue;

            Type type = asset.GetType();
            if (!includeNonCustomAssemblies && type.Assembly.GetName().Name != "Assembly-CSharp")
                continue;

            string typeName = type.Name;
            if (!groupedEntries.TryGetValue(typeName, out var list))
            {
                list = new List<SOEntry>();
                groupedEntries[typeName] = list;
            }

            bool wasSelected = previousSelection.TryGetValue(path, out bool prev) ? prev : true;
            list.Add(new SOEntry
            {
                path = path,
                typeName = typeName,
                asset = asset,
                selected = wasSelected
            });

            if (!groupFoldouts.ContainsKey(typeName))
                groupFoldouts[typeName] = false;
        }

        foreach (var kvp in groupedEntries)
        {
            kvp.Value.Sort((a, b) => string.Compare(a.path, b.path, StringComparison.OrdinalIgnoreCase));
        }
    }

    private static bool IsExcludedPath(string assetPath)
    {
        string normalized = "/" + assetPath.Replace('\\', '/');
        foreach (string folder in ExcludedFolders)
        {
            if (normalized.IndexOf(folder, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }
        return false;
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Selective ScriptableObject Exporter", EditorStyles.boldLabel);

        // Search & Refresh bar
        EditorGUILayout.BeginHorizontal();
        searchFilter = EditorGUILayout.TextField("Search", searchFilter);
        if (GUILayout.Button("Clear", GUILayout.Width(52)))
        {
            searchFilter = "";
            GUI.FocusControl(null);
        }
        if (GUILayout.Button("Refresh", GUILayout.Width(68)))
        {
            RefreshList();
        }
        EditorGUILayout.EndHorizontal();

        bool newIncludeAll = EditorGUILayout.ToggleLeft("Include Non-Custom Assembly SOs (Packages/Plugins)", includeNonCustomAssemblies);
        if (newIncludeAll != includeNonCustomAssemblies)
        {
            includeNonCustomAssemblies = newIncludeAll;
            RefreshList();
        }

        // Quick Selection Presets
        EditorGUILayout.Space(4);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Select All")) SetAllSelection(true);
        if (GUILayout.Button("Select None")) SetAllSelection(false);
        if (GUILayout.Button("Quests & Dialogue"))
            SelectOnlyTypes("QuestSO", "DialogueSO", "ActorSO", "LocationSO");
        if (GUILayout.Button("Items & Skills"))
            SelectOnlyTypes("ItemSO", "SkillSO");
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(6);

        // Scrollable Type & Asset list
        int totalSelected = 0;
        scrollPos = EditorGUILayout.BeginScrollView(scrollPos, EditorStyles.helpBox);

        if (groupedEntries.Count == 0)
        {
            EditorGUILayout.HelpBox("No custom ScriptableObjects found under Assets/.", MessageType.Info);
        }

        foreach (var kvp in groupedEntries)
        {
            string typeName = kvp.Key;
            List<SOEntry> visibleItems = kvp.Value.Where(MatchesSearch).ToList();
            if (visibleItems.Count == 0) continue;

            int selectedInGroup = visibleItems.Count(e => e.selected);
            totalSelected += selectedInGroup;
            bool allSelected = selectedInGroup == visibleItems.Count;

            EditorGUILayout.BeginHorizontal();
            bool newAllSelected = EditorGUILayout.Toggle(allSelected, GUILayout.Width(18));
            if (newAllSelected != allSelected)
            {
                foreach (var entry in visibleItems)
                    entry.selected = newAllSelected;
            }

            groupFoldouts[typeName] = EditorGUILayout.Foldout(
                groupFoldouts[typeName],
                $"{typeName}  ({selectedInGroup}/{visibleItems.Count})",
                true,
                EditorStyles.foldoutHeader);
            EditorGUILayout.EndHorizontal();

            if (groupFoldouts[typeName])
            {
                EditorGUI.indentLevel++;
                foreach (var entry in visibleItems)
                {
                    EditorGUILayout.BeginHorizontal();
                    entry.selected = EditorGUILayout.ToggleLeft(
                        new GUIContent($"{entry.asset.name}   [{entry.path}]", entry.path),
                        entry.selected);
                    if (GUILayout.Button("Ping", GUILayout.Width(46)))
                        EditorGUIUtility.PingObject(entry.asset);
                    EditorGUILayout.EndHorizontal();
                }
                EditorGUI.indentLevel--;
            }
        }

        EditorGUILayout.EndScrollView();

        // Export Settings & Action
        EditorGUILayout.Space(6);
        splitByType = EditorGUILayout.ToggleLeft("Export separate file per SO Type (e.g., SO_ItemSO.txt, SO_QuestSO.txt)", splitByType);
        using (new EditorGUI.DisabledScope(splitByType))
        {
            outputFileName = EditorGUILayout.TextField("Output File (AuditBundles/)", outputFileName);
        }

        EditorGUILayout.Space(4);
        EditorGUILayout.BeginHorizontal();
        using (new EditorGUI.DisabledScope(totalSelected == 0))
        {
            if (GUILayout.Button($"Export Selected ({totalSelected})", GUILayout.Height(30)))
            {
                ExportSelected();
            }
        }
        if (GUILayout.Button("Open AuditBundles", GUILayout.Width(140), GUILayout.Height(30)))
        {
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "AuditBundles");
            Directory.CreateDirectory(dir);
            EditorUtility.RevealInFinder(dir);
        }
        EditorGUILayout.EndHorizontal();
    }

    private bool MatchesSearch(SOEntry entry)
    {
        if (string.IsNullOrWhiteSpace(searchFilter)) return true;
        string term = searchFilter.Trim();
        return entry.typeName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0 ||
               entry.asset.name.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0 ||
               entry.path.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void SetAllSelection(bool state)
    {
        foreach (var kvp in groupedEntries)
        {
            foreach (var entry in kvp.Value)
            {
                if (MatchesSearch(entry))
                    entry.selected = state;
            }
        }
    }

    private void SelectOnlyTypes(params string[] types)
    {
        var set = new HashSet<string>(types, StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in groupedEntries)
        {
            bool match = set.Contains(kvp.Key);
            foreach (var entry in kvp.Value)
                entry.selected = match;
        }
    }

    private void ExportSelected()
    {
        string outputDir = Path.Combine(Directory.GetCurrentDirectory(), "AuditBundles");
        Directory.CreateDirectory(outputDir);

        List<string> written = new List<string>();

        if (splitByType)
        {
            foreach (var kvp in groupedEntries)
            {
                var selectedItems = kvp.Value.Where(e => e.selected && e.asset != null).ToList();
                if (selectedItems.Count == 0) continue;

                string filePath = Path.Combine(outputDir, $"SO_{SanitizeFileName(kvp.Key)}.txt");
                StringBuilder sb = new StringBuilder(65536);
                sb.AppendLine($"===== SCRIPTABLE OBJECT EXPORT: {kvp.Key} ({selectedItems.Count}) =====");
                sb.AppendLine();
                AppendGroup(kvp.Key, selectedItems, sb);
                File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
                written.Add(filePath);
            }
        }
        else
        {
            string safeFile = string.IsNullOrWhiteSpace(outputFileName) ? "SO_Audit_Dump.txt" : outputFileName.Trim();
            if (!safeFile.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)) safeFile += ".txt";

            string filePath = Path.Combine(outputDir, SanitizeFileName(safeFile));
            StringBuilder sb = new StringBuilder(131072);
            sb.AppendLine("===== SCRIPTABLE OBJECT AUDIT DUMP (ORDERED) =====");
            sb.AppendLine();

            foreach (var kvp in groupedEntries)
            {
                var selectedItems = kvp.Value.Where(e => e.selected && e.asset != null).ToList();
                if (selectedItems.Count == 0) continue;
                AppendGroup(kvp.Key, selectedItems, sb);
            }

            File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
            written.Add(filePath);
        }

        Debug.Log($"[SOAuditExporter] Exported {written.Count} file(s):\n" + string.Join("\n", written));
    }

    private static void AppendGroup(string typeName, List<SOEntry> items, StringBuilder sb)
    {
        sb.AppendLine($"================ {typeName} ({items.Count}) ================");
        sb.AppendLine();

        foreach (var item in items)
        {
            sb.AppendLine($"[{typeName}] {item.asset.name} | Path: {item.path}");
            WriteProperties(item.asset, sb);
            sb.AppendLine();
        }
    }

    private static void WriteProperties(UnityEngine.Object target, StringBuilder sb)
    {
        using (SerializedObject so = new SerializedObject(target))
        {
            SerializedProperty prop = so.GetIterator();
            bool enterChildren = true;

            while (prop.NextVisible(enterChildren))
            {
                enterChildren = true;
                if (prop.name == "m_Script") continue;

                string indent = new string(' ', 2 + prop.depth * 2);

                if (prop.isArray && prop.propertyType != SerializedPropertyType.String)
                {
                    sb.AppendLine($"{indent}{prop.name}: [Count={prop.arraySize}]");
                    continue;
                }

                if (prop.propertyType == SerializedPropertyType.Generic)
                {
                    sb.AppendLine($"{indent}{prop.name}:");
                    continue;
                }

                sb.AppendLine($"{indent}{prop.name}: {FormatValue(prop)}");
                enterChildren = false;
            }
        }
    }

    private static string FormatValue(SerializedProperty prop)
    {
        switch (prop.propertyType)
        {
            case SerializedPropertyType.Integer: return prop.intValue.ToString();
            case SerializedPropertyType.Boolean: return prop.boolValue ? "true" : "false";
            case SerializedPropertyType.Float: return prop.floatValue.ToString("0.###");
            case SerializedPropertyType.String:
                string s = (prop.stringValue ?? "").Replace("\r", " ").Replace("\n", "\\n");
                return $"\"{s}\"";
            case SerializedPropertyType.Color:
                Color c = prop.colorValue;
                return $"RGBA({c.r:0.##}, {c.g:0.##}, {c.b:0.##}, {c.a:0.##})";
            case SerializedPropertyType.Vector2:
                return $"({prop.vector2Value.x:0.##}, {prop.vector2Value.y:0.##})";
            case SerializedPropertyType.Vector3:
                return $"({prop.vector3Value.x:0.##}, {prop.vector3Value.y:0.##}, {prop.vector3Value.z:0.##})";
            case SerializedPropertyType.Enum:
                int idx = prop.enumValueIndex;
                return (idx >= 0 && idx < prop.enumDisplayNames.Length)
                    ? prop.enumDisplayNames[idx]
                    : prop.intValue.ToString();
            case SerializedPropertyType.ObjectReference:
                UnityEngine.Object obj = prop.objectReferenceValue;
                if (obj == null) return "None";
                string objPath = AssetDatabase.GetAssetPath(obj);
                return string.IsNullOrEmpty(objPath)
                    ? $"{obj.name} ({obj.GetType().Name})"
                    : $"{obj.name} ({obj.GetType().Name}) [{objPath}]";
            default:
                return $"<{prop.propertyType}>";
        }
    }

    private static string SanitizeFileName(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return name;
    }
}
