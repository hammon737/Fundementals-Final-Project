using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SwitchLevels : MonoBehaviour
{
    [SerializeField] float levelLoadDelay = 1f;
    [SerializeField] bool basic;
    [SerializeField] bool secret;
    [SerializeField] bool finale;

    void OnTriggerEnter2D(Collider2D other)
    {
        if (basic == true)
        {
            if (other.CompareTag("Player"))
            {
                StartCoroutine(LoadNextLevel());
            }

        }
        else if (secret == true)
        {
            if (other.CompareTag("Player"))
            {
                StartCoroutine(LoadSecretBoss());
            }
        }
        else if (finale == true)
        {
            if (other.CompareTag("Player"))
            {
                StartCoroutine(GoToFinale());
            }
        }

    }

    IEnumerator LoadNextLevel()
    {
        yield return new WaitForSecondsRealtime(levelLoadDelay);
        int currentSceneIndex = SceneManager.GetActiveScene().buildIndex;
        int nextSceneIndex = currentSceneIndex + 1;

        SceneManager.LoadScene(nextSceneIndex);
    }

    IEnumerator LoadSecretBoss()
    {
        yield return new WaitForSecondsRealtime(levelLoadDelay);
        SceneManager.LoadScene("Secret Boss");
    }

    IEnumerator GoToFinale()
    {
        yield return new WaitForSecondsRealtime(levelLoadDelay);
        SceneManager.LoadScene("Final Boss Encounter");
    }
}
