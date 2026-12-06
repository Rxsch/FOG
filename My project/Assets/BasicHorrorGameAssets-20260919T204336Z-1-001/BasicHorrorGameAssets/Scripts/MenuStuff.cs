using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MenuStuff : MonoBehaviour
{
    public string nextSceneName; // Name of the next scene to load

    private void Start()
    {
        // Makes sure the mouse works when returning from the game
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 1f;
    }

    public void B_LoadScene()
    {
        FogSceneTransition.LoadScene(nextSceneName);
    }

    public void B_QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
    
    // DeathScene buttons
    public void RetryCarnivalPuzzle2()
    {
        FogSceneTransition.LoadScene(CarnivalProgressManager.HasPendingRetry
            ? "Carnival_Combined" : "Carnival_Puzzle2");
    }

    public void GoToMainMenu()
    {
        CarnivalProgressManager.ClearRetryCheckpoint();
        FogSceneTransition.LoadScene("mainMenu");
    }
}
