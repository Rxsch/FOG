
using UnityEngine;

public class CarouselCircuitPuzzle : MonoBehaviour
{
    public GameObject[] circuits;

    public Material onMaterial;
    public Material offMaterial;

    // Carousel movement
    public Animator carouselAnimator;

    // Horse materials
    public Material horse1Material;
    public Material horse2Material;
    public Material horse3Material;
    public Material horse4Material;

    // Carousel lights
    public Material midTrimMaterial;

    public CarnivalTicketManager ticketManager;

    private bool ticketAwarded = false;

    // Used only by doors that explicitly require the carousel puzzle.
    public bool IsSolved { get; private set; }

    public bool[] states = new bool[9];

    void Start()
    {
        if (!IsSolved) ResetPuzzle();
    }

    public void PressCircuit(int index)
    {
        if (IsSolved || index < 0 || index >= 9 || states == null || states.Length != 9)
            return;

        Toggle(index);

        int row = index / 3;
        int col = index % 3;

        if (row > 0)
            Toggle(index - 3);

        if (row < 2)
            Toggle(index + 3);

        if (col > 0)
            Toggle(index - 1);

        if (col < 2)
            Toggle(index + 1);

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
            Renderer r = circuits[i].GetComponent<Renderer>();

            if (r != null)
            {
                r.material = states[i] ? onMaterial : offMaterial;
            }
        }
    }

    void CheckSolved()
    {
        foreach (bool state in states)
        {
            if (!state)
                return;
        }

        IsSolved = true;
        FogFeedbackOverlay.ShowNotice("ALL 9 LIGHTS ON - CAROUSEL RESTORED", 3f);

        // Restart carousel spinning
        if (carouselAnimator != null)
        {
            carouselAnimator.enabled = true;
            Debug.Log("Carousel started spinning!");
        }

        // Restore horse movement
        SetHorseSpeeds(2f, 2f, -2f, -2f);

        // Restore lights
        if (midTrimMaterial != null)
        {
            midTrimMaterial.SetFloat("_Use_Emissive", 1f);
        }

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

    // Restore the completed circuit on a checkpoint retry without awarding tickets.
    public void RestoreSolvedCheckpoint()
    {
        IsSolved = true;
        ticketAwarded = true;
        for (int i = 0; i < states.Length; i++) states[i] = true;
        UpdateVisuals();
        if (carouselAnimator != null) carouselAnimator.enabled = true;
        SetHorseSpeeds(2f, 2f, -2f, -2f);
        if (midTrimMaterial != null) midTrimMaterial.SetFloat("_Use_Emissive", 1f);
    }

    void SetHorseSpeeds(float h1, float h2, float h3, float h4)
    {
        if (horse1Material != null)
            horse1Material.SetFloat("_Speed", h1);

        if (horse2Material != null)
            horse2Material.SetFloat("_Speed", h2);

        if (horse3Material != null)
            horse3Material.SetFloat("_Speed", h3);

        if (horse4Material != null)
            horse4Material.SetFloat("_Speed", h4);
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

        // Stop carousel
        if (carouselAnimator != null)
            carouselAnimator.enabled = false;

        // Stop horses
        SetHorseSpeeds(0f, 0f, 0f, 0f);

        // Turn off carousel lights
        if (midTrimMaterial != null)
        {
            midTrimMaterial.SetFloat("_Use_Emissive", 0f);
        }

        UpdateVisuals();
    }
}
