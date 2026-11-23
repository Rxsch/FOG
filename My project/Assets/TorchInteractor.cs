using UnityEngine;

public class TorchInteractor : MonoBehaviour
{
    public float range = 3f;
    public KeyCode key = KeyCode.E;

    void Update()
    {
        if (NoteUI.Instance != null)
        {
            if (NoteUI.Instance.IsOpen) return;
            if (NoteUI.Instance.closedFrame == Time.frameCount) return;
        }

        if (!Input.GetKeyDown(key)) return;

        if (Physics.Raycast(transform.position, transform.forward, out RaycastHit hit, range))
        {
            var note = hit.collider.GetComponentInParent<NoteItem>();
            if (note != null) { note.Read(); return; }

            var stand = hit.collider.GetComponentInParent<TorchStand>();
            if (stand != null) PuzzleManager.Instance.OnTorchPressed(stand);
        }
    }
}