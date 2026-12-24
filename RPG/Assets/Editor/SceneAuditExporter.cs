using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Unity.Netcode;

public static class SceneAuditExporter
{
    private static readonly HashSet<string> DetailedComponentNames = new HashSet<string>
    {
        "Player_Movement", "Player_Combat", "PlayerHealth", "Player_ChangeEquipment",
        "Player_Bow", "Player_Spear", "ClientNetworkTransform", "NetworkObject",
        "NetworkManager", "StatsManager", "StatsUI", "GameManager", "UIManager",
        "SimpleJoystick", "ToggleSkillStats", "DialogueManager", "QuestLogUI",
        "ShopManager", "SceneChanger", "ElevationController", "NewElevationEntry",
        "NewElevationExit", "EventSystem", "InputSystemUIInputModule", "StandaloneInputModule"
    };

    [MenuItem("Dungeon/Audit/Export Scene & Inspector Dump")]
    public static void ExportDump()
    {
        var sb = new StringBuilder(32768);
        bool isPlaying = Application.isPlaying;

        sb.AppendLine("========================================");
        sb.AppendLine($"MODE: {(isPlaying ? "PLAY MODE (LIVE)" : "EDIT MODE")}");
        sb.AppendLine($"ACTIVE SCENE: {SceneManager.GetActiveScene().name}");
        sb.AppendLine($"Time.timeScale: {Time.timeScale} | PauseManager.IsPaused: {PauseManager.IsPaused}");
        sb.AppendLine($"Input Devices -> Keyboard: {Keyboard.current != null} | Mouse: {Mouse.current != null} | Touch: {Touchscreen.current != null}");

        var nm = NetworkManager.Singleton;
        sb.AppendLine(nm == null
            ? "NetworkManager.Singleton: NULL"
            : $"NetworkManager.Singleton: {nm.name} | IsListening={nm.IsListening} | IsServer={nm.IsServer} | IsClient={nm.IsClient} | IsHost={nm.IsHost}");

        var sm = StatsManager.instance;
        sb.AppendLine(sm == null
            ? "StatsManager.instance: NULL"
            : $"StatsManager.instance: {GetPath(sm.transform)} | active={sm.gameObject.activeInHierarchy} | speed={sm.speed} (base={sm.baseSpeed}) | dmg={sm.damage} | hp={sm.currentHealth}/{sm.maxHealth}");

        var gm = GameManager.Instance;
        sb.AppendLine(gm == null
            ? "GameManager.Instance: NULL"
            : $"GameManager.Instance: {GetPath(gm.transform)} | active={gm.gameObject.activeInHierarchy}");

        var esList = UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include);
        sb.AppendLine($"EventSystems Found: {esList.Length}");
        foreach (var es in esList)
        {
            var mods = new List<string>();
            foreach (var c in es.GetComponents<Component>())
                if (c != null) mods.Add(c.GetType().Name);
            sb.AppendLine($"  - {GetPath(es.transform)} [active={es.gameObject.activeInHierarchy}] ({string.Join(", ", mods)})");
        }

        sb.AppendLine("========================================\n");

        var scenes = new List<Scene>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
            scenes.Add(SceneManager.GetSceneAt(i));

        GameObject ddolProbe = null;
        if (isPlaying)
        {
            ddolProbe = new GameObject("__AuditDDOLProbe");
            UnityEngine.Object.DontDestroyOnLoad(ddolProbe);
            scenes.Add(ddolProbe.scene);
        }

        sb.AppendLine("===== EXPANDED HIERARCHY =====");
        var detailedTargets = new List<GameObject>();

        foreach (var scene in scenes)
        {
            if (!scene.IsValid()) continue;
            sb.AppendLine($"\n--- SCENE: {scene.name} ---");
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root == ddolProbe) continue;
                DumpHierarchy(root.transform, 0, sb, detailedTargets);
            }
        }

        sb.AppendLine("\n===== DETAILED INSPECTOR DUMP =====");
        foreach (var go in detailedTargets)
        {
            DumpInspector(go, sb);
        }

        if (ddolProbe != null)
            UnityEngine.Object.DestroyImmediate(ddolProbe);

        string dir = Path.Combine(Directory.GetCurrentDirectory(), "AuditBundles");
        Directory.CreateDirectory(dir);
        string fileName = isPlaying ? "SceneDump_Play.txt" : "SceneDump_Edit.txt";
        string outPath = Path.Combine(dir, fileName);

        File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
        Debug.Log($"[AuditExporter] Saved dump to: {outPath}");
        EditorUtility.RevealInFinder(outPath);
    }

    private static void DumpHierarchy(Transform t, int depth, StringBuilder sb, List<GameObject> detailedTargets)
    {
        var go = t.gameObject;
        var comps = go.GetComponents<Component>();
        var compNames = new List<string>();
        bool needsDetail = false;

        foreach (var c in comps)
        {
            if (c == null)
            {
                compNames.Add("MISSING_SCRIPT");
                needsDetail = true;
                continue;
            }

            string typeName = c.GetType().Name;
            if (typeName == "Transform") continue;

            string enabledTag = "";
            if (c is Behaviour b && !b.enabled) enabledTag = "[OFF]";
            else if (c is Collider2D col && !col.enabled) enabledTag = "[OFF]";

            compNames.Add(typeName + enabledTag);

            if (DetailedComponentNames.Contains(typeName) || c is Canvas || c is CanvasGroup)
                needsDetail = true;
        }

        string nameLower = go.name.ToLowerInvariant();
        if (nameLower.Contains("player") || nameLower.Contains("bluewarrior") ||
            nameLower.Contains("mobile") || nameLower.Contains("joystick") ||
            nameLower.Contains("attack") || nameLower.Contains("panel") || nameLower.Contains("hud"))
        {
            needsDetail = true;
        }

        if (needsDetail)
            detailedTargets.Add(go);

        string indent = new string(' ', depth * 2);
        string activeStr = go.activeInHierarchy ? "ON" : (go.activeSelf ? "PARENT_OFF" : "OFF");
        string layerName = LayerMask.LayerToName(go.layer);
        sb.AppendLine($"{indent}- {go.name} [{activeStr}] (Tag:{go.tag}, Layer:{layerName}) | {string.Join(", ", compNames)}");

        for (int i = 0; i < t.childCount; i++)
            DumpHierarchy(t.GetChild(i), depth + 1, sb, detailedTargets);
    }

    private static void DumpInspector(GameObject go, StringBuilder sb)
    {
        sb.AppendLine($"\n>>> {GetPath(go.transform)} [activeSelf={go.activeSelf}, activeInHierarchy={go.activeInHierarchy}, pos={go.transform.position}, scale={go.transform.localScale}]");

        foreach (var c in go.GetComponents<Component>())
        {
            if (c == null)
            {
                sb.AppendLine("  * MISSING SCRIPT");
                continue;
            }

            string typeName = c.GetType().Name;
            if (typeName == "Transform" || typeName == "CanvasRenderer") continue;

            if (c is RectTransform rt)
            {
                sb.AppendLine($"  * RectTransform: anchors=({rt.anchorMin}..{rt.anchorMax}), anchoredPos={rt.anchoredPosition}, sizeDelta={rt.sizeDelta}, rectSize={rt.rect.size}");
                continue;
            }
            if (c is Rigidbody2D rb)
            {
                sb.AppendLine($"  * Rigidbody2D: bodyType={rb.bodyType}, simulated={rb.simulated}, constraints={rb.constraints}, gravity={rb.gravityScale}, vel={rb.linearVelocity}");
                continue;
            }
            if (c is Canvas cv)
            {
                sb.AppendLine($"  * Canvas: renderMode={cv.renderMode}, sortingOrder={cv.sortingOrder}, overrideSorting={cv.overrideSorting}, enabled={cv.enabled}");
                continue;
            }
            if (c is CanvasScaler cs)
            {
                sb.AppendLine($"  * CanvasScaler: mode={cs.uiScaleMode}, refRes={cs.referenceResolution}, match={cs.matchWidthOrHeight}");
                continue;
            }
            if (c is CanvasGroup cg)
            {
                sb.AppendLine($"  * CanvasGroup: alpha={cg.alpha}, interactable={cg.interactable}, blocksRaycasts={cg.blocksRaycasts}");
                continue;
            }
            if (c is Collider2D col)
            {
                sb.AppendLine($"  * {typeName}: enabled={col.enabled}, isTrigger={col.isTrigger}");
                continue;
            }
            if (c is SpriteRenderer sr)
            {
                sb.AppendLine($"  * SpriteRenderer: enabled={sr.enabled}, sortingLayer={sr.sortingLayerName}, order={sr.sortingOrder}");
                continue;
            }

            bool isCustom = c.GetType().Namespace == null || DetailedComponentNames.Contains(typeName);
            if (!isCustom) continue;

            string stateStr = c is Behaviour b ? $" (enabled={b.enabled})" : "";
            sb.AppendLine($"  * {typeName}{stateStr}");

            try
            {
                var so = new SerializedObject(c);
                var prop = so.GetIterator();
                bool enterChildren = true;
                while (prop.NextVisible(enterChildren))
                {
                    enterChildren = false;
                    if (prop.name == "m_Script") continue;
                    sb.AppendLine($"      {prop.name}: {FormatProperty(prop)}");
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine($"      [Could not serialize: {ex.Message}]");
            }
        }
    }

    private static string FormatProperty(SerializedProperty prop)
    {
        if (prop.isArray && prop.propertyType != SerializedPropertyType.String)
        {
            int count = prop.arraySize;
            int maxShow = Math.Min(count, 10);
            var items = new List<string>();
            for (int i = 0; i < maxShow; i++)
                items.Add(FormatProperty(prop.GetArrayElementAtIndex(i)));
            if (count > maxShow) items.Add($"...(+{count - maxShow} more)");
            return $"[{count}] {{ {string.Join(", ", items)} }}";
        }

        switch (prop.propertyType)
        {
            case SerializedPropertyType.Integer: return prop.intValue.ToString();
            case SerializedPropertyType.Boolean: return prop.boolValue.ToString();
            case SerializedPropertyType.Float: return prop.floatValue.ToString("0.###");
            case SerializedPropertyType.String: return $"\"{prop.stringValue}\"";
            case SerializedPropertyType.Enum:
                int idx = prop.enumValueIndex;
                return (idx >= 0 && idx < prop.enumDisplayNames.Length)
                    ? prop.enumDisplayNames[idx]
                    : prop.intValue.ToString();
            case SerializedPropertyType.Vector2: return prop.vector2Value.ToString();
            case SerializedPropertyType.Vector3: return prop.vector3Value.ToString();
            case SerializedPropertyType.LayerMask: return $"Mask({prop.intValue})";
            case SerializedPropertyType.ObjectReference:
                return prop.objectReferenceValue == null
                    ? "NULL"
                    : $"{prop.objectReferenceValue.name} ({prop.objectReferenceValue.GetType().Name})";
            default: return $"({prop.propertyType})";
        }
    }

    private static string GetPath(Transform t)
    {
        var names = new Stack<string>();
        while (t != null)
        {
            names.Push(t.name);
            t = t.parent;
        }
        return string.Join("/", names);
    }
}