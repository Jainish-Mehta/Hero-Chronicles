using System;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class RedGoblinCombatAndAnimFixTool
{
    private const string RedGoblinPrefabPath = "Assets/Prefabs/RedGoblin.prefab";
    private const string RedGoblinControllerPath = "Assets/Animation/RedGoblin.controller";

    [MenuItem("Dungeon/Quest Tools/Fix RedGoblin Animation & Hitbox", false, 30)]
    public static void FixRedGoblinPrefabAndAnimator()
    {
        var log = new StringBuilder();
        log.AppendLine("=== RED GOBLIN ANIMATION & HITBOX FIX ===");

        float attackClipLength = 1.02f;
        float attackEventTime = 0.80f;

        // 1. Patch RedGoblin.controller & clips (LoopTime = false on Attack clips)
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(RedGoblinControllerPath);
        if (controller != null && controller.layers.Length > 0)
        {
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState child in sm.states)
            {
                AnimatorState state = child.state;
                if (state == null) continue;

                if (string.Equals(state.name, "EnemyIdle", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (AnimatorStateTransition tr in state.transitions)
                    {
                        if (tr.isExit)
                        {
                            tr.duration = 0f;
                            tr.hasFixedDuration = true;
                            tr.hasExitTime = false;
                            log.AppendLine("[Controller] EnemyIdle -> Exit: duration=0, hasFixedDuration=true, hasExitTime=false");
                        }
                    }
                }

                if (state.motion is AnimationClip clip)
                {
                    bool isAttackClip = state.name.IndexOf("Attack", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool shouldLoop = state.name.IndexOf("Idle", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                      state.name.IndexOf("Move", StringComparison.OrdinalIgnoreCase) >= 0;

                    if (string.Equals(clip.name, "Enemy_Torch_Attack", StringComparison.OrdinalIgnoreCase))
                    {
                        attackClipLength = clip.length;
                        foreach (AnimationEvent ev in clip.events)
                        {
                            if (string.Equals(ev.functionName, "Attack", StringComparison.OrdinalIgnoreCase))
                                attackEventTime = ev.time;
                        }
                    }

                    var clipSo = new SerializedObject(clip);
                    SerializedProperty loopProp = clipSo.FindProperty("m_AnimationClipSettings.m_LoopTime");
                    bool wasLooping = loopProp != null && loopProp.boolValue;

                    if (loopProp != null && ((shouldLoop && !wasLooping) || (isAttackClip && wasLooping)))
                    {
                        loopProp.boolValue = shouldLoop;
                        clipSo.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(clip);
                        log.AppendLine($"[Clip FIXED] '{clip.name}' (len={clip.length:F2}s): LoopTime {wasLooping} -> {shouldLoop}");
                    }
                    else
                    {
                        log.AppendLine($"[Clip OK] '{clip.name}' (len={clip.length:F2}s, LoopTime={wasLooping}, Events={clip.events.Length})");
                    }
                }
            }

            EditorUtility.SetDirty(controller);
        }
        else
        {
            log.AppendLine($"[ERROR] Could not load AnimatorController at '{RedGoblinControllerPath}'.");
        }

        // 2. Patch RedGoblin.prefab directly
        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(RedGoblinPrefabPath);
        if (prefabRoot != null)
        {
            try
            {
                Transform attackPoint = prefabRoot.transform.Find("AttackPoint");
                if (attackPoint != null)
                {
                    Vector3 oldPos = attackPoint.localPosition;
                    attackPoint.localPosition = new Vector3(0.65f, -0.05f, 0f);
                    log.AppendLine($"[Prefab] AttackPoint.localPosition: {oldPos} -> {attackPoint.localPosition}");
                }

                Transform detectPoint = prefabRoot.transform.Find("DetectionPoint");
                if (detectPoint != null)
                {
                    Vector3 oldDet = detectPoint.localPosition;
                    detectPoint.localPosition = Vector3.zero;
                    log.AppendLine($"[Prefab] DetectionPoint.localPosition: {oldDet} -> {detectPoint.localPosition}");
                }

                Enemy_Combat combat = prefabRoot.GetComponent<Enemy_Combat>();
                if (combat != null)
                {
                    combat.attackRange = 0.75f;
                    combat.useBoxHitbox = true;
                    combat.attackBoxSize = new Vector2(0.85f, 0.50f);
                    combat.maxVerticalOffset = 0.45f;
                    combat.requireAttackClip = true;
                    combat.requireTargetInFront = true;
                    combat.useAnimationEvent = true;
                    combat.logAttackChecks = true;
                    EditorUtility.SetDirty(combat);
                    log.AppendLine("[Prefab] Enemy_Combat: useAnimationEvent=true (0.80s frame), useBoxHitbox=true, box=(0.85, 0.50), maxVerticalOffset=0.45");
                }

                Enemy_Movement move = prefabRoot.GetComponent<Enemy_Movement>();
                if (move != null)
                {
                    move.attackRange = 1.0f;
                    move.attackCooldown = 1.6f;
                    move.attackDuration = attackClipLength;
                    move.attackHitDelay = attackEventTime;
                    EditorUtility.SetDirty(move);
                    log.AppendLine($"[Prefab] Enemy_Movement: attackRange=1.0, attackCooldown=1.6, attackDuration={attackClipLength:F2}, attackHitDelay={attackEventTime:F2}");
                }

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, RedGoblinPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }
        else
        {
            log.AppendLine($"[ERROR] Could not load prefab at '{RedGoblinPrefabPath}'.");
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log(log.ToString());
    }

    [MenuItem("Dungeon/Quest Tools/Fix RedGoblin HP Bar (100% Fill)", false, 31)]
    public static void FixRedGoblinHpBarPrefab()
    {
        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(RedGoblinPrefabPath);
        if (prefabRoot == null)
        {
            Debug.LogError($"[RedGoblinFix] Could not load prefab at '{RedGoblinPrefabPath}'.");
            return;
        }

        try
        {
            HpSliderManager sliderMgr = prefabRoot.GetComponentInChildren<HpSliderManager>(true);
            EnemyHealth health = prefabRoot.GetComponent<EnemyHealth>();
            if (sliderMgr != null)
            {
                sliderMgr.NormalizeSliderLayout();
                if (health != null) sliderMgr.RefreshSlider(health.maxHealth);
                EditorUtility.SetDirty(sliderMgr);
            }

            PrefabUtility.SaveAsPrefabAsset(prefabRoot, RedGoblinPrefabPath);
            Debug.Log("[RedGoblinFix] Normalized HpSlider Fill Area / Fill to 100% edge-to-edge on RedGoblin.prefab.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }
}