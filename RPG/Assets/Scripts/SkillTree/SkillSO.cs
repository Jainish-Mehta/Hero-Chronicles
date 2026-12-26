using UnityEngine;

public enum SkillCategory
{
    MaxHealth,
    BrokenHeart,
    Poison,
    FireMagic,
    IceMagic,
    ThunderMagic,
    UnlockBow,
    UnlockSpear
}

[CreateAssetMenu(fileName = "NewSkill", menuName = "SkillTree/Skill")]
public class SkillSO : ScriptableObject
{
    public string skillName;
    public SkillCategory category;
    public int maxLevel;
    public Sprite skillIcon;
}