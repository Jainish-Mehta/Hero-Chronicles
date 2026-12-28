using UnityEngine;

public class SFXManager : MonoBehaviour
{
    public const string PrefSfxVolume = "Dungeon_SFXVolume";
    public const string PrefSfxMuted = "Dungeon_SFXMuted";

    public static SFXManager Instance { get; private set; }

    [Header("Audio Source (Auto-Created If Empty)")]
    public AudioSource sfxSource;

    [Header("Optional Sound Clips (Drop Clips In Later)")]
    public AudioClip uiClickClip;
    public AudioClip menuOpenClip;
    public AudioClip itemPickupClip;
    public AudioClip healClip;
    public AudioClip questFanfareClip;
    public AudioClip levelUpClip;
    public AudioClip magicCastClip;
    public AudioClip hitImpactClip;

    private float volume = 0.85f;
    private bool isMuted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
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

        if (sfxSource == null)
        {
            sfxSource = GetComponent<AudioSource>();
            if (sfxSource == null) sfxSource = gameObject.AddComponent<AudioSource>();
        }
        sfxSource.playOnAwake = false;
        sfxSource.loop = false;

        volume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefSfxVolume, 0.85f));
        isMuted = PlayerPrefs.GetInt(PrefSfxMuted, 0) == 1;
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
        if (volume > 0.01f) isMuted = false;
        ApplyVolume();
        SavePrefs();
    }

    public void SetMuted(bool muted)
    {
        isMuted = muted;
        ApplyVolume();
        SavePrefs();
    }

    public void PlayOneShot(AudioClip clip, float scale = 1f)
    {
        if (clip == null || isMuted || volume <= 0.001f || sfxSource == null) return;
        sfxSource.PlayOneShot(clip, Mathf.Clamp01(volume * scale));
    }

    public void PlayUiClick() => PlayOneShot(uiClickClip, 0.85f);
    public void PlayMenuOpen() => PlayOneShot(menuOpenClip, 0.85f);
    public void PlayItemPickup() => PlayOneShot(itemPickupClip, 0.9f);
    public void PlayHeal() => PlayOneShot(healClip, 0.9f);
    public void PlayQuestFanfare() => PlayOneShot(questFanfareClip, 1f);
    public void PlayLevelUp() => PlayOneShot(levelUpClip, 1f);
    public void PlayMagicCast() => PlayOneShot(magicCastClip, 0.9f);
    public void PlayHitImpact() => PlayOneShot(hitImpactClip, 0.9f);

    private void ApplyVolume()
    {
        if (sfxSource != null)
            sfxSource.volume = isMuted ? 0f : volume;
    }

    private void SavePrefs()
    {
        PlayerPrefs.SetFloat(PrefSfxVolume, volume);
        PlayerPrefs.SetInt(PrefSfxMuted, isMuted ? 1 : 0);
        PlayerPrefs.Save();
    }
}