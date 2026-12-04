using UnityEngine;
using UnityEngine.Rendering.Universal;

public class UVReveal : MonoBehaviour
{
    public DecalProjector decal;

    private bool recorded;
    private Material originalMaterial;
    private Material greenMaterial;
    private Light glow;

    void Start()
    {
        if (decal == null) return;

        originalMaterial = decal.material;
        if (originalMaterial != null)
        {
            // Keep each number's texture, but tint only this projector at runtime.
            greenMaterial = new Material(originalMaterial);
            greenMaterial.name = originalMaterial.name + " (UV green)";
            if (greenMaterial.HasProperty("_BaseColor"))
                greenMaterial.SetColor("_BaseColor", new Color(0.12f, 1f, 0.28f, 1f));
            if (greenMaterial.HasProperty("_EmissionColor"))
                greenMaterial.SetColor("_EmissionColor", new Color(0.08f, 1.8f, 0.22f, 1f));
            decal.material = greenMaterial;
        }

        GameObject halo = new GameObject("UV number green glow");
        halo.transform.SetParent(decal.transform, false);
        halo.transform.localPosition = Vector3.forward * 0.4f;
        glow = halo.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(0.16f, 1f, 0.3f);
        glow.intensity = 0.8f;
        glow.range = 1.3f;
        glow.shadows = LightShadows.None;
        glow.enabled = false;
        decal.enabled = false;
    }

    public void Show()
    {
        if (decal == null) return;
        decal.enabled = true;
        if (glow != null) glow.enabled = true;
        if (!recorded)
        {
            recorded = true;
            FogInventoryHUD.RecordUVClue(gameObject.name);
        }
    }

    public void Hide()
    {
        if (decal != null) decal.enabled = false;
        if (glow != null) glow.enabled = false;
    }

    void OnDisable()
    {
        Hide();
    }

    void OnDestroy()
    {
        if (decal != null && decal.material == greenMaterial)
            decal.material = originalMaterial;
        if (greenMaterial != null)
            Destroy(greenMaterial);
    }
}
