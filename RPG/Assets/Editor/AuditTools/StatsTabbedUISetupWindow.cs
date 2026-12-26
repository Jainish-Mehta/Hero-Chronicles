using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public class StatsTabbedUISetupWindow : EditorWindow
{
    private int textPanelTopPadding = 120;
    private float tabHeightRatio = 0.78f;
    private float tabYOffsetNudge = 0f;
    private float tabSpacingRatio = 0.025f;
    private bool setInitialStatDefaults = true;
    private string statusMessage = string.Empty;

    [MenuItem("Dungeon/Audit/Iteration E - Build Tabbed StatsPanel (8 Slots)", false, 33)]
    public static void OpenWindow()
    {
        var win = GetWindow<StatsTabbedUISetupWindow>("Tabbed StatsPanel Builder");
        win.minSize = new Vector2(540f, 360f);
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Tabbed StatsPanel Builder (CORE / MAGIC / BUFFS)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Scale-aware builder: aligns CORE / MAGIC / BUFFS flush with the 2 stat columns directly above Row 1 " +
            "(below the STATS ribbon), wires all 8 StatsSlots with Rich Text + AutoSize, and initializes StatsManager defaults. Undo-safe (Ctrl+Z).",
            MessageType.Info);

        if (!string.IsNullOrEmpty(statusMessage))
            EditorGUILayout.HelpBox(statusMessage, MessageType.Info);

        using (new EditorGUILayout.VerticalScope("box"))
        {
            textPanelTopPadding = EditorGUILayout.IntSlider("TextPanel Top Padding", textPanelTopPadding, 40, 220);
            tabHeightRatio = EditorGUILayout.Slider("Tab Height (x Slot Height)", tabHeightRatio, 0.55f, 1.0f);
            tabYOffsetNudge = EditorGUILayout.Slider("Tab Bar Vertical Nudge", tabYOffsetNudge, -150f, 150f);
            tabSpacingRatio = EditorGUILayout.Slider("Tab Spacing Ratio", tabSpacingRatio, 0.01f, 0.06f);
            setInitialStatDefaults = EditorGUILayout.ToggleLeft("Set StatsManager defaults (Def 0, Crit 5%, Crit Dmg 150%, Regen 0.2/s)", setInitialStatDefaults);
        }

        EditorGUILayout.Space(8);

        Color prev = GUI.backgroundColor;
        GUI.backgroundColor = new Color(0.55f, 0.9f, 0.6f);
        if (GUILayout.Button("Build / Update Tabbed StatsPanel (Undo-Safe)", GUILayout.Height(36)))
        {
            BuildTabbedStatsPanel();
        }
        GUI.backgroundColor = prev;
    }

    private void BuildTabbedStatsPanel()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) return;

        StatsUI statsUI = Object.FindAnyObjectByType<StatsUI>(FindObjectsInactive.Include);
        StatsManager statsMgr = Object.FindAnyObjectByType<StatsManager>(FindObjectsInactive.Include);

        Transform statsPanel = FindByName("StatsPanel");
        if (statsPanel == null && statsUI != null)
            statsPanel = statsUI.transform;

        Transform textPanel = null;
        if (statsPanel != null)
            textPanel = FindChildRecursive(statsPanel, "TextPanel");
        if (textPanel == null)
            textPanel = FindByName("TextPanel");
        if (textPanel == null && statsUI != null && statsUI.statsSlots != null)
        {
            foreach (GameObject slot in statsUI.statsSlots)
            {
                if (slot != null && slot.transform.parent != null)
                {
                    textPanel = slot.transform.parent;
                    break;
                }
            }
        }

        if (statsPanel == null || textPanel == null || statsUI == null)
        {
            statusMessage =
                $"Missing object in scene '{scene.name}' -> " +
                $"StatsPanel={(statsPanel != null ? statsPanel.name : "NULL")}, " +
                $"TextPanel={(textPanel != null ? textPanel.name : "NULL")}, " +
                $"StatsUI={(statsUI != null ? statsUI.name : "NULL")}.";
            Debug.LogError("[TabbedStats] " + statusMessage);
            return;
        }

        Undo.SetCurrentGroupName("Build Tabbed StatsPanel");
        int undoGroup = Undo.GetCurrentGroup();

        // 1. Initialize StatsManager starting values first so Edit Mode previews match live values
        if (setInitialStatDefaults && statsMgr != null)
        {
            Undo.RecordObject(statsMgr, "Set Initial StatsManager Values");
            statsMgr.statsUI = statsUI;
            statsMgr.baseDefence = 0;
            statsMgr.defence = 0;
            statsMgr.baseCritChance = 5f;
            statsMgr.critChance = 5f;
            statsMgr.baseCritDamage = 150f;
            statsMgr.critDamage = 150f;
            statsMgr.baseHpRegen = 0.2f;
            statsMgr.hpRegen = 0.2f;
            statsMgr.baseStunTime = statsMgr.stunTime > 0f ? statsMgr.stunTime : 0.25f;
            statsMgr.damageLimit = Mathf.Max(statsMgr.damageLimit, 999);
            EditorUtility.SetDirty(statsMgr);
        }

        // 2. Gather or create all 8 StatsSlots inside TextPanel
        List<GameObject> slots = new List<GameObject>();
        for (int i = 0; i < textPanel.childCount; i++)
        {
            Transform child = textPanel.GetChild(i);
            if (child != null && child.name.IndexOf("Slot", System.StringComparison.OrdinalIgnoreCase) >= 0)
                slots.Add(child.gameObject);
        }

        if (slots.Count == 0 && statsUI.statsSlots != null)
        {
            foreach (GameObject s in statsUI.statsSlots)
            {
                if (s != null && !slots.Contains(s)) slots.Add(s);
            }
        }

        if (slots.Count == 0)
        {
            statusMessage = $"No StatsSlot objects found inside '{textPanel.name}'.";
            Debug.LogError("[TabbedStats] " + statusMessage);
            return;
        }

        GameObject templateSlot = slots[0];
        while (slots.Count < 8)
        {
            GameObject clone = Object.Instantiate(templateSlot, textPanel);
            clone.name = $"StatsSlot ({slots.Count + 1})";
            Undo.RegisterCreatedObjectUndo(clone, "Create StatsSlot");
            slots.Add(clone);
        }

        string[] previewLabels = statsMgr != null
            ? new[]
            {
                $"Damage: {statsMgr.baseDamage:0}",
                $"Speed: {statsMgr.baseSpeed:0.##}",
                $"Max HP: {statsMgr.baseMaxHealth:0}",
                $"Stun: {statsMgr.baseStunTime:0.##}s",
                $"Defence: {statsMgr.baseDefence:0}",
                $"Crit: {statsMgr.baseCritChance:0.#}%",
                $"Crit Dmg: {statsMgr.baseCritDamage:0.#}%",
                $"Regen: {statsMgr.baseHpRegen:0.##}/s"
            }
            : new[]
            {
                "Damage: 4", "Speed: 5", "Max HP: 20", "Stun: 0.25s",
                "Defence: 0", "Crit: 5%", "Crit Dmg: 150%", "Regen: 0.2/s"
            };

        for (int i = 0; i < 8; i++)
        {
            GameObject slotObj = slots[i];
            Undo.RecordObject(slotObj, $"Enable {slotObj.name}");
            slotObj.SetActive(true);
            EditorUtility.SetDirty(slotObj);

            TMP_Text tmp = slotObj.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null)
            {
                Undo.RecordObject(tmp, $"Format {slotObj.name} TMP");
                tmp.richText = true;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.overflowMode = TextOverflowModes.Ellipsis;
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 18f;
                tmp.fontSizeMax = 38f;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.text = previewLabels[i];
                EditorUtility.SetDirty(tmp);
            }
        }

        // 3. Apply top padding to TextPanel GridLayoutGroup & rebuild so slot bounds are exact
        GridLayoutGroup grid = textPanel.GetComponent<GridLayoutGroup>();
        if (grid != null)
        {
            Undo.RecordObject(grid, "Pad TextPanel Below Tabs");
            grid.padding = new RectOffset(grid.padding.left, grid.padding.right, textPanelTopPadding, grid.padding.bottom);
            EditorUtility.SetDirty(grid);
        }

        Canvas.ForceUpdateCanvases();
        if (textPanel is RectTransform tpRect)
            LayoutRebuilder.ForceRebuildLayoutImmediate(tpRect);

        // 4. Measure Row 1 slots in StatsPanel local space (automatically handles any localScale)
        RectTransform s0Rect = slots[0].GetComponent<RectTransform>();
        RectTransform s1Rect = slots.Count > 1 ? slots[1].GetComponent<RectTransform>() : s0Rect;

        Bounds b0 = GetLocalBounds(s0Rect, statsPanel);
        Bounds b1 = GetLocalBounds(s1Rect, statsPanel);

        float leftX = Mathf.Min(b0.min.x, b1.min.x);
        float rightX = Mathf.Max(b0.max.x, b1.max.x);
        float barWidth = Mathf.Max(200f, rightX - leftX);
        float centerX = (leftX + rightX) * 0.5f;

        float slotHeight = Mathf.Max(40f, b0.size.y);
        float barHeight = slotHeight * tabHeightRatio;
        float row1TopY = Mathf.Max(b0.max.y, b1.max.y);
        float gapAboveRow1 = slotHeight * 0.22f;
        float barCenterY = row1TopY + gapAboveRow1 + (barHeight * 0.5f) + tabYOffsetNudge;
        float spacing = barWidth * tabSpacingRatio;

        // Pull visual template (sprite & TMP font/material) from first StatsSlot
        Image templateImg = templateSlot.GetComponent<Image>();
        TMP_Text templateTmp = templateSlot.GetComponentInChildren<TMP_Text>(true);

        // 5. Create or update StatsTabBar inside StatsPanel
        Transform existingBar = FindChildRecursive(statsPanel, "StatsTabBar");
        GameObject tabBarObj;
        if (existingBar != null)
        {
            tabBarObj = existingBar.gameObject;
        }
        else
        {
            tabBarObj = new GameObject("StatsTabBar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            Undo.RegisterCreatedObjectUndo(tabBarObj, "Create StatsTabBar");
            tabBarObj.transform.SetParent(statsPanel, false);
        }
        tabBarObj.transform.SetAsLastSibling();

        RectTransform barRect = tabBarObj.GetComponent<RectTransform>();
        Undo.RecordObject(barRect, "Position StatsTabBar");
        barRect.localScale = Vector3.one;
        barRect.anchorMin = new Vector2(0.5f, 0.5f);
        barRect.anchorMax = new Vector2(0.5f, 0.5f);
        barRect.pivot = new Vector2(0.5f, 0.5f);
        barRect.localPosition = new Vector3(centerX, barCenterY, 0f);
        barRect.sizeDelta = new Vector2(barWidth, barHeight);
        EditorUtility.SetDirty(barRect);

        HorizontalLayoutGroup hlg = tabBarObj.GetComponent<HorizontalLayoutGroup>();
        if (hlg == null) hlg = Undo.AddComponent<HorizontalLayoutGroup>(tabBarObj);
        Undo.RecordObject(hlg, "Configure StatsTabBar HLG");
        hlg.spacing = spacing;
        hlg.padding = new RectOffset(0, 0, 0, 0);
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;
        EditorUtility.SetDirty(hlg);

        float maxFontSize = Mathf.Clamp(barHeight * 0.52f, 24f, 120f);
        float minFontSize = Mathf.Clamp(barHeight * 0.24f, 14f, 60f);

        Button coreBtn = CreateOrUpdateTabButton(tabBarObj.transform, "Tab_Core", "CORE", templateImg, templateTmp, new Color(0.75f, 0.92f, 1f, 1f), minFontSize, maxFontSize);
        Button magicBtn = CreateOrUpdateTabButton(tabBarObj.transform, "Tab_Magic", "MAGIC", templateImg, templateTmp, new Color(1f, 0.78f, 0.78f, 1f), minFontSize, maxFontSize);
        Button buffsBtn = CreateOrUpdateTabButton(tabBarObj.transform, "Tab_Buffs", "BUFFS", templateImg, templateTmp, new Color(0.84f, 0.9f, 0.96f, 1f), minFontSize, maxFontSize);

        // 6. Wire StatsUI
        Undo.RecordObject(statsUI, "Wire Tabbed StatsUI");
        statsUI.statsSlots = slots.GetRange(0, 8).ToArray();
        statsUI.coreTabButton = coreBtn;
        statsUI.magicTabButton = magicBtn;
        statsUI.buffsTabButton = buffsBtn;
        if (statsUI.statsCanvas == null)
            statsUI.statsCanvas = statsPanel.GetComponentInParent<CanvasGroup>();
        EditorUtility.SetDirty(statsUI);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);

        statusMessage = $"Tabbed StatsPanel updated! (Bar: {barWidth:0}x{barHeight:0} at Y={barCenterY:0}). Press Ctrl+S.";
        Debug.Log("[TabbedStats] " + statusMessage);
    }

    private static Bounds GetLocalBounds(RectTransform target, Transform relativeTo)
    {
        Vector3[] worldCorners = new Vector3[4];
        target.GetWorldCorners(worldCorners);

        Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);

        for (int i = 0; i < 4; i++)
        {
            Vector3 local = relativeTo.InverseTransformPoint(worldCorners[i]);
            min = Vector3.Min(min, local);
            max = Vector3.Max(max, local);
        }

        Bounds b = new Bounds();
        b.SetMinMax(min, max);
        return b;
    }

    private static Button CreateOrUpdateTabButton(
        Transform parent,
        string objName,
        string label,
        Image templateImg,
        TMP_Text templateTmp,
        Color tint,
        float minFont,
        float maxFont)
    {
        Transform existing = parent.Find(objName);
        GameObject btnObj;
        if (existing != null)
        {
            btnObj = existing.gameObject;
        }
        else
        {
            btnObj = new GameObject(objName, typeof(RectTransform), typeof(Image), typeof(Button));
            Undo.RegisterCreatedObjectUndo(btnObj, $"Create {objName}");
            btnObj.transform.SetParent(parent, false);
        }

        Image img = btnObj.GetComponent<Image>();
        Undo.RecordObject(img, $"Style {objName} Image");
        if (templateImg != null)
        {
            img.sprite = templateImg.sprite;
            img.type = templateImg.type;
            img.pixelsPerUnitMultiplier = templateImg.pixelsPerUnitMultiplier;
        }
        img.color = tint;
        EditorUtility.SetDirty(img);

        Button btn = btnObj.GetComponent<Button>();
        Undo.RecordObject(btn, $"Configure {objName} Button");
        btn.targetGraphic = img;
        EditorUtility.SetDirty(btn);

        Transform textTr = btnObj.transform.Find("Label");
        GameObject textObj;
        if (textTr != null)
        {
            textObj = textTr.gameObject;
        }
        else
        {
            textObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            Undo.RegisterCreatedObjectUndo(textObj, $"Create {objName} Label");
            textObj.transform.SetParent(btnObj.transform, false);
        }

        RectTransform textRect = textObj.GetComponent<RectTransform>();
        Undo.RecordObject(textRect, $"Stretch {objName} Label");
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(10f, 6f);
        textRect.offsetMax = new Vector2(-10f, -10f);
        EditorUtility.SetDirty(textRect);

        TMP_Text tmp = textObj.GetComponent<TMP_Text>();
        Undo.RecordObject(tmp, $"Style {objName} Label TMP");
        if (templateTmp != null)
        {
            tmp.font = templateTmp.font;
            tmp.fontSharedMaterial = templateTmp.fontSharedMaterial;
            tmp.color = templateTmp.color;
        }
        tmp.text = label;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = minFont;
        tmp.fontSizeMax = maxFont;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        EditorUtility.SetDirty(tmp);

        return btn;
    }

    private static Transform FindChildRecursive(Transform root, string targetName)
    {
        if (root == null) return null;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == targetName) return child;
            Transform found = FindChildRecursive(child, targetName);
            if (found != null) return found;
        }
        return null;
    }

    private static Transform FindByName(string objectName)
    {
        foreach (Transform tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (tr != null && tr.name == objectName) return tr;
        }
        return null;
    }
}