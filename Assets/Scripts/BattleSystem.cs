using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using TMPro;
using UnityEngine.SceneManagement;

// Owns battle state, turn resolution, runtime combat UI, transitions, and rewards.
public class BattleSystem : MonoBehaviour
{
    // Enemy HP is copied from its definition for each encounter, rather than stored on the shared asset.
    public sealed class EnemyState
    {
        public EnemyDefinition Definition;
        public int HP;
    }

    private sealed class EnemyUI
    {
        // Runtime enemy stage and health-bar controls for one encounter slot.
        public GameObject root;
        public Image battleSprite;
        public RectTransform battleSpriteRoot;
        public Animator battleAnimator;
        public GameObject artworkInstance;
        public SpriteRenderer artworkSource;
        public SpriteRenderer[] artworkRenderers;
        public FinalBossPhases finalBossPhases;
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI hpText;
        public Image hpFill;
    }

    private sealed class PartyMemberUI
    {
        // Runtime status card and on-stage sprite controls for one party member.
        public GameObject root;
        public Image background;
        public Outline outline;
        public TextMeshProUGUI turnIndicator;
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI statsText;
        public TextMeshProUGUI hpText;
        public TextMeshProUGUI mpText;
        public Image hpFill;
        public Image mpFill;
        public Image battleSprite;
        public RectTransform battleSpriteRoot;
        public Animator battleAnimator;
        public Vector2 battleSpriteTarget;
    }

    [SerializeField] private GameState gameState;
    [SerializeField] private float actionDelay = 0.6f;
    [SerializeField, Min(0.1f)] private float transitionDuration = 0.8f;
    // Start the revealed battle slightly enlarged, then settle to its normal overlay size.
    [SerializeField, Range(1f, 1.5f)] private float transitionZoomScale = 1.12f;
    [SerializeField] private Sprite defaultBattleRoomBackground;
    [SerializeField] private TMP_FontAsset battleOptionsFont;
    [SerializeField] private TMP_FontAsset statusFont;

    private TMP_FontAsset commandArrowFont;
    readonly List<EnemyState> enemies = new List<EnemyState>();
    readonly List<EnemyUI> enemyRows = new List<EnemyUI>();
    readonly List<PartyMemberUI> partyRows = new List<PartyMemberUI>();
    readonly List<Button> spellButtons = new List<Button>();
    readonly List<Image> spellBackgrounds = new List<Image>();
    readonly List<TextMeshProUGUI> spellIndicators = new List<TextMeshProUGUI>();
    readonly List<Button> targetButtons = new List<Button>();
    readonly List<Image> targetBackgrounds = new List<Image>();
    readonly List<TextMeshProUGUI> targetIndicators = new List<TextMeshProUGUI>();
    readonly Dictionary<PartyMemberState, int> attackStatBoosts = new Dictionary<PartyMemberState, int>();
    readonly Dictionary<PartyMemberState, int> defenseStatBoosts = new Dictionary<PartyMemberState, int>();
    // These references are cached so combat updates can refresh the runtime-built HUD without searching it.
    Canvas battleCanvas;
    GameObject battlePanel;
    Image roomBackgroundImage;
    Image transitionCurtain;
    Transform enemyListRoot;
    Transform partyStatusRoot;
    GameObject spellMenuRoot;
    TextMeshProUGUI spellMenuTitle;
    GameObject targetMenuRoot;
    TextMeshProUGUI targetMenuTitle;
    TextMeshProUGUI controlsText;
    TextMeshProUGUI messageText;
    readonly Button[] actionButtons = new Button[5];
    readonly Image[] actionBackgrounds = new Image[5];
    readonly TextMeshProUGUI[] actionIndicators = new TextMeshProUGUI[5];
    int selectedActionIndex;
    bool isBattleActive;
    bool isResolvingTurn;
    bool isTransitioning;
    bool isSpellMenuOpen;
    bool isTargetMenuOpen;
    bool returnToSpellMenuAfterTarget;
    bool defending;
    int currentMemberIndex;
    int actionsThisRound;
    int selectedSpellIndex;
    int selectedTargetIndex;
    System.Action<EnemyState> pendingEnemyTargetAction;

    private static readonly string[] ActionLabels = { "Attack", "Skill", "Item", "Defend", "Flee" };
    private const float BattleResultDisplayDelay = 2.5f;
    private const float FinalBossDefeatDisplayDelay = 6f;

    public event System.Action BattleClosed;

    public bool IsBattleActive => isBattleActive || isTransitioning || (battlePanel != null && battlePanel.activeSelf);
    public bool LastBattleWasVictory { get; private set; }

    private void Awake()
    {
        if (GameState.Instance != null)
            gameState = GameState.Instance;
        else if (gameState == null)
            gameState = FindAnyObjectByType<GameState>();
        commandArrowFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        if (commandArrowFont == null)
            Debug.LogError("BattleSystem could not load the Liberation Sans font for command arrows.", this);
        // Create the reusable HUD before a trigger can ask this component to start combat.
        BuildUI();
        battlePanel.SetActive(false);
    }

    private void Update()
    {
        if (!isBattleActive || isResolvingTurn || isTransitioning)
            return;

        // Target and spell menus handle their own navigation before the main action menu.
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;
        if (isTargetMenuOpen)
        {
            if (keyboard.escapeKey.wasPressedThisFrame || keyboard.backspaceKey.wasPressedThisFrame)
                CloseEnemyTargetMenu(true);
            else HandleChoiceInput(keyboard, targetButtons, ref selectedTargetIndex, RefreshTargetSelection);
            return;
        }
        if (isSpellMenuOpen)
        {
            if (keyboard.escapeKey.wasPressedThisFrame || keyboard.backspaceKey.wasPressedThisFrame)
                CloseSpellMenu();
            else HandleChoiceInput(keyboard, spellButtons, ref selectedSpellIndex, RefreshSpellSelection);
            return;
        }
        if (IsChoiceInput(keyboard))
            HandleChoiceInput(keyboard, actionButtons, ref selectedActionIndex, RefreshActionSelection);
        else if (keyboard.digit1Key.wasPressedThisFrame) Attack();
        else if (keyboard.digit2Key.wasPressedThisFrame) UseSkill();
        else if (keyboard.digit3Key.wasPressedThisFrame) UseItem();
        else if (keyboard.digit4Key.wasPressedThisFrame) Defend();
        else if (keyboard.digit5Key.wasPressedThisFrame) Flee();
    }

    private void LateUpdate()
    {
        foreach (EnemyUI row in enemyRows)
        {
            if (row.artworkSource == null)
                continue;

            foreach (SpriteRenderer renderer in row.artworkRenderers)
                renderer.enabled = false;

            Sprite animatedSprite = row.artworkSource.sprite;
            if (row.battleSprite.sprite != animatedSprite)
            {
                row.battleSprite.sprite = animatedSprite;
                row.battleSprite.enabled = animatedSprite != null;
                row.battleSprite.preserveAspect = animatedSprite != null;
            }
        }
    }

    public bool StartBattle(EnemyDefinition[] encounterEnemies)
    {
        return StartBattle(encounterEnemies, null);
    }

    public bool StartBattle(EnemyDefinition[] encounterEnemies, Sprite battleRoomBackground)
    {
        if (isBattleActive || isTransitioning || (battlePanel != null && battlePanel.activeSelf))
            return false;
        DialogueSystem dialogueSystem = FindAnyObjectByType<DialogueSystem>();
        if (dialogueSystem != null)
            dialogueSystem.Close();
        if (GameState.Instance != null)
            gameState = GameState.Instance;
        else if (gameState == null)
            gameState = FindAnyObjectByType<GameState>();
        if (gameState == null || encounterEnemies == null || encounterEnemies.Length == 0)
        {
            Debug.LogError("A GameState and at least one enemy are required to start a battle.", this);
            return false;
        }

        // Reset encounter-only state and copy valid enemy definitions into mutable battle records.
        enemies.Clear();
        foreach (EnemyDefinition definition in encounterEnemies)
        {
            if (definition != null)
                enemies.Add(new EnemyState { Definition = definition, HP = definition.MaxHP });
        }
        bool hasLivingParty = false;
        foreach (PartyMemberState member in gameState.Party)
            hasLivingParty |= member != null && member.IsAlive;
        if (enemies.Count == 0 || !hasLivingParty)
        {
            Debug.LogWarning("Battle could not start because there are no valid enemies or living party members.", this);
            return false;
        }

        isBattleActive = true;
        LastBattleWasVictory = false;
        isResolvingTurn = false;
        isTransitioning = true;
        defending = false;
        attackStatBoosts.Clear();
        defenseStatBoosts.Clear();
        currentMemberIndex = 0;
        actionsThisRound = 0;
        selectedActionIndex = 0;
        // Defer encounter-specific UI work until the field is hidden by the transition flash.
        StartCoroutine(TransitionIntoBattle(battleRoomBackground));
        return true;
    }

    public void Attack()
    {
        if (!CanAct()) return;
        if (enemies.Find(enemy => enemy.HP > 0) == null)
            return;

        // Attacks need a living target, so damage is resolved only after target selection.
        OpenEnemyTargetMenu(ResolveAttack, false);
    }

    private void ResolveAttack(EnemyState target)
    {
        if (!CanAct() || target == null || target.HP <= 0) return;
        PartyMemberState attacker = GetNextLivingMember();
        if (attacker == null) return;

        int damage = Mathf.Max(1, GetEffectiveAttackPower(attacker) - target.Definition.Defense);
        target.HP = Mathf.Max(0, target.HP - damage);
        SetMessage(attacker.Character.DisplayName + " attacks " + target.Definition.DisplayName + " for " + damage + " damage.");
        StartCoroutine(AnimateAttack(GetPartyActor(attacker), GetEnemyActor(target), false));
        RefreshUI();
        if (AllEnemiesDefeated())
        {
            FinishBattle(true);
            return;
        }
        CompletePartyAction();
    }

    public void Defend()
    {
        if (!CanAct()) return;
        // Defending reduces incoming damage for the next enemy phase.
        defending = true;
        PartyMemberState member = GetNextLivingMember();
        SetMessage((member != null ? member.Character.DisplayName : "The party") + " braces for the next attack.");
        CompletePartyAction();
    }

    public void UseItem()
    {
        if (!CanAct()) return;
        // Pick the first useful consumable and a suitable party member automatically.
        ItemDefinition usableItem = FindUsefulItem(out PartyMemberState target);
        bool boostsAttack = usableItem != null && usableItem.Effect == ItemEffect.BoostAttack;
        bool boostsDefense = usableItem != null && usableItem.Effect == ItemEffect.BoostDefense;
        if (target == null || usableItem == null)
        {
            SetMessage("There is no usable item.");
            RefreshUI();
            return;
        }

        int targetIndex = FindPartyMemberIndex(target);
        bool itemUsed = boostsAttack || boostsDefense
            ? gameState.TryConsumeStatBoostItem(usableItem, targetIndex)
            : gameState.TryUseItem(usableItem, targetIndex);
        if (!itemUsed)
        {
            SetMessage("There is no usable item.");
            RefreshUI();
            return;
        }

        if (boostsAttack)
            AddStatBoost(attackStatBoosts, target, usableItem.EffectAmount);
        else if (boostsDefense)
            AddStatBoost(defenseStatBoosts, target, usableItem.EffectAmount);

        GetNextLivingMember();
        string message = target.Character.DisplayName + " uses " + usableItem.DisplayName + ".";
        if (boostsAttack)
            message = target.Character.DisplayName + " uses " + usableItem.DisplayName + " to boost ATK by " + usableItem.EffectAmount + ".";
        else if (boostsDefense)
            message = target.Character.DisplayName + " uses " + usableItem.DisplayName + " to boost DEF by " + usableItem.EffectAmount + ".";
        SetMessage(message);
        CompletePartyAction();
    }

    public void UseSkill()
    {
        if (!CanAct()) return;
        // Only offer the acting member's assigned skills in the spell menu.
        PartyMemberState user = GetCurrentLivingMember();
        if (user == null) return;
        List<SkillDefinition> skills = new List<SkillDefinition>();
        foreach (SkillDefinition candidate in user.Character.Skills)
        {
            if (candidate != null &&
                (candidate.Effect == SkillEffect.DamageEnemy ||
                 candidate.Effect == SkillEffect.HealParty ||
                 candidate.Effect == SkillEffect.BoostStats))
                skills.Add(candidate);
        }
        if (skills.Count == 0)
        {
            SetMessage(user.Character.DisplayName + " has no spells.");
            RefreshUI();
            return;
        }

        OpenSpellMenu(user, skills);
    }

    private void CastSkill(SkillDefinition skill, EnemyState damageTarget = null, PartyMemberState healingTarget = null)
    {
        if (!CanAct() || skill == null) return;
        // Validate resources and targets before consuming MP or applying a skill effect.
        PartyMemberState user = GetCurrentLivingMember();
        if (user == null || user.CurrentMP < skill.MPCost)
        {
            SetMessage(user != null ? user.Character.DisplayName + " does not have enough MP." : "No party member can cast a spell.");
            CloseSpellMenu();
            RefreshUI();
            return;
        }

        if (skill.Effect == SkillEffect.DamageEnemy)
        {
            if (damageTarget == null || damageTarget.HP <= 0)
            {
                SetMessage("That enemy is no longer a valid target.");
                CloseSpellMenu();
                RefreshUI();
                return;
            }
        }
        else if (skill.Effect == SkillEffect.HealParty)
        {
            if (healingTarget == null || !healingTarget.IsAlive || healingTarget.CurrentHP >= healingTarget.MaxHP)
            {
                SetMessage("No party member needs healing.");
                CloseSpellMenu();
                RefreshUI();
                return;
            }
        }
        CloseSpellMenu();
        GetNextLivingMember();
        if (skill.Effect == SkillEffect.DamageEnemy)
        {
            int standardDamage = Mathf.Max(1, GetEffectiveAttackPower(user) - damageTarget.Definition.Defense);
            int scaledDamage = Mathf.RoundToInt(skill.Power * 1.5f);
            int damage = Mathf.Max(standardDamage + 1, scaledDamage - damageTarget.Definition.Defense);
            damageTarget.HP = Mathf.Max(0, damageTarget.HP - damage);
            SetMessage(user.Character.DisplayName + " uses " + skill.DisplayName + " for " + damage + " damage.");
            StartCoroutine(AnimateAttack(GetPartyActor(user), GetEnemyActor(damageTarget), true));
        }
        else if (skill.Effect == SkillEffect.HealParty)
        {
            int restored = Mathf.Min(skill.Power, healingTarget.MaxHP - healingTarget.CurrentHP);
            healingTarget.CurrentHP += restored;
            SetMessage(user.Character.DisplayName + " uses " + skill.DisplayName + " on " +
                       healingTarget.Character.DisplayName + " to restore " + restored + " HP.");
        }
        else if (skill.Effect == SkillEffect.BoostStats)
        {
            AddStatBoost(attackStatBoosts, user, skill.Power);
            AddStatBoost(defenseStatBoosts, user, skill.Power);
            SetMessage(user.Character.DisplayName + " uses " + skill.DisplayName + " to boost ATK and DEF by " + skill.Power + ".");
        }
        user.CurrentMP -= skill.MPCost;
        RefreshUI();
        if (AllEnemiesDefeated())
        {
            FinishBattle(true);
            return;
        }
        CompletePartyAction();
    }

    public void Flee()
    {
        if (!CanAct()) return;
        if (IsUnescapableBossEncounter())
        {
            SetMessage("You cannot run now!");
            return;
        }

        // Escape is a coin flip; failure consumes the party's action and triggers the enemy phase.
        if (Random.value < 0.5f)
        {
            isBattleActive = false;
            SetButtons(false);
            SetMessage("The party escaped.");
            StartCoroutine(CloseBattleAfterDelay());
            return;
        }

        SetMessage("The escape attempt failed!");
        GetNextLivingMember();
        CompletePartyAction();
    }

    private IEnumerator EnemyTurn()
    {
        // Each surviving enemy acts once, sometimes using one of its authored skills.
        isResolvingTurn = true;
        SetButtons(false);
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, actionDelay));

        List<EnemyState> livingEnemies = enemies.FindAll(enemy => enemy.HP > 0);
        foreach (EnemyState enemy in livingEnemies)
        {
            if (AllPartyDefeated())
            {
                FinishBattle(false);
                yield break;
            }

            SkillDefinition skill = ChooseEnemySkill(enemy);
            if (skill != null)
            {
                UseEnemySkill(enemy, skill);
            }
            else
            {
                PartyMemberState target = FindRandomLivingMember();
                if (target == null)
                {
                    FinishBattle(false);
                    yield break;
                }

                int rawDamage = Mathf.Max(1, enemy.Definition.Attack - GetEffectiveDefensePower(target));
                int damage = defending ? Mathf.Max(1, rawDamage / 2) : rawDamage;
                int appliedDamage = target.TakeDamage(damage);
                StartCoroutine(AnimateAttack(GetEnemyActor(enemy), GetPartyActor(target), false));
                SetMessage(enemy.Definition.DisplayName + " hits " + target.Character.DisplayName + " for " + appliedDamage + " damage.");
            }

            RefreshUI();
            if (AllPartyDefeated())
            {
                FinishBattle(false);
                yield break;
            }
            yield return new WaitForSecondsRealtime(Mathf.Max(0f, actionDelay));
        }

        defending = false;
        isResolvingTurn = false;
        currentMemberIndex = FindNextLivingMemberIndex(currentMemberIndex);
        actionsThisRound = 0;
        if (AllPartyDefeated())
        {
            FinishBattle(false);
            yield break;
        }

        SetMessage("Choose the next party action.");
        RefreshUI();
    }

    private SkillDefinition ChooseEnemySkill(EnemyState enemy)
    {
        if (enemy.Definition.Skills.Length == 0 ||
            Random.value >= enemy.Definition.EnemySkillUseChance)
            return null;

        List<SkillDefinition> usableSkills = new List<SkillDefinition>();
        foreach (SkillDefinition skill in enemy.Definition.Skills)
        {
            if (skill == null)
                continue;

            if (skill.Effect == SkillEffect.HealSelf)
            {
                if (enemy.HP < enemy.Definition.MaxHP)
                    usableSkills.Add(skill);
            }
            else if (skill.Effect == SkillEffect.DamageParty ||
                     skill.Effect == SkillEffect.DamageAllParty)
            {
                usableSkills.Add(skill);
            }
            else if (skill.Effect == SkillEffect.SetAllPartyHPToOne)
            {
                foreach (PartyMemberState member in gameState.Party)
                {
                    if (member != null && member.IsAlive && member.CurrentHP > 1)
                    {
                        usableSkills.Add(skill);
                        break;
                    }
                }
            }
        }

        float totalWeight = 0f;
        SkillDefinition lastSelectableSkill = null;
        foreach (SkillDefinition skill in usableSkills)
        {
            if (skill.EnemySelectionWeight <= 0f)
                continue;

            totalWeight += skill.EnemySelectionWeight;
            lastSelectableSkill = skill;
        }

        if (lastSelectableSkill == null)
            return null;

        float selection = Random.value * totalWeight;
        foreach (SkillDefinition skill in usableSkills)
        {
            if (skill.EnemySelectionWeight <= 0f)
                continue;

            selection -= skill.EnemySelectionWeight;
            if (selection < 0f)
                return skill;
        }

        return lastSelectableSkill;
    }

    private void UseEnemySkill(EnemyState enemy, SkillDefinition skill)
    {
        if (skill.Effect == SkillEffect.SetAllPartyHPToOne)
        {
            PartyMemberState firstTarget = null;
            foreach (PartyMemberState member in gameState.Party)
            {
                if (member == null || !member.IsAlive)
                    continue;

                member.CurrentHP = 1;
                if (firstTarget == null)
                    firstTarget = member;
            }

            if (firstTarget != null)
                StartCoroutine(AnimateAttack(GetEnemyActor(enemy), GetPartyActor(firstTarget), true));
            SetMessage(enemy.Definition.DisplayName + " uses " + skill.DisplayName +
                       " and reduces all living party members to 1 HP.");
            return;
        }

        if (skill.Effect == SkillEffect.HealSelf)
        {
            int healAmount = Mathf.Max(1, Mathf.RoundToInt(enemy.Definition.MaxHP * skill.Power / 100f));
            int restored = Mathf.Min(healAmount, enemy.Definition.MaxHP - enemy.HP);
            enemy.HP += restored;
            SetMessage(enemy.Definition.DisplayName + " uses " + skill.DisplayName + " and restores " + restored + " HP.");
            return;
        }

        if (skill.Effect == SkillEffect.DamageParty)
        {
            PartyMemberState target = FindRandomLivingMember();
            if (target == null)
                return;

            int damage = ApplyEnemySkillDamage(enemy, skill, target);
            StartCoroutine(AnimateAttack(GetEnemyActor(enemy), GetPartyActor(target), true));
            SetMessage(enemy.Definition.DisplayName + " uses " + skill.DisplayName + " on " +
                       target.Character.DisplayName + " for " + damage + " damage.");
            return;
        }

        if (skill.Effect == SkillEffect.DamageAllParty)
        {
            int totalDamage = 0;
            PartyMemberState firstTarget = null;
            foreach (PartyMemberState target in gameState.Party)
            {
                if (target == null || !target.IsAlive)
                    continue;

                if (firstTarget == null)
                    firstTarget = target;
                totalDamage += ApplyEnemySkillDamage(enemy, skill, target);
            }

            if (firstTarget != null)
                StartCoroutine(AnimateAttack(GetEnemyActor(enemy), GetPartyActor(firstTarget), true));
            SetMessage(enemy.Definition.DisplayName + " uses " + skill.DisplayName +
                       " against the party for " + totalDamage + " total damage.");
        }
    }

    private int ApplyEnemySkillDamage(EnemyState enemy, SkillDefinition skill, PartyMemberState target)
    {
        int scaledEnemyPower = enemy.Definition.Attack +
                               Mathf.CeilToInt(enemy.Definition.MaxHP * 0.01f);
        int rawDamage = Mathf.Max(1, Mathf.RoundToInt(scaledEnemyPower * skill.Power / 100f));
        int damage = Mathf.Max(1, rawDamage - GetEffectiveDefensePower(target));
        if (defending)
            damage = Mathf.Max(1, damage / 2);
        return target.TakeDamage(damage);
    }

    private void FinishBattle(bool victory)
    {
        isResolvingTurn = false;
        isBattleActive = false;
        LastBattleWasVictory = victory;
        SetButtons(false);
        if (victory)
        {
            // Only victories grant rewards; each possible drop is rolled independently.
            int experience = 0;
            int gold = 0;
            List<string> droppedItems = new List<string>();
            foreach (EnemyState enemy in enemies)
            {
                experience += enemy.Definition.ExperienceReward;
                gold += enemy.Definition.GoldReward;
                foreach (ItemDefinition drop in enemy.Definition.PossibleDrops)
                {
                    if (drop != null && Random.value < 0.25f)
                    {
                        gameState.AddItem(drop);
                        droppedItems.Add(drop.DisplayName);
                    }
                }
            }
            gameState.AwardExperience(experience);
            gameState.AddGold(gold);
            string rewardMessage = "Victory! Gained " + experience + " EXP and " + gold + " gold.";
            if (droppedItems.Count > 0)
                rewardMessage += "\nAdded to inventory: " + string.Join(", ", droppedItems);
            SetMessage(rewardMessage);
        }
        else
        {
            SetMessage("The party has been defeated.");
        }
        RefreshUI();
        StartCoroutine(CloseBattleAfterDelay(victory && HasDefeatedFinalBoss(), !victory));
    }

    private IEnumerator CloseBattleAfterDelay(bool finalBossDefeated = false, bool loadGameOver = false)
    {
        if (loadGameOver)
        {
            yield return new WaitForSecondsRealtime(BattleResultDisplayDelay);
            if (gameState != null)
                gameState.RestorePartyAfterDefeat();
            BattleClosed?.Invoke();
            if (battlePanel != null)
                battlePanel.SetActive(false);
            if (transitionCurtain != null)
                transitionCurtain.gameObject.SetActive(false);
            isTransitioning = false;
            SceneManager.LoadScene("GameOver");
            yield break;
        }

        // The slowed final-boss defeat clip and its phase transition need extra playback time.
        float displayDelay = finalBossDefeated
            ? FinalBossDefeatDisplayDelay
            : BattleResultDisplayDelay;
        yield return new WaitForSecondsRealtime(displayDelay);
        if (battlePanel != null && !isBattleActive)
            yield return TransitionOutOfBattle();
    }

    private bool CanAct()
    {
        // Lock all commands while the encounter is starting, resolving, or closing.
        return isBattleActive && !isResolvingTurn && !isTransitioning;
    }

    private PartyMemberState GetNextLivingMember()
    {
        // Advance the turn pointer past the current actor; lookup skips anyone already down.
        PartyMemberState member = GetCurrentLivingMember();
        if (member != null)
            currentMemberIndex = (currentMemberIndex + 1) % gameState.Party.Count;
        return member;
    }

    private PartyMemberState GetCurrentLivingMember()
    {
        // Resolve the acting member from the circular party index.
        for (int i = 0; i < gameState.Party.Count; i++)
        {
            int index = (currentMemberIndex + i) % gameState.Party.Count;
            PartyMemberState member = gameState.Party[index];
            if (member != null && member.IsAlive)
            {
                currentMemberIndex = index;
                return member;
            }
        }
        return null;
    }

    private void CompletePartyAction()
    {
        // Start the enemy phase after every living party member has acted once.
        actionsThisRound++;
        if (actionsThisRound >= GetLivingPartyCount())
        {
            StartCoroutine(EnemyTurn());
            return;
        }

        isResolvingTurn = true;
        RefreshUI();
        StartCoroutine(ShowNextPartyTurn());
    }

    private IEnumerator ShowNextPartyTurn()
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, actionDelay));
        if (!isBattleActive)
            yield break;

        isResolvingTurn = false;
        PartyMemberState next = GetCurrentLivingMember();
        SetMessage(next != null ? next.Character.DisplayName + "'s turn. Choose an action." : "Choose the next party action.");
        RefreshUI();
    }

    private int GetLivingPartyCount()
    {
        int count = 0;
        foreach (PartyMemberState member in gameState.Party)
        {
            if (member != null && member.IsAlive)
                count++;
        }
        return count;
    }

    private int FindNextLivingMemberIndex(int startIndex)
    {
        if (gameState.Party.Count == 0) return 0;
        for (int i = 0; i < gameState.Party.Count; i++)
        {
            int index = (startIndex + i) % gameState.Party.Count;
            PartyMemberState member = gameState.Party[index];
            if (member != null && member.IsAlive)
                return index;
        }
        return 0;
    }

    private PartyMemberState FindRandomLivingMember()
    {
        // Build the eligible target list first so defeated members cannot be selected.
        List<PartyMemberState> living = new List<PartyMemberState>();
        foreach (PartyMemberState member in gameState.Party)
        {
            if (member != null && member.IsAlive)
                living.Add(member);
        }
        return living.Count == 0 ? null : living[Random.Range(0, living.Count)];
    }

    private RectTransform GetPartyActor(PartyMemberState member)
    {
        // Map battle-state party members to their runtime stage transforms.
        int index = FindPartyMemberIndex(member);
        return index >= 0 && index < partyRows.Count ? partyRows[index].battleSpriteRoot : null;
    }

    private RectTransform GetEnemyActor(EnemyState enemy)
    {
        // Map mutable enemy records to their runtime stage transforms.
        int index = enemies.IndexOf(enemy);
        return index >= 0 && index < enemyRows.Count ? enemyRows[index].battleSpriteRoot : null;
    }

    private void SetAnimatorAction(RectTransform actor, string parameter, bool trigger)
    {
        Animator animator = GetActorAnimator(actor);
        if (animator == null || animator.runtimeAnimatorController == null) return;
        if (trigger)
            animator.SetTrigger(parameter);
        else
            animator.SetBool(parameter, true);
    }

    private static Animator GetActorAnimator(RectTransform actor)
    {
        if (actor == null)
            return null;

        Animator[] animators = actor.GetComponentsInChildren<Animator>(true);
        foreach (Animator animator in animators)
        {
            if (animator.enabled && animator.runtimeAnimatorController != null)
                return animator;
        }
        return null;
    }

    private IEnumerator IdleActorMotion(RectTransform actor)
    {
        // Add a subtle unscaled breathing pulse while a battler remains active.
        if (actor == null) yield break;
        Vector3 baseScale = actor.localScale;
        float phase = Random.Range(0f, Mathf.PI * 2f);
        while (actor != null && actor.gameObject.activeInHierarchy)
        {
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 1.8f + phase) * 0.012f;
            actor.localScale = new Vector3(baseScale.x * pulse, baseScale.y * pulse, baseScale.z);
            yield return null;
        }
    }

    private IEnumerator AnimateAttack(RectTransform attacker, RectTransform target, bool skill)
    {
        // Play a brief lunge and hit shake using unscaled UI animation time.
        if (attacker == null)
            yield break;

        Animator attackerAnimator = GetActorAnimator(attacker);
        if (attackerAnimator != null)
            attackerAnimator.SetTrigger("Attack");

        Vector3 startScale = attacker.localScale;
        Vector2 startPosition = attacker.anchoredPosition;
        Vector2 attackDirection = target != null ? (target.anchoredPosition - startPosition).normalized : Vector2.right;
        float elapsed = 0f;
        float duration = Mathf.Max(0.12f, actionDelay * 0.35f);

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float forward = Mathf.Sin(t * Mathf.PI);
            attacker.anchoredPosition = startPosition + attackDirection * (skill ? 32f : 18f) * forward;
            attacker.localScale = startScale * (1f + forward * 0.08f);
            yield return null;
        }

        attacker.anchoredPosition = startPosition;
        attacker.localScale = startScale;

        if (target != null)
        {
            Animator targetAnimator = GetActorAnimator(target);
            if (targetAnimator != null)
                targetAnimator.SetTrigger("Hit");

            Vector2 targetStart = target.anchoredPosition;
            elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                target.anchoredPosition = targetStart + Vector2.right * Mathf.Sin(t * Mathf.PI * 4f) * 6f;
                yield return null;
            }
            target.anchoredPosition = targetStart;
        }
    }

    private bool IsUnescapableBossEncounter()
    {
        foreach (EnemyState enemy in enemies)
        {
            if (enemy.Definition != null && enemy.Definition.DisplayName == "Sephiroth")
                return true;
        }

        foreach (EnemyUI enemy in enemyRows)
            if (enemy.finalBossPhases != null)
                return true;

        return false;
    }

    private void AddStatBoost(Dictionary<PartyMemberState, int> boosts, PartyMemberState member, int amount)
    {
        // Accumulate boosts for this battle without modifying the character's shared base stats.
        if (member == null || amount <= 0) return;
        boosts.TryGetValue(member, out int currentBoost);
        boosts[member] = currentBoost + amount;
    }

    private int GetEffectiveAttackPower(PartyMemberState member)
    {
        if (member == null) return 0;
        attackStatBoosts.TryGetValue(member, out int boost);
        return member.AttackPower + boost;
    }

    private int GetEffectiveDefensePower(PartyMemberState member)
    {
        if (member == null) return 0;
        defenseStatBoosts.TryGetValue(member, out int boost);
        return member.DefensePower + boost;
    }

    private int FindPartyMemberIndex(PartyMemberState target)
    {
        for (int i = 0; i < gameState.Party.Count; i++)
        {
            if (gameState.Party[i] == target)
                return i;
        }
        return -1;
    }

    private ItemDefinition FindUsefulItem(out PartyMemberState target)
    {
        // Skip unusable items and return the first consumable that can help a valid target.
        target = null;
        foreach (InventoryStack stack in gameState.Inventory)
        {
            if (stack == null || stack.Item == null || stack.Quantity <= 0) continue;
            if (stack.Item.Category != ItemCategory.Consumable) continue;
            if (stack.Item.Effect == ItemEffect.BoostAttack || stack.Item.Effect == ItemEffect.BoostDefense)
            {
                target = GetCurrentLivingMember();
                if (target != null)
                    return stack.Item;
                continue;
            }

            foreach (PartyMemberState member in gameState.Party)
            {
                if (member == null || !member.IsAlive) continue;
                bool needsItem = stack.Item.Effect == ItemEffect.HealHP && member.CurrentHP < member.MaxHP ||
                                 stack.Item.Effect == ItemEffect.RestoreMP && member.CurrentMP < member.MaxMP;
                if (!needsItem) continue;
                target = member;
                return stack.Item;
            }
        }
        return null;
    }

    private bool AllEnemiesDefeated()
    {
        return enemies.TrueForAll(enemy => enemy.HP <= 0);
    }

    private bool HasDefeatedFinalBoss()
    {
        int rowCount = Mathf.Min(enemyRows.Count, enemies.Count);
        for (int i = 0; i < rowCount; i++)
        {
            if (enemyRows[i].finalBossPhases != null && enemies[i].HP <= 0)
                return true;
        }
        return false;
    }

    private string GetEncounterOpeningMessage()
    {
        // Special encounters override the ordinary opening banner.
        foreach (EnemyState enemy in enemies)
        {
            if (enemy.Definition != null && enemy.Definition.DisplayName == "Sephiroth")
                return "The One-Winged Angel descends! Fight on!";
        }

        foreach (EnemyUI enemyRow in enemyRows)
        {
            if (enemyRow.finalBossPhases != null)
                return "This is the end of your road! Finish the fight!";
        }

        return "Enemies approach! Select a command.";
    }

    private bool AllPartyDefeated()
    {
        foreach (PartyMemberState member in gameState.Party)
        {
            if (member != null && member.IsAlive)
                return false;
        }
        return true;
    }

    private void BuildUI()
    {
        // Build a persistent overlay once; encounter-specific rows are rebuilt when combat starts.
        if (battleCanvas == null)
        {
            GameObject canvasObject = new GameObject("Battle Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            battleCanvas = canvasObject.GetComponent<Canvas>();
            battleCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem));
                eventSystem.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
        }
        if (battlePanel != null) return;

        battlePanel = new GameObject("Battle HUD", typeof(RectTransform), typeof(Image));
        battlePanel.transform.SetParent(battleCanvas.transform, false);
        RectTransform panelRect = battlePanel.GetComponent<RectTransform>();
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;
        battlePanel.GetComponent<Image>().color = Color.clear;

        GameObject room = CreateRect("Battle Room", battlePanel.transform, Vector2.zero, Vector2.one, new Color(0.12f, 0.16f, 0.21f));
        roomBackgroundImage = room.GetComponent<Image>();
        CreateRect("Battle Room Shade", battlePanel.transform, Vector2.zero, Vector2.one, new Color(0.015f, 0.025f, 0.055f, 0.18f));
        enemyListRoot = CreateRect("Enemy Formation", battlePanel.transform, Vector2.zero, Vector2.one, Color.clear).transform;
        partyStatusRoot = CreateRect("Party Status Strip", battlePanel.transform, new Vector2(0.46f, 0.018f), new Vector2(0.99f, 0.19f), Color.clear).transform;

        CreateCard("Command Menu", battlePanel.transform, new Vector2(0.72f, 0.43f), new Vector2(0.985f, 0.94f));
        CreateText("COMMAND", battlePanel.transform, new Vector2(0.735f, 0.875f), new Vector2(0.97f, 0.92f), 18, TextAnchor.MiddleLeft, AccentColor, FontStyle.Bold);
        UnityEngine.Events.UnityAction[] actions = { Attack, UseSkill, UseItem, Defend, Flee };
        for (int i = 0; i < actionButtons.Length; i++)
        {
            float top = 0.865f - i * 0.079f;
            float bottom = top - 0.07f;
            CreateActionButton(i, new Vector2(0.73f, bottom), new Vector2(0.975f, top), actions[i]);
        }

        CreateCard("Battle Message", battlePanel.transform, new Vector2(0.02f, 0.02f), new Vector2(0.45f, 0.145f));
        messageText = CreateText("Battle Message Text", battlePanel.transform, new Vector2(0.035f, 0.035f), new Vector2(0.435f, 0.13f), 18, TextAnchor.MiddleLeft, Color.white, FontStyle.Normal);
        controlsText = CreateText("Controls", battlePanel.transform, new Vector2(0.025f, 0.15f), new Vector2(0.42f, 0.19f), 13, TextAnchor.MiddleLeft, Color.white, FontStyle.Normal);
        controlsText.text = "↑ / ↓ Select     Enter Confirm";

        BuildPartyRows();
        BuildEnemyRows();
        spellMenuRoot = BuildChoiceMenu("Spell Menu", "Spell Menu Title", out spellMenuTitle);
        targetMenuRoot = BuildChoiceMenu("Enemy Target Menu", "Enemy Target Menu Title", out targetMenuTitle);

        GameObject curtainObject = new GameObject("Battle Transition Curtain", typeof(RectTransform), typeof(Image));
        curtainObject.transform.SetParent(battleCanvas.transform, false);
        RectTransform curtainRect = curtainObject.GetComponent<RectTransform>();
        curtainRect.anchorMin = Vector2.zero;
        curtainRect.anchorMax = Vector2.one;
        curtainRect.offsetMin = Vector2.zero;
        curtainRect.offsetMax = Vector2.zero;
        transitionCurtain = curtainObject.GetComponent<Image>();
        transitionCurtain.color = new Color(0f, 0f, 0f, 0f);
        transitionCurtain.raycastTarget = true;
        Canvas curtainCanvas = curtainObject.AddComponent<Canvas>();
        curtainCanvas.overrideSorting = true;
        curtainCanvas.sortingOrder = 2;
        curtainObject.SetActive(false);
    }

    private static readonly Color AccentColor = new Color(0.48f, 0.82f, 1f);
    private static readonly Color MutedColor = new Color(0.56f, 0.67f, 0.79f);
    private static readonly Color FrameColor = new Color(0.22f, 0.48f, 0.72f, 0.98f);
    private static readonly Color PanelColor = new Color(0.025f, 0.07f, 0.15f, 0.97f);

    private RectTransform CreateStageSprite(string objectName, Transform parent, Vector2 anchor, Vector2 size, Sprite sprite, out Image image)
    {
        return CreateStageSprite(objectName, parent, anchor, size, sprite, null, out image, out _);
    }

    private RectTransform CreateStageSprite(string objectName, Transform parent, Vector2 anchor, Vector2 size, Sprite sprite,
        RuntimeAnimatorController animatorController, out Image image, out Animator animator)
    {
        // Stage sprites have separate transforms so they can slide into view during the transition.
        GameObject actor = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(Outline));
        actor.transform.SetParent(parent, false);
        RectTransform rect = actor.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.sizeDelta = size;
        rect.anchoredPosition = Vector2.zero;

        image = actor.GetComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = sprite != null;
        image.color = Color.white;
        image.enabled = sprite != null;
        image.raycastTarget = false;
        Outline outline = actor.GetComponent<Outline>();
        outline.effectColor = new Color(0.64f, 0.81f, 0.95f, 0.8f);
        outline.effectDistance = new Vector2(2f, 2f);
        outline.enabled = sprite != null;
        animator = null;
        if (animatorController != null)
        {
            animator = actor.AddComponent<Animator>();
            animator.runtimeAnimatorController = animatorController;
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        }
        StartCoroutine(IdleActorMotion(rect));
        return rect;
    }

    private void SetBattleRoomBackground(Sprite background)
    {
        if (roomBackgroundImage == null)
            return;

        roomBackgroundImage.sprite = background;
        roomBackgroundImage.preserveAspect = false;
        roomBackgroundImage.color = background != null ? Color.white : new Color(0.18f, 0.2f, 0.22f, 1f);
    }

    private IEnumerator TransitionIntoBattle(Sprite battleRoomBackground)
    {
        // Cover the field first so encounter-specific HUD work happens behind the flash.
        transitionCurtain.gameObject.SetActive(true);
        transitionCurtain.color = Color.clear;
        yield return FadeTransitionCurtain(0f, 1f, transitionDuration * 0.2f, Color.white, false, false);

        BuildUI();
        BuildPartyRows();
        BuildEnemyRows();
        SetBattleRoomBackground(battleRoomBackground != null ? battleRoomBackground : defaultBattleRoomBackground);
        SetMessage(GetEncounterOpeningMessage());
        RefreshUI();

        battlePanel.SetActive(true);
        battlePanel.transform.localScale = Vector3.one * transitionZoomScale;
        SetStageActorsPosition(0f);
        yield return FadeTransitionCurtain(1f, 0f, transitionDuration * 0.8f, Color.white, true, true);
        battlePanel.transform.localScale = Vector3.one;
        transitionCurtain.gameObject.SetActive(false);
        isTransitioning = false;
        RefreshUI();
    }

    private IEnumerator TransitionOutOfBattle(bool keepScreenBlack = false)
    {
        isTransitioning = true;
        transitionCurtain.gameObject.SetActive(true);
        transitionCurtain.color = Color.clear;
        yield return FadeTransitionCurtain(0f, 1f, transitionDuration * 0.5f, Color.black, false, false);
        battlePanel.SetActive(false);
        if (keepScreenBlack)
        {
            transitionCurtain.color = Color.black;
        }
        else
        {
            yield return FadeTransitionCurtain(1f, 0f, transitionDuration * 0.5f, Color.black, false, false);
            transitionCurtain.gameObject.SetActive(false);
        }
        isTransitioning = false;
        BattleClosed?.Invoke();
    }

    private IEnumerator FadeTransitionCurtain(float from, float to, float duration, Color tint, bool slideActors, bool zoomBattlePanel)
    {
        // One eased progress value keeps the tint, actor slide, and optional zoom in sync.
        float elapsed = 0f;
        float safeDuration = Mathf.Max(0.01f, duration);
        while (elapsed < safeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / safeDuration);
            float easedProgress = progress * progress * (3f - 2f * progress);
            Color curtainColor = tint;
            curtainColor.a = Mathf.Lerp(from, to, easedProgress);
            transitionCurtain.color = curtainColor;
            if (slideActors)
                SetStageActorsPosition(easedProgress);
            if (zoomBattlePanel)
                battlePanel.transform.localScale = Vector3.one * Mathf.Lerp(transitionZoomScale, 1f, easedProgress);
            yield return null;
        }
        Color finalColor = tint;
        finalColor.a = to;
        transitionCurtain.color = finalColor;
        if (slideActors)
            SetStageActorsPosition(1f);
        if (zoomBattlePanel)
            battlePanel.transform.localScale = Vector3.one;
    }

    private void SetStageActorsPosition(float progress)
    {
        foreach (EnemyUI enemy in enemyRows)
        {
            enemy.battleSprite.rectTransform.anchoredPosition = Vector2.Lerp(Vector2.left * 640f, Vector2.zero, progress);
        }
        foreach (PartyMemberUI member in partyRows)
        {
            if (member.battleSpriteRoot == null)
                continue;
            Vector2 start = member.battleSpriteTarget + Vector2.right * 640f;
            member.battleSpriteRoot.anchoredPosition = Vector2.Lerp(start, member.battleSpriteTarget, progress);
        }
    }

    private GameObject CreateCard(string name, Transform parent, Vector2 min, Vector2 max)
    {
        GameObject frame = CreateRect(name, parent, min, max, FrameColor);
        AddOutline(frame, new Color(0.5f, 0.78f, 0.98f, 1f), 2f);
        GameObject inside = CreateRect(name + " Inner", frame.transform, Vector2.zero, Vector2.one, PanelColor);
        RectTransform innerRect = inside.GetComponent<RectTransform>();
        innerRect.offsetMin = new Vector2(3f, 3f);
        innerRect.offsetMax = new Vector2(-3f, -3f);
        return inside;
    }

    private GameObject CreateRect(string name, Transform parent, Vector2 min, Vector2 max, Color color)
    {
        GameObject instance = new GameObject(name, typeof(RectTransform), typeof(Image));
        instance.transform.SetParent(parent, false);
        RectTransform rect = instance.GetComponent<RectTransform>();
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        Image image = instance.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return instance;
    }

    private void AddOutline(GameObject instance, Color color, float thickness)
    {
        Outline outline = instance.AddComponent<Outline>();
        outline.effectColor = color;
        outline.effectDistance = new Vector2(thickness, thickness);
    }

    private TextMeshProUGUI CreateText(string objectName, Transform parent, Vector2 min, Vector2 max, int size, TextAnchor alignment, Color color, FontStyle style, TMP_FontAsset font = null)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = new Vector2(8, 2);
        rect.offsetMax = new Vector2(-8, -2);
        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.font = font != null ? font : TMP_Settings.defaultFontAsset;
        text.fontSize = size;
        text.fontStyle = style == FontStyle.Bold ? FontStyles.Bold : FontStyles.Normal;
        text.color = color;
        text.alignment = alignment == TextAnchor.MiddleCenter ? TextAlignmentOptions.Midline
            : alignment == TextAnchor.MiddleRight ? TextAlignmentOptions.MidlineRight
            : TextAlignmentOptions.MidlineLeft;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private void CreateActionButton(int index, Vector2 min, Vector2 max, UnityEngine.Events.UnityAction action)
    {
        GameObject buttonObject = new GameObject(ActionLabels[index], typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        buttonObject.transform.SetParent(battlePanel.transform, false);
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        Image background = buttonObject.GetComponent<Image>();
        background.color = PanelColor;
        AddOutline(buttonObject, new Color(0.25f, 0.52f, 0.75f, 0.55f), 1f);

        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = background;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(action);
        actionButtons[index] = button;
        actionBackgrounds[index] = background;
        actionIndicators[index] = CreateText("Selection Arrow", buttonObject.transform, new Vector2(0.02f, 0f), new Vector2(0.22f, 1f), 20, TextAnchor.MiddleCenter, AccentColor, FontStyle.Bold, commandArrowFont);
        actionIndicators[index].text = string.Empty;
        TextMeshProUGUI label = CreateText("Action Label", buttonObject.transform, new Vector2(0.22f, 0f), new Vector2(0.76f, 1f), 17, TextAnchor.MiddleLeft, Color.white, FontStyle.Normal, battleOptionsFont);
        label.text = ActionLabels[index];
        TextMeshProUGUI shortcut = CreateText("Shortcut", buttonObject.transform, new Vector2(0.76f, 0f), new Vector2(0.98f, 1f), 14, TextAnchor.MiddleRight, MutedColor, FontStyle.Normal, battleOptionsFont);
        shortcut.text = (index + 1).ToString();
    }

    private GameObject BuildChoiceMenu(string name, string title, out TextMeshProUGUI titleText)
    {
        GameObject menu = CreateRect(name, battlePanel.transform, new Vector2(0.72f, 0.43f), new Vector2(0.985f, 0.94f), PanelColor);
        AddOutline(menu, new Color(0.5f, 0.78f, 0.98f, 1f), 2f);
        titleText = CreateText(title, menu.transform, new Vector2(0.04f, 0.84f), new Vector2(0.96f, 0.98f), 17, TextAnchor.MiddleLeft, AccentColor, FontStyle.Bold);
        menu.SetActive(false);
        return menu;
    }

    private void OpenEnemyTargetMenu(System.Action<EnemyState> onTargetSelected, bool returnToSpellMenu)
    {
        // The callback lets attacks and offensive spells share the same target-selection UI.
        List<EnemyState> livingEnemies = enemies.FindAll(enemy => enemy.HP > 0);
        if (livingEnemies.Count == 0)
        {
            SetMessage("There are no enemies left to target.");
            return;
        }

        pendingEnemyTargetAction = onTargetSelected;
        returnToSpellMenuAfterTarget = returnToSpellMenu;
        isTargetMenuOpen = true;
        isSpellMenuOpen = false;
        controlsText.text = "↑ / ↓ Target     Enter Confirm     Esc Back";
        spellMenuRoot.SetActive(false);
        targetMenuTitle.text = "Select an enemy";
        ClearChoiceItems(targetMenuRoot.transform, targetMenuTitle, targetButtons, targetBackgrounds, targetIndicators);
        for (int i = 0; i < livingEnemies.Count; i++)
        {
            EnemyState target = livingEnemies[i];
            CreateTargetButton(target.Definition.DisplayName + "  (" + target.HP + " HP)", i, livingEnemies.Count + 1, () => SelectEnemyTarget(target));
        }
        CreateTargetButton("Back", livingEnemies.Count, livingEnemies.Count + 1, () => CloseEnemyTargetMenu(true));
        selectedTargetIndex = 0;
        targetMenuRoot.SetActive(true);
        SetButtons(CanAct());
        RefreshTargetSelection();
    }

    private void CreateTargetButton(string label, int index, int rowCount, UnityEngine.Events.UnityAction action)
    {
        CreateChoiceButton(targetMenuRoot.transform, label, index, rowCount, true, action, targetButtons, targetBackgrounds, targetIndicators, "Target Name");
    }

    private GameObject CreateChoiceButton(Transform parent, string label, int index, int rowCount, bool interactable,
        UnityEngine.Events.UnityAction action, List<Button> buttons, List<Image> backgrounds, List<TextMeshProUGUI> indicators, string labelName)
    {
        // Divide the menu's available height evenly among options and bind its callback.
        GameObject item = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        item.transform.SetParent(parent, false);
        RectTransform rect = item.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.04f, 0.82f - 0.78f * (index + 1) / rowCount);
        rect.anchorMax = new Vector2(0.96f, 0.82f - 0.78f * index / rowCount);
        rect.offsetMin = new Vector2(0f, 2f);
        rect.offsetMax = new Vector2(0f, -2f);

        Image background = item.GetComponent<Image>();
        background.color = PanelColor;
        Button button = item.GetComponent<Button>();
        button.targetGraphic = background;
        button.transition = Selectable.Transition.None;
        button.interactable = interactable;
        button.onClick.AddListener(action);
        buttons.Add(button);
        backgrounds.Add(background);
        indicators.Add(CreateText("Selection Arrow", item.transform, new Vector2(0.01f, 0f), new Vector2(0.2f, 1f), 18, TextAnchor.MiddleCenter, AccentColor, FontStyle.Bold));
        CreateText(labelName, item.transform, new Vector2(0.2f, 0f), new Vector2(0.96f, 1f), 15, TextAnchor.MiddleLeft, Color.white, FontStyle.Normal, battleOptionsFont).text = label;
        return item;
    }

    private void ClearChoiceItems(Transform menu, TextMeshProUGUI title, List<Button> buttons, List<Image> backgrounds, List<TextMeshProUGUI> indicators)
    {
        // Preserve the menu title while removing buttons from the previous selection list.
        for (int i = menu.childCount - 1; i >= 0; i--)
            if (menu.GetChild(i).gameObject != title.gameObject)
                Destroy(menu.GetChild(i).gameObject);
        buttons.Clear();
        backgrounds.Clear();
        indicators.Clear();
    }

    private static bool IsChoiceInput(Keyboard keyboard)
    {
        return keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame ||
               keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame ||
               keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame ||
               keyboard.spaceKey.wasPressedThisFrame;
    }

    private void HandleChoiceInput(Keyboard keyboard, System.Collections.Generic.IList<Button> buttons, ref int selectedIndex, System.Action refresh)
    {
        // Wrap navigation at either end and skip disabled options when moving through a menu.
        int direction = keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame ? -1
            : keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame ? 1 : 0;
        if (direction != 0 && buttons.Count > 0)
        {
            for (int attempt = 0; attempt < buttons.Count; attempt++)
            {
                selectedIndex = (selectedIndex + direction + buttons.Count) % buttons.Count;
                if (buttons[selectedIndex].interactable)
                    break;
            }
            refresh();
        }
        else if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)
        {
            if (selectedIndex >= 0 && selectedIndex < buttons.Count && buttons[selectedIndex].interactable)
                buttons[selectedIndex].onClick.Invoke();
        }
    }

    private void SelectEnemyTarget(EnemyState target)
    {
        // Recheck the target because it may have been defeated while the menu was open.
        if (!CanAct() || target == null || target.HP <= 0)
        {
            CloseEnemyTargetMenu(true);
            SetMessage("That enemy is no longer a valid target.");
            RefreshUI();
            return;
        }

        System.Action<EnemyState> targetAction = pendingEnemyTargetAction;
        CloseEnemyTargetMenu(false);
        targetAction?.Invoke(target);
    }

    private void CloseEnemyTargetMenu(bool restoreSpellMenu)
    {
        // Offensive spells return to their spell list when targeting is cancelled.
        isTargetMenuOpen = false;
        pendingEnemyTargetAction = null;
        if (targetMenuRoot != null)
            targetMenuRoot.SetActive(false);

        if (restoreSpellMenu && returnToSpellMenuAfterTarget)
        {
            isSpellMenuOpen = true;
            spellMenuRoot.SetActive(true);
        }
        else
        {
            isSpellMenuOpen = false;
            if (spellMenuRoot != null)
                spellMenuRoot.SetActive(false);
        }
        returnToSpellMenuAfterTarget = false;
        controlsText.text = "↑ / ↓ Select     Enter Confirm";
        SetButtons(CanAct());
        if (isSpellMenuOpen)
            RefreshSpellSelection();
    }

    private void RefreshTargetSelection()
    {
        RefreshChoiceSelection(targetButtons, targetBackgrounds, targetIndicators, selectedTargetIndex);
    }

    private void RefreshChoiceSelection(System.Collections.Generic.IList<Button> buttons, System.Collections.Generic.IList<Image> backgrounds, System.Collections.Generic.IList<TextMeshProUGUI> indicators, int selectedIndex)
    {
        // Mirror the selected option in both button highlighting and the arrow indicator.
        for (int i = 0; i < buttons.Count; i++)
        {
            bool selected = i == selectedIndex && buttons[i].interactable;
            backgrounds[i].color = selected
                ? new Color(0.075f, 0.23f, 0.37f, 1f)
                : buttons[i].interactable ? PanelColor : new Color(0.035f, 0.045f, 0.065f, 0.75f);
            indicators[i].text = selected ? "\u203A" : string.Empty;
            indicators[i].color = selected ? AccentColor : MutedColor;
        }
    }

    private void OpenSpellMenu(PartyMemberState user, List<SkillDefinition> skills)
    {
        // Damage and healing skills lead to target selection; stat boosts resolve immediately.
        isSpellMenuOpen = true;
        selectedSpellIndex = 0;
        spellMenuTitle.text = user.Character.DisplayName + " - Spells (" + user.CurrentMP + " MP)";
        ClearChoiceItems(spellMenuRoot.transform, spellMenuTitle, spellButtons, spellBackgrounds, spellIndicators);

        for (int i = 0; i < skills.Count; i++)
        {
            SkillDefinition skill = skills[i];
            bool canCast = user.CurrentMP >= skill.MPCost;
            UnityEngine.Events.UnityAction selectSkill;
            if (skill.Effect == SkillEffect.DamageEnemy)
                selectSkill = () => OpenEnemyTargetMenu(target => CastSkill(skill, target), true);
            else if (skill.Effect == SkillEffect.HealParty)
                selectSkill = () => OpenPartyTargetMenu(skill);
            else
                selectSkill = () => CastSkill(skill);
            CreateSpellButton(skill.DisplayName, skill.MPCost + " MP", i, skills.Count + 1, canCast, selectSkill);
        }
        CreateSpellButton("Back", "Esc", skills.Count, skills.Count + 1, true, CloseSpellMenu);
        selectedSpellIndex = spellButtons.FindIndex(button => button.interactable);
        spellMenuRoot.SetActive(true);
        SetButtons(CanAct());
        RefreshSpellSelection();
    }

    private void OpenPartyTargetMenu(SkillDefinition skill)
    {
        List<PartyMemberState> injuredMembers = new List<PartyMemberState>();
        foreach (PartyMemberState member in gameState.Party)
        {
            if (member != null && member.IsAlive && member.CurrentHP < member.MaxHP)
                injuredMembers.Add(member);
        }

        if (injuredMembers.Count == 0)
        {
            CloseSpellMenu();
            SetMessage("No party member needs healing.");
            RefreshUI();
            return;
        }

        isTargetMenuOpen = true;
        isSpellMenuOpen = false;
        returnToSpellMenuAfterTarget = true;
        controlsText.text = "↑ / ↓ Target     Enter Confirm     Esc Back";
        spellMenuRoot.SetActive(false);
        targetMenuTitle.text = "Select a party member";
        ClearChoiceItems(targetMenuRoot.transform, targetMenuTitle, targetButtons, targetBackgrounds, targetIndicators);

        for (int i = 0; i < injuredMembers.Count; i++)
        {
            PartyMemberState target = injuredMembers[i];
            string label = target.Character.DisplayName + "  (" + target.CurrentHP + " / " + target.MaxHP + " HP)";
            CreateTargetButton(label, i, injuredMembers.Count + 1, () => SelectPartyHealTarget(skill, target));
        }
        CreateTargetButton("Back", injuredMembers.Count, injuredMembers.Count + 1, () => CloseEnemyTargetMenu(true));
        selectedTargetIndex = 0;
        targetMenuRoot.SetActive(true);
        SetButtons(CanAct());
        RefreshTargetSelection();
    }

    private void SelectPartyHealTarget(SkillDefinition skill, PartyMemberState target)
    {
        if (!CanAct() || target == null || !target.IsAlive || target.CurrentHP >= target.MaxHP)
        {
            CloseEnemyTargetMenu(true);
            SetMessage("That party member is no longer a valid target.");
            RefreshUI();
            return;
        }

        CloseEnemyTargetMenu(false);
        CastSkill(skill, null, target);
    }

    private void CreateSpellButton(string label, string cost, int index, int rowCount, bool interactable, UnityEngine.Events.UnityAction action)
    {
        GameObject buttonObject = CreateChoiceButton(spellMenuRoot.transform, label, index, rowCount, interactable, action, spellButtons, spellBackgrounds, spellIndicators, "Spell Name");
        TextMeshProUGUI spellLabel = buttonObject.transform.Find("Spell Name").GetComponent<TextMeshProUGUI>();
        spellLabel.rectTransform.anchorMax = new Vector2(0.73f, 1f);
        TextMeshProUGUI spellCost = CreateText("Spell Cost", buttonObject.transform, new Vector2(0.72f, 0f), new Vector2(0.98f, 1f), 12, TextAnchor.MiddleRight, MutedColor, FontStyle.Normal, battleOptionsFont);
        spellCost.text = cost;
    }

    private void CloseSpellMenu()
    {
        // Return focus to the Skill command after leaving the spell list.
        isSpellMenuOpen = false;
        if (spellMenuRoot != null)
            spellMenuRoot.SetActive(false);
        selectedActionIndex = 1;
        if (battlePanel != null)
            SetButtons(CanAct());
    }

    private void RefreshSpellSelection()
    {
        RefreshChoiceSelection(spellButtons, spellBackgrounds, spellIndicators, selectedSpellIndex);
    }

    private void BuildPartyRows()
    {
        if (gameState == null || partyStatusRoot == null) return;
        if (partyRows.Count == gameState.Party.Count)
        {
            // Reuse the existing status panels when the roster size is stable; update only each battler sprite.
            for (int i = 0; i < partyRows.Count; i++)
            {
                PartyMemberState member = gameState.Party[i];
                Sprite battler = member != null && member.Character != null
                    ? (member.Character.BattleSprite != null ? member.Character.BattleSprite : member.Character.Portrait)
                    : null;
                partyRows[i].battleSprite.sprite = battler;
                partyRows[i].battleSprite.enabled = battler != null;
                partyRows[i].battleSprite.preserveAspect = battler != null;
                if (partyRows[i].battleSpriteRoot != null)
                    partyRows[i].battleSpriteRoot.gameObject.SetActive(battler != null);
                if (partyRows[i].battleAnimator != null)
                    partyRows[i].battleAnimator.runtimeAnimatorController =
                        member != null && member.Character != null ? member.Character.BattleAnimatorController : null;
            }
            return;
        }

        // Recreate party panels only when the roster size changes.
        foreach (PartyMemberUI previousRow in partyRows)
        {
            if (previousRow.root != null)
                Destroy(previousRow.root);
            if (previousRow.battleSpriteRoot != null)
                Destroy(previousRow.battleSpriteRoot.gameObject);
        }
        partyRows.Clear();
        int count = gameState.Party.Count;
        float gap = 0.012f;
        float width = count == 0 ? 0f : (1f - gap * (count - 1)) / count;
        RectTransform statusStripRect = partyStatusRoot.GetComponent<RectTransform>();
        for (int i = 0; i < count; i++)
        {
            PartyMemberState member = gameState.Party[i];
            float left = i * (width + gap);
            GameObject row = CreateRect("Party Member " + (i + 1), partyStatusRoot, new Vector2(left, 0f), new Vector2(left + width, 1f), FrameColor);
            GameObject panel = CreateRect("Party Member Inner", row.transform, Vector2.zero, Vector2.one, new Color(0.025f, 0.075f, 0.12f, 0.96f));
            RectTransform panelRect = panel.GetComponent<RectTransform>();
            panelRect.offsetMin = new Vector2(2f, 2f);
            panelRect.offsetMax = new Vector2(-2f, -2f);
            Outline outline = row.AddComponent<Outline>();
            outline.effectDistance = new Vector2(1f, 1f);
            outline.effectColor = new Color(0.35f, 0.67f, 0.86f, 0.8f);

            float rowCenter = left + width * 0.5f;
            float spriteX = Mathf.Lerp(statusStripRect.anchorMin.x, statusStripRect.anchorMax.x, rowCenter);
            Vector2 spriteAnchor = new Vector2(spriteX, 0.34f);
            Sprite battler = member != null && member.Character != null
                ? (member.Character.BattleSprite != null ? member.Character.BattleSprite : member.Character.Portrait)
                : null;
            Image stageSprite;
            Animator battleAnimator;
            RectTransform stageRoot = CreateStageSprite("Party Battler " + (i + 1), battlePanel.transform, spriteAnchor, new Vector2(130f, 182f), battler,
                member != null && member.Character != null ? member.Character.BattleAnimatorController : null,
                out stageSprite, out battleAnimator);
            stageRoot.SetSiblingIndex(partyStatusRoot.GetSiblingIndex() + 1);

            PartyMemberUI ui = new PartyMemberUI
            {
                root = row,
                background = panel.GetComponent<Image>(),
                outline = outline,
                turnIndicator = CreateText("Turn Indicator", panel.transform, new Vector2(0.02f, 0.78f), new Vector2(0.15f, 0.98f), 13, TextAnchor.MiddleCenter, AccentColor, FontStyle.Bold, commandArrowFont),
                nameText = CreateText("Name", panel.transform, new Vector2(0.14f, 0.78f), new Vector2(0.98f, 0.98f), 15, TextAnchor.MiddleLeft, Color.white, FontStyle.Bold, statusFont),
                statsText = CreateText("Stats", panel.transform, new Vector2(0.04f, 0.58f), new Vector2(0.98f, 0.77f), 10, TextAnchor.MiddleLeft, MutedColor, FontStyle.Normal),
                hpText = CreateText("HP Value", panel.transform, new Vector2(0.04f, 0.36f), new Vector2(0.98f, 0.57f), 12, TextAnchor.MiddleLeft, Color.white, FontStyle.Normal, statusFont),
                mpText = CreateText("MP Value", panel.transform, new Vector2(0.04f, 0.12f), new Vector2(0.98f, 0.34f), 12, TextAnchor.MiddleLeft, AccentColor, FontStyle.Normal, statusFont),
                hpFill = CreateGauge(panel.transform, "HP", new Vector2(0.04f, 0.3f), new Vector2(0.96f, 0.34f), new Color(0.24f, 0.86f, 0.48f, 1f)),
                mpFill = CreateGauge(panel.transform, "MP", new Vector2(0.04f, 0.06f), new Vector2(0.96f, 0.1f), new Color(0.28f, 0.65f, 1f, 1f)),
                battleSprite = stageSprite,
                battleSpriteRoot = stageRoot,
                battleAnimator = battleAnimator,
                battleSpriteTarget = stageRoot.anchoredPosition
            };
            partyRows.Add(ui);
        }
    }

    private Image CreateGauge(Transform parent, string label, Vector2 min, Vector2 max, Color fillColor)
    {
        GameObject background = CreateRect(label + " Gauge", parent, min, max, new Color(0.005f, 0.018f, 0.035f, 1f));
        GameObject fill = CreateRect(label + " Fill", background.transform, Vector2.zero, Vector2.one, fillColor);
        return fill.GetComponent<Image>();
    }

    private void BuildEnemyRows()
    {
        // Create one stage row per enemy; target-selection buttons are built separately as needed.
        if (enemyListRoot == null) return;
        if (enemyRows.Count == enemies.Count)
        {
            // Encounters with the same enemy count can reuse their stage UI instead of rebuilding it.
            for (int i = 0; i < enemyRows.Count; i++)
            {
                EnemyDefinition definition = enemies[i].Definition;
                SetEnemyArtwork(enemyRows[i], definition);
                enemyRows[i].battleSpriteRoot.sizeDelta = new Vector2(130f, 182f) * definition.BattleSpriteScale;
                SetEnemyHealthBarOnTop(enemyRows[i], definition.DisplayName);
                enemyRows[i].root.SetActive(true);
            }
            return;
        }

        for (int i = enemyListRoot.childCount - 1; i >= 0; i--)
            Destroy(enemyListRoot.GetChild(i).gameObject);
        enemyRows.Clear();
        int count = enemies.Count;
        if (count == 0) return;

        for (int i = 0; i < count; i++)
        {
            EnemyDefinition definition = enemies[i].Definition;
            int column = i % 2;
            int rowIndex = i / 2;
            Vector2 anchor = new Vector2(0.2f + column * 0.15f, 0.42f + rowIndex * 0.2f);
            Image stageSprite;
            Animator battleAnimator;
            RectTransform root = CreateStageSprite("Enemy Battler " + (i + 1), enemyListRoot, anchor,
                new Vector2(130f, 182f) * definition.BattleSpriteScale, definition.Artwork,
                definition.ArtworkObject == null ? definition.BattleAnimatorController : null,
                out stageSprite, out battleAnimator);
            TextMeshProUGUI nameText = CreateText("Enemy Name", root, new Vector2(0f, 0.12f), new Vector2(1f, 0.23f), 15, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold, statusFont);
            TextMeshProUGUI hpText = CreateText("Enemy HP", root, new Vector2(0f, 0.045f), new Vector2(1f, 0.13f), 12, TextAnchor.MiddleCenter, Color.white, FontStyle.Normal, statusFont);
            Image hpFill = CreateGauge(root, "Enemy HP", new Vector2(0.08f, 0.015f), new Vector2(0.92f, 0.045f), new Color(0.24f, 0.86f, 0.48f, 1f));
            EnemyUI ui = new EnemyUI
            {
                root = root.gameObject,
                battleSprite = stageSprite,
                battleSpriteRoot = root,
                battleAnimator = battleAnimator,
                nameText = nameText,
                hpText = hpText,
                hpFill = hpFill
            };
            SetEnemyArtwork(ui, definition);
            SetEnemyHealthBarOnTop(ui, definition.DisplayName);
            enemyRows.Add(ui);
        }
    }

    private static void SetEnemyHealthBarOnTop(EnemyUI row, string enemyDisplayName)
    {
        Transform healthBarRoot = row.hpFill.transform.parent;
        healthBarRoot.SetAsLastSibling();

        if (row.finalBossPhases != null)
        {
            row.nameText.fontSize = 21f;
            row.hpText.fontSize = 16f;
            SetTopAnchoredRect(row.nameText.rectTransform, new Vector2(400f, 34f), -18f);
            SetTopAnchoredRect(row.hpText.rectTransform, new Vector2(320f, 26f), -54f);
            SetTopAnchoredRect(healthBarRoot.GetComponent<RectTransform>(), new Vector2(380f, 16f), -88f);
        }
        else if (enemyDisplayName == "Sephiroth")
        {
            row.nameText.fontSize = 15f;
            row.hpText.fontSize = 12f;
            SetTopAnchoredRect(row.nameText.rectTransform, new Vector2(240f, 24f), -14f);
            SetTopAnchoredRect(row.hpText.rectTransform, new Vector2(240f, 20f), -40f);
            SetTopAnchoredRect(healthBarRoot.GetComponent<RectTransform>(), new Vector2(220f, 10f), -62f);
        }
        else
        {
            row.nameText.fontSize = 15f;
            row.hpText.fontSize = 12f;
            SetNormalizedRect(row.nameText.rectTransform, new Vector2(0f, 0.12f), new Vector2(1f, 0.23f));
            SetNormalizedRect(row.hpText.rectTransform, new Vector2(0f, 0.045f), new Vector2(1f, 0.13f));
            SetNormalizedRect(healthBarRoot.GetComponent<RectTransform>(), new Vector2(0.08f, 0.015f), new Vector2(0.92f, 0.045f));
        }

        Canvas canvas = healthBarRoot.GetComponent<Canvas>();
        if (canvas == null)
            canvas = healthBarRoot.gameObject.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 1;
    }

    private static void SetNormalizedRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.zero;
    }

    private static void SetTopAnchoredRect(RectTransform rect, Vector2 size, float offset)
    {
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, offset);
        rect.sizeDelta = size;
    }

    private void SetEnemyArtwork(EnemyUI row, EnemyDefinition definition)
    {
        if (row.artworkInstance != null)
            Destroy(row.artworkInstance);

        row.artworkInstance = null;
        row.artworkSource = null;
        row.artworkRenderers = null;
        row.finalBossPhases = null;
        row.battleSprite.sprite = definition.Artwork;
        row.battleSprite.enabled = row.battleSprite.sprite != null;
        row.battleSprite.preserveAspect = row.battleSprite.sprite != null;

        Animator stageAnimator = row.battleSpriteRoot.GetComponent<Animator>();
        if (stageAnimator != null)
        {
            stageAnimator.runtimeAnimatorController =
                definition.ArtworkObject == null ? definition.BattleAnimatorController : null;
            stageAnimator.enabled = stageAnimator.runtimeAnimatorController != null;
        }
        else if (definition.ArtworkObject == null && definition.BattleAnimatorController != null)
        {
            stageAnimator = row.battleSpriteRoot.gameObject.AddComponent<Animator>();
            stageAnimator.runtimeAnimatorController = definition.BattleAnimatorController;
            stageAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
        }

        row.battleAnimator = stageAnimator;
        if (definition.ArtworkObject == null)
            return;

        GameObject instance = Instantiate(definition.ArtworkObject, row.battleSpriteRoot, false);
        instance.name = definition.ArtworkObject.name + " Battle Artwork";
        instance.SetActive(true);
        row.artworkInstance = instance;
        row.finalBossPhases = instance.GetComponentInChildren<FinalBossPhases>(true);
        row.artworkSource = instance.GetComponentInChildren<SpriteRenderer>(true);
        row.artworkRenderers = instance.GetComponentsInChildren<SpriteRenderer>(true);
        foreach (SpriteRenderer renderer in row.artworkRenderers)
            renderer.enabled = false;

        foreach (Collider2D collider in instance.GetComponentsInChildren<Collider2D>(true))
            collider.enabled = false;
        foreach (Collider collider in instance.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;

        Animator artworkAnimator = instance.GetComponentInChildren<Animator>(true);
        if (artworkAnimator == null && definition.BattleAnimatorController != null)
            artworkAnimator = instance.AddComponent<Animator>();
        if (artworkAnimator != null)
        {
            if (artworkAnimator.runtimeAnimatorController == null)
                artworkAnimator.runtimeAnimatorController = definition.BattleAnimatorController;
            artworkAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
            artworkAnimator.enabled = artworkAnimator.runtimeAnimatorController != null;
            row.battleAnimator = artworkAnimator;
        }
    }

    private void RefreshActionSelection()
    {
        RefreshChoiceSelection(actionButtons, actionBackgrounds, actionIndicators, selectedActionIndex);
    }

    private void RefreshUI()
    {
        // Reflect current combat state in party/enemy stats, gauges, and turn indicators.
        if (gameState == null || partyRows.Count == 0) return;
        for (int i = 0; i < partyRows.Count && i < gameState.Party.Count; i++)
        {
            PartyMemberState member = gameState.Party[i];
            PartyMemberUI row = partyRows[i];
            if (member == null || member.Character == null)
            {
                row.root.SetActive(false);
                if (row.battleSpriteRoot != null)
                    row.battleSpriteRoot.gameObject.SetActive(false);
                continue;
            }
            row.root.SetActive(true);
            if (row.battleSpriteRoot != null)
                row.battleSpriteRoot.gameObject.SetActive(true);
            row.nameText.text = member.Character.DisplayName;
            row.statsText.text = "Lv " + member.Level + "  ATK " + GetEffectiveAttackPower(member) + "  DEF " + GetEffectiveDefensePower(member);
            row.hpText.text = "HP  " + member.CurrentHP + " / " + member.MaxHP;
            row.mpText.text = "MP  " + member.CurrentMP + " / " + member.MaxMP;
            SetGauge(row.hpFill, member.CurrentHP, member.MaxHP);
            SetGauge(row.mpFill, member.CurrentMP, member.MaxMP);
            bool isCurrent = isBattleActive && !isResolvingTurn && !isTransitioning && member.IsAlive && i == currentMemberIndex;
            row.turnIndicator.text = isCurrent ? "\u203A" : string.Empty;
            row.background.color = isCurrent
                ? new Color(0.07f, 0.16f, 0.25f, 1f)
                : member.IsAlive ? new Color(0.025f, 0.075f, 0.12f, 0.96f) : new Color(0.055f, 0.055f, 0.07f, 0.85f);
            row.outline.effectColor = isCurrent ? AccentColor : new Color(0.35f, 0.67f, 0.86f, 0.8f);
            row.nameText.color = member.IsAlive ? Color.white : MutedColor;
            if (row.battleSprite.enabled)
                row.battleSprite.color = member.IsAlive ? Color.white : new Color(0.48f, 0.48f, 0.52f, 0.8f);
        }
        for (int i = 0; i < enemyRows.Count && i < enemies.Count; i++)
        {
            EnemyState enemy = enemies[i];
            EnemyUI row = enemyRows[i];
            row.nameText.text = enemy.Definition.DisplayName;
            row.hpText.text = enemy.HP + " / " + enemy.Definition.MaxHP + " HP";
            SetGauge(row.hpFill, enemy.HP, enemy.Definition.MaxHP);
            if (row.finalBossPhases != null)
                row.finalBossPhases.SetBattleHealth(enemy.HP);
            row.nameText.color = enemy.HP > 0 ? Color.white : MutedColor;
            row.hpText.color = enemy.HP > 0 ? MutedColor : new Color(0.45f, 0.48f, 0.52f, 1f);
            if (row.battleSprite.enabled)
                row.battleSprite.color = enemy.HP > 0 ? Color.white : new Color(0.45f, 0.45f, 0.48f, 0.7f);
        }
        SetButtons(CanAct());
    }

    private void SetGauge(Image fill, int current, int maximum)
    {
        RectTransform rect = fill.rectTransform;
        float ratio = maximum <= 0 ? 0f : Mathf.Clamp01((float)current / maximum);
        rect.anchorMax = new Vector2(ratio, 1f);
        rect.offsetMax = Vector2.zero;
    }

    private void SetButtons(bool interactable)
    {
        // Keep button availability and keyboard selection aligned with the currently open menu.
        if (actionButtons[0] == null) return;
        for (int i = 0; i < actionButtons.Length; i++)
        {
            actionButtons[i].gameObject.SetActive(!isSpellMenuOpen && !isTargetMenuOpen);
            actionButtons[i].interactable = interactable && !isSpellMenuOpen && !isTargetMenuOpen && (i != 2 || HasUsableItem());
        }
        for (int i = 0; i < targetButtons.Count; i++)
            targetButtons[i].interactable = interactable && isTargetMenuOpen;
        if (isSpellMenuOpen && spellButtons.Count > 0)
            spellButtons[spellButtons.Count - 1].interactable = interactable;
        if (!isSpellMenuOpen && !isTargetMenuOpen && !actionButtons[selectedActionIndex].interactable)
        {
            for (int i = 0; i < actionButtons.Length; i++)
            {
                if (actionButtons[i].interactable)
                {
                    selectedActionIndex = i;
                    break;
                }
            }
        }
        RefreshActionSelection();
        if (isSpellMenuOpen)
            RefreshSpellSelection();
        if (isTargetMenuOpen)
            RefreshTargetSelection();
    }

    private bool HasUsableItem()
    {
        if (gameState == null) return false;
        foreach (InventoryStack stack in gameState.Inventory)
        {
            if (stack != null && stack.Item != null && stack.Quantity > 0 && stack.Item.Category == ItemCategory.Consumable &&
                stack.Item.Effect != ItemEffect.None)
                return true;
        }
        return false;
    }

    private void SetMessage(string message)
    {
        if (messageText != null)
            messageText.text = message;
    }
}
