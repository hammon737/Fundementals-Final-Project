using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;


public class LevelManager : MonoBehaviour
{
    [SerializeField] float sceneLoadDelay = 2f;

    public void LoadGame()
    {
        // Give menu feedback time to play before replacing the scene.
        StartCoroutine(WaitAndLoad("Level 1", 1f));
    }

    public void LoadStoryRecap()
    {
        // Preserve the menu's existing button-feedback delay before opening the recap.
        StartCoroutine(WaitAndLoad("Story Recap", 1f));
    }

    public void LoadGameOver()
    {
        StartCoroutine(WaitAndLoad("GameOver", 2f));
        StartCoroutine(WaitAndLoad("GameOver", sceneLoadDelay));
    }

    public void ReturnToMain()
    {
        SceneManager.LoadScene("MainMenu");
    }

    public void LoadTitleScreen()
    {
        SceneManager.LoadScene("TitleScreen");
    }

    public void QuitGame()
    {
        Debug.Log("Quitting game...");
        Application.Quit();
    }

    public void RestartGameOnLoss()
    {
        // Use the scene immediately before the current one in Build Settings as the retry target.
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex - 1);
    }

    IEnumerator WaitAndLoad(string sceneName, float delay)
    {
        // Use scaled game time so scene transitions respect pauses and slow motion.
        yield return new WaitForSeconds(delay);
        SceneManager.LoadScene(sceneName);
    }
}
