using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Shows a keyboard-driven, typewritten story recap before loading the next scene.
public class StoryRecap : MonoBehaviour
{
    // These recap beats and the destination scene can be edited per scene in the Inspector.
    [SerializeField] private string[] recapLines =
    {
        "Ren, Kiri, Rio, and Maya have followed the path laid out by the being they call their god.",
        "They seek the Malevolence, whose awakening could bring ruin to their world.",
        "Deep within a cavern, the party searches for a mysterious man whose magic may lead them to the Malevolence.",
        "But the cavern is full of traps, and time is running out."
    };
    [SerializeField] private DialogueSequence openingSequence;
    [SerializeField] private TMP_FontAsset introCutsceneFont;
    [SerializeField] private string nextSceneName = "Level 1";
    [SerializeField, Min(1f)] private float charactersPerSecond = 35f;
    [SerializeField, Min(0f)] private float arrowBobHeight = 8f;
    [SerializeField, Min(0f)] private float arrowBobSpeed = 4f;

    private TextMeshProUGUI dialogueText;
    private RectTransform continueArrow;
    private Vector2 arrowStartPosition;
    private string[] activeLines;
    private string activeDestination;
    private int currentLine;
    private int lineCharacterCount;
    private float revealProgress;
    private bool isTyping;
    private bool hasStarted;

    private void Start()
    {
        activeLines = recapLines;
        activeDestination = nextSceneName;
        if (openingSequence != null)
        {
            DialogueEntry[] entries = openingSequence.Entries;
            activeLines = new string[entries.Length];
            for (int i = 0; i < entries.Length; i++)
            {
                DialogueEntry entry = entries[i];
                string speaker = entry != null ? entry.Speaker : string.Empty;
                string text = entry != null ? entry.Text : string.Empty;
                activeLines[i] = string.IsNullOrWhiteSpace(speaker) ? text : speaker + ": " + text;
            }
        }

        if (activeLines == null || activeLines.Length == 0)
        {
            Debug.LogError("Story Recap needs at least one recap line.", this);
            enabled = false;
            return;
        }

        if (!BuildUI())
            return;

        hasStarted = true;
        ShowLine(0);
    }

    private void Update()
    {
        if (!hasStarted)
            return;

        Keyboard keyboard = Keyboard.current;
        // A press first completes an unfinished line; a later press advances past it.
        if (keyboard != null &&
            (keyboard.spaceKey.wasPressedThisFrame ||
             keyboard.enterKey.wasPressedThisFrame ||
             keyboard.numpadEnterKey.wasPressedThisFrame))
        {
            if (isTyping)
                FinishTyping();
            else
                AdvanceLine();
            return;
        }

        if (isTyping)
        {
            revealProgress += Mathf.Max(1f, charactersPerSecond) * Time.unscaledDeltaTime;
            dialogueText.maxVisibleCharacters = Mathf.Min(Mathf.FloorToInt(revealProgress), lineCharacterCount);

            if (dialogueText.maxVisibleCharacters >= lineCharacterCount)
                FinishTyping();
        }

        // Animate the prompt only after the current line has finished typing.
        if (continueArrow.gameObject.activeSelf)
        {
            float bob = Mathf.Sin(Time.unscaledTime * arrowBobSpeed) * arrowBobHeight * 0.5f;
            continueArrow.anchoredPosition = arrowStartPosition + Vector2.up * bob;
        }
    }

    private bool BuildUI()
    {
        // Construct the overlay at runtime so the scene only needs this controller object.
        GameObject canvasObject = new GameObject("Story Recap Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject backgroundObject = new GameObject("Black Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        backgroundObject.transform.SetParent(canvasObject.transform, false);
        RectTransform backgroundRect = backgroundObject.GetComponent<RectTransform>();
        backgroundRect.anchorMin = Vector2.zero;
        backgroundRect.anchorMax = Vector2.one;
        backgroundRect.offsetMin = Vector2.zero;
        backgroundRect.offsetMax = Vector2.zero;
        Image background = backgroundObject.GetComponent<Image>();
        background.color = Color.black;
        background.raycastTarget = false;

        GameObject textObject = new GameObject("Recap Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(canvasObject.transform, false);
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0.08f, 0.3f);
        textRect.anchorMax = new Vector2(0.92f, 0.7f);
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        dialogueText = textObject.GetComponent<TextMeshProUGUI>();
        dialogueText.font = introCutsceneFont != null ? introCutsceneFont : TMP_Settings.defaultFontAsset;
        if (dialogueText.font == null)
        {
            Debug.LogError("Story Recap could not find a default TextMesh Pro font asset.", this);
            enabled = false;
            Destroy(canvasObject);
            return false;
        }
        dialogueText.fontSize = 42f;
        dialogueText.color = Color.white;
        dialogueText.alignment = TextAlignmentOptions.Center;
        dialogueText.textWrappingMode = TextWrappingModes.Normal;
        dialogueText.raycastTarget = false;

        GameObject arrowObject = new GameObject("Continue Arrow", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        arrowObject.transform.SetParent(canvasObject.transform, false);
        continueArrow = arrowObject.GetComponent<RectTransform>();
        continueArrow.anchorMin = new Vector2(0.5f, 0.2f);
        continueArrow.anchorMax = new Vector2(0.5f, 0.2f);
        continueArrow.sizeDelta = new Vector2(80f, 60f);

        TextMeshProUGUI arrowText = arrowObject.GetComponent<TextMeshProUGUI>();
        arrowText.font = dialogueText.font;
        arrowText.text = "\u25BC";
        arrowText.fontSize = 34f;
        arrowText.color = new Color(0.8f, 0.86f, 1f);
        arrowText.alignment = TextAlignmentOptions.Center;
        arrowText.raycastTarget = false;

        arrowStartPosition = continueArrow.anchoredPosition;
        continueArrow.gameObject.SetActive(false);
        return true;
    }

    private void ShowLine(int lineIndex)
    {
        // TMP's visible-character limit provides the typewriter effect without editing the text.
        currentLine = lineIndex;
        dialogueText.text = activeLines[currentLine] ?? string.Empty;
        dialogueText.maxVisibleCharacters = 0;
        dialogueText.ForceMeshUpdate();
        lineCharacterCount = dialogueText.textInfo.characterCount;
        revealProgress = 0f;
        isTyping = lineCharacterCount > 0;

        if (!isTyping)
            FinishTyping();
    }

    private void FinishTyping()
    {
        dialogueText.maxVisibleCharacters = lineCharacterCount;
        isTyping = false;
        continueArrow.anchoredPosition = arrowStartPosition;
        continueArrow.gameObject.SetActive(true);
    }

    private void AdvanceLine()
    {
        // The final confirmation exits to the configured scene instead of wrapping to line one.
        int nextLineIndex = currentLine + 1;
        if (nextLineIndex < activeLines.Length)
        {
            continueArrow.gameObject.SetActive(false);
            ShowLine(nextLineIndex);
            return;
        }

        if (string.IsNullOrWhiteSpace(activeDestination))
        {
            Debug.LogError("Set Story Recap's next scene name before advancing past the final line.", this);
            return;
        }

        SceneManager.LoadScene(activeDestination);
    }

}
