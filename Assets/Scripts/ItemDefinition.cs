using UnityEngine;

[CreateAssetMenu(menuName = "Parallax/Item")]
// Stores reusable item category, effect, and effect-strength data.
public sealed class ItemDefinition : ScriptableObject
{
    // Reusable item data; inventory quantities are tracked separately in GameState.
    [SerializeField] private string displayName = "Item";
    [SerializeField] private ItemCategory category = ItemCategory.Consumable;
    [SerializeField] private ItemEffect effect = ItemEffect.HealHP;
    [SerializeField, Min(0)] private int effectAmount = 25;
    [SerializeField] private bool isKeyItem;

    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
    public ItemCategory Category => category;
    public ItemEffect Effect => effect;
    public int EffectAmount => Mathf.Max(0, effectAmount);
    // Treat either the explicit flag or the category as authoritative.
    public bool IsKeyItem => isKeyItem || category == ItemCategory.KeyItem;
}
