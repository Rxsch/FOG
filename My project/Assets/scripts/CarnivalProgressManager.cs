
using System.Collections;
using UnityEngine;

public class CarnivalProgressManager : MonoBehaviour
{
    [Header("Stage 3 - Code Puzzle")]
    public FogCodePanel codePanel;
    [TextArea] public string stage1SmokeInstruction = "RESTORE POWER TO THE CAROUSEL - TURN ALL 9 SQUARES GREEN";
    [TextArea] public string stage2SmokeInstruction = "SEARCH THE HAY BALES FOR 3 HIDDEN TICKETS";
    [TextArea] public string stage3SmokeInstruction = "FIND THE HIDDEN NUMBERS AND UNLOCK THE EXIT";
    public GameObject[] codeClues;

    [Header("Stage 2 - Hidden Tickets")]
    public GameObject hayBales;
    public GameObject weepingAngels;
    public GameObject stage2TicketManager;
    public GameObject allTicketsCollected;

    [Header("Circuit Puzzle (Stage 1) and Patrol Enemy (Stage 3)")]
    public GameObject patrolEnemies;
    public GameObject stage3TicketManager;
    public CarouselCircuitPuzzle circuitPuzzle;
    public CircuitPlayerInteractor circuitInteractor;

    [Header("Checkpoint Music (Carnival_Combined)")]
    [Tooltip("Optional. Leave empty to keep the Audio Source's current music.")]
    [SerializeField] private AudioSource backgroundMusic;
    [SerializeField] private AudioClip stage1Music;
    [SerializeField] private AudioClip stage2Music;
    [SerializeField] private AudioClip stage3Music;
    [Min(0f)] [SerializeField] private float musicFadeSeconds = 1.5f;

    [Header("Puzzle Success Sounds")]
    [Tooltip("Played when all nine squares are green.")]
    [SerializeField] private AudioClip circuitSuccessSound;
    [Tooltip("Played when all three hidden tickets are collected.")]
    [SerializeField] private AudioClip ticketsSuccessSound;
    [Tooltip("Played when the carnival combination is accepted.")]
    [SerializeField] private AudioClip codeSuccessSound;
    [SerializeField, Range(0f, 1f)] private float successVolume = 0.35f;

    private AudioSource successSource;
    private float musicVolume;
    private Coroutine musicTransition;

    [Header("Current Progress")]
    public int currentStage = 1;

    // Kept only across the trip through DeathScene, then consumed by Retry.
    private static int pendingRetryStage;

    public static bool HasPendingRetry => pendingRetryStage >= 2;

    public static void RecordDeathCheckpoint()
    {
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Carnival_Combined") return;
        CarnivalProgressManager progress = FindFirstObjectByType<CarnivalProgressManager>();
        if (progress != null && progress.currentStage >= 2 && progress.currentStage <= 3)
            pendingRetryStage = progress.currentStage;
    }

    public static void ClearRetryCheckpoint() { pendingRetryStage = 0; }

    public bool CanExit =>
        currentStage == 4 && circuitPuzzle.IsSolved && codePanel.IsSolved;

    public bool CanEnterCode => currentStage >= 3;

    void SetCodeClues(bool visible)
    {
        if (codeClues == null) return;
        foreach (GameObject clue in codeClues)
            if (clue != null) clue.SetActive(visible);
    }

    void Start()
    {
        currentStage = 1;
        InitializeSuccessSounds();
        InitializeMusic();
        ChangeMusic(stage1Music, false);

        hayBales.SetActive(false);
        weepingAngels.SetActive(false);
        stage2TicketManager.SetActive(false);
        allTicketsCollected.SetActive(false);

        patrolEnemies.SetActive(false);
        stage3TicketManager.SetActive(false);
        SetCodeClues(false);

        circuitInteractor.enabled = true;

        FogInventoryHUD.RecordTicket(0, 0);

        int retryStage = pendingRetryStage;
        pendingRetryStage = 0;
        if (retryStage >= 2)
        {
            circuitPuzzle.RestoreSolvedCheckpoint();
            if (retryStage == 2) StartStage2(true);
            else StartStage3(true);
            return;
        }
        stage3TicketManager.SetActive(true);

        StartCoroutine(ShowFirstInstruction());
    }

    IEnumerator ShowFirstInstruction()
    {
        yield return new WaitForSecondsRealtime(2f);

        if (currentStage == 1)
        {
            FogFeedbackOverlay.ShowSmokeMessage(
                stage1SmokeInstruction, 7f);
        }
    }

    void Update()
    {
#if UNITY_EDITOR
        // Replay the Inspector text in Play Mode without restarting the scene.
        if (Input.GetKeyDown(KeyCode.F8))
            FogFeedbackOverlay.ShowSmokeMessage(currentStage == 1 ? stage1SmokeInstruction :
                currentStage == 2 ? stage2SmokeInstruction : stage3SmokeInstruction, 3f);
#endif

        if (currentStage == 1 && circuitPuzzle.IsSolved)
        {
            StartStage2();
        }
        else if (currentStage == 2 &&
                 allTicketsCollected.activeInHierarchy)
        {
            StartStage3();
        }
        else if (currentStage == 3 &&
                 codePanel.IsSolved)
        {
            CompleteCarnival();
        }
    }

    void StartStage2(bool fromRetry = false)
    {
        currentStage = 2;
        circuitInteractor.enabled = false;
        // The success audio lives on this manager, so disabling the ticket manager
        // no longer interrupts the chime.
        stage3TicketManager.SetActive(false);
        ChangeMusic(stage2Music != null ? stage2Music : stage1Music, !fromRetry);

        allTicketsCollected.SetActive(false);
        stage2TicketManager.SetActive(true);
        hayBales.SetActive(true);
        weepingAngels.SetActive(true);

        FogFeedbackOverlay.ShowSmokeMessage(stage2SmokeInstruction, 4f);

        Debug.Log("Carnival Stage 2 started.");
    }

    void StartStage3(bool fromRetry = false)
    {
        currentStage = 3;
        AudioClip checkpointMusic = stage3Music != null ? stage3Music :
            (stage2Music != null ? stage2Music : stage1Music);
        ChangeMusic(checkpointMusic, !fromRetry);

        weepingAngels.SetActive(false);
        // A retry skips Stage 2, so its bales start inactive in the fresh scene.
        hayBales.SetActive(true);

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
        stage3TicketManager.SetActive(false);
        FogInventoryHUD.RecordTicket(0, 0);
        SetCodeClues(true);

        patrolEnemies.SetActive(true);
        circuitInteractor.enabled = false;

        FogFeedbackOverlay.ShowSmokeMessage(stage3SmokeInstruction, 4f);

        Debug.Log("Carnival Stage 3 started.");
    }

    void InitializeSuccessSounds()
    {
        successSource = gameObject.AddComponent<AudioSource>();
        successSource.playOnAwake = false;
        successSource.spatialBlend = 0f;
        successSource.loop = false;

        // Keep the existing default ticket chime when no custom clip is assigned.
        CarnivalTicketManager circuitTickets = stage3TicketManager.GetComponent<CarnivalTicketManager>();
        CarnivalTicketManager hiddenTickets = stage2TicketManager.GetComponent<CarnivalTicketManager>();
        if (circuitTickets != null)
            circuitTickets.ConfigureSuccessPlayback(successSource, circuitSuccessSound, successVolume);
        if (hiddenTickets != null)
            hiddenTickets.ConfigureSuccessPlayback(successSource, ticketsSuccessSound, successVolume);
    }

    void InitializeMusic()
    {
        if (backgroundMusic == null)
        {
            GameObject musicObject = GameObject.Find("BackgroundMusic");
            if (musicObject != null)
                backgroundMusic = musicObject.GetComponent<AudioSource>();
        }

        if (backgroundMusic != null)
            musicVolume = backgroundMusic.volume;
    }

    void ChangeMusic(AudioClip nextClip, bool fade)
    {
        // An unassigned checkpoint inherits the preceding music.
        if (backgroundMusic == null || nextClip == null)
            return;

        if (musicTransition != null)
        {
            StopCoroutine(musicTransition);
            musicTransition = null;
        }

        if (backgroundMusic.clip == nextClip)
        {
            backgroundMusic.volume = musicVolume;
            if (!backgroundMusic.isPlaying)
                backgroundMusic.Play();
            return;
        }

        if (!fade || !backgroundMusic.isPlaying || musicFadeSeconds <= 0f)
        {
            backgroundMusic.clip = nextClip;
            backgroundMusic.volume = musicVolume;
            backgroundMusic.loop = true;
            backgroundMusic.Play();
            return;
        }

        musicTransition = StartCoroutine(FadeToMusic(nextClip));
    }

    IEnumerator FadeToMusic(AudioClip nextClip)
    {
        float startVolume = backgroundMusic.volume;
        float elapsed = 0f;
        float halfDuration = musicFadeSeconds * 0.5f;

        while (elapsed < halfDuration)
        {
            elapsed += Time.deltaTime;
            backgroundMusic.volume = Mathf.Lerp(
                startVolume, 0f, Mathf.Clamp01(elapsed / halfDuration));
            yield return null;
        }

        backgroundMusic.volume = 0f;
        backgroundMusic.clip = nextClip;
        backgroundMusic.loop = true;
        backgroundMusic.Play();

        elapsed = 0f;
        while (elapsed < halfDuration)
        {
            elapsed += Time.deltaTime;
            backgroundMusic.volume = Mathf.Lerp(
                0f, musicVolume, Mathf.Clamp01(elapsed / halfDuration));
            yield return null;
        }

        backgroundMusic.volume = musicVolume;
        musicTransition = null;
    }

    void CompleteCarnival()
    {
        currentStage = 4;
        if (codeSuccessSound != null && successSource != null)
            successSource.PlayOneShot(codeSuccessSound, successVolume);

        // Prevent resetting the completed circuit.
        circuitInteractor.enabled = false;

        FogFeedbackOverlay.ShowNotice(
            "Code accepted. The exit is unlocked.", 5f);

        Debug.Log("All carnival puzzles completed.");
    }
}
