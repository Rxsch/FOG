using UnityEngine;

public class InteractionCrosshair : MonoBehaviour
{
    public Camera playerCamera;
    public GameObject grabCrosshair;
    public float interactionDistance = 3f;

    private UnityEngine.UI.Graphic[] defaultGraphics;

    void Start()
    {
        if (grabCrosshair != null)
        {
            grabCrosshair.SetActive(false);
            Transform parent = grabCrosshair.transform.parent;
            if (parent != null)
                foreach (Transform child in parent)
                    if (child.name.Trim() == "Default_Crosshair")
                        defaultGraphics = child.GetComponentsInChildren<UnityEngine.UI.Graphic>(true);
        }
    }

    void LateUpdate()
    {
        bool modal = PauseMenu.IsPaused || Time.timeScale <= 0f ||
            FogInventoryHUD.IsJournalOpen || FogCodePanel.IsModalOpen ||
            (NoteUI.Instance != null && NoteUI.Instance.IsOpen);
        if (defaultGraphics != null)
            foreach (var graphic in defaultGraphics)
                if (graphic != null) graphic.enabled = !modal;
        if (grabCrosshair == null) return;

        if (modal || playerCamera == null || Time.timeScale <= 0f ||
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
