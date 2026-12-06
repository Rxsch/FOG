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

        FogFeedbackOverlay.ShowNotice("UV LIGHT ACQUIRED - PRESS F TO TOGGLE", 2.5f);
        Destroy(gameObject);
    }
}