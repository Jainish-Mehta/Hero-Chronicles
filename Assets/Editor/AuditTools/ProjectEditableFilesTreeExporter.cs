using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class ProjectEditableFilesTreeExporter
{
    private static readonly HashSet<string> EditableExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".cs", ".unity", ".prefab", ".asset", ".controller", ".anim", ".overrideController",
        ".inputactions", ".json", ".asmdef", ".asmref", ".shader", ".hlsl", ".cginc",
        ".uss", ".uxml", ".mat", ".wav", ".mp3", ".ogg", ".md", ".txt", ".xml"
    };

    private static readonly HashSet<string> IgnoredFolderNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "TextMesh Pro", "StreamingAssets", "Plugins"
    };

    [MenuItem("Hero Chronicles/Audit Tools/Export Editable Files Tree")]
    public static void ExportEditableFilesTree()
    {
        string projectRoot = Directory.GetCurrentDirectory();
        string assetsRoot = Path.Combine(projectRoot, "Assets");
        string outDir = Path.Combine(projectRoot, "AuditBundles", "ProjectTree");
        Directory.CreateDirectory(outDir);
        string outPath = Path.Combine(outDir, "Editable_Files_Tree.txt");

        var extCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        int totalFiles = 0;
        var treeSb = new StringBuilder();

        treeSb.AppendLine("Assets/");
        BuildTree(assetsRoot, "", treeSb, extCounts, ref totalFiles);

        var finalSb = new StringBuilder();
        finalSb.AppendLine("======================================================================");
        finalSb.AppendLine("HERO CHRONICLES - EDITABLE PROJECT FILES TREE");
        finalSb.AppendLine($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        finalSb.AppendLine($"Total Editable Files: {totalFiles}");
        finalSb.AppendLine("======================================================================");
        finalSb.AppendLine();
        finalSb.AppendLine("--- SUMMARY BY EXTENSION ---");
        var sortedExts = new List<KeyValuePair<string, int>>(extCounts);
        sortedExts.Sort((a, b) => b.Value.CompareTo(a.Value));
        foreach (var kv in sortedExts)
            finalSb.AppendLine($"  {kv.Key,-20} : {kv.Value}");

        finalSb.AppendLine();
        finalSb.AppendLine("--- DIRECTORY TREE (Assets/) ---");
        finalSb.Append(treeSb);

        File.WriteAllText(outPath, finalSb.ToString(), new UTF8Encoding(false));
        Debug.Log($"[EditableFilesTree] Exported {totalFiles} editable file(s) -> {outPath}");
        EditorUtility.RevealInFinder(outPath);
    }

    private static bool DirectoryHasEditableFiles(string dirPath)
    {
        string name = Path.GetFileName(dirPath);
        if (IgnoredFolderNames.Contains(name)) return false;

        foreach (string f in Directory.GetFiles(dirPath))
        {
            if (EditableExtensions.Contains(Path.GetExtension(f)))
                return true;
        }
        foreach (string sub in Directory.GetDirectories(dirPath))
        {
            if (DirectoryHasEditableFiles(sub))
                return true;
        }
        return false;
    }

    private static void BuildTree(string dirPath, string indent, StringBuilder sb, Dictionary<string, int> extCounts, ref int totalFiles)
    {
        var dirs = new List<string>();
        foreach (string d in Directory.GetDirectories(dirPath))
        {
            if (DirectoryHasEditableFiles(d))
                dirs.Add(d);
        }
        dirs.Sort(StringComparer.OrdinalIgnoreCase);

        var files = new List<string>();
        foreach (string f in Directory.GetFiles(dirPath))
        {
            if (EditableExtensions.Contains(Path.GetExtension(f)))
                files.Add(f);
        }
        files.Sort(StringComparer.OrdinalIgnoreCase);

        int totalEntries = dirs.Count + files.Count;
        int idx = 0;

        foreach (string d in dirs)
        {
            idx++;
            bool isLast = idx == totalEntries;
            string connector = isLast ? "+-- " : "|-- ";
            sb.AppendLine($"{indent}{connector}{Path.GetFileName(d)}/");
            string childIndent = indent + (isLast ? "    " : "|   ");
            BuildTree(d, childIndent, sb, extCounts, ref totalFiles);
        }

        foreach (string f in files)
        {
            idx++;
            bool isLast = idx == totalEntries;
            string connector = isLast ? "+-- " : "|-- ";
            string ext = Path.GetExtension(f);
            extCounts[ext] = extCounts.TryGetValue(ext, out int c) ? c + 1 : 1;
            totalFiles++;
            sb.AppendLine($"{indent}{connector}{Path.GetFileName(f)}");
        }
    }
}