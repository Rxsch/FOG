using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CarouselCircuitPuzzle : MonoBehaviour
{
    public GameObject[] circuits;
    public Material onMaterial;
    public Material offMaterial;
    [SerializeField] private bool emissiveIndicators;
    [SerializeField, Range(0f, 8f)] private float indicatorGlowStrength = 0.65f;

    public Animator carouselAnimator;

    public Material horse1Material;
    public Material horse2Material;
    public Material horse3Material;
    public Material horse4Material;

    public Material midTrimMaterial;
    public Material topTrimMaterial;
    public CarnivalTicketManager ticketManager;

    [Header("Carnival power restoration")]
    [SerializeField] private Transform carnivalLightingRoot;
    [SerializeField, Min(0f)] private float lightRestoreSeconds = 5f;
    [SerializeField, Range(0f, 3f)] private float restoredFixtureMultiplier = 1f;
    [Tooltip("Keeps the carousel bulbs faintly visible while the circuit puzzle is unsolved.")]
    [SerializeField, Range(0f, 1f)] private float carouselIdleGlow;

    [Header("Ambient visibility (before and after power)")]
    [Tooltip("Use the staged ambient fade. Set Unsolved Ambient Strength to zero for complete darkness.")]
    [SerializeField] private bool pitchBlackUntilSolved;
    [Tooltip("Ambient visibility before the puzzle is solved. Decorative emitters stay off.")]
    [SerializeField, Range(0f, 2f)] private float unsolvedAmbientStrength = 0.4f;
    [Tooltip("Ambient brightness after the power fade completes.")]
    [SerializeField, Range(0f, 3f)] private float solvedAmbientStrength = 1.6f;
    [SerializeField] private Color restoredAmbientSky = new Color(0.12f, 0.13f, 0.16f, 1f);
    [SerializeField] private Color restoredAmbientEquator = new Color(0.114f, 0.125f, 0.133f, 1f);
    [SerializeField] private Color restoredAmbientGround = new Color(0.047f, 0.043f, 0.035f, 1f);

    public bool IsSolved { get; private set; }
    public bool[] states = new bool[9];

    private bool ticketAwarded;
    private MeshRenderer carouselRenderer;
    private MaterialPropertyBlock powerProperties;
    private Material onIndicator;
    private Material offIndicator;
    private Coroutine lightRestore;
#if UNITY_EDITOR
    private float currentPowerBlend;
    private bool lightingPreviewDirty;
#endif
    private readonly List<EmissionSlot> emissionSlots = new List<EmissionSlot>();
    private readonly List<FixtureLight> fixtureLights = new List<FixtureLight>();

    private sealed class EmissionSlot
    {
        public Renderer renderer;
        public int index;
        public string powerProperty;
        public float originalPower;
        public bool useEmissiveSwitch;
        public string colorProperty;
        public Color originalColor;
    }

    private sealed class FixtureLight
    {
        public Light light;
        public float originalIntensity;
    }

    void Awake()
    {
        if (states == null || states.Length != 9)
            states = new bool[9];

        if (emissiveIndicators)
        {
            onIndicator = CreateIndicatorMaterial(onMaterial);
            offIndicator = CreateIndicatorMaterial(offMaterial);
        }

        powerProperties = new MaterialPropertyBlock();

        // The original carousel mesh uses top/mid trim in slots 0/1 and horses in 4-7.
        // Bind the puzzle materials to this scene instance, not the shared prefab assets.
        if (carouselAnimator != null)
        {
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
                break;
            }
        }

        if (carnivalLightingRoot != null)
        {
            CapturePowerLighting();
            ApplyPowerLighting(0f);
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
            SetIndicatorEmission(indicator);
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
        SetCarouselPowered(true, true);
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

    void SetCarouselPowered(bool powered, bool animateLights = false)
    {
        if (carouselAnimator != null)
            carouselAnimator.enabled = powered;

        if (carouselRenderer != null)
        {
            // Keep the legacy standalone puzzle behaviour when no environment is assigned.
            if (carnivalLightingRoot == null)
            {
                if (topTrimMaterial != null)
                    SetMaterialFloat(0, "_Use_Emissive", powered ? 1f : 0f);
                if (midTrimMaterial != null)
                    SetMaterialFloat(1, "_Use_Emissive", powered ? 1f : 0f);
            }

            if (horse1Material != null)
                SetMaterialFloat(4, "_Speed", powered ? 2f : 0f);
            if (horse2Material != null)
                SetMaterialFloat(5, "_Speed", powered ? 2f : 0f);
            if (horse3Material != null)
                SetMaterialFloat(6, "_Speed", powered ? -2f : 0f);
            if (horse4Material != null)
                SetMaterialFloat(7, "_Speed", powered ? -2f : 0f);
        }

        if (carnivalLightingRoot == null) return;

        if (lightRestore != null)
        {
            StopCoroutine(lightRestore);
            lightRestore = null;
        }

        if (powered && animateLights && lightRestoreSeconds > 0f)
            lightRestore = StartCoroutine(RestorePowerGradually());
        else
            ApplyPowerLighting(powered ? 1f : 0f);
    }

    // Reuse the captured environmental lights and emissions without toggling
    // the solved puzzle, its indicators, carousel animation, or the lantern.
    public void SetMonsterBlinkLighting(float brightness)
    {
        if (!IsSolved || carnivalLightingRoot == null)
            return;

        // The player may reach Puzzle 3 before the initial power fade finishes.
        if (lightRestore != null)
        {
            StopCoroutine(lightRestore);
            lightRestore = null;
        }

        ApplyPowerLighting(Mathf.Clamp01(brightness));
    }

    void CapturePowerLighting()
    {
        // Scan only the carnival environment. The control-panel indicators are
        // handled separately; the player lantern and later-stage objects stay untouched.
        foreach (Renderer renderer in carnivalLightingRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer)) continue;
            // Include every LOD, even if currently culled or disabled. The renderer's enabled state is untouched.
            if (renderer.transform == transform || renderer.transform.IsChildOf(transform)) continue;

            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                if (material == null) continue;

                EmissionSlot slot = new EmissionSlot { renderer = renderer, index = i };
                // The original puzzle intentionally enables these two trim slots on success,
                // although their puzzle-specific materials start with the switch turned off.
                bool carouselTrim = renderer == carouselRenderer &&
                    ((i == 0 && topTrimMaterial != null) || (i == 1 && midTrimMaterial != null));

                if (material.HasProperty("_Use_Emissive") && material.HasProperty("_Emissive_Power"))
                {
                    if (!carouselTrim && material.GetFloat("_Use_Emissive") < 0.5f) continue;
                    slot.powerProperty = "_Emissive_Power";
                    slot.originalPower = material.GetFloat(slot.powerProperty);
                    slot.useEmissiveSwitch = true;
                }
                else if (material.HasProperty("_EmmesivePower"))
                {
                    // S_Lamps uses this spelling in its Shader Graph.
                    slot.powerProperty = "_EmmesivePower";
                    slot.originalPower = material.GetFloat(slot.powerProperty);
                }
                else if (material.HasProperty("_EmissionColor") && material.IsKeywordEnabled("_EMISSION"))
                {
                    slot.colorProperty = "_EmissionColor";
                    slot.originalColor = material.GetColor(slot.colorProperty);
                }
                else if (material.HasProperty("_EmissiveColor"))
                {
                    slot.colorProperty = "_EmissiveColor";
                    slot.originalColor = material.GetColor(slot.colorProperty);
                }

                bool hasPower = slot.powerProperty != null && slot.originalPower > 0f;
                bool hasColor = slot.colorProperty != null &&
                    (slot.originalColor.r > 0f || slot.originalColor.g > 0f || slot.originalColor.b > 0f);
                if (hasPower || hasColor)
                    emissionSlots.Add(slot);
            }
        }

        foreach (Light light in carnivalLightingRoot.GetComponentsInChildren<Light>(true))
        {
            if (!light.enabled || !light.gameObject.activeInHierarchy || light.intensity <= 0f) continue;
            if (light.type == LightType.Directional || light.transform.IsChildOf(transform)) continue;

            fixtureLights.Add(new FixtureLight { light = light, originalIntensity = light.intensity });
        }
    }

    IEnumerator RestorePowerGradually()
    {
        ApplyPowerLighting(0f);
        float elapsed = 0f;
        while (elapsed < lightRestoreSeconds)
        {
            yield return null;
            elapsed += Time.deltaTime;
            ApplyPowerLighting(Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01(elapsed / lightRestoreSeconds)));
        }

        ApplyPowerLighting(1f);
        lightRestore = null;
    }

    void ApplyPowerLighting(float brightness)
    {
#if UNITY_EDITOR
        currentPowerBlend = brightness;
#endif
        float fixtureBrightness = brightness * restoredFixtureMultiplier;

        if (pitchBlackUntilSolved)
            ApplyBlackoutLighting(brightness);

        // The panel is always powered so red/green states remain readable in the dark.
        SetIndicatorEmission(onIndicator);
        SetIndicatorEmission(offIndicator);

        foreach (EmissionSlot slot in emissionSlots)
        {
            if (slot.renderer == null) continue;

            // Show the carousel's shape before power is restored without lighting the rest of the carnival.
            float slotBrightness = slot.renderer == carouselRenderer
                ? Mathf.Max(brightness, carouselIdleGlow)
                : brightness;
            // Retain other per-slot properties; do not modify shared material assets.
            slot.renderer.GetPropertyBlock(powerProperties, slot.index);
            if (slot.useEmissiveSwitch)
                powerProperties.SetFloat("_Use_Emissive", slotBrightness > 0f ? 1f : 0f);
            if (slot.powerProperty != null)
                powerProperties.SetFloat(slot.powerProperty, slot.originalPower * slotBrightness * restoredFixtureMultiplier);
            if (slot.colorProperty != null)
                powerProperties.SetColor(slot.colorProperty, slot.originalColor * slotBrightness * restoredFixtureMultiplier);
            slot.renderer.SetPropertyBlock(powerProperties, slot.index);
        }

        foreach (FixtureLight fixture in fixtureLights)
            if (fixture.light != null)
                fixture.light.intensity = fixture.originalIntensity * fixtureBrightness;
    }

    void ApplyBlackoutLighting(float brightness)
    {
        // The camera background stays black; these gradient colours illuminate geometry only.
        float ambientStrength = Mathf.Lerp(unsolvedAmbientStrength, solvedAmbientStrength, brightness);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = ScaleAmbientColor(restoredAmbientSky, ambientStrength);
        RenderSettings.ambientEquatorColor = ScaleAmbientColor(restoredAmbientEquator, ambientStrength);
        RenderSettings.ambientGroundColor = ScaleAmbientColor(restoredAmbientGround, ambientStrength);
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.reflectionIntensity = 0.1f * brightness;
    }

    static Color ScaleAmbientColor(Color tint, float strength)
    {
        return new Color(tint.r * strength, tint.g * strength, tint.b * strength, tint.a);
    }

#if UNITY_EDITOR
    // Allow lighting adjustments from the Inspector while testing in Play Mode.
    // OnValidate only marks the data dirty; rendering changes run on the main thread.
    void OnValidate()
    {
        lightingPreviewDirty = true;
    }

    void LateUpdate()
    {
        if (!lightingPreviewDirty || carnivalLightingRoot == null || powerProperties == null) return;
        lightingPreviewDirty = false;
        ApplyPowerLighting(currentPowerBlend);
    }
#endif

    void SetIndicatorEmission(Material indicator)
    {
        if (indicator == null || !indicator.HasProperty("_EmissionColor") ||
            !indicator.HasProperty("_BaseColor")) return;

        indicator.SetColor("_EmissionColor", indicator.GetColor("_BaseColor") * indicatorGlowStrength);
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
