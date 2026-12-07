using System;
using System.Collections.Generic;
using UnityEngine;

// Persistent run state for party members, inventory, gold, and experience.
public class GameState : MonoBehaviour
{
    public static GameState Instance { get; private set; }

    [Header("Battle party")]
    [SerializeField] private CharacterDefinition[] partyMembers = Array.Empty<CharacterDefinition>();
    [Header("Battle rewards")]
    [SerializeField] private int startingGold = 100;
    [SerializeField] private ItemDefinition[] startingItems = Array.Empty<ItemDefinition>();
    [SerializeField, Min(0)] private int startingItemQuantity = 3;

    [SerializeField] private List<PartyMemberState> party = new List<PartyMemberState>();
    [SerializeField] private List<InventoryStack> inventory = new List<InventoryStack>();
    [SerializeField] private int gold;

    public IReadOnlyList<PartyMemberState> Party => party;
    public IReadOnlyList<InventoryStack> Inventory => inventory;
    public int Gold => gold;
    public event Action InventoryChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        // Keep the game-wide party and inventory alive when scenes are replaced.
        Instance = this;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
        if (party.Count == 0)
            StartNewGame();
        else if (inventory.Count == 0)
            AddStartingItems();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public void StartNewGame()
    {
        // Reset the run before seeding its starting party, currency, and inventory.
        party.Clear();
        inventory.Clear();
        gold = Mathf.Max(0, startingGold);

        foreach (CharacterDefinition character in partyMembers ?? Array.Empty<CharacterDefinition>())
        {
            if (character != null && party.Count < 4)
                party.Add(new PartyMemberState(character));
        }
        if (party.Count == 0)
            Debug.LogWarning("GameState has no starting characters. Assign CharacterDefinition assets to its battle party.", this);

        AddStartingItems();
        InventoryChanged?.Invoke();
    }

    public void RestorePartyAfterDefeat()
    {
        // Reloading a defeated run must not leave the persistent party unable to enter any battle.
        foreach (PartyMemberState member in party)
        {
            if (member == null || member.Character == null)
                continue;
            member.CurrentHP = member.MaxHP;
            member.CurrentMP = member.MaxMP;
        }
    }

    private void AddStartingItems()
    {
        foreach (ItemDefinition item in startingItems ?? Array.Empty<ItemDefinition>())
        {
            if (item != null && startingItemQuantity > 0)
                AddItem(item, startingItemQuantity);
        }
    }

    public PartyMemberState GetMember(int index)
    {
        return index >= 0 && index < party.Count ? party[index] : null;
    }

    public int GetItemCount(ItemDefinition item)
    {
        InventoryStack stack = FindStack(item);
        return stack == null ? 0 : stack.Quantity;
    }

    public void AddItem(ItemDefinition item, int quantity = 1)
    {
        if (item == null || quantity <= 0)
            return;

        InventoryStack stack = FindStack(item);
        if (stack == null)
            inventory.Add(new InventoryStack(item, quantity));
        else
            stack.Quantity += quantity;
        InventoryChanged?.Invoke();
    }

    public bool TryUseItem(ItemDefinition item, int partyMemberIndex)
    {
        // Validate the target and item before changing either inventory or party state.
        if (item == null || item.IsKeyItem || item.Category != ItemCategory.Consumable)
            return false;

        PartyMemberState member = GetMember(partyMemberIndex);
        InventoryStack stack = FindStack(item);
        if (member == null || !member.IsAlive || stack == null || stack.Quantity <= 0)
            return false;

        int restored;
        switch (item.Effect)
        {
            case ItemEffect.HealHP:
                restored = Mathf.Min(item.EffectAmount, member.MaxHP - member.CurrentHP);
                if (restored <= 0) return false;
                member.CurrentHP += restored;
                break;
            case ItemEffect.RestoreMP:
                restored = Mathf.Min(item.EffectAmount, member.MaxMP - member.CurrentMP);
                if (restored <= 0) return false;
                member.CurrentMP += restored;
                break;
            default:
                return false;
        }

        RemoveItem(item, 1);
        return true;
    }

    public bool TryConsumeStatBoostItem(ItemDefinition item, int partyMemberIndex)
    {
        if (item == null || item.IsKeyItem || item.Category != ItemCategory.Consumable ||
            (item.Effect != ItemEffect.BoostAttack && item.Effect != ItemEffect.BoostDefense) ||
            item.EffectAmount <= 0)
            return false;

        PartyMemberState member = GetMember(partyMemberIndex);
        if (member == null || !member.IsAlive)
            return false;

        return RemoveItem(item, 1);
    }

    private bool RemoveItem(ItemDefinition item, int quantity = 1)
    {
        InventoryStack stack = FindStack(item);
        if (stack == null || quantity <= 0 || stack.Quantity < quantity)
            return false;

        stack.Quantity -= quantity;
        if (stack.Quantity == 0)
            inventory.Remove(stack);
        InventoryChanged?.Invoke();
        return true;
    }

    public void AddGold(int amount)
    {
        if (amount <= 0)
            return;
        gold = Mathf.Min(int.MaxValue - amount, gold) + amount;
    }

    public void AwardExperience(int amount)
    {
        if (amount <= 0)
            return;

        // Carry excess experience forward without changing current HP or MP on level-up.
        foreach (PartyMemberState member in party)
        {
            if (member == null || member.Character == null)
                continue;
            member.Experience += amount;
            while (member.Experience >= ExperienceToNextLevel(member.Level))
            {
                member.Experience -= ExperienceToNextLevel(member.Level);
                member.Level++;
            }
        }
    }

    private InventoryStack FindStack(ItemDefinition item)
    {
        return inventory.Find(stack => stack != null && stack.Item == item);
    }

    private static int ExperienceToNextLevel(int level)
    {
        return Mathf.Max(1, level * 100);
    }
}
