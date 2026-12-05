using UnityEngine;
using UnityEngine.Rendering.Universal;

public class UVReveal : MonoBehaviour
{
    public DecalProjector decal;

    private bool recorded;
    private Material originalMaterial;
    private Material fluorescentMaterial;

    void Start()
    {
        if (decal == null) return;

        originalMaterial = decal.material;
        Material template = Resources.Load<Material>("UVFluorescent");
        if (template != null && originalMaterial != null &&
            originalMaterial.HasProperty("Base_Map"))
        {
            fluorescentMaterial = new Material(template);
            fluorescentMaterial.name = originalMaterial.name + " (UV fluorescent)";
            // The original image alpha masks both the green pigment and its emission.
            fluorescentMaterial.SetTexture("Base_Map", originalMaterial.GetTexture("Base_Map"));
            fluorescentMaterial.SetTextureScale("Base_Map", originalMaterial.GetTextureScale("Base_Map"));
            fluorescentMaterial.SetTextureOffset("Base_Map", originalMaterial.GetTextureOffset("Base_Map"));
            decal.material = fluorescentMaterial;
        }
        else
        {
            Debug.LogWarning("UV fluorescent material or number texture is missing.", this);
        }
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
        if (decal != null) decal.enabled = false;
    }

    void OnDisable()
    {
        Hide();
    }

    void OnDestroy()
    {
        if (decal != null && decal.material == fluorescentMaterial)
            decal.material = originalMaterial;
        if (fluorescentMaterial != null)
            Destroy(fluorescentMaterial);
    }
}
