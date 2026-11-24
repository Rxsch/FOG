using UnityEngine;

public class UVFlashlightController : MonoBehaviour
{
    public Light uvLight;

    void OnEnable()
    {
        // When the flashlight is picked up, start with the light ON
        if (uvLight != null)
            uvLight.enabled = true;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.F))
        {
            if (uvLight != null)
                uvLight.enabled = !uvLight.enabled;
        }
    }
}