using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Builds and scrolls a runtime credits canvas, then returns to the title scene.
public sealed class CreditsRoll : MonoBehaviour
{
    [SerializeField, TextArea(8, 40)] private string creditsText =
        "THANK YOU FOR PLAYING\n\nCreated by\n[Your Name]\n\nWriting\n[Add credits]\n\nArt and Design\n[Add credits]\n\nMusic and Sound\n[Add credits]\n\nSpecial Thanks\n[Add credits]";
    [SerializeField, Min(1f)] private float scrollSpeed = 45f;
    [SerializeField, Min(0f)] private float postRollPause = 2f;
    [SerializeField, Min(12f)] private float fontSize = 42f;
    [SerializeField] private TMP_FontAsset creditsFont;
    [SerializeField] private string titleSceneName = "MainMenu";

    private IEnumerator Start()
    {
        // Validate authored output before constructing UI.
        if (string.IsNullOrWhiteSpace(creditsText))
        {
            Debug.LogError("CreditsRoll needs credit text before the credits can play.", this);
            yield break;
        }

        if (string.IsNullOrWhiteSpace(titleSceneName))
        {
            Debug.LogError("CreditsRoll needs a title scene name to load after the credits.", this);
            yield break;
        }

        GameObject canvasObject = new GameObject(
            "Credits Canvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject backgroundObject = new GameObject(
            "Black Background",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        backgroundObject.transform.SetParent(canvasObject.transform, false);
        RectTransform backgroundRect = backgroundObject.GetComponent<RectTransform>();
        backgroundRect.anchorMin = Vector2.zero;
        backgroundRect.anchorMax = Vector2.one;
        backgroundRect.offsetMin = Vector2.zero;
        backgroundRect.offsetMax = Vector2.zero;
        Image background = backgroundObject.GetComponent<Image>();
        background.color = Color.black;
        background.raycastTarget = false;

        GameObject textObject = new GameObject(
            "Credits Text",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        textObject.transform.SetParent(canvasObject.transform, false);
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0.1f, 0f);
        textRect.anchorMax = new Vector2(0.9f, 0f);
        textRect.pivot = new Vector2(0.5f, 0f);
        textRect.sizeDelta = new Vector2(0f, 100f);

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.font = creditsFont != null
            ? creditsFont
            : Resources.Load<TMP_FontAsset>("Fonts & Materials/FOT-NEWRODIN PRO EB SDF");
        if (text.font == null)
        {
            Debug.LogError("CreditsRoll could not find a default Text Mesh Pro font asset.", this);
            Destroy(canvasObject);
            yield break;
        }

        text.text = creditsText;
        text.fontSize = fontSize;
        text.color = Color.white;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        yield return null;
        text.ForceMeshUpdate();

        float textHeight = Mathf.Max(100f, text.preferredHeight);
        textRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, textHeight);
        float canvasHeight = canvas.pixelRect.height / Mathf.Max(0.01f, canvas.scaleFactor);
        if (canvasHeight <= 0f)
        {
            Debug.LogError("CreditsRoll could not determine the screen height for its scroll.", this);
            Destroy(canvasObject);
            yield break;
        }
        textRect.anchoredPosition = new Vector2(0f, -textHeight - 20f);

        while (textRect.anchoredPosition.y < canvasHeight + 20f)
        {
            textRect.anchoredPosition += Vector2.up * Mathf.Max(1f, scrollSpeed) * Time.unscaledDeltaTime;
            yield return null;
        }

        if (postRollPause > 0f)
            yield return new WaitForSecondsRealtime(postRollPause);

        SceneManager.LoadScene(titleSceneName);
    }
}
