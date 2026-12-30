using System;
using UnityEngine;

public enum FootstepSurface
{
    Grass,
    Sand,
    Wood,
    Stone
}

public struct SfxDebugEvent
{
    public float time;
    public string actionName;
    public string clipName;
    public float effectiveVolume;
    public float pitch;
    public string status;
}

public class SfxMixerChannel
{
    public string key;
    public string label;
    public bool isCategory;
    public float defaultValue;
    public Func<SFXManager, float> getValue;
    public Action<SFXManager, float> setValue;
    public Action<SFXManager> preview;
}

public class SFXManager : MonoBehaviour
{
    public const string PrefSfxVolume = "Dungeon_SFXVolume";
    public const string PrefSfxMuted = "Dungeon_SFXMuted";

    public static SFXManager Instance { get; private set; }
    public static event Action<SfxDebugEvent> OnSfxEvent;

    [Header("Audio Sources (Auto-Created If Empty)")]
    public AudioSource sfxSource;
    public AudioSource pitchedSfxSource;

    [Header("Category Volume Multipliers (Live Play-Mode Tuning)")]
    [Range(0f, 2f)] public float uiCategoryVolume = 1.00f;
    [Range(0f, 2f)] public float progressionCategoryVolume = 1.00f;
    [Range(0f, 2f)] public float worldCategoryVolume = 1.00f;
    [Range(0f, 2f)] public float combatCategoryVolume = 1.00f;
    [Range(0f, 2f)] public float footstepCategoryVolume = 1.00f;

    [Header("UI & Menus")]
    public AudioClip uiClickClip;
    [Range(0f, 2f)] public float uiClickVolume = 0.30f;
    public AudioClip uiDenyClip;
    [Range(0f, 2f)] public float uiDenyVolume = 0.15f;
    public AudioClip menuOpenClip;
    [Range(0f, 2f)] public float menuOpenVolume = 0.15f;
    public AudioClip menuCloseClip;
    [Range(0f, 2f)] public float menuCloseVolume = 0.15f;

    [Header("Inventory, Economy & Progression")]
    public AudioClip itemPickupClip;
    [Range(0f, 2f)] public float itemPickupVolume = 0.13f;
    public AudioClip healClip;
    [Range(0f, 2f)] public float healVolume = 0.18f;
    public AudioClip equipGearClip;
    [Range(0f, 2f)] public float equipGearVolume = 0.19f;
    public AudioClip coinTransactionClip;
    [Range(0f, 2f)] public float coinTransactionVolume = 0.19f;
    public AudioClip mergeEnhanceClip;
    [Range(0f, 2f)] public float mergeEnhanceVolume = 0.20f;
    public AudioClip rarityAscendClip;
    [Range(0f, 2f)] public float rarityAscendVolume = 0.20f;
    public AudioClip skillConfirmClip;
    [Range(0f, 2f)] public float skillConfirmVolume = 0.19f;
    public AudioClip questFanfareClip;
    [Range(0f, 2f)] public float questFanfareVolume = 0.20f;
    public AudioClip levelUpClip;
    [Range(0f, 2f)] public float levelUpVolume = 0.20f;

    [Header("World, Waypoints & Events")]
    public AudioClip waypointUnlockClip;
    [Range(0f, 2f)] public float waypointUnlockVolume = 0.20f;
    public AudioClip waypointTeleportClip;
    [Range(0f, 2f)] public float waypointTeleportVolume = 0.20f;
    public AudioClip ambushAlertClip;
    [Range(0f, 2f)] public float ambushAlertVolume = 0.25f;

    [Header("Weapons & Magic (7 Combat Clips)")]
    public AudioClip swordHitClip;
    [Range(0f, 2f)] public float swordHitVolume = 0.20f;
    public AudioClip weaponSwingClip;
    [Range(0f, 2f)] public float weaponSwingVolume = 0.18f;
    public AudioClip arrowHitClip;
    [Range(0f, 2f)] public float arrowHitVolume = 0.20f;
    public AudioClip fireMagicClip;
    [Range(0f, 2f)] public float fireMagicVolume = 0.22f;
    public AudioClip iceShotClip;
    [Range(0f, 2f)] public float iceShotVolume = 0.20f;
    public AudioClip iceFreezeClip;
    [Range(0f, 2f)] public float iceFreezeVolume = 0.18f;
    public AudioClip thunderMagicClip;
    [Range(0f, 2f)] public float thunderMagicVolume = 0.22f;

    [Header("Combat & Status")]
    public AudioClip magicCastClip;
    [Range(0f, 2f)] public float magicCastVolume = 0.15f;
    public AudioClip hitImpactClip;
    [Range(0f, 2f)] public float hitImpactVolume = 0.15f;
    public AudioClip playerDeathClip;
    [Range(0f, 2f)] public float playerDeathVolume = 0.15f;
    public AudioClip enemyHitPlayerClip;
    [Range(0f, 2f)] public float enemyHitPlayerVolume = 0.15f;
    public AudioClip enemyDeathClip;
    [Range(0f, 2f)] public float enemyDeathVolume = 0.15f;
    public AudioClip arrowThunkClip;
    [Range(0f, 2f)] public float arrowThunkVolume = 0.15f;
    public AudioClip poisonProcClip;
    [Range(0f, 2f)] public float poisonProcVolume = 0.15f;
    public AudioClip iceShatterClip;
    [Range(0f, 2f)] public float iceShatterVolume = 0.15f;

    [Header("Footsteps (4 Surfaces)")]
    public AudioClip footstepGrassClip;
    [Range(0f, 2f)] public float footstepGrassVolume = 0.10f;
    public AudioClip footstepSandClip;
    [Range(0f, 2f)] public float footstepSandVolume = 0.10f;
    public AudioClip footstepWoodClip;
    [Range(0f, 2f)] public float footstepWoodVolume = 0.10f;
    public AudioClip footstepStoneClip;
    [Range(0f, 2f)] public float footstepStoneVolume = 0.10f;

    private float volume = 0.85f;
    private float lastVolume = 0.85f;
    private bool isMuted;
    private AudioSource uiClickSource;
    private float lastUiClickUnscaledTime = -10f;
    private float lastUiDenyUnscaledTime = -10f;
    private float lastItemPickupUnscaledTime = -10f;
    private Vector3 lastItemPickupPos;
    private bool hasLastItemPickupPos;
    private float lastCoinTxUnscaledTime = -10f;
    private Vector3 lastCoinTxPos;
    private bool hasLastCoinTxPos;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        OnSfxEvent = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (transform.parent == null)
            DontDestroyOnLoad(gameObject);

        volume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefSfxVolume, 0.85f));
        lastVolume = volume >= 0.05f ? volume : 0.50f;
        isMuted = PlayerPrefs.GetInt(PrefSfxMuted, 0) == 1 || volume <= 0.005f;
        LoadSavedChannelVolumes();

        EnsureSources();
        ApplyVolume();
    }

    private void EnsureSources()
    {
        if (sfxSource == null)
        {
            AudioSource[] existing = GetComponents<AudioSource>();
            sfxSource = existing.Length > 0 ? existing[0] : gameObject.AddComponent<AudioSource>();
        }
        sfxSource.playOnAwake = false;
        sfxSource.loop = false;
        sfxSource.pitch = 1f;

        if (pitchedSfxSource == null)
        {
            AudioSource[] existing = GetComponents<AudioSource>();
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != sfxSource)
                {
                    pitchedSfxSource = existing[i];
                    break;
                }
            }
            if (pitchedSfxSource == null)
                pitchedSfxSource = gameObject.AddComponent<AudioSource>();
        }
        pitchedSfxSource.playOnAwake = false;
        pitchedSfxSource.loop = false;

        if (uiClickSource == null)
        {
            AudioSource[] existing = GetComponents<AudioSource>();
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != sfxSource && existing[i] != pitchedSfxSource)
                {
                    uiClickSource = existing[i];
                    break;
                }
            }
            if (uiClickSource == null)
                uiClickSource = gameObject.AddComponent<AudioSource>();
        }
        uiClickSource.playOnAwake = false;
        uiClickSource.loop = false;
        uiClickSource.pitch = 1f;

        ApplyVolume();
    }

    public static SFXManager EnsureInstance()
    {
        if (Instance != null) return Instance;
        SFXManager existing = FindAnyObjectByType<SFXManager>(FindObjectsInactive.Include);
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }

        GameObject go = new GameObject("SFXManager");
        return go.AddComponent<SFXManager>();
    }

    public float GetVolume() => volume;
    public bool IsMuted() => isMuted;

    public void SetVolume(float newVolume)
    {
        volume = Mathf.Clamp01(newVolume);
        if (volume <= 0.005f)
        {
            volume = 0f;
            isMuted = true;
        }
        else
        {
            if (volume >= 0.05f) lastVolume = volume;
            isMuted = false;
        }
        ApplyVolume();
        SavePrefs();
    }

    public void SetMuted(bool muted)
    {
        isMuted = muted;
        if (!isMuted && volume <= 0.005f)
            volume = Mathf.Clamp01(lastVolume >= 0.05f ? lastVolume : 0.50f);
        ApplyVolume();
        SavePrefs();
    }

    public void PlayOneShot(AudioClip clip, float scale = 1f, string actionName = "PlayOneShot")
    {
        float clampedScale = Mathf.Clamp(scale, 0f, 2.5f);
        float effVol = isMuted ? 0f : volume * clampedScale;

        if (clip == null)
        {
            EmitEvent(actionName, "<NULL>", effVol, 1f, "NULL_CLIP");
            return;
        }
        if (isMuted)
        {
            EmitEvent(actionName, clip.name, 0f, 1f, "MUTED");
            return;
        }
        if (volume <= 0.001f || clampedScale <= 0.001f)
        {
            EmitEvent(actionName, clip.name, 0f, 1f, "ZERO_VOL");
            return;
        }

        EnsureSources();
        if (sfxSource == null) return;
        sfxSource.pitch = 1f;
        sfxSource.PlayOneShot(clip, clampedScale);
        EmitEvent(actionName, clip.name, effVol, 1f, "OK");
    }

    public void PlayOneShotPitched(AudioClip clip, float scale = 1f, float minPitch = 0.94f, float maxPitch = 1.06f, string actionName = "PlayOneShotPitched")
    {
        float clampedScale = Mathf.Clamp(scale, 0f, 2.5f);
        float effVol = isMuted ? 0f : volume * clampedScale;
        float pitch = UnityEngine.Random.Range(minPitch, maxPitch);

        if (clip == null)
        {
            EmitEvent(actionName, "<NULL>", effVol, pitch, "NULL_CLIP");
            return;
        }
        if (isMuted)
        {
            EmitEvent(actionName, clip.name, 0f, pitch, "MUTED");
            return;
        }
        if (volume <= 0.001f || clampedScale <= 0.001f)
        {
            EmitEvent(actionName, clip.name, 0f, pitch, "ZERO_VOL");
            return;
        }

        EnsureSources();
        if (pitchedSfxSource == null) return;
        pitchedSfxSource.pitch = pitch;
        pitchedSfxSource.PlayOneShot(clip, clampedScale);
        EmitEvent(actionName, clip.name, effVol, pitch, "OK");
    }

    private static void EmitEvent(string action, string clipName, float effVol, float pitch, string status)
    {
        if (OnSfxEvent == null) return;
        OnSfxEvent.Invoke(new SfxDebugEvent
        {
            time = Time.unscaledTime,
            actionName = action,
            clipName = clipName,
            effectiveVolume = effVol,
            pitch = pitch,
            status = status
        });
    }

    private void PlayUiMonophonic(AudioClip clip, float scale, string actionName)
    {
        float clampedScale = Mathf.Clamp(scale, 0f, 2.5f);
        float effVol = isMuted ? 0f : Mathf.Clamp01(volume * clampedScale);

        if (clip == null) { EmitEvent(actionName, "<NULL>", effVol, 1f, "NULL_CLIP"); return; }
        if (isMuted) { EmitEvent(actionName, clip.name, 0f, 1f, "MUTED"); return; }
        if (volume <= 0.001f || clampedScale <= 0.001f) { EmitEvent(actionName, clip.name, 0f, 1f, "ZERO_VOL"); return; }

        EnsureSources();
        if (uiClickSource == null) return;
        // Stop previous click voice immediately so rapid 50x clicking NEVER queues 1-2s of trailing clicks!
        uiClickSource.Stop();
        uiClickSource.clip = clip;
        uiClickSource.pitch = 1f;
        uiClickSource.volume = effVol;
        uiClickSource.Play();
        EmitEvent(actionName, clip.name, effVol, 1f, "OK");
    }

    // --- UI & Menus ---
    public void PlayUiClick()
    {
        if (Time.unscaledTime - lastUiClickUnscaledTime < 0.065f) return;
        lastUiClickUnscaledTime = Time.unscaledTime;
        PlayUiMonophonic(uiClickClip, uiCategoryVolume * uiClickVolume, "PlayUiClick");
    }

    public void PlayUiDeny()
    {
        if (Time.unscaledTime - lastUiDenyUnscaledTime < 0.10f) return;
        lastUiDenyUnscaledTime = Time.unscaledTime;
        PlayUiMonophonic(uiDenyClip, uiCategoryVolume * uiDenyVolume, "PlayUiDeny");
    }

    public void PlayMenuOpen() => PlayOneShot(menuOpenClip, uiCategoryVolume * menuOpenVolume, "PlayMenuOpen");
    public void PlayMenuClose() => PlayOneShot(menuCloseClip != null ? menuCloseClip : menuOpenClip, uiCategoryVolume * menuCloseVolume, "PlayMenuClose");

    // --- Inventory, Economy & Progression ---
    public void PlayItemPickup()
    {
        if (Time.unscaledTime - lastItemPickupUnscaledTime < 0.09f) return;
        lastItemPickupUnscaledTime = Time.unscaledTime;
        hasLastItemPickupPos = false;
        PlayOneShotPitched(itemPickupClip, progressionCategoryVolume * itemPickupVolume, 0.96f, 1.05f, "PlayItemPickup");
    }

    public void PlayItemPickupAt(Vector3 worldPos)
    {
        float dt = Time.unscaledTime - lastItemPickupUnscaledTime;
        if (dt < 0.09f) return;
        // Suppress stacked pickup blasts when walking through 20 dropped items in the same spot / short range
        if (hasLastItemPickupPos && dt < 0.24f && (worldPos - lastItemPickupPos).sqrMagnitude <= 2.56f)
            return;
        lastItemPickupUnscaledTime = Time.unscaledTime;
        lastItemPickupPos = worldPos;
        hasLastItemPickupPos = true;
        PlayOneShotPitched(itemPickupClip, progressionCategoryVolume * itemPickupVolume, 0.96f, 1.05f, "PlayItemPickup");
    }

    public void PlayHeal() => PlayOneShot(healClip, progressionCategoryVolume * healVolume, "PlayHeal");
    public void PlayEquipGear() => PlayOneShotPitched(equipGearClip, progressionCategoryVolume * equipGearVolume, 0.96f, 1.04f, "PlayEquipGear");

    public void PlayCoinTransaction()
    {
        if (Time.unscaledTime - lastCoinTxUnscaledTime < 0.09f) return;
        lastCoinTxUnscaledTime = Time.unscaledTime;
        hasLastCoinTxPos = false;
        PlayOneShot(coinTransactionClip, progressionCategoryVolume * coinTransactionVolume, "PlayCoinTransaction");
    }

    public void PlayCoinTransactionAt(Vector3 worldPos)
    {
        float dt = Time.unscaledTime - lastCoinTxUnscaledTime;
        if (dt < 0.09f) return;
        if (hasLastCoinTxPos && dt < 0.24f && (worldPos - lastCoinTxPos).sqrMagnitude <= 2.56f)
            return;
        lastCoinTxUnscaledTime = Time.unscaledTime;
        lastCoinTxPos = worldPos;
        hasLastCoinTxPos = true;
        PlayOneShot(coinTransactionClip, progressionCategoryVolume * coinTransactionVolume, "PlayCoinTransaction");
    }
    public void PlayMergeEnhance() => PlayOneShot(mergeEnhanceClip != null ? mergeEnhanceClip : questFanfareClip, progressionCategoryVolume * mergeEnhanceVolume, "PlayMergeEnhance");
    public void PlayRarityAscend() => PlayOneShot(rarityAscendClip != null ? rarityAscendClip : questFanfareClip, progressionCategoryVolume * rarityAscendVolume, "PlayRarityAscend");
    public void PlaySkillConfirm() => PlayOneShot(skillConfirmClip != null ? skillConfirmClip : uiClickClip, progressionCategoryVolume * skillConfirmVolume, "PlaySkillConfirm");
    public void PlayQuestFanfare() => PlayOneShot(questFanfareClip, progressionCategoryVolume * questFanfareVolume, "PlayQuestFanfare");
    public void PlayLevelUp() => PlayOneShot(levelUpClip, progressionCategoryVolume * levelUpVolume, "PlayLevelUp");

    // --- World, Waypoints & Events ---
    public void PlayWaypointUnlock() => PlayOneShot(waypointUnlockClip, worldCategoryVolume * waypointUnlockVolume, "PlayWaypointUnlock");
    public void PlayWaypointTeleport() => PlayOneShot(waypointTeleportClip, worldCategoryVolume * waypointTeleportVolume, "PlayWaypointTeleport");
    public void PlayAmbushAlert() => PlayOneShot(ambushAlertClip, worldCategoryVolume * ambushAlertVolume, "PlayAmbushAlert");

    // --- Weapons & Magic (7 Combat Clips) ---
    public void PlaySwordHit() => PlayOneShotPitched(swordHitClip != null ? swordHitClip : hitImpactClip, combatCategoryVolume * swordHitVolume, 0.93f, 1.07f, "PlaySwordHit");
    public void PlayWeaponSwing() => PlayOneShotPitched(weaponSwingClip, combatCategoryVolume * weaponSwingVolume, 0.93f, 1.07f, "PlayWeaponSwing");
    public void PlayArrowHit() => PlayOneShotPitched(arrowHitClip != null ? arrowHitClip : hitImpactClip, combatCategoryVolume * arrowHitVolume, 0.94f, 1.06f, "PlayArrowHit");
    public void PlayFireMagic() => PlayOneShot(fireMagicClip != null ? fireMagicClip : magicCastClip, combatCategoryVolume * fireMagicVolume, "PlayFireMagic");
    public void PlayIceShot() => PlayOneShotPitched(iceShotClip != null ? iceShotClip : magicCastClip, combatCategoryVolume * iceShotVolume, 0.96f, 1.04f, "PlayIceShot");
    public void PlayIceFreeze() => PlayOneShotPitched(iceFreezeClip != null ? iceFreezeClip : iceShatterClip, combatCategoryVolume * iceFreezeVolume, 0.96f, 1.04f, "PlayIceFreeze");
    public void PlayThunderMagic() => PlayOneShot(thunderMagicClip != null ? thunderMagicClip : magicCastClip, combatCategoryVolume * thunderMagicVolume, "PlayThunderMagic");

    // --- Combat & Status ---
    public void PlayMagicCast() => PlayOneShot(magicCastClip != null ? magicCastClip : fireMagicClip, combatCategoryVolume * magicCastVolume, "PlayMagicCast");
    public void PlayHitImpact() => PlayOneShotPitched(hitImpactClip != null ? hitImpactClip : swordHitClip, combatCategoryVolume * hitImpactVolume, 0.94f, 1.06f, "PlayHitImpact");
    public void PlayPlayerDeath() => PlayOneShot(playerDeathClip, combatCategoryVolume * playerDeathVolume, "PlayPlayerDeath");
    public void PlayEnemyHitPlayer() => PlayOneShotPitched(enemyHitPlayerClip, combatCategoryVolume * enemyHitPlayerVolume, 0.94f, 1.06f, "PlayEnemyHitPlayer");
    public void PlayEnemyDeath() => PlayOneShotPitched(enemyDeathClip, combatCategoryVolume * enemyDeathVolume, 0.92f, 1.08f, "PlayEnemyDeath");
    public void PlayArrowThunk() => PlayOneShotPitched(arrowThunkClip, combatCategoryVolume * arrowThunkVolume, 0.92f, 1.08f, "PlayArrowThunk");
    public void PlayPoisonProc() => PlayOneShotPitched(poisonProcClip, combatCategoryVolume * poisonProcVolume, 0.95f, 1.05f, "PlayPoisonProc");
    public void PlayIceShatter() => PlayOneShotPitched(iceShatterClip, combatCategoryVolume * iceShatterVolume, 0.94f, 1.06f, "PlayIceShatter");

    // --- Footsteps (4 Surfaces) ---
    public void PlayFootstep(FootstepSurface surface)
    {
        AudioClip clip = footstepGrassClip;
        float clipVol = footstepGrassVolume;
        string act = "PlayFootstep(Grass)";
        switch (surface)
        {
            case FootstepSurface.Sand:
                clip = footstepSandClip != null ? footstepSandClip : footstepGrassClip;
                clipVol = footstepSandVolume;
                act = "PlayFootstep(Sand)";
                break;
            case FootstepSurface.Wood:
                clip = footstepWoodClip != null ? footstepWoodClip : footstepGrassClip;
                clipVol = footstepWoodVolume;
                act = "PlayFootstep(Wood)";
                break;
            case FootstepSurface.Stone:
                clip = footstepStoneClip != null ? footstepStoneClip : footstepGrassClip;
                clipVol = footstepStoneVolume;
                act = "PlayFootstep(Stone)";
                break;
        }
        PlayOneShotPitched(clip, footstepCategoryVolume * clipVol, 0.93f, 1.07f, act);
    }

    private void ApplyVolume()
    {
        float v = isMuted ? 0f : volume;
        if (sfxSource != null) sfxSource.volume = v;
        if (pitchedSfxSource != null) pitchedSfxSource.volume = v;
        if (uiClickSource != null && isMuted) uiClickSource.Stop();
    }

    private void SavePrefs()
    {
        PlayerPrefs.SetFloat(PrefSfxVolume, volume);
        PlayerPrefs.SetInt(PrefSfxMuted, isMuted ? 1 : 0);
        PlayerPrefs.Save();
    }

    private const string PrefChannelPrefix = "Dungeon_SFXCh_";

    private static readonly SfxMixerChannel[] AllMixerChannels =
    {
        // 5 Category Multipliers
        new SfxMixerChannel { key="cat_ui",      label="UI & MENUS (CAT)",     isCategory=true, defaultValue=1.00f, getValue=m=>m.uiCategoryVolume,          setValue=(m,v)=>m.uiCategoryVolume=v,          preview=m=>m.PlayUiClick() },
        new SfxMixerChannel { key="cat_prog",    label="PROGRESSION (CAT)",    isCategory=true, defaultValue=1.00f, getValue=m=>m.progressionCategoryVolume, setValue=(m,v)=>m.progressionCategoryVolume=v, preview=m=>m.PlayCoinTransaction() },
        new SfxMixerChannel { key="cat_world",   label="WORLD & EVENTS (CAT)", isCategory=true, defaultValue=1.00f, getValue=m=>m.worldCategoryVolume,       setValue=(m,v)=>m.worldCategoryVolume=v,       preview=m=>m.PlayWaypointUnlock() },
        new SfxMixerChannel { key="cat_combat",  label="COMBAT & MAGIC (CAT)", isCategory=true, defaultValue=1.00f, getValue=m=>m.combatCategoryVolume,      setValue=(m,v)=>m.combatCategoryVolume=v,      preview=m=>m.PlaySwordHit() },
        new SfxMixerChannel { key="cat_foot",    label="FOOTSTEPS (CAT)",      isCategory=true, defaultValue=1.00f, getValue=m=>m.footstepCategoryVolume,    setValue=(m,v)=>m.footstepCategoryVolume=v,    preview=m=>m.PlayFootstep(FootstepSurface.Grass) },

        // UI & Menus (4)
        new SfxMixerChannel { key="ui_click",    label="UI CLICK",             defaultValue=0.30f, getValue=m=>m.uiClickVolume,          setValue=(m,v)=>m.uiClickVolume=v,          preview=m=>m.PlayUiClick() },
        new SfxMixerChannel { key="ui_deny",     label="UI DENY",              defaultValue=0.15f, getValue=m=>m.uiDenyVolume,           setValue=(m,v)=>m.uiDenyVolume=v,           preview=m=>m.PlayUiDeny() },
        new SfxMixerChannel { key="menu_open",   label="MENU OPEN",            defaultValue=0.15f, getValue=m=>m.menuOpenVolume,         setValue=(m,v)=>m.menuOpenVolume=v,         preview=m=>m.PlayMenuOpen() },
        new SfxMixerChannel { key="menu_close",  label="MENU CLOSE",           defaultValue=0.15f, getValue=m=>m.menuCloseVolume,        setValue=(m,v)=>m.menuCloseVolume=v,        preview=m=>m.PlayMenuClose() },

        // Inventory, Economy & Progression (9)
        new SfxMixerChannel { key="item_pickup", label="ITEM PICKUP",          defaultValue=0.13f, getValue=m=>m.itemPickupVolume,       setValue=(m,v)=>m.itemPickupVolume=v,       preview=m=>m.PlayItemPickup() },
        new SfxMixerChannel { key="heal",        label="HEAL POTION",          defaultValue=0.18f, getValue=m=>m.healVolume,             setValue=(m,v)=>m.healVolume=v,             preview=m=>m.PlayHeal() },
        new SfxMixerChannel { key="equip_gear",  label="EQUIP / SWAP GEAR",    defaultValue=0.19f, getValue=m=>m.equipGearVolume,        setValue=(m,v)=>m.equipGearVolume=v,        preview=m=>m.PlayEquipGear() },
        new SfxMixerChannel { key="coin_tx",     label="COIN BUY / SELL",      defaultValue=0.19f, getValue=m=>m.coinTransactionVolume,  setValue=(m,v)=>m.coinTransactionVolume=v,  preview=m=>m.PlayCoinTransaction() },
        new SfxMixerChannel { key="merge_enh",   label="COPY MERGE",           defaultValue=0.20f, getValue=m=>m.mergeEnhanceVolume,     setValue=(m,v)=>m.mergeEnhanceVolume=v,     preview=m=>m.PlayMergeEnhance() },
        new SfxMixerChannel { key="rarity_asc",  label="RARITY ASCEND (+15)",  defaultValue=0.20f, getValue=m=>m.rarityAscendVolume,     setValue=(m,v)=>m.rarityAscendVolume=v,     preview=m=>m.PlayRarityAscend() },
        new SfxMixerChannel { key="skill_conf",  label="SKILL UPGRADE",        defaultValue=0.19f, getValue=m=>m.skillConfirmVolume,     setValue=(m,v)=>m.skillConfirmVolume=v,     preview=m=>m.PlaySkillConfirm() },
        new SfxMixerChannel { key="quest_fan",   label="QUEST FANFARE",        defaultValue=0.20f, getValue=m=>m.questFanfareVolume,     setValue=(m,v)=>m.questFanfareVolume=v,     preview=m=>m.PlayQuestFanfare() },
        new SfxMixerChannel { key="level_up",    label="LEVEL UP",             defaultValue=0.20f, getValue=m=>m.levelUpVolume,          setValue=(m,v)=>m.levelUpVolume=v,          preview=m=>m.PlayLevelUp() },

        // World, Waypoints & Events (3)
        new SfxMixerChannel { key="wp_unlock",   label="WAYPOINT UNLOCK",      defaultValue=0.20f, getValue=m=>m.waypointUnlockVolume,   setValue=(m,v)=>m.waypointUnlockVolume=v,   preview=m=>m.PlayWaypointUnlock() },
        new SfxMixerChannel { key="wp_tp",       label="WAYPOINT TELEPORT",    defaultValue=0.20f, getValue=m=>m.waypointTeleportVolume, setValue=(m,v)=>m.waypointTeleportVolume=v, preview=m=>m.PlayWaypointTeleport() },
        new SfxMixerChannel { key="ambush",      label="AMBUSH ALERT",         defaultValue=0.25f, getValue=m=>m.ambushAlertVolume,      setValue=(m,v)=>m.ambushAlertVolume=v,      preview=m=>m.PlayAmbushAlert() },

        // Weapons & Magic (7)
        new SfxMixerChannel { key="sword_hit",   label="SWORD / SPEAR HIT",    defaultValue=0.20f, getValue=m=>m.swordHitVolume,         setValue=(m,v)=>m.swordHitVolume=v,         preview=m=>m.PlaySwordHit() },
        new SfxMixerChannel { key="wep_swing",   label="SWING / BOW SHOT",     defaultValue=0.18f, getValue=m=>m.weaponSwingVolume,      setValue=(m,v)=>m.weaponSwingVolume=v,      preview=m=>m.PlayWeaponSwing() },
        new SfxMixerChannel { key="arrow_hit",   label="ARROW HIT ENEMY",      defaultValue=0.20f, getValue=m=>m.arrowHitVolume,         setValue=(m,v)=>m.arrowHitVolume=v,         preview=m=>m.PlayArrowHit() },
        new SfxMixerChannel { key="fire_magic",  label="FIRE MAGIC [Q]",       defaultValue=0.22f, getValue=m=>m.fireMagicVolume,        setValue=(m,v)=>m.fireMagicVolume=v,        preview=m=>m.PlayFireMagic() },
        new SfxMixerChannel { key="ice_shot",    label="ICE SHOT [E]",         defaultValue=0.20f, getValue=m=>m.iceShotVolume,          setValue=(m,v)=>m.iceShotVolume=v,          preview=m=>m.PlayIceShot() },
        new SfxMixerChannel { key="ice_freeze",  label="ICE FREEZE PROC",      defaultValue=0.18f, getValue=m=>m.iceFreezeVolume,        setValue=(m,v)=>m.iceFreezeVolume=v,        preview=m=>m.PlayIceFreeze() },
        new SfxMixerChannel { key="thunder",     label="THUNDER MAGIC [R]",    defaultValue=0.22f, getValue=m=>m.thunderMagicVolume,     setValue=(m,v)=>m.thunderMagicVolume=v,     preview=m=>m.PlayThunderMagic() },

        // Combat & Status (6)
        new SfxMixerChannel { key="p_death",     label="PLAYER DEATH",         defaultValue=0.15f, getValue=m=>m.playerDeathVolume,      setValue=(m,v)=>m.playerDeathVolume=v,      preview=m=>m.PlayPlayerDeath() },
        new SfxMixerChannel { key="e_hit_p",     label="ENEMY HIT PLAYER",     defaultValue=0.15f, getValue=m=>m.enemyHitPlayerVolume,   setValue=(m,v)=>m.enemyHitPlayerVolume=v,   preview=m=>m.PlayEnemyHitPlayer() },
        new SfxMixerChannel { key="e_death",     label="ENEMY DEATH",          defaultValue=0.15f, getValue=m=>m.enemyDeathVolume,       setValue=(m,v)=>m.enemyDeathVolume=v,       preview=m=>m.PlayEnemyDeath() },
        new SfxMixerChannel { key="arr_thunk",   label="ARROW WALL THUNK",     defaultValue=0.15f, getValue=m=>m.arrowThunkVolume,       setValue=(m,v)=>m.arrowThunkVolume=v,       preview=m=>m.PlayArrowThunk() },
        new SfxMixerChannel { key="poison",      label="POISON PROC",          defaultValue=0.15f, getValue=m=>m.poisonProcVolume,       setValue=(m,v)=>m.poisonProcVolume=v,       preview=m=>m.PlayPoisonProc() },
        new SfxMixerChannel { key="ice_shat",    label="ICE SHATTER",          defaultValue=0.15f, getValue=m=>m.iceShatterVolume,       setValue=(m,v)=>m.iceShatterVolume=v,       preview=m=>m.PlayIceShatter() },

        // Footsteps (4)
        new SfxMixerChannel { key="step_grass",  label="FOOTSTEP - GRASS",     defaultValue=0.10f, getValue=m=>m.footstepGrassVolume,    setValue=(m,v)=>m.footstepGrassVolume=v,    preview=m=>m.PlayFootstep(FootstepSurface.Grass) },
        new SfxMixerChannel { key="step_sand",   label="FOOTSTEP - SAND",      defaultValue=0.10f, getValue=m=>m.footstepSandVolume,     setValue=(m,v)=>m.footstepSandVolume=v,     preview=m=>m.PlayFootstep(FootstepSurface.Sand) },
        new SfxMixerChannel { key="step_wood",   label="FOOTSTEP - WOOD",      defaultValue=0.10f, getValue=m=>m.footstepWoodVolume,     setValue=(m,v)=>m.footstepWoodVolume=v,     preview=m=>m.PlayFootstep(FootstepSurface.Wood) },
        new SfxMixerChannel { key="step_stone",  label="FOOTSTEP - STONE",     defaultValue=0.10f, getValue=m=>m.footstepStoneVolume,    setValue=(m,v)=>m.footstepStoneVolume=v,    preview=m=>m.PlayFootstep(FootstepSurface.Stone) },
    };

    public static SfxMixerChannel[] GetAllMixerChannels() => AllMixerChannels;

    public void SetChannelVolume(SfxMixerChannel ch, float value, bool saveImmediately = false)
    {
        if (ch == null) return;
        float clamped = Mathf.Clamp(value, 0f, 1.5f);
        ch.setValue?.Invoke(this, clamped);
        PlayerPrefs.SetFloat(PrefChannelPrefix + ch.key, clamped);
        if (saveImmediately) PlayerPrefs.Save();
    }

    public void SaveAllChannelPrefs()
    {
        PlayerPrefs.Save();
    }

    public void LoadSavedChannelVolumes()
    {
        for (int i = 0; i < AllMixerChannels.Length; i++)
        {
            SfxMixerChannel ch = AllMixerChannels[i];
            string prefKey = PrefChannelPrefix + ch.key;
            if (PlayerPrefs.HasKey(prefKey))
                ch.setValue?.Invoke(this, Mathf.Clamp(PlayerPrefs.GetFloat(prefKey, ch.defaultValue), 0f, 1.5f));
        }
    }

    public void ResetAllChannelsToDefaults()
    {
        for (int i = 0; i < AllMixerChannels.Length; i++)
        {
            SfxMixerChannel ch = AllMixerChannels[i];
            ch.setValue?.Invoke(this, ch.defaultValue);
            PlayerPrefs.DeleteKey(PrefChannelPrefix + ch.key);
        }
        PlayerPrefs.Save();
    }
}