using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class EmptyFieldScanner
{
    [MenuItem("Dungeon/Audit/Find All Empty Fields In Open Scene")]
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
            {
                ScanTransform(root.transform, sb, ref totalMissing);
            }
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
            if (c == null)
            {
                sb.AppendLine($"[MISSING SCRIPT] {GetPath(t)}");
                totalMissing++;
                continue;
            }

            // Scan only authored project scripts (global namespace)
            if (c is not MonoBehaviour || c.GetType().Namespace != null) continue;

            var issues = new List<string>();
            var so = new SerializedObject(c);
            var prop = so.GetIterator();
            bool enterChildren = true;

            while (prop.NextVisible(enterChildren))
            {
                enterChildren = false;
                if (prop.name == "m_Script") continue;

                if (prop.isArray && prop.propertyType != SerializedPropertyType.String)
                {
                    if (prop.arraySize == 0)
                    {
                        issues.Add($"{prop.name}: EMPTY_ARRAY [0]");
                        totalMissing++;
                    }
                    else
                    {
                        for (int idx = 0; idx < prop.arraySize; idx++)
                        {
                            var elem = prop.GetArrayElementAtIndex(idx);
                            if (elem.propertyType == SerializedPropertyType.ObjectReference &&
                                elem.objectReferenceValue == null)
                            {
                                issues.Add($"{prop.name}[{idx}]: NULL");
                                totalMissing++;
                            }
                        }
                    }
                }
                else if (prop.propertyType == SerializedPropertyType.ObjectReference &&
                         prop.objectReferenceValue == null)
                {
                    issues.Add($"{prop.name}: NULL");
                    totalMissing++;
                }
            }

            if (issues.Count > 0)
            {
                string state = go.activeInHierarchy ? "ON" : "OFF";
                sb.AppendLine($"{GetPath(t)} [{state}] -> {c.GetType().Name}");
                foreach (string issue in issues)
                {
                    sb.AppendLine($"    - {issue}");
                }
            }
        }

        for (int i = 0; i < t.childCount; i++)
        {
            ScanTransform(t.GetChild(i), sb, ref totalMissing);
        }
    }

    private static string GetPath(Transform t)
    {
        var stack = new Stack<string>();
        while (t != null)
        {
            stack.Push(t.name);
            t = t.parent;
        }
        return string.Join("/", stack);
    }
}