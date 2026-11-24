using UnityEngine;

public class PuzzleResetButton : MonoBehaviour
{
    public CarouselCircuitPuzzle puzzle;

    public void Press()
    {
        puzzle.ResetPuzzle();
    }
}