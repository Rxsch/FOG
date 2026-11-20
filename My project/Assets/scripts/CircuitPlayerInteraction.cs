using UnityEngine;

public class CircuitPlayerInteractor : MonoBehaviour
{
    public Camera playerCamera;
    public float interactionDistance = 3f;

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.E))
        {
            Ray ray = new Ray(
                playerCamera.transform.position,
                playerCamera.transform.forward
            );

            if (Physics.Raycast(ray, out RaycastHit hit, interactionDistance))
            {
                // Normal circuit buttons
                CircuitButton circuitButton =
                    hit.collider.GetComponent<CircuitButton>();

                if (circuitButton != null)
                {
                    circuitButton.Press();
                    return;
                }

                // Reset button
                PuzzleResetButton resetButton =
                    hit.collider.GetComponent<PuzzleResetButton>();

                if (resetButton != null)
                {
                    resetButton.Press();
                }
            }
        }
    }
}