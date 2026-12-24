using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class HierarchyExporter
{
    [MenuItem("Dungeon/Audit/Export Hierarchy (Scene-Wise)")]
    public static void ExportSceneWiseHierarchy()
    {
        string dir = Path.Combine(Directory.GetCurrentDirectory(), "AuditBundles");
        Directory.CreateDirectory(dir);

        bool isPlaying = Application.isPlaying;
        string modeSuffix = isPlaying ? "_Play" : "_Edit";

        var scenes = new List<Scene>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (s.IsValid() && s.isLoaded)
                scenes.Add(s);
        }

        GameObject ddolProbe = null;
        if (isPlaying)
        {
            ddolProbe = new GameObject("__HierarchyExportProbe");
            Object.DontDestroyOnLoad(ddolProbe);
            if (ddolProbe.scene.IsValid())
                scenes.Add(ddolProbe.scene);
        }

        string lastSavedPath = null;
        int fileCount = 0;

        foreach (Scene scene in scenes)
        {
            var sb = new StringBuilder(16384);
            sb.AppendLine($"===== HIERARCHY: {scene.name} ({(isPlaying ? "PLAY MODE" : "EDIT MODE")}) =====");
            sb.AppendLine();

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == ddolProbe) continue;
                DumpNode(root.transform, 0, sb);
            }

            string safeName = SanitizeFileName(string.IsNullOrEmpty(scene.name) ? "Untitled" : scene.name);
            string outPath = Path.Combine(dir, $"Hierarchy_{safeName}{modeSuffix}.txt");
            File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);

            Debug.Log($"[HierarchyExporter] Saved: {outPath}");
            lastSavedPath = outPath;
            fileCount++;
        }

        if (ddolProbe != null)
            Object.DestroyImmediate(ddolProbe);

        Debug.Log($"[HierarchyExporter] Exported {fileCount} scene file(s) to: {dir}");

        if (!string.IsNullOrEmpty(lastSavedPath))
            EditorUtility.RevealInFinder(lastSavedPath);
    }

    private static void DumpNode(Transform t, int depth, StringBuilder sb)
    {
        GameObject go = t.gameObject;
        var compNames = new List<string>();

        foreach (Component c in go.GetComponents<Component>())
        {
            if (c == null)
            {
                compNames.Add("MISSING_SCRIPT");
                continue;
            }

            string typeName = c.GetType().Name;
            if (typeName == "Transform") continue;

            string state = "";
            if (c is Behaviour b && !b.enabled) state = "[OFF]";
            else if (c is Collider2D col && !col.enabled) state = "[OFF]";

            compNames.Add(typeName + state);
        }

        string indent = new string(' ', depth * 2);
        string activeStr = go.activeInHierarchy ? "ON" : (go.activeSelf ? "PARENT_OFF" : "OFF");
        string layerName = LayerMask.LayerToName(go.layer);

        sb.AppendLine($"{indent}- {go.name} [{activeStr}] (Tag:{go.tag}, Layer:{layerName}) | {string.Join(", ", compNames)}");

        for (int i = 0; i < t.childCount; i++)
            DumpNode(t.GetChild(i), depth + 1, sb);
    }

    private static string SanitizeFileName(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return name.Replace(' ', '_');
    }
}