using UnityEngine;

public class PuzzleResetButton : MonoBehaviour
{
    public CarouselCircuitPuzzle puzzle;

    public void Press()
    {
        if (puzzle == null)
        {
            Debug.LogWarning("Reset button is missing a CarouselCircuitPuzzle reference.", this);
            return;
        }

        puzzle.ResetPuzzle();
        FogFeedbackOverlay.ShowNotice("CIRCUIT RESET", 1.3f);
    }
}