using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "NewItem")]
public class ItemSO : ScriptableObject
{
    public string itemName;
    [TextArea] public string itemDescription;
    public Sprite icon;

    public bool isUsable = true;
    public bool isGold;
    public int stackLimit = 5;

    [Header("Stats")]
    public int currentHealth;
    public int maxHealth;
    public int speed;
    public int damage;

    [Header("Temporary Stats")]
    public float duration;

    // Dictionary for clean stat access
    public Dictionary<string, int> StatsDict => new Dictionary<string, int>
    {
        { "Current Health", currentHealth },
        { "Max Health", maxHealth },
        { "Speed", speed },
        { "Damage", damage }
    };
}
