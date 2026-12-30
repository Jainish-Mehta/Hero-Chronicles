using TMPro;
using UnityEngine;

public class BGMManager : MonoBehaviour
{
    public const string PrefBgmVolume = "bgmVolume";
    public const string PrefBgmLastVolume = "lastVolume";
    public const string PrefBgmMuted = "Dungeon_BGMMuted";

    public static BGMManager Instance { get; private set; }

    [SerializeField] private AudioSource bgmSource;
    [SerializeField] private TMP_Text volumeText;

    private float volume = 0.5f;
    private float lastVolume = 0.5f;
    private bool isMuted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            if (transform.parent == null)
                DontDestroyOnLoad(gameObject);

            if (bgmSource == null)
                bgmSource = GetComponent<AudioSource>();

            volume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefBgmVolume, 0.5f));
            lastVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefBgmLastVolume, volume > 0.01f ? volume : 0.5f));
            isMuted = PlayerPrefs.GetInt(PrefBgmMuted, volume <= 0.001f ? 1 : 0) == 1;

            ApplyVolume();

            if (bgmSource != null && bgmSource.clip != null)
            {
                bgmSource.loop = true;
                if (!bgmSource.isPlaying) bgmSource.Play();
            }
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
        }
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
        if (!isMuted)
        {
            if (volume <= 0.005f)
                volume = Mathf.Clamp01(lastVolume >= 0.05f ? lastVolume : 0.25f);
            if (bgmSource != null && bgmSource.clip != null && !bgmSource.isPlaying)
                bgmSource.Play();
        }
        ApplyVolume();
        SavePrefs();
    }

    public void playBGM()
    {
        if (bgmSource != null && !bgmSource.isPlaying)
            bgmSource.Play();
    }

    public void stopBGM()
    {
        if (bgmSource != null && bgmSource.isPlaying)
            bgmSource.Stop();
    }

    public void changeTrack(AudioClip newClip)
    {
        if (bgmSource == null) return;
        bgmSource.clip = newClip;
        bgmSource.loop = true;
        bgmSource.Play();
        UpdateVolumeText();
    }

    public void setVolumeUp() => SetVolume(volume + 0.05f);
    public void setVolumeDown() => SetVolume(volume - 0.05f);
    public void toggleVolume() => SetMuted(!isMuted);

    private void ApplyVolume()
    {
        if (bgmSource != null)
            bgmSource.volume = isMuted ? 0f : volume;
        UpdateVolumeText();
    }

    private void SavePrefs()
    {
        PlayerPrefs.SetFloat(PrefBgmVolume, volume);
        PlayerPrefs.SetFloat(PrefBgmLastVolume, lastVolume);
        PlayerPrefs.SetInt(PrefBgmMuted, isMuted ? 1 : 0);
        PlayerPrefs.Save();
    }

    private void UpdateVolumeText()
    {
        if (volumeText == null) return;
        if (isMuted || volume <= 0.001f)
            volumeText.text = "Muted";
        else
            volumeText.text = $"{Mathf.RoundToInt(volume * 100f)}/100";
    }
}