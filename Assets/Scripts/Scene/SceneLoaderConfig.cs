using TMPro;
using UnityEngine;

[CreateAssetMenu(fileName = "SceneLoaderConfig", menuName = "Hero Chronicles/Scene Loader Config")]
public class SceneLoaderConfig : ScriptableObject
{
    public const string ResourcePath = "SceneLoaderConfig";

    [Header("Editable Game Title (Change Here Anytime)")]
    public string gameTitle = "HERO CHRONICLES";
    public string gameSubtitle = "ISLANDS OF THE FALLEN KEEP";

    [Header("Running Swordsman Loader (Warrior_Run.png Frames)")]
    public Sprite[] runnerFrames;
    public float runnerFps = 11f;

    [Header("Authentic In-Game UI Sprites")]
    public Sprite trackFrameSprite;
    public Sprite bannerBarSprite;
    public TMP_FontAsset titleFont;
    public Material outlineMaterial;

    private static SceneLoaderConfig cached;

    public static SceneLoaderConfig Load()
    {
        if (cached != null) return cached;
        cached = Resources.Load<SceneLoaderConfig>(ResourcePath);
        return cached;
    }
}