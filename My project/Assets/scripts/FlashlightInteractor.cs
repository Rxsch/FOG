using UnityEngine;

public class FlashlightInteractor : MonoBehaviour
{
    public Camera playerCamera;
    public float interactionDistance = 3f;

    void Update()
    {
        if (Time.timeScale <= 0f || FogCodePanel.IsModalOpen ||
            (NoteUI.Instance != null &&
             (NoteUI.Instance.IsOpen || NoteUI.Instance.closedFrame == Time.frameCount)))
            return;

        if (playerCamera == null) return;

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);

        if (Physics.Raycast(ray, out RaycastHit hit, interactionDistance))
        {
            UVFlashlightPickup flashlight =
                hit.collider.GetComponentInParent<UVFlashlightPickup>();

            if (flashlight != null)
            {
                FogFeedbackOverlay.RequestPrompt("E  PICK UP UV LIGHT", 15);
                if (Input.GetKeyDown(KeyCode.E))
                    flashlight.PickUp();
            }
        }
    }
}
