using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SFXAuditTesterWindow : EditorWindow
{
    private int selectedTab;
    private readonly string[] tabs = { "Soundboard & Mixer (33)", "Sound Bug Scanner", "Live Play-Mode Monitor" };
    private Vector2 scrollPos;

    // Sequential Play-All state
    private bool isTestingSequence;
    private int sequenceIndex;
    private double nextSequenceTime;

    // Scan output
    private string lastScanReport = "";
    private int lastIssueCount;

    // Live Play-Mode monitor log
    private readonly List<SfxDebugEvent> liveLog = new List<SfxDebugEvent>(128);
    private bool onlyShowProblems;

    // Editor AudioUtil reflection for Edit-Mode auditioning
    private static MethodInfo playPreviewMethod;
    private static MethodInfo stopPreviewMethod;

    private struct SfxEntry
    {
        public string category;
        public string label;
        public Func<SFXManager, AudioClip> getClip;
        public Func<SFXManager, float> getVol;
        public Action<SFXManager, float> setVol;
        public Action<SFXManager> playLive;
    }

    private static readonly SfxEntry[] Entries =
    {
        // UI & Menus
        new SfxEntry { category="UI & Menus", label="UI Click", getClip=m=>m.uiClickClip, getVol=m=>m.uiClickVolume, setVol=(m,v)=>m.uiClickVolume=v, playLive=m=>m.PlayUiClick() },
        new SfxEntry { category="UI & Menus", label="UI Deny", getClip=m=>m.uiDenyClip, getVol=m=>m.uiDenyVolume, setVol=(m,v)=>m.uiDenyVolume=v, playLive=m=>m.PlayUiDeny() },
        new SfxEntry { category="UI & Menus", label="Menu Open", getClip=m=>m.menuOpenClip, getVol=m=>m.menuOpenVolume, setVol=(m,v)=>m.menuOpenVolume=v, playLive=m=>m.PlayMenuOpen() },
        new SfxEntry { category="UI & Menus", label="Menu Close", getClip=m=>m.menuCloseClip, getVol=m=>m.menuCloseVolume, setVol=(m,v)=>m.menuCloseVolume=v, playLive=m=>m.PlayMenuClose() },

        // Inventory, Economy & Progression
        new SfxEntry { category="Inventory & Progression", label="Item Pickup", getClip=m=>m.itemPickupClip, getVol=m=>m.itemPickupVolume, setVol=(m,v)=>m.itemPickupVolume=v, playLive=m=>m.PlayItemPickup() },
        new SfxEntry { category="Inventory & Progression", label="Heal Potion", getClip=m=>m.healClip, getVol=m=>m.healVolume, setVol=(m,v)=>m.healVolume=v, playLive=m=>m.PlayHeal() },
        new SfxEntry { category="Inventory & Progression", label="Equip / Swap Weapon", getClip=m=>m.equipGearClip, getVol=m=>m.equipGearVolume, setVol=(m,v)=>m.equipGearVolume=v, playLive=m=>m.PlayEquipGear() },
        new SfxEntry { category="Inventory & Progression", label="Coin Transaction", getClip=m=>m.coinTransactionClip, getVol=m=>m.coinTransactionVolume, setVol=(m,v)=>m.coinTransactionVolume=v, playLive=m=>m.PlayCoinTransaction() },
        new SfxEntry { category="Inventory & Progression", label="Merge Enhance", getClip=m=>m.mergeEnhanceClip, getVol=m=>m.mergeEnhanceVolume, setVol=(m,v)=>m.mergeEnhanceVolume=v, playLive=m=>m.PlayMergeEnhance() },
        new SfxEntry { category="Inventory & Progression", label="Rarity Ascend (+15)", getClip=m=>m.rarityAscendClip, getVol=m=>m.rarityAscendVolume, setVol=(m,v)=>m.rarityAscendVolume=v, playLive=m=>m.PlayRarityAscend() },
        new SfxEntry { category="Inventory & Progression", label="Skill Confirm", getClip=m=>m.skillConfirmClip, getVol=m=>m.skillConfirmVolume, setVol=(m,v)=>m.skillConfirmVolume=v, playLive=m=>m.PlaySkillConfirm() },
        new SfxEntry { category="Inventory & Progression", label="Quest Fanfare", getClip=m=>m.questFanfareClip, getVol=m=>m.questFanfareVolume, setVol=(m,v)=>m.questFanfareVolume=v, playLive=m=>m.PlayQuestFanfare() },
        new SfxEntry { category="Inventory & Progression", label="Level Up", getClip=m=>m.levelUpClip, getVol=m=>m.levelUpVolume, setVol=(m,v)=>m.levelUpVolume=v, playLive=m=>m.PlayLevelUp() },

        // World, Waypoints & Events
        new SfxEntry { category="World & Events", label="Waypoint Unlock", getClip=m=>m.waypointUnlockClip, getVol=m=>m.waypointUnlockVolume, setVol=(m,v)=>m.waypointUnlockVolume=v, playLive=m=>m.PlayWaypointUnlock() },
        new SfxEntry { category="World & Events", label="Waypoint Teleport", getClip=m=>m.waypointTeleportClip, getVol=m=>m.waypointTeleportVolume, setVol=(m,v)=>m.waypointTeleportVolume=v, playLive=m=>m.PlayWaypointTeleport() },
        new SfxEntry { category="World & Events", label="Ambush Alert", getClip=m=>m.ambushAlertClip, getVol=m=>m.ambushAlertVolume, setVol=(m,v)=>m.ambushAlertVolume=v, playLive=m=>m.PlayAmbushAlert() },

        // Weapons & Magic (7 Clips)
        new SfxEntry { category="Weapons & Magic", label="Sword / Spear Hit", getClip=m=>m.swordHitClip, getVol=m=>m.swordHitVolume, setVol=(m,v)=>m.swordHitVolume=v, playLive=m=>m.PlaySwordHit() },
        new SfxEntry { category="Weapons & Magic", label="Swing Whoosh / Bow", getClip=m=>m.weaponSwingClip, getVol=m=>m.weaponSwingVolume, setVol=(m,v)=>m.weaponSwingVolume=v, playLive=m=>m.PlayWeaponSwing() },
        new SfxEntry { category="Weapons & Magic", label="Arrow Hit Enemy", getClip=m=>m.arrowHitClip, getVol=m=>m.arrowHitVolume, setVol=(m,v)=>m.arrowHitVolume=v, playLive=m=>m.PlayArrowHit() },
        new SfxEntry { category="Weapons & Magic", label="Fire Magic [Q]", getClip=m=>m.fireMagicClip, getVol=m=>m.fireMagicVolume, setVol=(m,v)=>m.fireMagicVolume=v, playLive=m=>m.PlayFireMagic() },
        new SfxEntry { category="Weapons & Magic", label="Ice Shot [E]", getClip=m=>m.iceShotClip, getVol=m=>m.iceShotVolume, setVol=(m,v)=>m.iceShotVolume=v, playLive=m=>m.PlayIceShot() },
        new SfxEntry { category="Weapons & Magic", label="Ice Freeze Proc", getClip=m=>m.iceFreezeClip, getVol=m=>m.iceFreezeVolume, setVol=(m,v)=>m.iceFreezeVolume=v, playLive=m=>m.PlayIceFreeze() },
        new SfxEntry { category="Weapons & Magic", label="Thunder Magic [R]", getClip=m=>m.thunderMagicClip, getVol=m=>m.thunderMagicVolume, setVol=(m,v)=>m.thunderMagicVolume=v, playLive=m=>m.PlayThunderMagic() },

        // Combat & Status
        new SfxEntry { category="Combat & Status", label="Player Death", getClip=m=>m.playerDeathClip, getVol=m=>m.playerDeathVolume, setVol=(m,v)=>m.playerDeathVolume=v, playLive=m=>m.PlayPlayerDeath() },
        new SfxEntry { category="Combat & Status", label="Enemy Hit Player", getClip=m=>m.enemyHitPlayerClip, getVol=m=>m.enemyHitPlayerVolume, setVol=(m,v)=>m.enemyHitPlayerVolume=v, playLive=m=>m.PlayEnemyHitPlayer() },
        new SfxEntry { category="Combat & Status", label="Enemy Death", getClip=m=>m.enemyDeathClip, getVol=m=>m.enemyDeathVolume, setVol=(m,v)=>m.enemyDeathVolume=v, playLive=m=>m.PlayEnemyDeath() },
        new SfxEntry { category="Combat & Status", label="Arrow Thunk (Wall)", getClip=m=>m.arrowThunkClip, getVol=m=>m.arrowThunkVolume, setVol=(m,v)=>m.arrowThunkVolume=v, playLive=m=>m.PlayArrowThunk() },
        new SfxEntry { category="Combat & Status", label="Poison Proc", getClip=m=>m.poisonProcClip, getVol=m=>m.poisonProcVolume, setVol=(m,v)=>m.poisonProcVolume=v, playLive=m=>m.PlayPoisonProc() },
        new SfxEntry { category="Combat & Status", label="Ice Shatter", getClip=m=>m.iceShatterClip, getVol=m=>m.iceShatterVolume, setVol=(m,v)=>m.iceShatterVolume=v, playLive=m=>m.PlayIceShatter() },

        // Footsteps
        new SfxEntry { category="Footsteps", label="Footstep - Grass", getClip=m=>m.footstepGrassClip, getVol=m=>m.footstepGrassVolume, setVol=(m,v)=>m.footstepGrassVolume=v, playLive=m=>m.PlayFootstep(FootstepSurface.Grass) },
        new SfxEntry { category="Footsteps", label="Footstep - Sand", getClip=m=>m.footstepSandClip, getVol=m=>m.footstepSandVolume, setVol=(m,v)=>m.footstepSandVolume=v, playLive=m=>m.PlayFootstep(FootstepSurface.Sand) },
        new SfxEntry { category="Footsteps", label="Footstep - Wood", getClip=m=>m.footstepWoodClip, getVol=m=>m.footstepWoodVolume, setVol=(m,v)=>m.footstepWoodVolume=v, playLive=m=>m.PlayFootstep(FootstepSurface.Wood) },
        new SfxEntry { category="Footsteps", label="Footstep - Stone", getClip=m=>m.footstepStoneClip, getVol=m=>m.footstepStoneVolume, setVol=(m,v)=>m.footstepStoneVolume=v, playLive=m=>m.PlayFootstep(FootstepSurface.Stone) },
    };

    [MenuItem("Hero Chronicles/Audit Tools/SFX Soundboard & Bug Scanner")]
    public static void OpenWindow()
    {
        var w = GetWindow<SFXAuditTesterWindow>("SFX Tester & Scanner");
        w.minSize = new Vector2(680, 520);
        w.Show();
    }

    private void OnEnable()
    {
        SFXManager.OnSfxEvent += HandleLiveSfxEvent;
        EditorApplication.update += HandleEditorUpdate;
    }

    private void OnDisable()
    {
        SFXManager.OnSfxEvent -= HandleLiveSfxEvent;
        EditorApplication.update -= HandleEditorUpdate;
        isTestingSequence = false;
        StopEditorPreview();
    }

    private void HandleLiveSfxEvent(SfxDebugEvent ev)
    {
        liveLog.Insert(0, ev);
        if (liveLog.Count > 200) liveLog.RemoveAt(liveLog.Count - 1);
        Repaint();
    }

    private void HandleEditorUpdate()
    {
        if (!isTestingSequence) return;
        if (EditorApplication.timeSinceStartup < nextSequenceTime) return;

        SFXManager mgr = FindActiveSfxManager();
        if (mgr == null || sequenceIndex >= Entries.Length)
        {
            isTestingSequence = false;
            Repaint();
            return;
        }

        AuditionEntry(mgr, Entries[sequenceIndex]);
        sequenceIndex++;
        nextSequenceTime = EditorApplication.timeSinceStartup + 0.65;
        Repaint();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(4);
        selectedTab = GUILayout.Toolbar(selectedTab, tabs, GUILayout.Height(26));
        EditorGUILayout.Space(6);

        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);
        switch (selectedTab)
        {
            case 0: DrawSoundboardTab(); break;
            case 1: DrawBugScannerTab(); break;
            case 2: DrawLiveMonitorTab(); break;
        }
        EditorGUILayout.EndScrollView();
    }

    private void DrawSoundboardTab()
    {
        SFXManager mgr = FindActiveSfxManager();
        if (mgr == null)
        {
            EditorGUILayout.HelpBox("No SFXManager found in active scene. Run 'Wire All 33 SFX Clips & Sync Volumes' first.", MessageType.Error);
            if (GUILayout.Button("Wire All 33 SFX Clips & Sync Volumes", GUILayout.Height(30)))
                SFXSceneAutoWirer.WireAllSfxIntoScenes();
            return;
        }

        int missingCount = 0;
        for (int i = 0; i < Entries.Length; i++)
            if (Entries[i].getClip(mgr) == null) missingCount++;

        EditorGUILayout.HelpBox(
            EditorApplication.isPlaying
                ? $"PLAY MODE LIVE MIXER -Â Click PLAY to hear real effective volume (Master SFX: {Mathf.RoundToInt(mgr.GetVolume() * 100f)}%). Missing clips: {missingCount}/{Entries.Length}."
                : $"EDIT MODE SOUNDBOARD -Â Click PLAY to audition clips directly. Missing clips: {missingCount}/{Entries.Length}. (Use Play Mode to judge exact relative volume mix.)",
            missingCount > 0 ? MessageType.Warning : MessageType.Info);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button(isTestingSequence ? $"STOP SEQUENCE ({sequenceIndex}/{Entries.Length})" : "Test All 33 Sequentially", GUILayout.Height(28)))
            {
                if (isTestingSequence)
                {
                    isTestingSequence = false;
                    StopEditorPreview();
                }
                else
                {
                    isTestingSequence = true;
                    sequenceIndex = 0;
                    nextSequenceTime = 0;
                }
            }

            if (GUILayout.Button("Wire All 33 Clips", GUILayout.Height(28), GUILayout.Width(140)))
                SFXSceneAutoWirer.WireAllSfxIntoScenes();

            using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
            {
                if (GUILayout.Button("Sync Sliders To Both Scenes", GUILayout.Height(28), GUILayout.Width(195)))
                    SFXSceneAutoWirer.SyncVolumesFromSourceToBothScenes(mgr);
            }
        }

        EditorGUILayout.Space(6);
        string currentCat = "";
        for (int i = 0; i < Entries.Length; i++)
        {
            SfxEntry e = Entries[i];
            if (e.category != currentCat)
            {
                currentCat = e.category;
                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField(currentCat, EditorStyles.boldLabel);
            }

            AudioClip clip = e.getClip(mgr);
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                Color prevBg = GUI.backgroundColor;
                if (clip == null) GUI.backgroundColor = new Color(1f, 0.45f, 0.45f);
                if (GUILayout.Button("PLAY", GUILayout.Width(54), GUILayout.Height(20)))
                    AuditionEntry(mgr, e);
                GUI.backgroundColor = prevBg;

                EditorGUILayout.LabelField(e.label, GUILayout.Width(165));
                EditorGUILayout.LabelField(clip != null ? clip.name : "MISSING (None)", clip != null ? EditorStyles.miniLabel : EditorStyles.boldLabel, GUILayout.Width(175));

                float curVol = e.getVol(mgr);
                float nextVol = EditorGUILayout.Slider(curVol, 0f, 1.5f);
                if (!Mathf.Approximately(curVol, nextVol))
                {
                    Undo.RecordObject(mgr, "Adjust SFX Volume");
                    e.setVol(mgr, nextVol);
                    EditorUtility.SetDirty(mgr);
                }
            }
        }
    }

    private void DrawBugScannerTab()
    {
        EditorGUILayout.HelpBox("Scans SFXManager bindings, AudioSources, AudioListeners, dead SFX methods, and active-scene UI Buttons lacking SFXManager hooks. Saves report to AuditBundles/FullSFXAudit/.", MessageType.Info);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Run Full Sound Bug Scan", GUILayout.Height(30)))
                RunFullSoundBugScan();

            if (GUILayout.Button("Open Report Folder", GUILayout.Height(30), GUILayout.Width(160)))
            {
                string dir = Path.Combine(Directory.GetCurrentDirectory(), "AuditBundles", "FullSFXAudit");
                Directory.CreateDirectory(dir);
                EditorUtility.RevealInFinder(dir);
            }
        }

        if (!string.IsNullOrEmpty(lastScanReport))
        {
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField($"Scan Result -Â Findings/Warnings: {lastIssueCount}", EditorStyles.boldLabel);
            EditorGUILayout.TextArea(lastScanReport, GUILayout.ExpandHeight(true));
        }
    }

    private void DrawLiveMonitorTab()
    {
        EditorGUILayout.HelpBox("Live Play-Mode feed of EVERY SFX call (including NULL_CLIP, MUTED, or ZERO_VOL drops). Play the game with this tab docked to catch silent actions instantly!", MessageType.Info);

        using (new EditorGUILayout.HorizontalScope())
        {
            onlyShowProblems = EditorGUILayout.ToggleLeft("Only Show Problems (NULL / MUTED / ZERO_VOL)", onlyShowProblems, GUILayout.Width(310));
            if (GUILayout.Button("Clear Log", GUILayout.Width(90))) liveLog.Clear();
        }

        EditorGUILayout.Space(4);
        if (liveLog.Count == 0)
        {
            EditorGUILayout.LabelField("No SFX events captured yet. Enter Play Mode and click UI, walk, attack, or cast spells.", EditorStyles.miniLabel);
            return;
        }

        for (int i = 0; i < liveLog.Count; i++)
        {
            SfxDebugEvent ev = liveLog[i];
            if (onlyShowProblems && ev.status == "OK") continue;

            Color prev = GUI.color;
            if (ev.status != "OK") GUI.color = new Color(1f, 0.45f, 0.45f);
            else GUI.color = new Color(0.82f, 0.98f, 0.86f);

            EditorGUILayout.LabelField(
                $"[{ev.time:000.0}s]  [{ev.status,-9}]  {ev.actionName,-22} | clip={ev.clipName,-22} | vol={ev.effectiveVolume:0.00} | pitch={ev.pitch:0.00}",
                EditorStyles.miniLabel);
            GUI.color = prev;
        }
    }

    private void RunFullSoundBugScan()
    {
        var sb = new StringBuilder();
        int issues = 0;
        sb.AppendLine("===== HERO CHRONICLES - FULL SOUND BUG SCAN =====");
        sb.AppendLine($"Active Scene: {SceneManager.GetActiveScene().name} | Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine();

        // 1. SFXManager & Clip Checks
        sb.AppendLine("[1] SFXManager CLIP & VOLUME CHECK");
        SFXManager mgr = FindActiveSfxManager();
        if (mgr == null)
        {
            sb.AppendLine("  [ERROR] No SFXManager found in active scene!");
            issues++;
        }
        else
        {
            int wired = 0;
            for (int i = 0; i < Entries.Length; i++)
            {
                AudioClip c = Entries[i].getClip(mgr);
                float v = Entries[i].getVol(mgr);
                if (c == null)
                {
                    sb.AppendLine($"  [MISSING CLIP] {Entries[i].category} -> {Entries[i].label}");
                    issues++;
                }
                else
                {
                    wired++;
                    if (v <= 0.001f)
                    {
                        sb.AppendLine($"  [ZERO VOLUME]  {Entries[i].label} ({c.name}) has volume = 0");
                        issues++;
                    }
                }
            }
            sb.AppendLine($"  Summary: {wired}/{Entries.Length} clips assigned on '{mgr.name}'.");
        }

        // 2. AudioListener & AudioSource Checks
        sb.AppendLine();
        sb.AppendLine("[2] AUDIO LISTENER & AUDIO SOURCE CHECK");
        AudioListener[] listeners = UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude);
        if (listeners.Length != 1)
        {
            sb.AppendLine($"  [WARN] Found {listeners.Length} active AudioListeners (expected exactly 1).");
            issues++;
        }
        else
        {
            sb.AppendLine($"  [OK] 1 active AudioListener on '{listeners[0].gameObject.name}'.");
        }

        // 3. Call-Site Coverage of all SFXManager.Play*() Methods
        sb.AppendLine();
        sb.AppendLine("[3] SFXManager.Play*() CALL-SITE COVERAGE ACROSS Assets/Scripts");
        string scriptsRoot = Path.Combine(Application.dataPath, "Scripts");
        var allCode = new StringBuilder();
        var scriptHasSfx = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        if (Directory.Exists(scriptsRoot))
        {
            foreach (string file in Directory.GetFiles(scriptsRoot, "*.cs", SearchOption.AllDirectories))
            {
                string txt = File.ReadAllText(file);
                if (!file.EndsWith("SFXManager.cs", StringComparison.OrdinalIgnoreCase))
                    allCode.AppendLine(txt);

                string cls = Path.GetFileNameWithoutExtension(file);
                scriptHasSfx[cls] = txt.Contains("SFXManager");
            }
        }
        string combined = allCode.ToString();
        MethodInfo[] methods = typeof(SFXManager).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        foreach (MethodInfo mi in methods)
        {
            if (!mi.Name.StartsWith("Play", StringComparison.Ordinal)) continue;
            if (mi.Name == "PlayOneShot" || mi.Name == "PlayOneShotPitched") continue;
            int hits = Regex.Matches(combined, @"\b" + Regex.Escape(mi.Name) + @"\s*\(").Count;
            if (hits == 0)
            {
                sb.AppendLine($"  [UNUSED SFX] SFXManager.{mi.Name}() has 0 callers in Assets/Scripts!");
                issues++;
            }
            else
            {
                sb.AppendLine($"  [OK] {mi.Name,-24} -> {hits} call site(s)");
            }
        }

        // 4. Active Scene UI Button Audit (Persistent Inspector OnClick targets)
        sb.AppendLine();
        sb.AppendLine("[4] SCENE UI BUTTON SOUND AUDIT (Inspector-Wired Buttons)");
        Button[] buttons = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsInactive.Include);
        int silentPersistent = 0;
        for (int i = 0; i < buttons.Length; i++)
        {
            Button b = buttons[i];
            if (b == null) continue;
            int count = b.onClick.GetPersistentEventCount();
            if (count == 0) continue;

            bool anySfxTarget = false;
            var targetsDesc = new List<string>();
            for (int e = 0; e < count; e++)
            {
                UnityEngine.Object tgt = b.onClick.GetPersistentTarget(e);
                string meth = b.onClick.GetPersistentMethodName(e);
                string typeName = tgt != null ? tgt.GetType().Name : "null";
                targetsDesc.Add($"{typeName}.{meth}");
                if (scriptHasSfx.TryGetValue(typeName, out bool hasSfx) && hasSfx)
                    anySfxTarget = true;
            }

            if (!anySfxTarget)
            {
                sb.AppendLine($"  [CHECK BUTTON] {GetHierarchyPath(b.transform)} -> {string.Join(", ", targetsDesc)}");
                silentPersistent++;
                issues++;
            }
        }
        if (silentPersistent == 0)
            sb.AppendLine($"  [OK] All Inspector-wired UI Buttons ({buttons.Length} total buttons scanned) route to scripts with SFXManager hooks.");

        lastIssueCount = issues;
        lastScanReport = sb.ToString();

        string outDir = Path.Combine(Directory.GetCurrentDirectory(), "AuditBundles", "FullSFXAudit");
        Directory.CreateDirectory(outDir);
        string outPath = Path.Combine(outDir, "SFX_Bug_Scan_Report.txt");
        File.WriteAllText(outPath, lastScanReport, new UTF8Encoding(false));
        Debug.Log($"[SFXBugScanner] Scan complete ({issues} finding(s)) -> {outPath}");
    }

    private static void AuditionEntry(SFXManager mgr, SfxEntry e)
    {
        if (EditorApplication.isPlaying)
        {
            e.playLive?.Invoke(mgr);
            return;
        }

        AudioClip clip = e.getClip(mgr);
        if (clip == null)
        {
            Debug.LogWarning($"[SFXTester] '{e.label}' clip is NULL (None).");
            return;
        }
        PlayEditorPreview(clip);
    }

    private static SFXManager FindActiveSfxManager()
    {
        if (SFXManager.Instance != null) return SFXManager.Instance;
        return UnityEngine.Object.FindAnyObjectByType<SFXManager>(FindObjectsInactive.Include);
    }

    private static void PlayEditorPreview(AudioClip clip)
    {
        if (clip == null) return;
        EnsureAudioUtilReflection();
        StopEditorPreview();
        if (playPreviewMethod != null)
        {
            ParameterInfo[] pars = playPreviewMethod.GetParameters();
            if (pars.Length == 3) playPreviewMethod.Invoke(null, new object[] { clip, 0, false });
            else if (pars.Length == 1) playPreviewMethod.Invoke(null, new object[] { clip });
        }
    }

    private static void StopEditorPreview()
    {
        EnsureAudioUtilReflection();
        if (stopPreviewMethod != null)
            stopPreviewMethod.Invoke(null, null);
    }

    private static void EnsureAudioUtilReflection()
    {
        if (playPreviewMethod != null) return;
        Assembly editorAsm = typeof(AudioImporter).Assembly;
        Type utilType = editorAsm.GetType("UnityEditor.AudioUtil");
        if (utilType == null) return;

        playPreviewMethod = utilType.GetMethod("PlayPreviewClip", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(AudioClip), typeof(int), typeof(bool) }, null);
        if (playPreviewMethod == null)
            playPreviewMethod = utilType.GetMethod("PlayClip", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(AudioClip) }, null);

        stopPreviewMethod = utilType.GetMethod("StopAllPreviewClips", BindingFlags.Static | BindingFlags.Public);
        if (stopPreviewMethod == null)
            stopPreviewMethod = utilType.GetMethod("StopAllClips", BindingFlags.Static | BindingFlags.Public);
    }

    private static string GetHierarchyPath(Transform t)
    {
        if (t == null) return "";
        var stack = new Stack<string>();
        while (t != null)
        {
            stack.Push(t.name);
            t = t.parent;
        }
        return string.Join("/", stack);
    }
}