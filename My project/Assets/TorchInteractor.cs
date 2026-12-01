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
        if (stand == null || stand.IsLit) return;

        FogFeedbackOverlay.RequestPrompt(key + "  LIGHT TORCH", 10);
        if (!Input.GetKeyDown(key)) return;

        PuzzleManager manager = PuzzleManager.Instance;
        if (manager != null)
            manager.OnTorchPressed(stand);
        else
            Debug.LogWarning("Torch interaction ignored: no PuzzleManager exists in this scene.", this);
    }
}
