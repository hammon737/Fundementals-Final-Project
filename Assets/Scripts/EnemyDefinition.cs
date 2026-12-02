using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Parallax/Enemy")]
public sealed class EnemyDefinition : ScriptableObject
{
    // Reusable enemy stats and rewards; each battle copies HP into its own runtime state.
    [SerializeField] private string displayName = "Enemy";
    [SerializeField, Min(1)] private int maxHP = 50;
    [SerializeField, Min(0)] private int attack = 8;
    [SerializeField, Min(0)] private int defense = 2;
    [SerializeField, Min(0)] private int experienceReward = 10;
    [SerializeField, Min(0)] private int goldReward = 5;
    [SerializeField, InspectorName("Artwork (GameObject)"), Tooltip("Assign a prefab with a SpriteRenderer. Its sprite takes precedence over the fallback Sprite.")]
    private GameObject artworkObject;
    [SerializeField, InspectorName("Fallback Artwork (Sprite)")]
    private Sprite artwork;
    [SerializeField, Min(0.1f)] private float battleSpriteScale = 1f;
    [SerializeField] private RuntimeAnimatorController battleAnimatorController;
    [SerializeField, Range(0f, 1f)] private float enemySkillUseChance = 0.35f;
    [SerializeField] private SkillDefinition[] skills = Array.Empty<SkillDefinition>();
    [SerializeField] private ItemDefinition[] possibleDrops = Array.Empty<ItemDefinition>();

    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
    // Clamp authored values so battle resolution can rely on sensible stat ranges.
    public int MaxHP => Mathf.Max(1, maxHP);
    public int Attack => Mathf.Max(0, attack);
    public int Defense => Mathf.Max(0, defense);
    public int ExperienceReward => Mathf.Max(0, experienceReward);
    public int GoldReward => Mathf.Max(0, goldReward);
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
    public GameObject ArtworkObject => artworkObject;
    public float BattleSpriteScale => Mathf.Max(0.1f, battleSpriteScale);
    public RuntimeAnimatorController BattleAnimatorController => battleAnimatorController;
    public float EnemySkillUseChance => Mathf.Clamp01(enemySkillUseChance);
    public SkillDefinition[] Skills => skills ?? Array.Empty<SkillDefinition>();
    public ItemDefinition[] PossibleDrops => possibleDrops ?? Array.Empty<ItemDefinition>();

    public float getHP()
    {
        return MaxHP;
    }
}
