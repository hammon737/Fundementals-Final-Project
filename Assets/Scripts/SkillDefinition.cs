using UnityEngine;

[CreateAssetMenu(menuName = "Parallax/Skill")]
// Stores reusable party and enemy skill behavior and targeting metadata.
public sealed class SkillDefinition : ScriptableObject
{
    // Shared ability data used by both party spell menus and enemy turns.
    [SerializeField] private string displayName = "Skill";
    [SerializeField, Min(0)] private int mpCost = 5;
    [SerializeField] private SkillEffect effect = SkillEffect.DamageEnemy;
    [SerializeField, Min(0), Tooltip("Enemy damage skills use a percent of the enemy's stat-scaled power; HealSelf uses a percent of max HP.")]
    private int power = 10;
    [SerializeField, Min(0f), Tooltip("Relative weight when enemies randomly select this skill; lower values make it less likely.")]
    private float enemySelectionWeight = 1f;

    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
    // Clamp authored values so MP costs and effect power are never negative.
    public int MPCost => Mathf.Max(0, mpCost);
    public SkillEffect Effect => effect;
    public int Power => Mathf.Max(0, power);
    public float EnemySelectionWeight => Mathf.Max(0f, enemySelectionWeight);
}
