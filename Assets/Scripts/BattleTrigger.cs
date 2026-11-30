using UnityEngine;

// Starts the configured encounter once the player enters this object's 2D trigger.
[RequireComponent(typeof(BoxCollider2D))]
public sealed class BattleTrigger : MonoBehaviour
{
    [SerializeField] private BattleSystem battleSystem;
    [SerializeField] private EnemyDefinition[] encounterEnemies;
    [SerializeField] private Sprite battleRoomBackground;
    [SerializeField] private AudioSource oneWingedAngel;
    // Compare the collider's root so child colliders on the player are recognized too.
    [SerializeField] private string playerTag = "Player";

    // Lock only after StartBattle succeeds, allowing failed starts to be retried on re-entry.
    private bool battleStarted;

    private void Awake()
    {
        // Enforce trigger behavior even if this component is added to a solid collider in the Inspector.
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // Ignore non-player overlaps and duplicate player colliders during the active encounter.
        if (!battleStarted && other.transform.root.CompareTag(playerTag))
            TriggerBattle();
    }

    public void TriggerBattle()
    {
        if (battleStarted)
            return;

        if (battleSystem == null)
            battleSystem = FindAnyObjectByType<BattleSystem>();

        if (battleSystem == null)
        {
            Debug.LogError("BattleTrigger could not find a BattleSystem in the scene.", this);
            return;
        }

        if (!battleSystem.StartBattle(encounterEnemies, battleRoomBackground))
            return;

        // A successful start guarantees the close callback belongs to this encounter.
        battleStarted = true;

        // Subscribe only after a battle starts so the music stops with this encounter.
        battleSystem.BattleClosed += StopBattleMusic;
        if (oneWingedAngel != null && encounterEnemies[0] != null && encounterEnemies[0].DisplayName == "Sephiroth")
        {
            oneWingedAngel.Play();
        }
    }

    private void StopBattleMusic()
    {
        if (oneWingedAngel != null)
            oneWingedAngel.Stop();

        battleSystem.BattleClosed -= StopBattleMusic;
    }
}
