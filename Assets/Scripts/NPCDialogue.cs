using System;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Collider2D))]
// Handles NPC dialogue, optional follow-up battles, and player movement locking.
public class NPCDialogue : MonoBehaviour
{
    [SerializeField] DialogueSystem dialogueSystem;
    [SerializeField] DialogueSequence dialogueSequence;
    [SerializeField] string playerTag = "Player";
    // Enable for cutscene dialogue that should begin on contact; leave off for E-key interactions.
    [SerializeField] bool startOnEnter;
    [SerializeField] EnemyDefinition[] battleEnemies = Array.Empty<EnemyDefinition>();
    [SerializeField] AudioSource battleMusic;

    bool playerInRange;
    bool waitingForDialogue;
    bool waitingForBattle;
    bool hasTriggeredOnEnter;
    PlayerMove playerMovement;
    BattleSystem battleSystem;
    Collider2D interactionArea;

    private void Awake()
    {
        interactionArea = GetComponent<Collider2D>();
        if (!interactionArea.isTrigger)
            Debug.LogWarning("NPCDialogue requires its Collider2D to have Is Trigger enabled.", this);
    }

    private void Update()
    {
        if (waitingForDialogue && dialogueSystem != null && !dialogueSystem.IsShowing)
        {
            waitingForDialogue = false;
            StartFollowUpBattle();
        }

        Keyboard keyboard = Keyboard.current;
        if (!playerInRange || keyboard == null || !keyboard.eKey.wasPressedThisFrame)
            return;
        battleSystem = FindAnyObjectByType<BattleSystem>();
        if (battleSystem != null && battleSystem.IsBattleActive)
            return;

        StartSequence();
    }

    private bool StartSequence()
    {
        // Shared entry point keeps automatic and button-triggered dialogue validation consistent.
        if (dialogueSystem == null)
        {
            Debug.LogError("Assign a DialogueSystem to this NPC.", this);
            return false;
        }

        if (dialogueSequence == null)
        {
            Debug.LogError("Assign a DialogueSequence or TestDialogue asset to this NPC.", this);
            return false;
        }

        if (dialogueSystem.IsShowing || waitingForDialogue || waitingForBattle)
            return false;

        DialogueSystem.DialogueLine[] lines = dialogueSequence.ToDialogueLines();
        if (lines.Length == 0)
        {
            Debug.LogError("The assigned DialogueSequence has no entries.", this);
            return false;
        }

        if (playerMovement == null)
            playerMovement = FindAnyObjectByType<PlayerMove>();
        if (playerMovement != null)
            playerMovement.SetMovementPaused(true);

        dialogueSystem.StartDialogue(lines);
        if (!dialogueSystem.IsShowing)
        {
            if (playerMovement != null)
                playerMovement.SetMovementPaused(false);
            return false;
        }

        waitingForDialogue = true;
        return true;
    }

    private void StartFollowUpBattle()
    {
        if (battleEnemies == null || battleEnemies.Length == 0)
        {
            if (playerMovement != null)
                playerMovement.SetMovementPaused(false);
            return;
        }

        if (battleSystem == null)
            battleSystem = FindAnyObjectByType<BattleSystem>();
        if (battleSystem == null)
        {
            Debug.LogError("NPCDialogue could not find a BattleSystem for its follow-up encounter.", this);
            if (playerMovement != null)
                playerMovement.SetMovementPaused(false);
            return;
        }

        if (!battleSystem.StartBattle(battleEnemies))
        {
            Debug.LogError("NPCDialogue could not start its follow-up encounter.", this);
            if (playerMovement != null)
                playerMovement.SetMovementPaused(false);
            return;
        }

        waitingForBattle = true;
        battleSystem.BattleClosed += ResumePlayerAfterBattle;
        if (battleMusic != null)
            battleMusic.Play();
    }

    private void ResumePlayerAfterBattle()
    {
        bool wasVictory = battleSystem != null && battleSystem.LastBattleWasVictory;
        if (battleSystem != null)
            battleSystem.BattleClosed -= ResumePlayerAfterBattle;
        if (battleMusic != null)
            battleMusic.Stop();
        waitingForBattle = false;
        if (playerMovement != null)
            playerMovement.SetMovementPaused(false);

        if (wasVictory)
            Destroy(gameObject);
        else
            hasTriggeredOnEnter = false;
    }

    private void OnDisable()
    {
        if (battleSystem != null)
            battleSystem.BattleClosed -= ResumePlayerAfterBattle;
        if (battleMusic != null)
            battleMusic.Stop();
        if (playerMovement != null && (waitingForDialogue || waitingForBattle))
            playerMovement.SetMovementPaused(false);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // Check the root so child colliders on the player count as the same character.
        if (other.transform.root.CompareTag(playerTag) && !playerInRange)
        {
            playerInRange = true;
            playerMovement = other.GetComponentInParent<PlayerMove>();
            // Start the cutscene once on entry; dialogue line advancement remains manual.
            if (startOnEnter && !hasTriggeredOnEnter)
            {
                hasTriggeredOnEnter = true;
                StartSequence();
            }
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.transform.root.CompareTag(playerTag))
            playerInRange = false;
    }
}
