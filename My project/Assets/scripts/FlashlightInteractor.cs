using UnityEngine;

public class FlashlightInteractor : MonoBehaviour
{
    public Camera playerCamera;
    public float interactionDistance = 3f;

    void Update()
    {
        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);

        if (Physics.Raycast(ray, out RaycastHit hit, interactionDistance))
        {
            UVFlashlightPickup flashlight =
                hit.collider.GetComponentInParent<UVFlashlightPickup>();

            if (flashlight != null && Input.GetKeyDown(KeyCode.E))
            {
                flashlight.PickUp();
            }
        }
    }
}