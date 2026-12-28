using UnityEngine;

[ExecuteAlways]
[RequireComponent(typeof(SpriteRenderer))]
public class HomeBackdropMood : MonoBehaviour
{
    public enum MoodPreset
    {
        GoldenHour = 0,
        WarmDawn = 1,
        DuskRaid = 2,
        Twilight = 3,
        Custom = 4
    }

    [Header("1-Click Lighting / Mood Preset")]
    public MoodPreset mood = MoodPreset.GoldenHour;
    public Color customTint = Color.white;

    private SpriteRenderer sr;

    private void OnEnable()
    {
        ApplyMood();
    }

    private void OnValidate()
    {
        ApplyMood();
    }

    public void ApplyMood()
    {
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        if (sr == null) return;

        switch (mood)
        {
            case MoodPreset.GoldenHour:
                sr.color = Color.white;
                break;
            case MoodPreset.WarmDawn:
                sr.color = new Color(1.00f, 0.94f, 0.88f, 1f);
                break;
            case MoodPreset.DuskRaid:
                sr.color = new Color(0.84f, 0.68f, 0.64f, 1f);
                break;
            case MoodPreset.Twilight:
                sr.color = new Color(0.64f, 0.70f, 0.88f, 1f);
                break;
            case MoodPreset.Custom:
                sr.color = customTint;
                break;
        }
    }
}