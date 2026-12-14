using UnityEngine;

public class DoorInteraction : MonoBehaviour
{
    public Transform hingePoint;
    public Transform windowObject;

    public float openAngle = 90f;
    public float openSpeed = 250f;
    public float interactionDistance = 3f;

    // Only the configured Asylum exit requires the UV combination.
    public FogCodePanel codePanel;

    private bool isOpen = false;

    private float currentAngle = 0f;
    private float targetAngle = 0f;

    private Vector3 windowLocalPosition;
    private Quaternion windowLocalRotation;

    void Start()
    {
        if (windowObject != null)
        {
            windowLocalPosition =
                transform.InverseTransformPoint(
                    windowObject.position);

            windowLocalRotation =
                Quaternion.Inverse(transform.rotation)
                * windowObject.rotation;
        }
    }

    void Update()
    {
        if (Time.timeScale <= 0f) return;

        Camera cam = Camera.main;
        if (cam != null && !FogCodePanel.IsModalOpen &&
            Physics.Raycast(cam.transform.position, cam.transform.forward,
                out RaycastHit visibleDoor, interactionDistance) &&
            (visibleDoor.collider.gameObject == gameObject ||
             visibleDoor.collider.transform.IsChildOf(transform)))
        {
            if (codePanel != null && !codePanel.IsSolved)
                FogFeedbackOverlay.RequestPrompt("E  ENTER EXIT CODE", 20);
            else
                FogFeedbackOverlay.RequestPrompt(isOpen ? "E  CLOSE DOOR" : "E  OPEN DOOR", 10);
        }

        if (cam != null && !FogCodePanel.IsModalOpen && Input.GetKeyDown(KeyCode.E))
        {
            if (Physics.Raycast(
                cam.transform.position,
                cam.transform.forward,
                out RaycastHit hit,
                interactionDistance))
            {
                if (hit.collider.gameObject == gameObject ||
                    hit.collider.transform.IsChildOf(transform))
                {
                    if (codePanel != null && !codePanel.IsSolved)
                    {
                        codePanel.Open();
                        return;
                    }

                    isOpen = !isOpen;
                    targetAngle = isOpen ? openAngle : 0f;
                }
            }
        }

        float newAngle = Mathf.MoveTowards(
            currentAngle,
            targetAngle,
            openSpeed * Time.deltaTime
        );

        float difference = newAngle - currentAngle;

        if (hingePoint != null)
        {
            transform.RotateAround(
                hingePoint.position,
                Vector3.up,
                difference
            );

            currentAngle = newAngle;
        }
    }

    void LateUpdate()
    {
        if (windowObject != null)
        {
            windowObject.position =
                transform.TransformPoint(windowLocalPosition);

            windowObject.rotation =
                transform.rotation * windowLocalRotation;
        }
    }
}