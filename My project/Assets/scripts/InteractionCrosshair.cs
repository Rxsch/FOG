using UnityEngine;

public class InteractionCrosshair : MonoBehaviour
{
    public Camera playerCamera;
    public GameObject grabCrosshair;
    public float interactionDistance = 3f;

    void Start()
    {
        if (grabCrosshair != null)
            grabCrosshair.SetActive(false);
    }

    void Update()
    {
        if (grabCrosshair == null) return;

        if (playerCamera == null || Time.timeScale <= 0f ||
            FogCodePanel.IsModalOpen ||
            (NoteUI.Instance != null &&
             (NoteUI.Instance.IsOpen || NoteUI.Instance.closedFrame == Time.frameCount)))
        {
            grabCrosshair.SetActive(false);
            return;
        }

        bool showHand = false;
        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);

        if (Physics.Raycast(ray, out RaycastHit hit, interactionDistance) &&
            hit.collider.CompareTag("Interactable"))
        {
            showHand = true;
        }

        grabCrosshair.SetActive(showHand);
    }
}
