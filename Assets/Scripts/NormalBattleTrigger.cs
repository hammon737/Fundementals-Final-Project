using UnityEngine;

// Field encounter variant: entering its 2D trigger starts combat and pauses exploration movement.
[RequireComponent(typeof(BoxCollider2D))]
public sealed class NormalBattleTrigger : MonoBehaviour
{
    [SerializeField] private BattleSystem battleSystem;
    [SerializeField] private EnemyDefinition[] encounterEnemies;
    [SerializeField] private Sprite battleRoomBackground;
    [SerializeField] private AudioSource battleMusic;
    // The trigger accepts colliders attached to the player root, not just its root collider.
    [SerializeField] private string playerTag = "Player";

    private PlayerMove playerMove;
    // Prevent multiple player colliders from requesting the same encounter.
    private bool battleStarted;

    private void Awake()
    {
        // Keep scene-authored encounter volumes configured as triggers at runtime.
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // Start only for the player, and only until this trigger has successfully launched combat.
        if (!battleStarted && other.transform.root.CompareTag(playerTag))
            TriggerNormalBattle();
    }

    public void TriggerNormalBattle()
    {
        if (battleStarted)
            return;

        if (battleSystem == null)
            battleSystem = FindAnyObjectByType<BattleSystem>();

        if (battleSystem == null)
        {
            Debug.LogError("NormalBattleTrigger could not find a BattleSystem in the scene.", this);
            return;
        }

        if (playerMove == null)
            playerMove = FindAnyObjectByType<PlayerMove>();

        if (!battleSystem.StartBattle(encounterEnemies, battleRoomBackground))
            return;

        // The battle owns movement pause until BattleClosed signals the field transition is done.
        battleStarted = true;

        // Stop field movement while combat runs, then restore it when the battle closes.
        if (playerMove != null)
            playerMove.SetMovementPaused(true);
        battleSystem.BattleClosed += HandleBattleClosed;
        if (battleMusic != null)
        {
            battleMusic.Play();
        }
    }

    private void HandleBattleClosed()
    {
        if (battleMusic != null)
            battleMusic.Stop();

        if (playerMove != null)
            playerMove.SetMovementPaused(false);

        bool wasVictory = battleSystem.LastBattleWasVictory;
        battleSystem.BattleClosed -= HandleBattleClosed;
        if (wasVictory)
            Destroy(gameObject);
        else
            battleStarted = false;
    }
}
