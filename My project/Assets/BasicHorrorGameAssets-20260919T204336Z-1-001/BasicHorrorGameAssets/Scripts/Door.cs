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

    public CarouselCircuitPuzzle requiredCarouselPuzzle;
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

        if (handUI != null)
            handUI.SetActive(false);

        if (fadeFX != null)
            fadeFX.SetActive(false);
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Reach"))
        {
            inReach = true;

            if (handUI != null)
                handUI.SetActive(true);
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Reach"))
        {
            inReach = false;

            if (handUI != null)
                handUI.SetActive(false);
        }
    }

    void Update()
    {
        // Display the appropriate interaction prompt.
        if (inReach && !FogCodePanel.IsModalOpen &&
            Time.timeScale > 0f)
        {
            if (carnivalProgress != null &&
                carnivalProgress.currentStage < 3)
            {
                FogFeedbackOverlay.RequestPrompt(
                    "COMPLETE THE CURRENT PUZZLE FIRST", 20);
            }
            else if (requiredCodePanel != null &&
                     !requiredCodePanel.IsSolved)
            {
                FogFeedbackOverlay.RequestPrompt(
                    !requiresKey ||
                    (invKey != null && invKey.activeInHierarchy)
                        ? "E  ENTER CODE"
                        : "FIND THE KEY FIRST", 20);
            }
            else if (carnivalProgress != null &&
                     carnivalProgress.CanExit)
            {
                FogFeedbackOverlay.RequestPrompt(
                    "E  OPEN EXIT", 20);
            }
        }

        if (Time.timeScale <= 0f ||
            !inReach ||
            FogCodePanel.IsModalOpen ||
            !Input.GetButtonDown("Interact"))
        {
            return;
        }

        if (requiresKey && invKey == null)
        {
            Debug.LogError(
                "Assign Inv Key in the Door component.",
                this);
            return;
        }

        if (requiresKey && !invKey.activeInHierarchy)
        {
            ShowNoKeyText();
            return;
        }

        if (requiredCarouselPuzzle != null &&
            !requiredCarouselPuzzle.IsSolved)
        {
            FogFeedbackOverlay.ShowNotice(
                "Solve the carousel puzzle first.", 2f);
            return;
        }

        // Prevent entering the code before Stage 3.
        if (carnivalProgress != null &&
            !carnivalProgress.CanEnterCode &&
            !carnivalProgress.CanExit)
        {
            FogFeedbackOverlay.ShowNotice(
                "Complete the current carnival puzzle first.", 3f);
            return;
        }

        if (requiredCodePanel != null &&
            !requiredCodePanel.IsSolved)
        {
            requiredCodePanel.Open();
            return;
        }

        // Prevent leaving before all puzzles are completed.
        if (carnivalProgress != null &&
            !carnivalProgress.CanExit)
        {
            FogFeedbackOverlay.ShowNotice(
                "Complete the remaining carnival puzzles first.", 3f);
            return;
        }

        if (handUI != null)
            handUI.SetActive(false);

        if (UIText != null)
            UIText.SetActive(false);

        FogSceneTransition.LoadScene(nextSceneName);
    }

    void ShowNoKeyText()
    {
        if (UIText == null || noKeyAnimator == null)
        {
            Debug.LogError(
                "Assign UI Text and make sure NoKeyText has an Animator.",
                this);
            return;
        }

        UIText.SetActive(true);
        noKeyAnimator.Play("NoKey", 0, 0f);
    }
}
