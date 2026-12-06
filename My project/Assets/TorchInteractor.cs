using UnityEngine;

// Uses the same target for the prompt, hand HUD and E-key interaction.
public class TorchInteractor : MonoBehaviour
{
    public float range = 3f;
    public KeyCode key = KeyCode.E;

    [SerializeField] private GameObject grabHandUI;
    [SerializeField] private GameObject defaultCrosshair;

    private bool showHand;

    private static bool InteractionBlocked()
    {
        return Time.timeScale <= 0f || PauseMenu.IsPaused ||
            FogInventoryHUD.IsJournalOpen || FogCodePanel.IsModalOpen ||
            (NoteUI.Instance != null &&
             (NoteUI.Instance.IsOpen || NoteUI.Instance.closedFrame == Time.frameCount));
    }

    private void Update()
    {
        showHand = false;
        if (InteractionBlocked()) return;

        if (!Physics.Raycast(transform.position, transform.forward, out RaycastHit hit, range))
            return;

        NoteItem note = hit.collider.GetComponentInParent<NoteItem>();
        if (note != null)
        {
            if (!note.isActiveAndEnabled || NoteUI.Instance == null || !NoteUI.Instance.IsReady)
                return;

            showHand = true;
            FogFeedbackOverlay.RequestPrompt(key + "  READ NOTE", 10);
            if (Input.GetKeyDown(key)) note.Read();
            return;
        }

        TorchStand stand = hit.collider.GetComponentInParent<TorchStand>();
        if (stand == null || !stand.isActiveAndEnabled) return;
        PuzzleManager manager = PuzzleManager.Instance;
        if (manager == null || !manager.CanInteract) return;

        showHand = true;
        FogFeedbackOverlay.RequestPrompt(key + (stand.IsLit ? "  EXTINGUISH" : "  LIGHT"), 10);
        if (!Input.GetKeyDown(key)) return;

        manager.OnTorchPressed(stand);
        showHand = manager.CanInteract;
    }

    private void LateUpdate()
    {
        // Recheck modals after all Update calls (for example when a note opens).
        bool visible = !InteractionBlocked();
        SetVisible(grabHandUI, visible && showHand);
        SetVisible(defaultCrosshair, visible && !showHand);
    }

    private void OnDisable()
    {
        SetVisible(grabHandUI, false);
        SetVisible(defaultCrosshair, false);
    }

    private static void SetVisible(GameObject target, bool visible)
    {
        if (target != null && target.activeSelf != visible)
            target.SetActive(visible);
    }
}
