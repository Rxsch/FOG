using UnityEngine;
using UnityEngine.Rendering.Universal;

public class UVReveal : MonoBehaviour
{
    public DecalProjector decal;
    private bool recorded;

    void Start()
    {
        if (decal != null)
            decal.enabled = false;
    }

    public void Show()
    {
        if (decal == null) return;
        decal.enabled = true;
        if (!recorded)
        {
            recorded = true;
            FogInventoryHUD.RecordUVClue(gameObject.name);
        }
    }

    public void Hide()
    {
        if (decal != null)
            decal.enabled = false;
    }
}