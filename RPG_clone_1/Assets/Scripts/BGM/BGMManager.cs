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
            DontDestroyOnLoad(gameObject);

            float savedVolume = PlayerPrefs.GetFloat("bgmVolume", 0.5f);
            lastVolume = PlayerPrefs.GetFloat("lastVolume", savedVolume);
            bgmSource.volume = savedVolume;

            if (bgmSource.clip != null)
            {
                bgmSource.loop = true;
                bgmSource.Play();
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
        if (!bgmSource.isPlaying)
        {
            bgmSource.Play();
        }
    }

    public void stopBGM()
    {
        if (bgmSource.isPlaying)
        {
            bgmSource.Stop();
        }
    }

    public void changeTrack(AudioClip newClip)
    {
        bgmSource.clip = newClip;
        bgmSource.loop = true;
        bgmSource.Play();
        updateVolumeText();
    }

    public void setVolumeUp()
    {
        bgmSource.volume = Mathf.Clamp01(bgmSource.volume + 0.05f);
        saveVolume();
    }

    public void setVolumeDown()
    {
        bgmSource.volume = Mathf.Clamp01(bgmSource.volume - 0.05f);
        saveVolume();
    }

    public void toggleVolume()
    {
        if (bgmSource.volume == 0f)
        {
            bgmSource.volume = lastVolume;
        }
        else
        {
            lastVolume = bgmSource.volume;
            bgmSource.volume = 0f;
        }
        saveVolume();
    }

    private void saveVolume()
    {
        PlayerPrefs.SetFloat("bgmVolume", bgmSource.volume);
        PlayerPrefs.SetFloat("lastVolume", lastVolume);
        PlayerPrefs.Save();
        updateVolumeText();
    }

    private void updateVolumeText()
    {
        if (volumeText != null)
        {
            if (bgmSource.volume == 0f)
                volumeText.text = "Muted";
            else
                volumeText.text = $"{Mathf.RoundToInt(bgmSource.volume * 100f)}/100";
        }
    }
}
