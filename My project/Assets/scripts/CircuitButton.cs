using UnityEngine;

public class CircuitButton : MonoBehaviour
{
    public CarouselCircuitPuzzle puzzle;
    public int circuitIndex;

    public void Press()
    {
        puzzle.PressCircuit(circuitIndex);
    }
}