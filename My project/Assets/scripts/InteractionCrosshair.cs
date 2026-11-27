using UnityEngine;

public class InteractionCrosshair : MonoBehaviour
{
    public Camera playerCamera;
    public GameObject grabCrosshair;
    public float interactionDistance = 3f;

    void Start()
    {
        grabCrosshair.SetActive(false);
    }

    void Update()
    {
        bool showHand = false;

        Ray ray = new Ray(
            playerCamera.transform.position,
            playerCamera.transform.forward
        );

        if (Physics.Raycast(ray, out RaycastHit hit,
            interactionDistance))
        {
            if (hit.collider.CompareTag("Interactable"))
            {
                showHand = true;
            }
        }

        grabCrosshair.SetActive(showHand);
    }
}