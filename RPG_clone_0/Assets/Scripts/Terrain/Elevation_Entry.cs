using UnityEngine;

public class ElevationController : MonoBehaviour
{
    private void Start()
    {
        if (playerSprite == null)
        {
            GameObject player = GameObject.Find("BlueWarrior");
            if (player != null)
            {
                playerSprite = player.GetComponentInChildren<SpriteRenderer>();
                Debug.Log("Assigned SpriteRenderer from BlueWarrior: " + playerSprite.name);
            }
            else
            {
                Debug.LogWarning("BlueWarrior not found in scene.");
            }
        }
    }

    public static ElevationController Instance;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
            Destroy(gameObject);
    }

    public static int mountainLevel = 0;

    [Header("Boundary Colliders")]
    public Collider2D[] outerBoundaryColliders;
    public Collider2D[] middleBoundaryColliders;
    public Collider2D[] innerBoundaryColliders;

    [Header("Mountain Colliders")]
    public Collider2D[] outermountainColliders;
    public Collider2D[] middlemountainColliders;
    public Collider2D[] innermountainColliders;

    [Header("Player Visuals")]
    public SpriteRenderer playerSprite;
    public SpriteRenderer[] enemySprite;
    public SpriteRenderer arrowSprite;

    public int baseSortingOrder = 9;

    private int outerCount = 0;
    private int middleCount = 0;
    private int innerCount = 0;

    public void OnZoneTriggered(Relay.ZoneType zone)
    {
        switch (zone)
        {
            case Relay.ZoneType.Outer:
                outerCount++;
                ToggleZone(outerBoundaryColliders, outermountainColliders, outerCount, "Outer", 10);
                break;

            case Relay.ZoneType.Middle:
                middleCount++;
                ToggleZone(middleBoundaryColliders, middlemountainColliders, middleCount, "Middle", 12);
                break;

            case Relay.ZoneType.Inner:
                innerCount++;
                ToggleZone(innerBoundaryColliders, innermountainColliders, innerCount, "Inner", 14);
                break;
        }
    }

    private void ToggleZone(Collider2D[] boundaries, Collider2D[] mountains, int count, string label, int level)
    {
        bool boundaryState = count % 2 == 1; // ON for odd entries
        bool mountainState = !boundaryState;

        foreach (var col in boundaries)
            col.enabled = boundaryState;

        foreach (var col in mountains)
            col.enabled = mountainState;

        // Adjust mountainLevel based on toggle state
        mountainLevel = boundaryState ? level : GetLowerActiveLevel(level);
        UpdatePlayerSorting();

        Debug.Log($"{label} zone triggered {count} times. Boundaries: {(boundaryState ? "ON" : "OFF")}, Mountains: {(mountainState ? "ON" : "OFF")}, Level: {mountainLevel}");
    }

    private void UpdatePlayerSorting()
    {
        if (playerSprite != null)
        {
            playerSprite.sortingOrder = mountainLevel;
            Debug.Log("Player sorting order set to: " + playerSprite.sortingOrder);
        }
        
        if (arrowSprite != null)
            arrowSprite.sortingOrder = mountainLevel;
    }

    public void UpdateEnemySorting()
    {
        foreach (var enemy in enemySprite)
        {
            if (enemy != null)
                enemy.sortingOrder = mountainLevel;
        }
        Debug.Log("Enemy sorting updated to mountain level: " + mountainLevel);
    }


    private int GetLowerActiveLevel(int currentLevel)
    {
        // Check which lower zone is still active
        if (currentLevel == 14 && middleCount % 2 == 1) return 12;
        if (currentLevel >= 12 && outerCount % 2 == 1) return 10;
        return 9; // Default to base if no lower zones are active
    }

}
