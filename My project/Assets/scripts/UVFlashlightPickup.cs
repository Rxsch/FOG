using UnityEngine;

public class UVFlashlightPickup : MonoBehaviour
{
    public GameObject heldFlashlight;

    public void PickUp()
    {
        if (heldFlashlight != null)
        {
            heldFlashlight.SetActive(true);
        }

        Destroy(gameObject);
    }
}