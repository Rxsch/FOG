using System.Collections.Generic;
using UnityEngine;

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
