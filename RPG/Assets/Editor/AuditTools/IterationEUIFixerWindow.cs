using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public class IterationEUIFixerWindow : EditorWindow
{
    private bool fixAndroidCanvasScalers = true;
    private bool fixQuestCanvasFraming = true;
    private bool fixQuestDetailHeaderAndObjectives = true;
    private bool fixQuestSlotEllipsis = true;
    private bool fixDialogueAndroidAnchors = true;
    private bool fixCanvasSortingAndMenuBar = true;
    private bool fixSkillAndStatsPanels = true;
    private bool enableMaxHpAndRangeStatSlots = true;
    private bool wireUiManagerHudRefs = true;
    private bool resetDebugSkillPoints = true;
    private int startingSkillPoints = 1;

    private string previewReport = string.Empty;
    private string statusMessage = string.Empty;
    private Vector2 scrollPos;

    [MenuItem("Dungeon/Audit/Iteration E - 16:9 UI & Panel Fixer", false, 32)]
    public static void OpenWindow()
    {
        var win = GetWindow<IterationEUIFixerWindow>("Iteration E UI Fixer");
        win.minSize = new Vector2(650f, 700f);
        win.BuildDryRunPreview();
    }

    private void OnGUI()
    {
        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

        EditorGUILayout.LabelField("Iteration E: Android-Safe 16:9 UI Framing & Polish", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Aligns Dialogue Choices flush with the Portrait left edge (-925) and DialogueBox right edge (+875), " +
            "leaves manual QuestRibbon & QuestDetailRibbon untouched, keeps Objectives contained, and preserves Android Simulator parity. Undo-safe (Ctrl+Z).",
            MessageType.Info);

        if (!string.IsNullOrEmpty(statusMessage))
            EditorGUILayout.HelpBox(statusMessage, MessageType.Info);

        using (new EditorGUILayout.VerticalScope("box"))
        {
            EditorGUILayout.LabelField("1. Layout & Android Parity Fixes", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            fixAndroidCanvasScalers = EditorGUILayout.ToggleLeft("Set all Screen-Space CanvasScalers to Match Height (1.0) at 1920x1080", fixAndroidCanvasScalers);
            fixQuestCanvasFraming = EditorGUILayout.ToggleLeft("Join QuestLog (-450) + QuestDetails (360) flush at 0.90 scale & fix Accept/Decline/Complete margins", fixQuestCanvasFraming);
            fixQuestDetailHeaderAndObjectives = EditorGUILayout.ToggleLeft("Contain QuestObjectives ('Complete' text) inside Backing [Leaves Ribbons Untouched]", fixQuestDetailHeaderAndObjectives);
            fixQuestSlotEllipsis = EditorGUILayout.ToggleLeft("Contain QuestLogSlot names with '...' Ellipsis & reserve Lv. width", fixQuestSlotEllipsis);
            fixDialogueAndroidAnchors = EditorGUILayout.ToggleLeft("Align Dialogue Choices flush with Portrait (-925) & Box (+875), 0 gaps, Bottom-Center", fixDialogueAndroidAnchors);
            fixCanvasSortingAndMenuBar = EditorGUILayout.ToggleLeft("Enforce Canvas.sortingOrder (MenuToggle above MenuBar) & lift MenuBar/Bar", fixCanvasSortingAndMenuBar);
            fixSkillAndStatsPanels = EditorGUILayout.ToggleLeft("Center SkillPanel/StatsPanel & Preserve Aspect on Sword SkillIcon", fixSkillAndStatsPanels);
            enableMaxHpAndRangeStatSlots = EditorGUILayout.ToggleLeft("Enable StatsSlot (3) [Max HP] & StatsSlot (4) [Range] in StatsUI", enableMaxHpAndRangeStatSlots);
            wireUiManagerHudRefs = EditorGUILayout.ToggleLeft("Wire Game UI & ExpCanvas into UIManager HUD Auto-Hide", wireUiManagerHudRefs);
            resetDebugSkillPoints = EditorGUILayout.ToggleLeft("Set SkillTreeManager.availablePoints", resetDebugSkillPoints);
            if (resetDebugSkillPoints)
            {
                EditorGUI.indentLevel++;
                startingSkillPoints = EditorGUILayout.IntSlider("Starting Skill Points", startingSkillPoints, 0, 5);
                EditorGUI.indentLevel--;
            }
            if (EditorGUI.EndChangeCheck()) BuildDryRunPreview();

            EditorGUILayout.Space(4);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Refresh Dry-Run Preview", GUILayout.Height(26)))
                    BuildDryRunPreview();

                if (GUILayout.Button("Copy Preview (Clipboard)", GUILayout.Width(190), GUILayout.Height(26)))
                {
                    EditorGUIUtility.systemCopyBuffer = previewReport;
                    Debug.Log("[IterationE] Copied UI dry-run preview to clipboard.");
                }
            }
        }

        EditorGUILayout.Space(6);

        using (new EditorGUILayout.VerticalScope("box"))
        {
            EditorGUILayout.LabelField("2. Dry-Run Inspection", EditorStyles.boldLabel);
            EditorGUILayout.TextArea(previewReport, GUILayout.MinHeight(190));
        }

        EditorGUILayout.Space(6);

        Color prev = GUI.backgroundColor;
        GUI.backgroundColor = new Color(0.55f, 0.9f, 0.6f);
        if (GUILayout.Button("Apply Selected Iteration E UI Fixes (Undo-Safe)", GUILayout.Height(34)))
        {
            ApplyFixes();
        }
        GUI.backgroundColor = prev;

        EditorGUILayout.EndScrollView();
    }

    private void BuildDryRunPreview()
    {
        Scene scene = SceneManager.GetActiveScene();
        var sb = new StringBuilder();
        sb.AppendLine("=== ITERATION E: UI POLISH DRY-RUN PREVIEW ===");
        sb.AppendLine($"Scene: {(scene.IsValid() ? scene.path : "None")}");
        sb.AppendLine();
        sb.AppendLine("[DialogueCanvas/Choices] Center X=-25, Width=1800, Y=76, Height=132 -> flush with Portrait left (-925) & DialogueBox right (+875)");
        sb.AppendLine("[Quest Ribbons] Skipped (preserving manual QuestRibbon & QuestDetailRibbon layout)");
        sb.AppendLine("[Quest Objectives] Grid cell 650x58 + LayoutElements so 'Complete' stays strictly inside Backing");
        sb.AppendLine("[Quest Action Buttons] Accept / Decline / Complete -> NoWrap AutoSize (20..56) w/ right margin 64px");

        previewReport = sb.ToString();
    }

    private void ApplyFixes()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) return;

        Undo.SetCurrentGroupName("Iteration E UI Polish");
        int undoGroup = Undo.GetCurrentGroup();
        int changes = 0;

        // 1. Lock all Screen-Space CanvasScalers to Match Height (1.0)
        if (fixAndroidCanvasScalers)
        {
            foreach (CanvasScaler scaler in Object.FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include))
            {
                if (scaler == null) continue;
                Canvas c = scaler.GetComponent<Canvas>();
                if (c == null || c.renderMode == RenderMode.WorldSpace) continue;

                Undo.RecordObject(scaler, "Set CanvasScaler Match Height");
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 1f;
                EditorUtility.SetDirty(scaler);
                changes++;
            }
        }

        // 2. Flush join for QuestLog + QuestDetails & crisp Accept/Decline/Complete ribbon buttons
        if (fixQuestCanvasFraming)
        {
            Transform questCanvas = FindByName("QuestCanvas");
            if (questCanvas != null)
            {
                if (questCanvas.Find("QuestLog") is RectTransform ql)
                {
                    Undo.RecordObject(ql, "Fix QuestLog Framing");
                    ql.localScale = new Vector3(0.90f, 0.90f, 1f);
                    ql.anchoredPosition = new Vector2(-450f, -540f);
                    EditorUtility.SetDirty(ql);
                    changes++;
                }

                if (questCanvas.Find("QuestDetails") is RectTransform qd)
                {
                    Undo.RecordObject(qd, "Fix QuestDetails Framing");
                    qd.localScale = new Vector3(0.90f, 0.90f, 1f);
                    qd.anchoredPosition = new Vector2(360f, -540f);
                    EditorUtility.SetDirty(qd);
                    changes++;

                    if (qd.Find("Options") is RectTransform opts)
                    {
                        Undo.RecordObject(opts, "Widen QuestDetails Options Mask");
                        opts.anchoredPosition = new Vector2(407f, -118.14f);
                        opts.sizeDelta = new Vector2(-714f, -526.66f);
                        EditorUtility.SetDirty(opts);
                        changes++;

                        string[] btnNames = { "Accept", "Decline", "Complete" };
                        foreach (string btnName in btnNames)
                        {
                            if (opts.Find(btnName) is RectTransform btnRect)
                            {
                                Undo.RecordObject(btnRect, $"Position {btnName} Button");
                                btnRect.anchoredPosition = new Vector2(142f, btnRect.anchoredPosition.y);
                                EditorUtility.SetDirty(btnRect);

                                TMP_Text label = btnRect.GetComponentInChildren<TMP_Text>(true);
                                if (label != null)
                                {
                                    Undo.RecordObject(label, $"Polish {btnName} Label");
                                    label.text = btnName;
                                    label.textWrappingMode = TextWrappingModes.NoWrap;
                                    label.overflowMode = TextOverflowModes.Overflow;
                                    label.enableAutoSizing = true;
                                    label.fontSizeMin = 20f;
                                    label.fontSizeMax = 56f;
                                    label.alignment = TextAlignmentOptions.Center;
                                    label.margin = new Vector4(24f, 12f, 64f, 20f);
                                    EditorUtility.SetDirty(label);
                                }
                                changes++;
                            }
                        }
                    }
                }
            }
        }

        // 3. Clean QuestObjectives row layout only (QuestRibbon & QuestDetailRibbon preserved manually)
        if (fixQuestDetailHeaderAndObjectives)
        {
            Transform questDetails = FindByName("QuestDetails");
            Transform questObjectives = questDetails != null ? questDetails.Find("Backing/QuestObjectives") : null;
            if (questObjectives != null)
            {
                GridLayoutGroup objGrid = questObjectives.GetComponent<GridLayoutGroup>();
                if (objGrid != null)
                {
                    Undo.RecordObject(objGrid, "Normalize QuestObjectives Grid");
                    objGrid.padding = new RectOffset(24, 24, 4, 0);
                    objGrid.cellSize = new Vector2(650f, 58f);
                    objGrid.spacing = new Vector2(0f, 4f);
                    objGrid.childAlignment = TextAnchor.UpperCenter;
                    EditorUtility.SetDirty(objGrid);
                }

                foreach (QuestObjectiveSlot objSlot in questObjectives.GetComponentsInChildren<QuestObjectiveSlot>(true))
                {
                    if (objSlot == null) continue;

                    HorizontalLayoutGroup hlg = objSlot.GetComponent<HorizontalLayoutGroup>();
                    if (hlg != null)
                    {
                        Undo.RecordObject(hlg, "Normalize QuestObjectiveSlot HLG");
                        hlg.padding = new RectOffset(8, 8, 0, 0);
                        hlg.spacing = 12f;
                        hlg.childAlignment = TextAnchor.MiddleLeft;
                        hlg.childControlWidth = true;
                        hlg.childControlHeight = true;
                        hlg.childForceExpandWidth = false;
                        hlg.childForceExpandHeight = true;
                        EditorUtility.SetDirty(hlg);
                    }

                    var slotSO = new SerializedObject(objSlot);
                    TMP_Text objText = slotSO.FindProperty("objectiveText")?.objectReferenceValue as TMP_Text
                                       ?? objSlot.transform.Find("ObjectiveText")?.GetComponent<TMP_Text>();
                    TMP_Text trackText = slotSO.FindProperty("trackingText")?.objectReferenceValue as TMP_Text
                                         ?? objSlot.transform.Find("ObjectiveTrackingText")?.GetComponent<TMP_Text>();

                    if (objText != null)
                    {
                        Undo.RecordObject(objText, "Polish ObjectiveText");
                        objText.textWrappingMode = TextWrappingModes.NoWrap;
                        objText.overflowMode = TextOverflowModes.Ellipsis;
                        objText.enableAutoSizing = true;
                        objText.fontSizeMin = 22f;
                        objText.fontSizeMax = 40f;
                        objText.alignment = TextAlignmentOptions.MidlineLeft;
                        objText.margin = Vector4.zero;
                        EditorUtility.SetDirty(objText);

                        LayoutElement le = GetOrAddLayoutElement(objText.gameObject);
                        Undo.RecordObject(le, "Configure ObjectiveText LayoutElement");
                        le.minWidth = 360f;
                        le.preferredWidth = 430f;
                        le.flexibleWidth = 1f;
                        EditorUtility.SetDirty(le);
                    }

                    if (trackText != null)
                    {
                        Undo.RecordObject(trackText, "Polish ObjectiveTrackingText");
                        trackText.textWrappingMode = TextWrappingModes.NoWrap;
                        trackText.overflowMode = TextOverflowModes.Overflow;
                        trackText.enableAutoSizing = true;
                        trackText.fontSizeMin = 22f;
                        trackText.fontSizeMax = 38f;
                        trackText.alignment = TextAlignmentOptions.MidlineRight;
                        trackText.margin = Vector4.zero;
                        EditorUtility.SetDirty(trackText);

                        LayoutElement le = GetOrAddLayoutElement(trackText.gameObject);
                        Undo.RecordObject(le, "Configure ObjectiveTrackingText LayoutElement");
                        le.minWidth = 175f;
                        le.preferredWidth = 185f;
                        le.flexibleWidth = 0f;
                        EditorUtility.SetDirty(le);
                    }

                    changes++;
                }
            }
        }

        // 4. Contain Quest names with '...' Ellipsis in QuestLogSlots
        if (fixQuestSlotEllipsis)
        {
            foreach (QuestLogSlot slot in Object.FindObjectsByType<QuestLogSlot>(FindObjectsInactive.Include))
            {
                if (slot == null) continue;

                var slotSO = new SerializedObject(slot);
                TMP_Text nameText = slotSO.FindProperty("questNameText")?.objectReferenceValue as TMP_Text
                                    ?? slot.transform.Find("QuestSlotText")?.GetComponent<TMP_Text>();
                TMP_Text levelText = slotSO.FindProperty("questLevelText")?.objectReferenceValue as TMP_Text
                                     ?? slot.transform.Find("QuestLevelText")?.GetComponent<TMP_Text>();

                HorizontalLayoutGroup hlg = slot.GetComponent<HorizontalLayoutGroup>();
                if (hlg != null)
                {
                    Undo.RecordObject(hlg, "Configure QuestSlot Layout");
                    hlg.padding = new RectOffset(52, 52, 0, 0);
                    hlg.spacing = 12f;
                    hlg.childControlWidth = true;
                    hlg.childControlHeight = true;
                    hlg.childForceExpandWidth = false;
                    hlg.childForceExpandHeight = true;
                    EditorUtility.SetDirty(hlg);
                }

                if (nameText != null)
                {
                    Undo.RecordObject(nameText, "Enable Ellipsis on QuestSlotText");
                    nameText.textWrappingMode = TextWrappingModes.NoWrap;
                    nameText.overflowMode = TextOverflowModes.Ellipsis;
                    nameText.enableAutoSizing = true;
                    nameText.fontSizeMin = 36f;
                    nameText.fontSizeMax = 44f;
                    nameText.fontSize = 42f;
                    nameText.alignment = TextAlignmentOptions.MidlineLeft;
                    nameText.margin = new Vector4(6f, 14f, 6f, 22f);
                    EditorUtility.SetDirty(nameText);

                    LayoutElement nameLe = GetOrAddLayoutElement(nameText.gameObject);
                    Undo.RecordObject(nameLe, "Configure QuestSlotText LayoutElement");
                    nameLe.minWidth = 350f;
                    nameLe.preferredWidth = 475f;
                    nameLe.flexibleWidth = 1f;
                    EditorUtility.SetDirty(nameLe);
                }

                if (levelText != null)
                {
                    Undo.RecordObject(levelText, "Contain QuestLevelText");
                    levelText.textWrappingMode = TextWrappingModes.NoWrap;
                    levelText.overflowMode = TextOverflowModes.Overflow;
                    levelText.enableAutoSizing = true;
                    levelText.fontSizeMin = 28f;
                    levelText.fontSizeMax = 42f;
                    levelText.fontSize = 38f;
                    levelText.alignment = TextAlignmentOptions.MidlineRight;
                    levelText.margin = new Vector4(4f, 14f, 10f, 22f);
                    EditorUtility.SetDirty(levelText);

                    LayoutElement lvlLe = GetOrAddLayoutElement(levelText.gameObject);
                    Undo.RecordObject(lvlLe, "Configure QuestLevelText LayoutElement");
                    lvlLe.minWidth = 120f;
                    lvlLe.preferredWidth = 135f;
                    lvlLe.flexibleWidth = 0f;
                    EditorUtility.SetDirty(lvlLe);
                }

                changes++;
            }
        }

        // 5. Tight Bottom-Center DialogueCanvas stack: Choices flush with Portrait left (-925) & Box right (+875)
        if (fixDialogueAndroidAnchors)
        {
            Transform dialogueCanvas = FindByName("DialogueCanvas");
            if (dialogueCanvas != null)
            {
                changes += SetBottomCenterRect(dialogueCanvas.Find("DialogueImage") as RectTransform, new Vector2(-700f, 315f), new Vector2(450f, 350f));
                changes += SetBottomCenterRect(dialogueCanvas.Find("ActorName") as RectTransform, new Vector2(-225f, 552f), new Vector2(500f, 120f));
                changes += SetBottomCenterRect(dialogueCanvas.Find("DialogueBox") as RectTransform, new Vector2(175f, 282f), new Vector2(1400f, 440f));

                if (dialogueCanvas.Find("Choices") is RectTransform choices)
                {
                    // Center X=-25, Width=1800 -> Left=-925 (flush w/ Portrait), Right=+875 (flush w/ DialogueBox), Top=142 (flush w/ Portrait bottom 140)
                    changes += SetBottomCenterRect(choices, new Vector2(-25f, 76f), new Vector2(1800f, 132f));

                    GridLayoutGroup grid = choices.GetComponent<GridLayoutGroup>();
                    if (grid != null)
                    {
                        Undo.RecordObject(grid, "Set Dialogue Choices Grid");
                        grid.cellSize = new Vector2(450f, 132f);
                        grid.spacing = Vector2.zero;
                        grid.childAlignment = TextAnchor.MiddleLeft;
                        EditorUtility.SetDirty(grid);
                    }
                }
            }
        }

        // 6. Deterministic Canvas.sortingOrder
        if (fixCanvasSortingAndMenuBar)
        {
            changes += SetCanvasSortingOrder("Game UI", 10);
            changes += SetCanvasSortingOrder("ExpCanvas", 10);
            changes += SetCanvasSortingOrder("Character Switch", 10);
            changes += SetCanvasSortingOrder("Inventory Canvas", 10);
            changes += SetCanvasSortingOrder("MobileControls", 10);

            changes += SetCanvasSortingOrder("StatsCanvas", 20);
            changes += SetCanvasSortingOrder("SkillCanvas", 20);
            changes += SetCanvasSortingOrder("QuestCanvas", 20);
            changes += SetCanvasSortingOrder("MenuBar", 20);
            changes += SetCanvasSortingOrder("Shop Canvas", 20);

            changes += SetCanvasSortingOrder("MenuToggle", 30);
            changes += SetCanvasSortingOrder("DialogueCanvas", 40);
            changes += SetCanvasSortingOrder("PlayerRespanCanvas", 50);
            changes += SetCanvasSortingOrder("Black (1)", 100);

            Transform menuBar = FindByName("MenuBar");
            if (menuBar != null && menuBar.Find("Bar") is RectTransform barRect)
            {
                Undo.RecordObject(barRect, "Lift MenuBar Above MenuToggle");
                barRect.anchoredPosition = new Vector2(barRect.anchoredPosition.x, 550f);
                EditorUtility.SetDirty(barRect);
                changes++;
            }
        }

        // 7. SkillPanel & StatsPanel polish
        if (fixSkillAndStatsPanels)
        {
            Transform skillPanel = FindByName("SkillPanel");
            if (skillPanel is RectTransform spRect)
            {
                Undo.RecordObject(spRect, "Center SkillPanel");
                spRect.anchoredPosition = new Vector2(0f, -10f);
                EditorUtility.SetDirty(spRect);
                changes++;

                Transform swordBtn = skillPanel.Find("SkillButtonBlue (9)/SkillIcon");
                if (swordBtn != null)
                {
                    Image icon = swordBtn.GetComponent<Image>();
                    if (icon != null)
                    {
                        Undo.RecordObject(icon, "Preserve Aspect on Sword SkillIcon");
                        icon.preserveAspect = true;
                        EditorUtility.SetDirty(icon);
                        changes++;
                    }
                }
            }

            Transform statsPanel = FindByName("StatsPanel");
            if (statsPanel is RectTransform stRect)
            {
                Undo.RecordObject(stRect, "Center StatsPanel");
                stRect.anchoredPosition = new Vector2(0f, -10f);
                EditorUtility.SetDirty(stRect);
                changes++;
            }
        }

        // 8. Enable Max HP & Range slots in StatsPanel
        if (enableMaxHpAndRangeStatSlots)
        {
            StatsUI statsUI = Object.FindAnyObjectByType<StatsUI>(FindObjectsInactive.Include);
            Transform textPanel = FindByName("TextPanel");
            if (statsUI != null && textPanel != null)
            {
                GameObject s1 = textPanel.Find("StatsSlot (1)")?.gameObject;
                GameObject s2 = textPanel.Find("StatsSlot (2)")?.gameObject;
                GameObject s3 = textPanel.Find("StatsSlot (3)")?.gameObject;
                GameObject s4 = textPanel.Find("StatsSlot (4)")?.gameObject;

                if (s3 != null)
                {
                    Undo.RecordObject(s3, "Enable StatsSlot (3)");
                    s3.SetActive(true);
                    TMP_Text t3 = s3.GetComponentInChildren<TMP_Text>(true);
                    if (t3 != null) { Undo.RecordObject(t3, "Label Max HP"); t3.text = "Max HP: 20"; EditorUtility.SetDirty(t3); }
                }
                if (s4 != null)
                {
                    Undo.RecordObject(s4, "Enable StatsSlot (4)");
                    s4.SetActive(true);
                    TMP_Text t4 = s4.GetComponentInChildren<TMP_Text>(true);
                    if (t4 != null) { Undo.RecordObject(t4, "Label Range"); t4.text = "Range: 1"; EditorUtility.SetDirty(t4); }
                }

                if (s1 != null && s2 != null && s3 != null && s4 != null)
                {
                    Undo.RecordObject(statsUI, "Wire 4 StatsUI Slots");
                    statsUI.statsSlots = new[] { s1, s2, s3, s4 };
                    EditorUtility.SetDirty(statsUI);
                    changes++;
                }
            }
        }

        // 9. Wire Game UI & ExpCanvas into UIManager
        if (wireUiManagerHudRefs)
        {
            UIManager uiMgr = Object.FindAnyObjectByType<UIManager>(FindObjectsInactive.Include);
            if (uiMgr != null)
            {
                var so = new SerializedObject(uiMgr);
                Transform gameUi = FindByName("Game UI");
                Transform expCanvas = FindByName("ExpCanvas");
                if (gameUi != null) so.FindProperty("gameUiHud").objectReferenceValue = gameUi.gameObject;
                if (expCanvas != null) so.FindProperty("expHud").objectReferenceValue = expCanvas.gameObject;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(uiMgr);
                changes++;
            }
        }

        // 10. Set SkillTreeManager.availablePoints
        if (resetDebugSkillPoints)
        {
            SkillTreeManager stm = Object.FindAnyObjectByType<SkillTreeManager>(FindObjectsInactive.Include);
            if (stm != null)
            {
                Undo.RecordObject(stm, "Reset Skill Points");
                stm.availablePoints = startingSkillPoints;
                if (stm.pointsText != null)
                {
                    Undo.RecordObject(stm.pointsText, "Update Skill Points Label");
                    stm.pointsText.text = "Skill Points: " + startingSkillPoints;
                    EditorUtility.SetDirty(stm.pointsText);
                }
                EditorUtility.SetDirty(stm);
                changes++;
            }
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);

        statusMessage = $"Applied {changes} Iteration E fix(es). Press Ctrl+S to save SinglePlayerScene.";
        Debug.Log("[IterationE] " + statusMessage);
        BuildDryRunPreview();
    }

    private static int SetBottomCenterRect(RectTransform rt, Vector2 anchoredPos, Vector2 sizeDelta)
    {
        if (rt == null) return 0;
        Undo.RecordObject(rt, $"Anchor {rt.name} Bottom-Center");
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;
        EditorUtility.SetDirty(rt);
        return 1;
    }

    private static LayoutElement GetOrAddLayoutElement(GameObject go)
    {
        LayoutElement le = go.GetComponent<LayoutElement>();
        if (le == null) le = Undo.AddComponent<LayoutElement>(go);
        return le;
    }

    private static int SetCanvasSortingOrder(string canvasObjName, int order)
    {
        Transform tr = FindByName(canvasObjName);
        if (tr == null) return 0;

        Canvas canvas = tr.GetComponent<Canvas>();
        if (canvas == null) return 0;

        Undo.RecordObject(canvas, $"Set {canvasObjName} SortingOrder");
        canvas.sortingOrder = order;
        EditorUtility.SetDirty(canvas);
        return 1;
    }

    private static Transform FindByName(string objectName)
    {
        foreach (Transform tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            if (tr != null && tr.name == objectName) return tr;
        }
        return null;
    }
}