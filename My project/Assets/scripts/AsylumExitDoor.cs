using UnityEngine;
using UnityEngine.SceneManagement;

// Attach to the stationary door trigger, not the swinging hinge.
[RequireComponent(typeof(BoxCollider))]
public class AsylumExitDoor : MonoBehaviour
{
    [SerializeField] private string nextSceneName = "Asylum";
    [SerializeField] private KeyCode interactKey = KeyCode.E;
    [SerializeField] private PuzzleManager puzzle;
    [SerializeField] private Transform player;

    private bool isUnlocked;
    private bool loadingScene;
    [SerializeField, Min(0.5f)] private float interactionDistance = 3f;
    private Renderer[] doorRenderers;
    private Camera playerView;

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

    private void Awake()
    {
        doorRenderers = GetComponentsInChildren<Renderer>(true);
        if (player == null)
        {
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            if (playerObject != null) player = playerObject.transform;
        }
        if (player != null) playerView = player.GetComponentInChildren<Camera>();
    }

    private void Update()
    {
        if (loadingScene || Time.timeScale <= 0f ||
            FogCodePanel.IsModalOpen || FogInventoryHUD.IsJournalOpen ||
            NoteUI.Instance?.IsOpen == true || !IsLookingAtDoor()) return;

        FogFeedbackOverlay.RequestPrompt(
            IsUnlocked ? "LEFT CLICK / " + interactKey + "  ENTER ASYLUM" : "ASYLUM — COMPLETE THE TORCH PUZZLE FIRST",
            20);

        if (!Input.GetMouseButtonDown(0) && !Input.GetButtonDown("Interact") &&
            !Input.GetKeyDown(interactKey)) return;
        if (!IsUnlocked)
        {
            FogFeedbackOverlay.ShowNotice("Solve the torch puzzle to unlock the exit.", 2f);
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(nextSceneName))
        {
            FogFeedbackOverlay.ShowNotice("Asylum is missing from the build scene list.", 3f);
            return;
        }

        loadingScene = true;
        FogSceneTransition.LoadScene(nextSceneName);
    }

    private bool IsLookingAtDoor()
    {
        Camera view = playerView != null && playerView.isActiveAndEnabled
            ? playerView : Camera.main;
        if (view == null) return false;

        bool foundBounds = false;
        Bounds bounds = new Bounds();
        foreach (Renderer doorRenderer in doorRenderers)
        {
            if (doorRenderer == null || !doorRenderer.enabled ||
                !doorRenderer.gameObject.activeInHierarchy) continue;
            if (!foundBounds)
            {
                bounds = doorRenderer.bounds;
                foundBounds = true;
            }
            else bounds.Encapsulate(doorRenderer.bounds);
        }
        if (!foundBounds) return false;

        // Use the visible doorway rather than the prefab's elevated trigger.
        bounds.Expand(0.2f);
        Ray aim = new Ray(view.transform.position, view.transform.forward);
        if (!bounds.IntersectRay(aim, out float distance) ||
            distance > interactionDistance) return false;

        // A wall in front of the doorway must still block interaction.
        if (Physics.Raycast(aim, out RaycastHit hit, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
            hit.distance + 0.15f < distance &&
            !hit.transform.IsChildOf(transform))
            return false;

        return true;
    }
}
