
using UnityEngine;

public class CarnivalProgressManager : MonoBehaviour
{
    [Header("Stage 1 - Code Puzzle")]
    public FogCodePanel codePanel;

    [Header("Stage 2 - Hidden Tickets")]
    public GameObject hayBales;
    public GameObject weepingAngels;
    public GameObject stage2TicketManager;
    public GameObject allTicketsCollected;

    [Header("Stage 3 - Circuit Puzzle")]
    public GameObject patrolEnemies;
    public GameObject stage3TicketManager;
    public CarouselCircuitPuzzle circuitPuzzle;
    public CircuitPlayerInteractor circuitInteractor;

    [Header("Current Progress")]
    public int currentStage = 1;

    public bool CanExit =>
        currentStage == 4 && circuitPuzzle.IsSolved;

    void Start()
    {
        currentStage = 1;

        hayBales.SetActive(false);
        weepingAngels.SetActive(false);
        stage2TicketManager.SetActive(false);

        patrolEnemies.SetActive(false);
        stage3TicketManager.SetActive(false);

        circuitInteractor.enabled = false;

        FogInventoryHUD.RecordTicket(0, 0);

        FogFeedbackOverlay.ShowNotice(
            "Find the hidden carnival code.", 4f);
    }

    void Update()
    {
        if (currentStage == 1 && codePanel.IsSolved)
        {
            StartStage2();
        }
        else if (currentStage == 2 &&
                 allTicketsCollected.activeInHierarchy)
        {
            StartStage3();
        }
        else if (currentStage == 3 &&
                 circuitPuzzle.IsSolved)
        {
            CompleteCarnival();
        }
    }

    void StartStage2()
    {
        currentStage = 2;

        stage2TicketManager.SetActive(true);
        hayBales.SetActive(true);
        weepingAngels.SetActive(true);

        FogFeedbackOverlay.ShowNotice(
            "Something has awakened. Find 3 hidden tickets.",
            5f);

        Debug.Log("Carnival Stage 2 started.");
    }

    void StartStage3()
    {
        currentStage = 3;

        weepingAngels.SetActive(false);

        // Keep the hay bales visible,
        // but prevent further searching.
        foreach (HayBaleSearch bale in
                 hayBales.GetComponentsInChildren<HayBaleSearch>())
        {
            bale.enabled = false;

            BoxCollider searchCollider =
                bale.GetComponent<BoxCollider>();

            if (searchCollider != null &&
                searchCollider.isTrigger)
            {
                searchCollider.enabled = false;
            }

            Light glow = bale.GetComponent<Light>();

            if (glow != null)
                glow.enabled = false;
        }

        stage2TicketManager.SetActive(false);
        stage3TicketManager.SetActive(true);

        patrolEnemies.SetActive(true);
        circuitInteractor.enabled = true;

        FogFeedbackOverlay.ShowNotice(
            "Restore power to the carousel.", 5f);

        Debug.Log("Carnival Stage 3 started.");
    }

    void CompleteCarnival()
    {
        currentStage = 4;

        // Prevent resetting the completed circuit.
        circuitInteractor.enabled = false;

        FogFeedbackOverlay.ShowNotice(
            "Power restored. The exit is unlocked.", 5f);

        Debug.Log("All carnival puzzles completed.");
    }
}
