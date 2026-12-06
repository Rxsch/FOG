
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

    public bool[] states = new bool[9];

    void Start()
    {
        ResetPuzzle();
    }

    public void PressCircuit(int index)
    {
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
<<<<<<< Updated upstream
=======

        if (!IsSolved)
        {
            int lit = 0;
            foreach (bool state in states)
                if (state) lit++;
        }
>>>>>>> Stashed changes
    }

    void Toggle(int index)
    {
        states[index] = !states[index];
    }

    void UpdateVisuals()
    {
        for (int i = 0; i < circuits.Length; i++)
        {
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

        Debug.Log("CAROUSEL PUZZLE SOLVED!");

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
            ticketAwarded = true;

            if (ticketManager != null)
            {
                ticketManager.CollectTicket();
            }
        }

        if (!ticketAwarded && ticketManager != null)
        {
            ticketAwarded = true;
            ticketManager.CollectTicket();
        }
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
