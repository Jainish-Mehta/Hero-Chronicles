using UnityEngine;
using TMPro;

public class BGMManager : MonoBehaviour
{
    private static BGMManager instance;
    [SerializeField] private AudioSource bgmSource;
    [SerializeField] private TMP_Text volumeText;

    private float lastVolume = 0.5f;

    void Awake()
    {
        if (instance == null)
        {
            instance = this;
            if (transform.parent == null)
                DontDestroyOnLoad(gameObject);

            if (bgmSource == null)
                bgmSource = GetComponent<AudioSource>();

            if (bgmSource != null)
            {
                float savedVolume = PlayerPrefs.GetFloat("bgmVolume", 0.5f);
                lastVolume = PlayerPrefs.GetFloat("lastVolume", savedVolume);
                bgmSource.volume = savedVolume;

                if (bgmSource.clip != null)
                {
                    bgmSource.loop = true;
                    bgmSource.Play();
                }
            }

            updateVolumeText();
        }
        else
        {
            Destroy(gameObject);
        }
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
        updateVolumeText();
    }

    public void setVolumeUp()
    {
        if (bgmSource == null) return;
        bgmSource.volume = Mathf.Clamp01(bgmSource.volume + 0.05f);
        saveVolume();
    }

    public void setVolumeDown()
    {
        if (bgmSource == null) return;
        bgmSource.volume = Mathf.Clamp01(bgmSource.volume - 0.05f);
        saveVolume();
    }

    public void toggleVolume()
    {
        if (bgmSource == null) return;
        if (bgmSource.volume == 0f)
            bgmSource.volume = lastVolume;
        else
        {
            lastVolume = bgmSource.volume;
            bgmSource.volume = 0f;
        }
        saveVolume();
    }

    private void saveVolume()
    {
        if (bgmSource == null) return;
        PlayerPrefs.SetFloat("bgmVolume", bgmSource.volume);
        PlayerPrefs.SetFloat("lastVolume", lastVolume);
        PlayerPrefs.Save();
        updateVolumeText();
    }

    private void updateVolumeText()
    {
        if (volumeText != null && bgmSource != null)
        {
            if (bgmSource.volume == 0f)
                volumeText.text = "Muted";
            else
                volumeText.text = $"{Mathf.RoundToInt(bgmSource.volume * 100f)}/100";
        }
    }
}