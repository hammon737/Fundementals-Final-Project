using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Reveals the first level from black after the story recap hands control to gameplay.
public sealed class SceneFadeIn : MonoBehaviour
{
    [SerializeField, Min(0f)] private float fadeDuration = 1.25f;

    private void Awake()
    {
        // Create the overlay at runtime so the level only needs this small controller component.
        GameObject canvasObject = new GameObject("Scene Fade Canvas", typeof(RectTransform), typeof(Canvas));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        // Render above the normal HUD until the fade finishes.
        canvas.sortingOrder = short.MaxValue;

        GameObject imageObject = new GameObject("Black Fade", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        imageObject.transform.SetParent(canvasObject.transform, false);

        RectTransform imageRect = imageObject.GetComponent<RectTransform>();
        imageRect.anchorMin = Vector2.zero;
        imageRect.anchorMax = Vector2.one;
        imageRect.offsetMin = Vector2.zero;
        imageRect.offsetMax = Vector2.zero;

        Image image = imageObject.GetComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = false;
        StartCoroutine(FadeOut(image, canvasObject));
    }

    private IEnumerator FadeOut(Image image, GameObject canvasObject)
    {
        float duration = Mathf.Max(0.01f, fadeDuration);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            // Unscaled time keeps the reveal moving even if the arriving scene starts paused.
            elapsed += Time.unscaledDeltaTime;
            Color color = image.color;
            color.a = 1f - Mathf.Clamp01(elapsed / duration);
            image.color = color;
            yield return null;
        }

        Destroy(canvasObject);
    }
}
