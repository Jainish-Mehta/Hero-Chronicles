using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class MagicButtonsSetupTool
{
    private const string CircleSpritePath = "Assets/UI Elements/SkillIcons/MagicCircleMask.png";

    [MenuItem("Dungeon/Setup Circular Magic Buttons & Controller")]
    public static void SetupMagicUI()
    {
        Sprite circleSprite = EnsureCircleSprite();

        GameObject mobileControls = GameObject.Find("MobileControls");
        if (mobileControls == null)
        {
            EditorUtility.DisplayDialog("Missing MobileControls", "Could not find 'MobileControls' in the scene.", "OK");
            return;
        }

        Player_Movement playerMove = Object.FindAnyObjectByType<Player_Movement>(FindObjectsInactive.Include);
        if (playerMove == null)
        {
            EditorUtility.DisplayDialog("Missing Player", "Could not find BlueWarrior (Player_Movement) in the scene.", "OK");
            return;
        }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Setup Circular Magic Buttons & Controller");
        int undoGroup = Undo.GetCurrentGroup();

        PlayerMagicController magicCtrl = playerMove.GetComponent<PlayerMagicController>();
        if (magicCtrl == null)
            magicCtrl = Undo.AddComponent<PlayerMagicController>(playerMove.gameObject);

        Undo.RecordObject(magicCtrl, "Wire PlayerMagicController");
        magicCtrl.playerMovement = playerMove;
        magicCtrl.playerSpriteRenderer = playerMove.GetComponent<SpriteRenderer>() ?? playerMove.GetComponentInChildren<SpriteRenderer>();
        magicCtrl.enemyLayer = LayerMask.GetMask("Enemy");

        TMP_FontAsset fontAsset = FindBangersFont();
        Material outlineMat = Resources.Load<Material>("Fonts & Materials/StatsBlackOutline");

        // Fanned cleanly around your Attack Icon (-300, 250) without touching Attack Icon or Joy Stick
        magicCtrl.fireButton = CreateOrUpdateMagicButton(
            mobileControls.transform, "MagicBtn_Fire", SkillCategory.FireMagic,
            new Vector2(-475f, 195f), 110f,
            FindSubSprite("MobileButtons", "MobileButtons_1"),
            FindSubSprite("fire_icon64", "fire_icon64_0"),
            circleSprite, fontAsset, outlineMat);

        magicCtrl.iceButton = CreateOrUpdateMagicButton(
            mobileControls.transform, "MagicBtn_Ice", SkillCategory.IceMagic,
            new Vector2(-445f, 365f), 110f,
            FindSubSprite("MobileButtons", "MobileButtons_2"),
            FindSubSprite("ice_icon64", "ice_icon64_0"),
            circleSprite, fontAsset, outlineMat);

        magicCtrl.thunderButton = CreateOrUpdateMagicButton(
            mobileControls.transform, "MagicBtn_Thunder", SkillCategory.ThunderMagic,
            new Vector2(-290f, 445f), 110f,
            FindSubSprite("MobileButtons", "MobileButtons_3"),
            FindSubSprite("thunder_icon64", "thunder_icon64_0"),
            circleSprite, fontAsset, outlineMat);

        EditorUtility.SetDirty(magicCtrl);
        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        EditorUtility.DisplayDialog(
            "Magic Buttons Ready",
            "Created Fire (Q), Ice (F), and Thunder (R) circular buttons around Attack Icon and wired PlayerMagicController on BlueWarrior.\n\n" +
            "Each button automatically stays hidden until you unlock Lv.1 of that spell in the Skills Panel. Press Ctrl+S to save!",
            "OK"
        );
    }

    private static MagicSkillButtonUI CreateOrUpdateMagicButton(
        Transform parent,
        string objName,
        SkillCategory category,
        Vector2 anchoredPos,
        float size,
        Sprite ringSprite,
        Sprite iconSprite,
        Sprite circleMaskSprite,
        TMP_FontAsset fontAsset,
        Material outlineMat)
    {
        Transform existing = parent.Find(objName);
        if (existing != null)
            Undo.DestroyObjectImmediate(existing.gameObject);

        GameObject root = new GameObject(objName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(MagicSkillButtonUI));
        Undo.RegisterCreatedObjectUndo(root, "Create " + objName);
        root.transform.SetParent(parent, false);

        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(1f, 0f);
        rootRect.anchorMax = new Vector2(1f, 0f);
        rootRect.pivot = new Vector2(0.5f, 0.5f);
        rootRect.anchoredPosition = anchoredPos;
        rootRect.sizeDelta = new Vector2(size, size);

        Image rootHitImg = root.GetComponent<Image>();
        rootHitImg.sprite = circleMaskSprite;
        rootHitImg.color = new Color(0f, 0f, 0f, 0.01f); // Transparent circular raycast target

        Button btn = root.GetComponent<Button>();
        btn.targetGraphic = rootHitImg;

        // 1. Circular Mask Container (holds SkillIcon + Clock CooldownOverlay)
        GameObject maskGo = new GameObject("IconMask", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Mask));
        maskGo.transform.SetParent(root.transform, false);
        RectTransform maskRect = maskGo.GetComponent<RectTransform>();
        maskRect.anchorMin = Vector2.zero;
        maskRect.anchorMax = Vector2.one;
        maskRect.offsetMin = new Vector2(14f, 14f);
        maskRect.offsetMax = new Vector2(-14f, -14f);

        Image maskImg = maskGo.GetComponent<Image>();
        maskImg.sprite = circleMaskSprite;
        maskImg.raycastTarget = false;
        maskGo.GetComponent<Mask>().showMaskGraphic = false;

        // 1a. Skill Icon (your own Fire / Ice / Thunder icon)
        GameObject iconGo = new GameObject("SkillIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        iconGo.transform.SetParent(maskGo.transform, false);
        RectTransform iconRect = iconGo.GetComponent<RectTransform>();
        iconRect.anchorMin = Vector2.zero;
        iconRect.anchorMax = Vector2.one;
        iconRect.offsetMin = Vector2.zero;
        iconRect.offsetMax = Vector2.zero;

        Image iconImg = iconGo.GetComponent<Image>();
        iconImg.sprite = iconSprite;
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        // 1b. Clockwise Radial 360 Cooldown Overlay
        GameObject cdGo = new GameObject("CooldownOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        cdGo.transform.SetParent(maskGo.transform, false);
        RectTransform cdRect = cdGo.GetComponent<RectTransform>();
        cdRect.anchorMin = Vector2.zero;
        cdRect.anchorMax = Vector2.one;
        cdRect.offsetMin = Vector2.zero;
        cdRect.offsetMax = Vector2.zero;

        Image cdImg = cdGo.GetComponent<Image>();
        cdImg.sprite = circleMaskSprite;
        cdImg.color = new Color(0f, 0f, 0f, 0.72f);
        cdImg.type = Image.Type.Filled;
        cdImg.fillMethod = Image.FillMethod.Radial360;
        cdImg.fillOrigin = (int)Image.Origin360.Top;
        cdImg.fillClockwise = true;
        cdImg.fillAmount = 0f;
        cdImg.enabled = false;
        cdImg.raycastTarget = false;

        // 2. Pixel-Art Ring Frame sitting cleanly on top of the mask
        GameObject ringGo = new GameObject("RingFrame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        ringGo.transform.SetParent(root.transform, false);
        RectTransform ringRect = ringGo.GetComponent<RectTransform>();
        ringRect.anchorMin = Vector2.zero;
        ringRect.anchorMax = Vector2.one;
        ringRect.offsetMin = Vector2.zero;
        ringRect.offsetMax = Vector2.zero;

        Image ringImg = ringGo.GetComponent<Image>();
        ringImg.sprite = ringSprite;
        ringImg.preserveAspect = true;
        ringImg.raycastTarget = false;

        // 3. Centered Cooldown Seconds Text
        GameObject txtGo = new GameObject("CooldownText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        txtGo.transform.SetParent(root.transform, false);
        RectTransform txtRect = txtGo.GetComponent<RectTransform>();
        txtRect.anchorMin = Vector2.zero;
        txtRect.anchorMax = Vector2.one;
        txtRect.offsetMin = new Vector2(10f, 10f);
        txtRect.offsetMax = new Vector2(-10f, -10f);

        TextMeshProUGUI tmp = txtGo.GetComponent<TextMeshProUGUI>();
        if (fontAsset != null) tmp.font = fontAsset;
        if (outlineMat != null) tmp.fontSharedMaterial = outlineMat;
        tmp.text = "";
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 20f;
        tmp.fontSizeMax = 38f;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        tmp.enabled = false;

        MagicSkillButtonUI ui = root.GetComponent<MagicSkillButtonUI>();
        ui.skillCategory = category;
        ui.castButton = btn;
        ui.cooldownOverlay = cdImg;
        ui.cooldownText = tmp;

        // Match semi-transparent mobile HUD feel
        CanvasGroup cg = root.AddComponent<CanvasGroup>();
        cg.alpha = 0.88f;

        return ui;
    }

    private static Sprite EnsureCircleSprite()
    {
        if (!File.Exists(CircleSpritePath))
        {
            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float center = (size - 1) * 0.5f;
            float radius = size * 0.5f - 1.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                    float alpha = Mathf.Clamp01(radius - dist + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();

            Directory.CreateDirectory(Path.GetDirectoryName(CircleSpritePath));
            File.WriteAllBytes(CircleSpritePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(CircleSpritePath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(CircleSpritePath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(CircleSpritePath);
    }

    private static Sprite FindSubSprite(string textureName, string spriteName)
    {
        string[] guids = AssetDatabase.FindAssets($"t:Texture2D {textureName}");
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!Path.GetFileNameWithoutExtension(path).Equals(textureName, System.StringComparison.OrdinalIgnoreCase))
                continue;

            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is Sprite s && s.name == spriteName)
                    return s;
            }
        }
        return null;
    }

    private static TMP_FontAsset FindBangersFont()
    {
        string[] guids = AssetDatabase.FindAssets("t:TMP_FontAsset Bangers");
        return guids.Length > 0 ? AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guids[0])) : null;
    }
}