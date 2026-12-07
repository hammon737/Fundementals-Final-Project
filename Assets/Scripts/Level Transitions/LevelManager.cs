using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;


// Centralized scene-transition entry points for menu and game-over buttons.
public class LevelManager : MonoBehaviour
{
    [SerializeField] float sceneLoadDelay = 2f;
    private static string retrySceneName;

    private static readonly string[] StorySequence =
    {
        "Level 1",
        "Level 2",
        "Level 3"
    };

    private void Awake()
    {
        string activeScene = SceneManager.GetActiveScene().name;
        if (activeScene != "MainMenu" &&
            activeScene != "TitleScreen" &&
            activeScene != "Story Recap" &&
            activeScene != "GameOver" &&
            activeScene != "Credits")
            retrySceneName = activeScene;
    }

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
        StartCoroutine(WaitAndLoad("GameOver", sceneLoadDelay));
    }

    public void LoadNextLevel()
    {
        string nextScene = GetNextScene(SceneManager.GetActiveScene().name);
        if (string.IsNullOrWhiteSpace(nextScene))
        {
            Debug.LogError("No next story scene is configured after " + SceneManager.GetActiveScene().name + ".", this);
            return;
        }

        SceneManager.LoadScene(nextScene);
    }

    public static string GetNextScene(string sceneName)
    {
        if (sceneName == "Level 4")
            return "Level 5";

        if (sceneName == "Level 3")
            return "Final Boss Encounter";

        for (int i = 0; i < StorySequence.Length - 1; i++)
        {
            if (StorySequence[i] == sceneName)
                return StorySequence[i + 1];
        }

        return null;
    }

    public void ReturnToMain()
    {
        SceneManager.LoadScene("MainMenu");
    }


    public void LoadTitleScreen()
    {
        SceneManager.LoadScene("TitleScreen");
    }

    public void LoadCredits()
    {
        StartCoroutine(WaitAndLoad("Credits", 1f));
    }

    public void QuitGame()
    {
        Debug.Log("Quitting game...");
        Application.Quit();
    }

    public void RestartGameOnLoss()
    {
        if (string.IsNullOrWhiteSpace(retrySceneName))
        {
            Debug.LogError("No gameplay scene is available to retry.", this);
            return;
        }

        if (GameState.Instance != null)
            GameState.Instance.RestorePartyAfterDefeat();
        SceneManager.LoadScene(retrySceneName);
    }

    IEnumerator WaitAndLoad(string sceneName, float delay)
    {
        // Use scaled game time so scene transitions respect pauses and slow motion.
        yield return new WaitForSeconds(delay);
        SceneManager.LoadScene(sceneName);
    }
}
