using UnityEngine;

public class CarouselCircuitPuzzle : MonoBehaviour
{
    public GameObject[] circuits;

    public Material onMaterial;
    public Material offMaterial;

    public bool[] states = new bool[9];

    void Start()
    {
        // Starting pattern:
        // 1, 5, 9 OFF
        // everything else ON

        states[0] = false;
        states[1] = true;
        states[2] = true;

        states[3] = true;
        states[4] = false;
        states[5] = true;

        states[6] = true;
        states[7] = true;
        states[8] = false;

        UpdateVisuals();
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

    UpdateVisuals();
}
}