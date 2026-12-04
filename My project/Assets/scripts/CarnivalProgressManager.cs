
using System.Collections;
using UnityEngine;

public class CarnivalProgressManager : MonoBehaviour
{
    [Header("Stage 1 - Code Puzzle")]
    public FogCodePanel codePanel;
    [TextArea] public string stage1SmokeInstruction = "FIND THE HIDDEN CARNIVAL CODE";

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

    [Header("Checkpoint Music (Carnival_Combined)")]
    [Tooltip("Optional. Leave empty to keep the Audio Source's current music.")]
    [SerializeField] private AudioSource backgroundMusic;
    [SerializeField] private AudioClip stage1Music;
    [SerializeField] private AudioClip stage2Music;
    [SerializeField] private AudioClip stage3Music;
    [Min(0f)] [SerializeField] private float musicFadeSeconds = 1.5f;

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
        currentStage == 4 && circuitPuzzle.IsSolved;

    void Start()
    {
        currentStage = 1;
        InitializeMusic();
        ChangeMusic(stage1Music, false);

        hayBales.SetActive(false);
        weepingAngels.SetActive(false);
        stage2TicketManager.SetActive(false);

        patrolEnemies.SetActive(false);
        stage3TicketManager.SetActive(false);

        circuitInteractor.enabled = false;

        FogInventoryHUD.RecordTicket(0, 0);

        int retryStage = pendingRetryStage;
        pendingRetryStage = 0;
        if (retryStage == 2) { StartStage2(true); return; }
        if (retryStage == 3) { StartStage3(true); return; }

        FogFeedbackOverlay.ShowSmokeMessage(stage1SmokeInstruction, 3f);
    }

    void Update()
    {
#if UNITY_EDITOR
        // Replay the Inspector text in Play Mode without restarting the scene.
        if (Input.GetKeyDown(KeyCode.F8))
            FogFeedbackOverlay.ShowSmokeMessage(stage1SmokeInstruction, 3f);
#endif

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

    void StartStage2(bool fromRetry = false)
    {
        currentStage = 2;
        ChangeMusic(stage2Music != null ? stage2Music : stage1Music, !fromRetry);

        stage2TicketManager.SetActive(true);
        hayBales.SetActive(true);
        weepingAngels.SetActive(true);

        FogFeedbackOverlay.ShowNotice(
            "Something has awakened. Find 3 hidden tickets.",
            5f);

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
        stage3TicketManager.SetActive(true);

        patrolEnemies.SetActive(true);
        circuitInteractor.enabled = true;

        FogFeedbackOverlay.ShowNotice(
            "Restore power to the carousel.", 5f);

        Debug.Log("Carnival Stage 3 started.");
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

        // Prevent resetting the completed circuit.
        circuitInteractor.enabled = false;

        FogFeedbackOverlay.ShowNotice(
            "Power restored. The exit is unlocked.", 5f);

        Debug.Log("All carnival puzzles completed.");
    }
}
