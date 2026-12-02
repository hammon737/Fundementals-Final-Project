using UnityEngine;
using UnityEngine.SceneManagement;

// Loads a configured scene when the matching 2D collider enters this trigger.
public class SwitchLevels : MonoBehaviour
{
    [SerializeField] private string sceneName = string.Empty;

    void OnTriggerEnter2D(Collider2D other)
    {
        // Match the trigger object's tag, then require the collider to belong to the player.
        if (CompareTag(other.tag))
        {
            if (other.CompareTag("Player"))
            {
                string destination = sceneName;
                if (string.IsNullOrWhiteSpace(destination))
                    destination = LevelManager.GetNextScene(SceneManager.GetActiveScene().name);

                if (string.IsNullOrWhiteSpace(destination))
                {
                    Debug.LogError("SwitchLevels has no destination scene configured.", this);
                    return;
                }

                SceneManager.LoadScene(destination);
            }
        }
    }
}
