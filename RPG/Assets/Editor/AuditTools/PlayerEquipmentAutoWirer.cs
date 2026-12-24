using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class PlayerEquipmentAutoWirer
{
    public static void AutoWireEquipment()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid())
        {
            Debug.LogWarning("[PlayerEquipmentAutoWirer] No active scene loaded.");
            return;
        }

        Transform playerTr = FindByPath(scene, "===Camera===/Player/BlueWarrior");
        if (playerTr == null)
        {
            Debug.LogError("[PlayerEquipmentAutoWirer] BlueWarrior not found at '===Camera===/Player/BlueWarrior'.");
            return;
        }

        Undo.SetCurrentGroupName("Auto-Wire Player Equipment & Switch Buttons");
        int undoGroup = Undo.GetCurrentGroup();

        GameObject playerObj = playerTr.gameObject;
        Animator animator = playerObj.GetComponent<Animator>();
        Player_Movement movement = playerObj.GetComponent<Player_Movement>();
        Player_Combat combat = playerObj.GetComponent<Player_Combat>();

        Player_ChangeEquipment equipment = playerObj.GetComponent<Player_ChangeEquipment>()
            ?? Undo.AddComponent<Player_ChangeEquipment>(playerObj);
        Player_Bow bow = playerObj.GetComponent<Player_Bow>()
            ?? Undo.AddComponent<Player_Bow>(playerObj);
        Player_Spear spear = playerObj.GetComponent<Player_Spear>()
            ?? Undo.AddComponent<Player_Spear>(playerObj);

        Transform attackPoint = playerTr.Find("AttackPoint");
        Transform launchPoint = playerTr.Find("LaunchPoint");
        SimpleJoystick joystick = FindByPath(scene, "===Camera===/Player/MobileControls/Joy Stick")?.GetComponent<SimpleJoystick>();
        StatsUI statsUI = FindByPath(scene, "===Camera===/MANAGER FOLDER/UIManager/StatsCanvas/StatsPanel")?.GetComponent<StatsUI>();
        GameObject arrowPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Arrow.prefab");

        // 1. Wire Player_Bow (starts disabled; Sword is default)
        Undo.RecordObject(bow, "Wire Player_Bow");
        bow.launchPoint = launchPoint;
        bow.arrowPrefab = arrowPrefab;
        bow.animator = animator;
        bow.playerMovement = movement;
        bow.joystick = joystick;
        bow.enabled = false;

        // 2. Wire Player_Spear (starts disabled; Sword is default)
        Undo.RecordObject(spear, "Wire Player_Spear");
        spear.attackPoint = attackPoint;
        spear.statsUI = statsUI;
        spear.enemyLayer = LayerMask.GetMask("Enemy");
        spear.animator = animator;
        spear.Player = playerObj;
        spear.enabled = false;

        // 3. Wire Player_ChangeEquipment
        Undo.RecordObject(equipment, "Wire Player_ChangeEquipment");
        equipment.currentWeapon = Player_ChangeEquipment.WeaponType.Sword;
        equipment.combat = combat;
        equipment.bow = bow;
        equipment.spear = spear;
        equipment.animator = animator;

        // 4. Wire Player_Movement (visualsChild intentionally stays null on BlueWarrior)
        if (movement != null)
        {
            Undo.RecordObject(movement, "Wire Player_Movement");
            movement.equipment = equipment;
            movement.playerSpear = spear;
        }

        // 5. Rewire Character Switch HUD Buttons (Sword / Bow / Spear)
        RewireButton(scene, "===Camera===/Player/Character Switch/BG/Sword", equipment.EquipSword);
        RewireButton(scene, "===Camera===/Player/Character Switch/BG/Bow", equipment.EquipBow);
        RewireButton(scene, "===Camera===/Player/Character Switch/BG/Spear", equipment.EquipSpear);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[PlayerEquipmentAutoWirer] Wired Player_ChangeEquipment, Player_Bow, Player_Spear, Player_Movement, and Sword/Bow/Spear buttons. Press Ctrl+S to save.");
    }

    private static void RewireButton(Scene scene, string path, UnityAction action)
    {
        Transform btnTr = FindByPath(scene, path);
        if (btnTr == null) return;

        Button btn = btnTr.GetComponent<Button>();
        if (btn == null) return;

        Undo.RecordObject(btn, "Rewire Weapon Switch Button");
        for (int i = btn.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
        {
            UnityEventTools.RemovePersistentListener(btn.onClick, i);
        }
        UnityEventTools.AddVoidPersistentListener(btn.onClick, action);
    }

    private static Transform FindByPath(Scene scene, string fullPath)
    {
        string[] parts = fullPath.Split('/');
        if (parts.Length == 0) return null;

        Transform current = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == parts[0])
            {
                current = root.transform;
                break;
            }
        }

        for (int i = 1; i < parts.Length && current != null; i++)
            current = current.Find(parts[i]);

        return current;
    }
}
