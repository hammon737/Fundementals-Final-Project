using UnityEngine;

[CreateAssetMenu(menuName = "Parallax/Skill")]
public sealed class SkillDefinition : ScriptableObject
{
    // Shared ability data used to populate the current party member's spell menu.
    [SerializeField] private string displayName = "Skill";
    [SerializeField, Min(0)] private int mpCost = 5;
    [SerializeField] private SkillEffect effect = SkillEffect.DamageEnemy;
    [SerializeField, Min(0)] private int power = 10;

    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
    // Clamp authored values so MP costs and effect power are never negative.
    public int MPCost => Mathf.Max(0, mpCost);
    public SkillEffect Effect => effect;
    public int Power => Mathf.Max(0, power);
}
