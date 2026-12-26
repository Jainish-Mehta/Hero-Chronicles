using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class SkillAndWeaponWiringTool
{
    [MenuItem("Dungeon/Auto-Wire Skills, Weapons & Mobile UI")]
    public static void RunAutoWire()
    {
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Auto-Wire Skills, Weapons & Mobile UI");
        int undoGroup = Undo.GetCurrentGroup();

        List<string> report = new List<string>();

        WireSkillTree(report);
        WireWeaponSwitchingAndMobileAttack(report);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        string summary = string.Join("\n• ", report);
        Debug.Log("[SkillAndWeaponWiringTool] Done!\n• " + summary);
        EditorUtility.DisplayDialog(
            "Auto-Wire Complete",
            "All updates applied (press Ctrl+Z to undo, or Ctrl+S to save):\n\n• " + summary,
            "OK"
        );
    }

    private static void WireSkillTree(List<string> report)
    {
        SkillTreeManager treeManager = Object.FindAnyObjectByType<SkillTreeManager>(FindObjectsInactive.Include);
        if (treeManager == null)
        {
            report.Add("WARNING: SkillTreeManager not found in scene.");
            return;
        }

        // 1. Ensure SkillCanvas starts closed (Alpha 0, non-interactable)
        CanvasGroup cg = treeManager.GetComponent<CanvasGroup>();
        if (cg != null)
        {
            Undo.RecordObject(cg, "Close SkillCanvas Default");
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;
            EditorUtility.SetDirty(cg);
            report.Add("SkillCanvas CanvasGroup set to start closed (Alpha 0).");
        }

        // 2. Collect all 20 slots & set Stage 1/2/3 on CombatPanel + MagicPanel (preserving all manual SOs/prereqs)
        List<SkillSlot> allSlots = new List<SkillSlot>();
        Transform skillPanel = treeManager.transform.Find("SkillPanel");

        if (skillPanel != null)
        {
            Transform combatPanel = skillPanel.Find("CombatTree/CombatPanel");
            Transform magicPanel = skillPanel.Find("MagicTree/MagicPanel");
            Transform weaponPanel = skillPanel.Find("WeaponPanel");

            int stagedCount = 0;
            stagedCount += AssignGridStages(combatPanel, allSlots);
            stagedCount += AssignGridStages(magicPanel, allSlots);
            report.Add($"Updated Stage 1/2/3 across {stagedCount} Combat & Magic grid slots (prereqs & icons untouched).");

            if (weaponPanel != null)
            {
                FixWeaponSlot(weaponPanel.Find("UnlockBow"), allSlots, report);
                FixWeaponSlot(weaponPanel.Find("UnlockSpear"), allSlots, report);
            }
        }

        // 3. Register all 20 slots into SkillTreeManager
        if (allSlots.Count > 0)
        {
            Undo.RecordObject(treeManager, "Register All SkillSlots");
            treeManager.skillSlots = allSlots.ToArray();
            EditorUtility.SetDirty(treeManager);
            report.Add($"Registered all {allSlots.Count} SkillSlots (including UnlockSpear) on SkillTreeManager.");
        }

        // 4. Wire SkillManager references
        SkillManager skillManager = treeManager.GetComponent<SkillManager>()
            ?? Object.FindAnyObjectByType<SkillManager>(FindObjectsInactive.Include);
        if (skillManager != null)
        {
            Undo.RecordObject(skillManager, "Wire SkillManager References");
            skillManager.combat = Object.FindAnyObjectByType<Player_Combat>(FindObjectsInactive.Include);
            skillManager.spearCombat = Object.FindAnyObjectByType<Player_Spear>(FindObjectsInactive.Include);
            skillManager.equipment = Object.FindAnyObjectByType<Player_ChangeEquipment>(FindObjectsInactive.Include);
            EditorUtility.SetDirty(skillManager);
            report.Add("Wired BlueWarrior Combat, Spear & Equipment onto SkillManager.");
        }
    }

    private static int AssignGridStages(Transform gridPanel, List<SkillSlot> collector)
    {
        if (gridPanel == null) return 0;

        int count = 0;
        for (int i = 0; i < gridPanel.childCount; i++)
        {
            SkillSlot slot = gridPanel.GetChild(i).GetComponent<SkillSlot>();
            if (slot == null) continue;

            int targetStage = Mathf.Clamp((i / 3) + 1, 1, 3);
            bool shouldStartUnlocked = targetStage == 1;

            Undo.RecordObject(slot, "Assign SkillSlot Stage");
            slot.stage = targetStage;
            slot.isUnlocked = shouldStartUnlocked;
            slot.currentLevel = 0;
            slot.UpdateUI();

            EditorUtility.SetDirty(slot);
            if (slot.skillIcon != null) EditorUtility.SetDirty(slot.skillIcon);
            if (slot.skillButton != null) EditorUtility.SetDirty(slot.skillButton);
            if (slot.skillLevelText != null) EditorUtility.SetDirty(slot.skillLevelText);

            collector.Add(slot);
            count++;
        }
        return count;
    }

    private static void FixWeaponSlot(Transform slotTf, List<SkillSlot> collector, List<string> report)
    {
        if (slotTf == null) return;

        SkillSlot slot = slotTf.GetComponent<SkillSlot>();
        if (slot != null)
        {
            Undo.RecordObject(slot, "Unlock Weapon SkillSlot");
            slot.stage = 1;
            slot.currentLevel = 0;
            slot.isUnlocked = true;
            slot.UpdateUI();
            EditorUtility.SetDirty(slot);
            if (slot.skillIcon != null) EditorUtility.SetDirty(slot.skillIcon);
            if (slot.skillButton != null) EditorUtility.SetDirty(slot.skillButton);
            collector.Add(slot);
        }

        // Fix overflowing LevelBacking / LevelText so "0/1" sits neatly inside the bottom-right corner
        Transform backingTf = slotTf.Find("LevelBacking");
        if (backingTf is RectTransform backingRect)
        {
            Undo.RecordObject(backingRect, "Fix Weapon LevelBacking Alignment");
            backingRect.anchorMin = new Vector2(1f, 0f);
            backingRect.anchorMax = new Vector2(1f, 0f);
            backingRect.pivot = new Vector2(1f, 0f);
            backingRect.anchoredPosition = new Vector2(-10f, 6f);
            backingRect.sizeDelta = new Vector2(46f, 24f);
            EditorUtility.SetDirty(backingRect);

            Transform textTf = backingTf.Find("LevelText");
            if (textTf is RectTransform textRect)
            {
                Undo.RecordObject(textRect, "Fix Weapon LevelText Alignment");
                textRect.anchorMin = Vector2.zero;
                textRect.anchorMax = Vector2.one;
                textRect.pivot = new Vector2(0.5f, 0.5f);
                textRect.anchoredPosition = Vector2.zero;
                textRect.sizeDelta = Vector2.zero;
                EditorUtility.SetDirty(textRect);

                TMP_Text tmp = textTf.GetComponent<TMP_Text>();
                if (tmp != null)
                {
                    Undo.RecordObject(tmp, "Fix Weapon LevelText Style");
                    tmp.margin = Vector4.zero;
                    tmp.alignment = TextAlignmentOptions.BottomRight;
                    tmp.enableAutoSizing = true;
                    tmp.fontSizeMin = 14f;
                    tmp.fontSizeMax = 24f;
                    tmp.textWrappingMode = TextWrappingModes.NoWrap;
                    tmp.raycastTarget = false;
                    EditorUtility.SetDirty(tmp);
                }
            }
        }

        report.Add($"Unlocked {slotTf.name} (0/1) & aligned LevelText inside button border.");
    }

    private static void WireWeaponSwitchingAndMobileAttack(List<string> report)
    {
        Player_ChangeEquipment equipment = Object.FindAnyObjectByType<Player_ChangeEquipment>(FindObjectsInactive.Include);
        Player_Movement movement = Object.FindAnyObjectByType<Player_Movement>(FindObjectsInactive.Include);

        if (equipment == null)
        {
            report.Add("WARNING: Player_ChangeEquipment not found on Player.");
            return;
        }

        Undo.RecordObject(equipment, "Wire Equipment Lock & Mobile Attack");

        // 1. Wire Top HUD Character Switch buttons (without modifying layout/icons)
        GameObject switchHud = GameObject.Find("Character Switch");
        if (switchHud != null)
        {
            Transform bg = switchHud.transform.Find("BG");
            if (bg != null)
            {
                equipment.swordSwitchButton = bg.Find("Sword")?.GetComponent<Button>();
                equipment.bowSwitchButton = bg.Find("Bow")?.GetComponent<Button>();
                equipment.spearSwitchButton = bg.Find("Spear")?.GetComponent<Button>();
            }
        }

        equipment.bowUnlocked = false;
        equipment.spearUnlocked = false;
        equipment.RefreshWeaponSwitchUI();
        report.Add("Wired Character Switch buttons (Sword active; Bow & Spear locked until Skill Tree unlock).");

        // 2. Fix MobileControls/Attack Icon (add Button directly on it, keep manual pos/size/alpha)
        GameObject mobileControls = GameObject.Find("MobileControls");
        if (mobileControls != null)
        {
            Transform attackIconTf = mobileControls.transform.Find("Attack Icon");
            if (attackIconTf != null)
            {
                Image attackImg = attackIconTf.GetComponent<Image>();
                Button attackBtn = attackIconTf.GetComponent<Button>();
                if (attackBtn == null)
                    attackBtn = Undo.AddComponent<Button>(attackIconTf.gameObject);

                Undo.RecordObject(attackBtn, "Wire Mobile Attack Icon Button");
                attackBtn.targetGraphic = attackImg;

                if (movement != null)
                {
                    // Remove any old persistent AttackButton listeners to prevent duplicates
                    for (int i = attackBtn.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
                    {
                        if (attackBtn.onClick.GetPersistentMethodName(i) == nameof(Player_Movement.AttackButton))
                            UnityEventTools.RemovePersistentListener(attackBtn.onClick, i);
                    }
                    UnityEventTools.AddVoidPersistentListener(attackBtn.onClick, movement.AttackButton);
                }
                EditorUtility.SetDirty(attackBtn);

                equipment.mobileAttackButtonImage = attackImg;
                equipment.swordAttackSprite = FindSubSprite("MobileButtons", "MobileButtons_6");
                equipment.bowAttackSprite = FindSubSprite("MobileButtons_1", "MobileButtons_Bow_1");
                equipment.spearAttackSprite = FindSubSprite("MobileButtons_1", "MobileButtons_Spear_1");

                report.Add("Added Button + OnClick to MobileControls/Attack Icon & wired Sword/Bow/Spear attack sprite swap (pos/size/alpha preserved).");
            }
        }

        EditorUtility.SetDirty(equipment);
    }

    private static Sprite FindSubSprite(string textureName, string spriteName)
    {
        string[] guids = AssetDatabase.FindAssets($"t:Texture2D {textureName}");
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!System.IO.Path.GetFileNameWithoutExtension(path).Equals(textureName, System.StringComparison.OrdinalIgnoreCase))
                continue;

            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(path);
            foreach (Object asset in subAssets)
            {
                if (asset is Sprite s && s.name == spriteName)
                    return s;
            }
        }
        return null;
    }
}