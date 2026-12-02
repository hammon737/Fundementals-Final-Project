using UnityEngine;
using UnityEngine.EventSystems;

// Plays one UI hover effect through the attached AudioSource.
public class HoverSounds : MonoBehaviour, IPointerEnterHandler
{
    [SerializeField] AudioSource audioSource;
    [SerializeField] AudioClip hoverClip;

    public void OnPointerEnter(PointerEventData eventData)
    {
        // UI pointer events call this when the cursor enters the attached element.
        if (audioSource != null && hoverClip != null)
        {
            audioSource.PlayOneShot(hoverClip);
        }
    }
}
