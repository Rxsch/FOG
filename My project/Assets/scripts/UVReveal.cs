using UnityEngine;
using UnityEngine.Rendering.Universal;

public class UVReveal : MonoBehaviour
{
    public DecalProjector decal;

    void Start()
    {
        if (decal != null)
            decal.enabled = false;
    }

    public void Show()
    {
        if (decal != null)
            decal.enabled = true;
    }

    public void Hide()
    {
        if (decal != null)
            decal.enabled = false;
    }
}