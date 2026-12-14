using UnityEngine;

public class CircuitButton : MonoBehaviour
{
    public CarouselCircuitPuzzle puzzle;
    public int circuitIndex;

    public void Press()
    {
        if (puzzle != null) puzzle.PressCircuit(circuitIndex);
    }
}