// Effects an ability can apply during combat.
public enum SkillEffect
{
    HealParty,
    DamageEnemy,
    BoostStats,
    DamageParty,
    DamageAllParty,
    HealSelf,
    SetAllPartyHPToOne
}

// Broad inventory grouping used to decide how an item can be used.
public enum ItemCategory
{
    Consumable,
    KeyItem,
    Material
}

// Outcomes supported by usable item definitions.
public enum ItemEffect
{
    None,
    HealHP,
    RestoreMP,
    BoostAttack,
    BoostDefense
}
