using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public class HomeDioramaSpriteAnimator : MonoBehaviour
{
    public Sprite[] frames;
    public float fps = 7f;
    public float startTimeOffset = 0f;

    private SpriteRenderer sr;
    private float timer;
    private int index;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        timer = startTimeOffset;
        if (frames != null && frames.Length > 0 && sr != null)
        {
            index = Mathf.Abs(Mathf.FloorToInt(startTimeOffset * Mathf.Max(1f, fps))) % frames.Length;
            sr.sprite = frames[index];
        }
    }

    private void Update()
    {
        if (sr == null || frames == null || frames.Length <= 1) return;

        float safeFps = Mathf.Max(0.5f, fps);
        timer += Time.unscaledDeltaTime * safeFps;
        if (timer >= 1f)
        {
            int steps = Mathf.FloorToInt(timer);
            timer -= steps;
            index = (index + steps) % frames.Length;
            if (frames[index] != null)
                sr.sprite = frames[index];
        }
    }
}