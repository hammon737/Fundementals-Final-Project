using UnityEngine;
using UnityEngine.SceneManagement;

public class SwitchLevels : MonoBehaviour
{
    [SerializeField] private string sceneName = string.Empty;

    void OnTriggerEnter2D(Collider2D other)
    {
        if (CompareTag(other.tag))
        {
            if (other.CompareTag("Player"))
            {
                SceneManager.LoadScene(sceneName);
            }
        }
    }
}
