using UnityEngine;
using UnityEngine.SceneManagement;

public class Door : MonoBehaviour
{
    public GameObject handUI;
    public GameObject UIText;

    public GameObject invKey;
    public bool requiresKey = true;
    public GameObject fadeFX;

    public string nextSceneName;

    // Optional additional puzzle condition. Unassigned on existing doors.
    public CarouselCircuitPuzzle requiredCarouselPuzzle;

    // Assigned only on exits with an additional combination puzzle.
    public FogCodePanel requiredCodePanel;
    public CarnivalProgressManager carnivalProgress;

    private bool inReach;
    private Animator noKeyAnimator;

    void Start()
    {
        if (UIText != null)
        {
            noKeyAnimator = UIText.GetComponent<Animator>();
            UIText.SetActive(false);
        }

        if (handUI != null) handUI.SetActive(false);

        if (fadeFX != null)
        {
            fadeFX.SetActive(false);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Reach"))
        {
            inReach = true;
            if (handUI != null) handUI.SetActive(true);
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Reach"))
        {
            inReach = false;
            if (handUI != null) handUI.SetActive(false);

            // Let the text animation finish even after looking away.
        }
    }

    void Update()
    {
        if (inReach && !FogCodePanel.IsModalOpen && Time.timeScale > 0f &&
            requiredCodePanel != null && !requiredCodePanel.IsSolved)
        {
            FogFeedbackOverlay.RequestPrompt(
                !requiresKey || (invKey != null && invKey.activeInHierarchy)
                    ? "E  ENTER CARNIVAL CODE"
                    : "FIND THE KEY FIRST", 20);
        }

        if (Time.timeScale <= 0f || !inReach || FogCodePanel.IsModalOpen || !Input.GetButtonDown("Interact"))
        {
            return;
        }

        if (requiresKey && invKey == null)
        {
            Debug.LogError(
                "Assign Inv Key in the Door component.",
                this
            );
            return;
        }

        if (requiresKey && !invKey.activeInHierarchy)
        {
            ShowNoKeyText();
            return;
        }

        // Puzzle conditions are independent of the optional key requirement.
        if (requiredCarouselPuzzle != null && !requiredCarouselPuzzle.IsSolved)
        {
            FogFeedbackOverlay.ShowNotice("Solve the carousel puzzle first.", 2f);
            return;
        }

        if (requiredCodePanel != null && !requiredCodePanel.IsSolved)
        {
            requiredCodePanel.Open();
            return;
        }

        if (carnivalProgress != null && !carnivalProgress.CanExit)
        {
            FogFeedbackOverlay.ShowNotice(
                "Complete the remaining carnival puzzles first.", 3f);

            return;
        }

        if (handUI != null) handUI.SetActive(false);
        if (UIText != null) UIText.SetActive(false);

        FogSceneTransition.LoadScene(nextSceneName);
    }

    void ShowNoKeyText()
    {
        if (UIText == null || noKeyAnimator == null)
        {
            Debug.LogError(
                "Assign UI Text and make sure NoKeyText has an Animator.",
                this
            );
            return;
        }

        UIText.SetActive(true);

        // Restart the animation from the beginning.
        noKeyAnimator.Play("NoKey", 0, 0f);
    }
}