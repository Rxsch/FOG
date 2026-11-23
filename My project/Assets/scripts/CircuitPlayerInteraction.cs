using UnityEngine;

public class CircuitPlayerInteractor : MonoBehaviour
{
    public Camera playerCamera;
    public float interactionDistance = 3f;

    // Existing hand icon from HUD
    public GameObject grabCrosshair;

    void Update()
    {
        bool lookingAtInteractable = false;

        Ray ray = new Ray(
            playerCamera.transform.position,
            playerCamera.transform.forward
        );

        if (Physics.Raycast(ray, out RaycastHit hit, interactionDistance))
        {
            CircuitButton circuitButton =
                hit.collider.GetComponent<CircuitButton>();

            PuzzleResetButton resetButton =
                hit.collider.GetComponent<PuzzleResetButton>();

            // Show hand if looking at either type of button
            if (circuitButton != null || resetButton != null)
            {
                lookingAtInteractable = true;
            }

            // Press E
            if (Input.GetKeyDown(KeyCode.E))
            {
                if (circuitButton != null)
                {
                    circuitButton.Press();
                }
                else if (resetButton != null)
                {
                    resetButton.Press();
                }
            }
        }

        // Turn hand icon on/off
        if (grabCrosshair != null)
        {
            grabCrosshair.SetActive(lookingAtInteractable);
        }
    }
}