using UnityEngine;

// An exit door that is only usable after PuzzleManager has solved the puzzle.
[RequireComponent(typeof(Collider))]
public class AsylumExitDoor : MonoBehaviour
{
    [SerializeField] private string nextSceneName = "Asylum";
    [SerializeField] private KeyCode interactKey = KeyCode.E;

    private bool isUnlocked;
    private bool playerNearby;
    private bool loadingScene;

    // Called by PuzzleManager.onSolved (the existing event also opens the door).
    public void UnlockDoor()
    {
        isUnlocked = true;
    }

    private void Update()
    {
        if (!playerNearby || loadingScene || Time.timeScale == 0f) return;

        FogFeedbackOverlay.RequestPrompt(
            isUnlocked ? interactKey + "  ENTER ASYLUM" : "DOOR LOCKED",
            20);

        if (!isUnlocked || !Input.GetKeyDown(interactKey)) return;

        if (!Application.CanStreamedLevelBeLoaded(nextSceneName))
        {
            Debug.LogError($"Scene '{nextSceneName}' is not included in the Build Profiles scene list.", this);
            return;
        }

        loadingScene = true;
        Time.timeScale = 1f;
        FogSceneTransition.LoadScene(nextSceneName);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Reach") || other.CompareTag("Player"))
            playerNearby = true;
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Reach") || other.CompareTag("Player"))
            playerNearby = false;
    }
}
