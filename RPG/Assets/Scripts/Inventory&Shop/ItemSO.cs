using UnityEngine;

[CreateAssetMenu(fileName = "NewItem")]
public class ItemSO : ScriptableObject
{
    public string itemName;
    [TextArea]public string itemDescription;
    public Sprite icon;

    public bool isGold;
    public int stackLimit=5;

    [Header("Stats")]
    public int currentHealth;
    public int maxHealth;
    public int speed;
    public int damage;
    
    public int[] StatsArray => new int[] { currentHealth, maxHealth, speed, damage };

    [Header("Temporary Stats")]
    public float duration;
}
