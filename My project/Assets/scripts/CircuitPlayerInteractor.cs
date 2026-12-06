using UnityEngine;

public class CircuitPlayerInteractor : MonoBehaviour
{
    public Camera playerCamera;
    public float interactionDistance = 3f;

    public RectTransform defaultCrosshair;
    public GameObject grabCrosshair;
    public float hoverScale = 1.6f;

    [Header("Combined Carnival panel")]
    [SerializeField] private CarouselCircuitPuzzle circuitPuzzle;
    [SerializeField] private PuzzleResetButton panelResetButton;

    private Vector3 originalScale;

    void Awake()
    {
        if (defaultCrosshair != null)
            originalScale = defaultCrosshair.localScale;
    }

    void Update()
    {
        if (playerCamera == null || !playerCamera.isActiveAndEnabled)
            playerCamera = Camera.main;
        if (playerCamera == null || Time.timeScale <= 0f ||
            FogCodePanel.IsModalOpen || FogInventoryHUD.IsJournalOpen)
        {
            ResetCrosshair();
            return;
        }

        Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        CircuitButton circuitButton = null;
        PuzzleResetButton resetButton = null;

        if (circuitPuzzle != null)
        {
            // Stage 1 uses the actual buttons copied from Carnival_Puzzle3.
            // Query those colliders directly so merged scenery cannot intercept E.
            if (!circuitPuzzle.IsSolved && circuitPuzzle.isActiveAndEnabled)
                FindPanelButton(ray, out circuitButton, out resetButton);
        }
        else if (Physics.Raycast(ray, out RaycastHit hit, interactionDistance))
        {
            // Original standalone Puzzle 3 interaction.
            circuitButton = hit.collider.GetComponentInParent<CircuitButton>();
            resetButton = hit.collider.GetComponentInParent<PuzzleResetButton>();
        }

        if (circuitButton != null && (circuitButton.puzzle == null || circuitButton.puzzle.IsSolved))
            circuitButton = null;
        if (resetButton != null && resetButton.puzzle == null)
            resetButton = null;

        bool lookingAtInteractable = circuitButton != null || resetButton != null;

        if (resetButton != null)
            FogFeedbackOverlay.RequestPrompt("E  RESET PUZZLE", 15);
        else if (circuitButton != null)
            FogFeedbackOverlay.RequestPrompt("E  TOGGLE LIGHT - NEIGHBORS ALSO CHANGE", 14);

        if (lookingAtInteractable && Input.GetKeyDown(KeyCode.E))
        {
            if (resetButton != null)
                resetButton.Press();
            else
                circuitButton.Press();
        }

        if (grabCrosshair != null)
            grabCrosshair.SetActive(lookingAtInteractable);

        if (defaultCrosshair != null)
            defaultCrosshair.localScale = lookingAtInteractable
                ? originalScale * hoverScale : originalScale;
    }

    void FindPanelButton(Ray ray, out CircuitButton circuitButton, out PuzzleResetButton resetButton)
    {
        circuitButton = null;
        resetButton = null;
        float nearest = interactionDistance;

        if (circuitPuzzle.circuits != null)
        {
            foreach (GameObject item in circuitPuzzle.circuits)
            {
                if (item == null || !item.activeInHierarchy) continue;
                CircuitButton button = item.GetComponent<CircuitButton>();
                if (button == null || button.puzzle != circuitPuzzle) continue;

                if (TryHitButton(ray, item.GetComponent<BoxCollider>(), out float distance) &&
                    distance < nearest)
                {
                    nearest = distance;
                    circuitButton = button;
                }
            }
        }

        if (panelResetButton != null && panelResetButton.gameObject.activeInHierarchy &&
            panelResetButton.puzzle == circuitPuzzle &&
            TryHitButton(ray, panelResetButton.GetComponent<BoxCollider>(), out float resetDistance) &&
            resetDistance < nearest)
        {
            circuitButton = null;
            resetButton = panelResetButton;
        }
    }

    bool TryHitButton(Ray ray, BoxCollider box, out float distance)
    {
        distance = float.PositiveInfinity;
        if (box == null || !box.gameObject.activeInHierarchy) return false;

        // Each original switch is a box with its visible face on local +Z.
        // InverseTransformVector keeps distance in world units even at the panel's 3x scale.
        Vector3 origin = box.transform.InverseTransformPoint(ray.origin);
        Vector3 direction = box.transform.InverseTransformVector(ray.direction);
        Vector3 half = box.size * 0.5f;
        float front = box.center.z + half.z;

        if (origin.z < front || direction.z >= -0.0001f) return false;

        if (box.enabled && box.Raycast(ray, out RaycastHit hit, interactionDistance))
        {
            distance = hit.distance;
            return true;
        }

        // The narrow, visible switch face is a reliable fallback when local physics
        // transforms are stale at scene load. A tiny margin makes aiming less finicky.
        float t = (front - origin.z) / direction.z;
        if (t < 0f || t > interactionDistance) return false;
        Vector3 point = origin + direction * t - box.center;
        const float edgeMargin = 0.04f;
        if (Mathf.Abs(point.x) > half.x + edgeMargin ||
            Mathf.Abs(point.y) > half.y + edgeMargin)
            return false;

        distance = t;
        return true;
    }

    void ResetCrosshair()
    {
        if (defaultCrosshair != null)
            defaultCrosshair.localScale = originalScale;
        if (grabCrosshair != null)
            grabCrosshair.SetActive(false);
    }

    void OnDisable()
    {
        ResetCrosshair();
    }
}
