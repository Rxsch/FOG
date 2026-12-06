using UnityEngine;

public class CarouselCircuitPuzzle : MonoBehaviour
{
    public GameObject[] circuits;
    public Material onMaterial;
    public Material offMaterial;
    [SerializeField] private bool emissiveIndicators;

    public Animator carouselAnimator;

    public Material horse1Material;
    public Material horse2Material;
    public Material horse3Material;
    public Material horse4Material;

    public Material midTrimMaterial;
    public Material topTrimMaterial;
    public CarnivalTicketManager ticketManager;

    public bool IsSolved { get; private set; }
    public bool[] states = new bool[9];

    private bool ticketAwarded;
    private MeshRenderer carouselRenderer;
    private MaterialPropertyBlock powerProperties;
    private Material onIndicator;
    private Material offIndicator;

    void Awake()
    {
        if (states == null || states.Length != 9)
            states = new bool[9];

        if (emissiveIndicators)
        {
            onIndicator = CreateIndicatorMaterial(onMaterial);
            offIndicator = CreateIndicatorMaterial(offMaterial);
        }

        // The original carousel mesh uses top/mid trim in slots 0/1 and horses in 4-7.
        // Bind the puzzle materials to this scene instance, not the shared prefab assets.
        if (carouselAnimator == null) return;

        foreach (MeshRenderer renderer in carouselAnimator.GetComponentsInChildren<MeshRenderer>(true))
        {
            Material[] materials = renderer.sharedMaterials;
            if (materials.Length < 8) continue;

            carouselRenderer = renderer;
            if (topTrimMaterial != null) materials[0] = topTrimMaterial;
            if (midTrimMaterial != null) materials[1] = midTrimMaterial;
            if (horse1Material != null) materials[4] = horse1Material;
            if (horse2Material != null) materials[5] = horse2Material;
            if (horse3Material != null) materials[6] = horse3Material;
            if (horse4Material != null) materials[7] = horse4Material;
            renderer.sharedMaterials = materials;
            powerProperties = new MaterialPropertyBlock();
            break;
        }
    }

    void Start()
    {
        if (!IsSolved) ResetPuzzle();
    }

    Material CreateIndicatorMaterial(Material source)
    {
        if (source == null) return null;
        Material indicator = new Material(source);
        if (indicator.HasProperty("_EmissionColor") && indicator.HasProperty("_BaseColor"))
        {
            indicator.EnableKeyword("_EMISSION");
            indicator.SetColor("_EmissionColor", indicator.GetColor("_BaseColor") * 0.65f);
        }
        return indicator;
    }

    public void PressCircuit(int index)
    {
        if (IsSolved || index < 0 || index >= 9) return;

        Toggle(index);
        int row = index / 3;
        int col = index % 3;

        if (row > 0) Toggle(index - 3);
        if (row < 2) Toggle(index + 3);
        if (col > 0) Toggle(index - 1);
        if (col < 2) Toggle(index + 1);

        UpdateVisuals();
        CheckSolved();

        if (!IsSolved)
        {
            int lit = 0;
            foreach (bool state in states)
                if (state) lit++;

            FogFeedbackOverlay.ShowNotice(
                "LIGHTS " + lit + "/9 - EACH PRESS ALSO CHANGES ITS NEIGHBORS", 1.4f);
        }
    }

    void Toggle(int index)
    {
        states[index] = !states[index];
    }

    void UpdateVisuals()
    {
        if (circuits == null) return;
        for (int i = 0; i < Mathf.Min(circuits.Length, states.Length); i++)
        {
            if (circuits[i] == null) continue;
            Renderer renderer = circuits[i].GetComponent<Renderer>();
            if (renderer == null) continue;

            Material material = states[i] ? (onIndicator != null ? onIndicator : onMaterial)
                : (offIndicator != null ? offIndicator : offMaterial);
            if (material != null) renderer.sharedMaterial = material;
        }
    }

    void CheckSolved()
    {
        foreach (bool state in states)
            if (!state) return;

        IsSolved = true;
        SetCarouselPowered(true);
        FogFeedbackOverlay.ShowNotice("ALL 9 LIGHTS ON - CAROUSEL RESTORED", 3f);

        if (!ticketAwarded)
        {
            if (ticketManager == null)
                ticketManager = FindFirstObjectByType<CarnivalTicketManager>();
            if (ticketManager != null)
            {
                ticketManager.CollectAllTickets();
                ticketAwarded = true;
            }
        }
    }

    public void RestoreSolvedCheckpoint()
    {
        IsSolved = true;
        ticketAwarded = true;
        for (int i = 0; i < states.Length; i++) states[i] = true;
        UpdateVisuals();
        SetCarouselPowered(true);
    }

    void SetCarouselPowered(bool powered)
    {
        if (carouselAnimator != null)
            carouselAnimator.enabled = powered;

        if (carouselRenderer == null) return;

        if (topTrimMaterial != null)
            SetMaterialFloat(0, "_Use_Emissive", powered ? 1f : 0f);
        if (midTrimMaterial != null)
            SetMaterialFloat(1, "_Use_Emissive", powered ? 1f : 0f);
        if (horse1Material != null)
            SetMaterialFloat(4, "_Speed", powered ? 2f : 0f);
        if (horse2Material != null)
            SetMaterialFloat(5, "_Speed", powered ? 2f : 0f);
        if (horse3Material != null)
            SetMaterialFloat(6, "_Speed", powered ? -2f : 0f);
        if (horse4Material != null)
            SetMaterialFloat(7, "_Speed", powered ? -2f : 0f);
    }

    void SetMaterialFloat(int slot, string property, float value)
    {
        carouselRenderer.GetPropertyBlock(powerProperties, slot);
        powerProperties.SetFloat(property, value);
        carouselRenderer.SetPropertyBlock(powerProperties, slot);
    }

    public void ResetPuzzle()
    {
        IsSolved = false;
        states[0] = false;
        states[1] = true;
        states[2] = true;

        states[3] = true;
        states[4] = false;
        states[5] = true;

        states[6] = true;
        states[7] = true;
        states[8] = false;

        SetCarouselPowered(false);
        UpdateVisuals();
    }

    void OnDestroy()
    {
        if (onIndicator != null) Destroy(onIndicator);
        if (offIndicator != null) Destroy(offIndicator);
    }
}
