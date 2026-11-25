using UnityEngine;

public class DoorInteraction : MonoBehaviour
{
    public float openAngle = 90f;
    public float openSpeed = 3f;
    public float interactionDistance = 3f;

    private bool isOpen = false;
    private Quaternion closedRotation;
    private Quaternion openRotation;

    void Start()
    {
        closedRotation = transform.localRotation;

        openRotation = closedRotation *
            Quaternion.Euler(0, openAngle, 0);
    }

    void Update()
    {
        Camera cam = Camera.main;

        if (cam != null && Input.GetKeyDown(KeyCode.E))
        {
            if (Physics.Raycast(cam.transform.position,
                cam.transform.forward,
                out RaycastHit hit, interactionDistance))
            {
                if (hit.collider.gameObject == gameObject)
                {
                    isOpen = !isOpen;
                }
            }
        }

        transform.localRotation = Quaternion.Slerp(
            transform.localRotation,
            isOpen ? openRotation : closedRotation,
            Time.deltaTime * openSpeed
        );
    }
}