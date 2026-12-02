using UnityEngine;

// Shows unobtrusive hints without changing the E-key puzzle interaction.
public class TorchInteractor : MonoBehaviour
{
    public float range = 3f;
    public KeyCode key = KeyCode.E;

    private void Update()
    {
        if (Time.timeScale == 0f) return;
        if (NoteUI.Instance != null &&
            (NoteUI.Instance.IsOpen || NoteUI.Instance.closedFrame == Time.frameCount))
            return;

        if (!Physics.Raycast(transform.position, transform.forward, out RaycastHit hit, range))
            return;

        NoteItem note = hit.collider.GetComponentInParent<NoteItem>();
        if (note != null)
        {
            FogFeedbackOverlay.RequestPrompt(key + "  READ NOTE", 10);
            if (Input.GetKeyDown(key)) note.Read();
            return;
        }

        TorchStand stand = hit.collider.GetComponentInParent<TorchStand>();
        if (stand == null) return;
        PuzzleManager manager = PuzzleManager.Instance;
        if (manager == null || !manager.CanInteract) return;

        FogFeedbackOverlay.RequestPrompt(key + (stand.IsLit ? "  EXTINGUISH — " : "  IGNITE — ") + MemoryLabel(stand.torchId), 10);
        if (!Input.GetKeyDown(key)) return;

        manager.OnTorchPressed(stand);
    }
    // Labels are narrative clues, not the solution order or room arrangement.
    private static string MemoryLabel(int id)
    {
        switch (id)
        {
            case 1: return "DRINKING";
            case 2: return "DIVORCE";
            case 3: return "HOSPITAL";
            case 4: return "CRASH";
            default: return "TORCH";
        }
    }

}
