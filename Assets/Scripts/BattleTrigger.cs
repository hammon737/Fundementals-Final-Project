using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Starts the configured encounter once the player enters this object's 2D trigger.
[RequireComponent(typeof(BoxCollider2D))]
public sealed class BattleTrigger : MonoBehaviour
{
    [SerializeField] private BattleSystem battleSystem;
    [SerializeField] private EnemyDefinition[] encounterEnemies;
    [SerializeField] private Sprite battleRoomBackground;
    [SerializeField] private AudioSource oneWingedAngel;
    [SerializeField] private DialogueSystem dialogueSystem;
    [SerializeField] private DialogueSequence dialogueAfterVictory;
    [SerializeField] private Font victoryDialogueFont;
    [SerializeField] private bool destroyAfterVictoryDialogue;
    [SerializeField] private bool destroyBeforeVictoryDialogue;
    [SerializeField] private string sceneAfterVictory;
    [SerializeField, Min(0f)] private float fadeToBlackDuration = 1f;
    // Compare the collider's root so child colliders on the player are recognized too.
    [SerializeField] private string playerTag = "Player";
    [SerializeField] private bool startBattleOnSceneLoad;

    // Lock only after StartBattle succeeds, allowing failed starts to be retried on re-entry.
    private bool battleStarted;

    private void Awake()
    {
        // Enforce trigger behavior even if this component is added to a solid collider in the Inspector.
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    private void Start()
    {
        if (startBattleOnSceneLoad)
            TriggerBattle();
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
        battleSystem.BattleClosed += HandleBattleClosed;
        if (oneWingedAngel != null && encounterEnemies[0] != null && encounterEnemies[0].DisplayName == "Sephiroth")
        {
            oneWingedAngel.Play();
        }
    }

    private void HandleBattleClosed()
    {
        if (oneWingedAngel != null)
            oneWingedAngel.Stop();

        battleSystem.BattleClosed -= HandleBattleClosed;
        if (!battleSystem.LastBattleWasVictory)
        {
            battleStarted = false;
            return;
        }

        if (dialogueAfterVictory != null)
            battleSystem.StartCoroutine(PlayPostVictorySequence());
        else
            battleSystem.StartCoroutine(LoadPostVictoryScene());
    }

    private IEnumerator LoadPostVictoryScene()
    {
        string destinationScene = sceneAfterVictory;
        if (string.IsNullOrWhiteSpace(destinationScene))
            destinationScene = LevelManager.GetNextScene(SceneManager.GetActiveScene().name);

        if (!string.IsNullOrWhiteSpace(destinationScene))
        {
            yield return FadeToBlack(fadeToBlackDuration);
            Destroy(gameObject);
            SceneManager.LoadScene(destinationScene);
            yield break;
        }

        Destroy(gameObject);
    }

    private IEnumerator PlayPostVictorySequence()
    {
        GameObject triggerObject = gameObject;
        DialogueSequence victoryDialogue = dialogueAfterVictory;
        bool destroyBeforeDialogue = destroyBeforeVictoryDialogue;
        bool destroyAfterDialogue = destroyAfterVictoryDialogue;
        string destinationScene = sceneAfterVictory;
        float fadeDuration = fadeToBlackDuration;

        DialogueSystem activeDialogueSystem = dialogueSystem != null
            ? dialogueSystem
            : FindAnyObjectByType<DialogueSystem>();
        if (activeDialogueSystem == null)
        {
            Debug.LogError("BattleTrigger could not find a DialogueSystem for the victory dialogue.", battleSystem);
            Destroy(triggerObject);
            yield break;
        }

        PlayerMove playerMovement = FindAnyObjectByType<PlayerMove>();
        if (playerMovement != null)
            playerMovement.SetMovementPaused(true);

        activeDialogueSystem.StartDialogue(victoryDialogue.ToDialogueLines(), victoryDialogueFont);
        if (!activeDialogueSystem.IsShowing)
        {
            Debug.LogError("BattleTrigger could not start the post-victory dialogue.", battleSystem);
            if (playerMovement != null)
                playerMovement.SetMovementPaused(false);
            Destroy(triggerObject);
            yield break;
        }

        if (destroyBeforeDialogue)
            Destroy(triggerObject);

        while (activeDialogueSystem.IsShowing)
            yield return null;

        if (destroyAfterDialogue || !destroyBeforeDialogue)
            Destroy(triggerObject);

        if (!string.IsNullOrWhiteSpace(destinationScene))
        {
            yield return FadeToBlack(fadeDuration);
            SceneManager.LoadScene(destinationScene);
            yield break;
        }

        destinationScene = LevelManager.GetNextScene(SceneManager.GetActiveScene().name);
        if (!string.IsNullOrWhiteSpace(destinationScene))
        {
            yield return FadeToBlack(fadeDuration);
            SceneManager.LoadScene(destinationScene);
            yield break;
        }

        if (playerMovement != null)
            playerMovement.SetMovementPaused(false);
    }

    private static IEnumerator FadeToBlack(float duration)
    {
        GameObject canvasObject = new GameObject(
            "Victory Fade Canvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        GameObject imageObject = new GameObject(
            "Black Fade",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        imageObject.transform.SetParent(canvasObject.transform, false);
        RectTransform imageRect = imageObject.GetComponent<RectTransform>();
        imageRect.anchorMin = Vector2.zero;
        imageRect.anchorMax = Vector2.one;
        imageRect.offsetMin = Vector2.zero;
        imageRect.offsetMax = Vector2.zero;

        Image image = imageObject.GetComponent<Image>();
        image.color = new Color(0f, 0f, 0f, 0f);
        image.raycastTarget = false;

        float safeDuration = Mathf.Max(0.01f, duration);
        float elapsed = 0f;
        while (elapsed < safeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            image.color = new Color(0f, 0f, 0f, Mathf.Clamp01(elapsed / safeDuration));
            yield return null;
        }

        image.color = Color.black;
    }
}
