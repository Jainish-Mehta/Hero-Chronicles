using System.IO;
using UnityEditor;
using UnityEngine;

public class AuditToolboxWindow : EditorWindow
{
    [MenuItem("Dungeon/Audit/Open Export Hub")]
    public static void OpenHub()
    {
        var window = GetWindow<AuditToolboxWindow>("Dungeon Audit Hub");
        window.minSize = new Vector2(360, 260);
        window.Show();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Dungeon — Audit & Export Group", EditorStyles.boldLabel);
        EditorGUILayout.Space(6);

        EditorGUILayout.LabelField("Exporters", EditorStyles.miniBoldLabel);
        if (GUILayout.Button("1. ScriptableObject Exporter (Items, Quests, Dialogues...)", GUILayout.Height(28)))
        {
            SOAuditExporterWindow.ShowWindow();
        }

        if (GUILayout.Button("2. Export Full Scene (Ordered Hierarchy + Inspector)", GUILayout.Height(28)))
        {
            RunMenu("Dungeon/Audit/Export Full Scene (Hierarchy + Inspector)");
        }

        if (GUILayout.Button("3. Scan Empty Fields In Open Scene", GUILayout.Height(28)))
        {
            RunMenu("Dungeon/Audit/Find All Empty Fields In Open Scene");
        }

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Scene Utilities", EditorStyles.miniBoldLabel);
        if (GUILayout.Button("Fix Screen-Space Canvases (16:9 Landscape)", GUILayout.Height(26)))
        {
            RunMenu("Dungeon/Audit/Fix Screen-Space Canvases (16:9 Landscape)");
        }

        EditorGUILayout.Space(8);
        if (GUILayout.Button("Open AuditBundles Folder", GUILayout.Height(26)))
        {
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "AuditBundles");
            Directory.CreateDirectory(dir);
            EditorUtility.RevealInFinder(dir);
        }
    }

    private static void RunMenu(string menuPath)
    {
        if (!EditorApplication.ExecuteMenuItem(menuPath))
        {
            Debug.LogWarning($"[AuditToolboxWindow] Menu item not found: '{menuPath}'. Make sure the corresponding script is in Assets/Editor/AuditTools/.");
        }
    }
}
