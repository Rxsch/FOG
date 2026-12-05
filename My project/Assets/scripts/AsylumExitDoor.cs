using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class AsylumExitDoor : MonoBehaviour
{
    [SerializeField] private string nextSceneName = "Asylum";
    [SerializeField] private KeyCode interactKey = KeyCode.E;
    [SerializeField] private PuzzleManager puzzle;
    [SerializeField] private Transform player;
    [SerializeField, Min(0.1f)] private float interactionDistance = 1.5f;

    private BoxCollider doorway;
    private bool isUnlocked;
    private bool loadingScene;

    private void Awake()
    {
        doorway = GetComponent<BoxCollider>();
    }

    public void UnlockDoor()
    {
        isUnlocked = true;
    }

    private void Update()
    {
        if (player == null || doorway == null || loadingScene || Time.timeScale <= 0f ||
            FogCodePanel.IsModalOpen || FogInventoryHUD.IsJournalOpen ||
            NoteUI.Instance?.IsOpen == true) return;

        // Distance to the stationary doorway works even without physics trigger events.
        Vector3 playerCenter = player.position + Vector3.up;
        if (doorway.bounds.SqrDistance(playerCenter) >
            interactionDistance * interactionDistance) return;

        bool unlocked = puzzle != null ? puzzle.IsSolved : isUnlocked;
        FogFeedbackOverlay.RequestPrompt(unlocked ? "LEFT CLICK / E  ENTER ASYLUM" :
            "ASYLUM - COMPLETE THE TORCH PUZZLE FIRST", 20);

        if (!Input.GetMouseButtonDown(0) && !Input.GetKeyDown(interactKey) &&
            !Input.GetButtonDown("Interact")) return;
        if (!unlocked)
        {
            FogFeedbackOverlay.ShowNotice("Solve the torch puzzle to enter Asylum.", 2f);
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
}
