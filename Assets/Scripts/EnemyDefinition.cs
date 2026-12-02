using System;
using UnityEngine;

// A reusable, inspector-authored enemy profile stored as a ScriptableObject.
[CreateAssetMenu(menuName = "Parallax/Enemy")]
public sealed class EnemyDefinition : ScriptableObject
{
    // Identity and combat stats. These values define the enemy template; battle
    // encounters keep and modify their own HP so the asset remains reusable.
    [SerializeField] private string displayName = "Enemy";
    [SerializeField, Min(1)] private int maxHP = 50;
    [SerializeField, Min(0)] private int attack = 8;
    [SerializeField, Min(0)] private int defense = 2;
    [SerializeField, Min(0)] private int experienceReward = 10;
    [SerializeField, Min(0)] private int goldReward = 5;

    // Prefer an artwork prefab because it can provide animation or a nested
    // SpriteRenderer. The direct sprite remains available as a simple fallback.
    [SerializeField, InspectorName("Artwork (GameObject)"), Tooltip("Assign a prefab with a SpriteRenderer. Its sprite takes precedence over the fallback Sprite.")]
    private GameObject artworkObject;
    [SerializeField, InspectorName("Fallback Artwork (Sprite)")]
    private Sprite artwork;
    [SerializeField, Min(0.1f)] private float battleSpriteScale = 1f;
    [SerializeField] private RuntimeAnimatorController battleAnimatorController;

    // Controls enemy AI variety while empty arrays keep definitions safe for
    // encounters that do not grant skills or item drops.
    [SerializeField, Range(0f, 1f)] private float enemySkillUseChance = 0.35f;
    [SerializeField] private SkillDefinition[] skills = Array.Empty<SkillDefinition>();
    [SerializeField] private ItemDefinition[] possibleDrops = Array.Empty<ItemDefinition>();

    // Use the asset name as a stable fallback when no player-facing name is set.
    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;

    // Sanitise serialized values at read time, including assets edited outside
    // Unity's constrained field ranges.
    public int MaxHP => Mathf.Max(1, maxHP);
    public int Attack => Mathf.Max(0, attack);
    public int Defense => Mathf.Max(0, defense);
    public int ExperienceReward => Mathf.Max(0, experienceReward);
    public int GoldReward => Mathf.Max(0, goldReward);

    // Resolve artwork from the prefab first, then fall back to the standalone
    // sprite. Warn once for this asset when the configured prefab is incomplete.
    public Sprite Artwork
    {
        get
        {
            if (artworkObject == null)
                return artwork;

            SpriteRenderer spriteRenderer = artworkObject.GetComponentInChildren<SpriteRenderer>(true);
            if (spriteRenderer == null || spriteRenderer.sprite == null)
            {
                Debug.LogWarning("Enemy definition '" + name + "' has an artwork GameObject without a SpriteRenderer sprite.", this);
                return null;
            }

            return spriteRenderer.sprite;
        }
    }

    // Expose presentation data separately because instantiating the prefab may
    // preserve components or animation state that a Sprite alone cannot provide.
    public GameObject ArtworkObject => artworkObject;
    public float BattleSpriteScale => Mathf.Max(0.1f, battleSpriteScale);
    public RuntimeAnimatorController BattleAnimatorController => battleAnimatorController;

    // Guarantee valid AI and collection data even if a definition is corrupted
    // or deserialized with a null array.
    public float EnemySkillUseChance => Mathf.Clamp01(enemySkillUseChance);
    public SkillDefinition[] Skills => skills ?? Array.Empty<SkillDefinition>();
    public ItemDefinition[] PossibleDrops => possibleDrops ?? Array.Empty<ItemDefinition>();

    // Return this template's starting HP for systems that initialize a battle
    // copy rather than mutating the ScriptableObject itself.
    public float getHP()
    {
        return MaxHP;
    }
}
