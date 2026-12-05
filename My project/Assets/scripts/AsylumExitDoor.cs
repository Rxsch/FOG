using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Attach to the stationary door trigger, not the swinging hinge.
[RequireComponent(typeof(BoxCollider))]
public class AsylumExitDoor : MonoBehaviour
{
    [SerializeField] private string nextSceneName = "Asylum";
    [SerializeField] private KeyCode interactKey = KeyCode.E;
    [SerializeField] private PuzzleManager puzzle;

    private bool isUnlocked;
    private bool loadingScene;
    private readonly HashSet<Collider> nearbyColliders = new HashSet<Collider>();

    private bool IsUnlocked => puzzle != null ? puzzle.IsSolved : isUnlocked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterSchoolExit()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        ConfigureSchoolExit(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ConfigureSchoolExit(scene);
    }

    private static void ConfigureSchoolExit(Scene scene)
    {
        if (scene.name != "School") return;

        // Door (3) may be a scene-only prefab instance, so bind it when School loads.
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform candidate in root.GetComponentsInChildren<Transform>(true))
            {
                if (candidate.name != "Door (3)") continue;
                AsylumExitDoor exit = candidate.GetComponent<AsylumExitDoor>();
                if (exit == null) exit = candidate.gameObject.AddComponent<AsylumExitDoor>();
                exit.puzzle = FindFirstObjectByType<PuzzleManager>();
                exit.nextSceneName = "Asylum";
                candidate.GetComponent<BoxCollider>().isTrigger = true;
                return;
            }
        }
        Debug.LogWarning("School exit Door (3) is missing. Save the scene containing that door.");
    }

    public void UnlockDoor()
    {
        isUnlocked = true;
    }

    private void Update()
    {
        nearbyColliders.RemoveWhere(collider => collider == null || !collider.enabled ||
            !collider.gameObject.activeInHierarchy);
        if (nearbyColliders.Count == 0 || loadingScene || Time.timeScale <= 0f ||
            FogCodePanel.IsModalOpen || FogInventoryHUD.IsJournalOpen ||
            NoteUI.Instance?.IsOpen == true) return;

        FogFeedbackOverlay.RequestPrompt(
            IsUnlocked ? interactKey + "  ENTER ASYLUM" : "COMPLETE THE TORCH PUZZLE FIRST",
            20);

        if (!Input.GetButtonDown("Interact") && !Input.GetKeyDown(interactKey)) return;
        if (!IsUnlocked)
        {
            FogFeedbackOverlay.ShowNotice("Solve the torch puzzle to unlock the exit.", 2f);
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(nextSceneName))
        {
            Debug.LogError($"Scene '{nextSceneName}' is not included in the Build Profiles scene list.", this);
            return;
        }

        loadingScene = true;
        FogSceneTransition.LoadScene(nextSceneName);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Reach") || other.CompareTag("Player"))
            nearbyColliders.Add(other);
    }

    private void OnTriggerExit(Collider other)
    {
        nearbyColliders.Remove(other);
    }

    private void OnDisable()
    {
        nearbyColliders.Clear();
    }
}
