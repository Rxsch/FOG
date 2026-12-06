using UnityEngine;

public class CircuitPlayerInteractor : MonoBehaviour
{
    public Camera playerCamera;
    public float interactionDistance = 3f;

    public RectTransform defaultCrosshair;
    public GameObject grabCrosshair;
    public float hoverScale = 1.6f;

    private Vector3 originalScale;

    void Awake()
    {
        if (defaultCrosshair != null)
            originalScale = defaultCrosshair.localScale;
    }

    void Update()
    {
        if (playerCamera == null || Time.timeScale <= 0f ||
            PauseMenu.IsPaused || FogCodePanel.IsModalOpen)
        {
            ResetCrosshair();
            return;
        }

        bool lookingAtInteractable = false;

        Ray ray = new Ray(
            playerCamera.transform.position,
            playerCamera.transform.forward
        );

        if (Physics.Raycast(ray, out RaycastHit hit, interactionDistance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            CircuitButton circuitButton =
                hit.collider.GetComponentInParent<CircuitButton>();

            PuzzleResetButton resetButton =
                hit.collider.GetComponentInParent<PuzzleResetButton>();

            if (circuitButton != null && (circuitButton.puzzle == null || circuitButton.puzzle.IsSolved))
                circuitButton = null;
            if (resetButton != null && resetButton.puzzle == null)
                resetButton = null;

            if (circuitButton != null || resetButton != null)
            {
                lookingAtInteractable = true;

                if (resetButton != null)
                    FogFeedbackOverlay.RequestPrompt("E  RESET PUZZLE", 15);
                else if (circuitButton != null)
                    FogFeedbackOverlay.RequestPrompt("E  TOGGLE LIGHT - NEIGHBORS ALSO CHANGE", 14);
            }

            if (Input.GetKeyDown(KeyCode.E))
            {
                if (circuitButton != null)
                    circuitButton.Press();
                else if (resetButton != null)
                    resetButton.Press();
            }
        }

        if (defaultCrosshair == null && grabCrosshair != null)
            grabCrosshair.SetActive(lookingAtInteractable);

        if (defaultCrosshair != null)
        {
            defaultCrosshair.localScale = lookingAtInteractable
                ? originalScale * hoverScale
                : originalScale;
        }
    }

    void ResetCrosshair()
    {
        if (defaultCrosshair != null)
            defaultCrosshair.localScale = originalScale;
        if (defaultCrosshair == null && grabCrosshair != null)
            grabCrosshair.SetActive(false);
    }

    void OnDisable()
    {
        ResetCrosshair();
    }
}
