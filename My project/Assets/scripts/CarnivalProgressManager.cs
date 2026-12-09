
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

    [Header("Puzzle 3 - Monster Light Blinking")]
    [Tooltip("Blink the restored carnival power from Puzzle 3 until the scene changes.")]
    [SerializeField] private bool stage3LightBlinkEnabled = true;
    [Tooltip("Seconds the carnival lights stay on.")]
    [SerializeField, Range(0.25f, 10f)] private float stage3LightsOnSeconds = 2f;
    [Tooltip("Seconds the carnival lights stay fully off.")]
    [SerializeField, Range(0.25f, 10f)] private float stage3LightsOffSeconds = 1f;
    [Tooltip("Seconds to gradually fade from restored lighting to darkness.")]
    [SerializeField, Range(0f, 5f)] private float stage3LightsFadeOutSeconds = 0.6f;
    [Tooltip("Seconds to gradually fade from darkness back to restored lighting.")]
    [SerializeField, Range(0f, 5f)] private float stage3LightsFadeInSeconds = 0.6f;

    [Header("Puzzle Music (Carnival_Combined)")]
    [SerializeField] private AudioSource backgroundMusic;
    [Tooltip("Optional music for the circuit puzzle. Leave empty for silence.")]
    [SerializeField] private AudioClip stage1Music;
    [Tooltip("Optional music for the hidden tickets puzzle. Leave empty for silence.")]
    [SerializeField] private AudioClip stage2Music;
    [Min(0f)] [SerializeField] private float musicFadeSeconds = 1.5f;

    [Header("Puzzle 3 - Loop Music")]
    [Tooltip("Optional looping music for the code puzzle. Leave empty for silence.")]
    [SerializeField] private AudioClip stage3Music;
    [Header("Puzzle 3 - Loop Range")]
    [Tooltip("Minute of the audio at which the loop begins.")]
    [SerializeField, Min(0)] private int stage3MusicStartMinute;
    [Tooltip("Seconds within the starting minute (decimals allowed).")]
    [SerializeField, Range(0f, 59.99f)] private float stage3MusicStartSecond;
    [Tooltip("Minute of the audio where the loop ends. End 0:00 uses the end of the clip.")]
    [SerializeField, Min(0)] private int stage3MusicEndMinute;
    [Tooltip("Seconds within the ending minute. End 0:00 uses the end of the clip.")]
    [SerializeField, Range(0f, 59.99f)] private float stage3MusicEndSecond;
    [Header("Puzzle 3 - Volume and Fades")]
    [SerializeField, Range(0f, 1f)] private float stage3MusicVolume = 0.2f;
    [Tooltip("Seconds to fade in when Puzzle 3 starts, including Retry.")]
    [SerializeField, Range(0f, 10f)] private float stage3MusicFadeIn = 2f;
    [Tooltip("Seconds to fade out when the code is solved.")]
    [SerializeField, Range(0f, 10f)] private float stage3MusicFadeOut = 2f;

    [Header("Puzzle Success Sounds")]
    [Tooltip("Played when all nine squares are green.")]
    [SerializeField] private AudioClip circuitSuccessSound;
    [Tooltip("Played when all three hidden tickets are collected.")]
    [SerializeField] private AudioClip ticketsSuccessSound;
    [Tooltip("Played when the carnival combination is accepted.")]
    [SerializeField] private AudioClip codeSuccessSound;
    [SerializeField, Range(0f, 1f)] private float successVolume = 0.35f;

    [Header("Puzzle 1 - Girl Voice")]
    [Tooltip("Optional clips. Fill them in the order you want them to play.")]
    [SerializeField] private AudioClip girlVoice01;
    [SerializeField] private AudioClip girlVoice02;
    [SerializeField] private AudioClip girlVoice03;
    [SerializeField] private AudioClip girlVoice04;
    [SerializeField] private AudioClip girlVoice05;
    [SerializeField] private AudioClip girlVoice06;
    [SerializeField] private AudioClip girlVoice07;
    [SerializeField, Min(0.1f)] private float girlVoiceInterval = 15f;
    [SerializeField, Range(0f, 1f)] private float girlVoiceVolume = 0.5f;
    [Tooltip("Seconds to fade in at the start of each voice clip. Set to zero to disable.")]
    [SerializeField, Range(0f, 3f)] private float girlVoiceFadeIn = 0.25f;
    [Tooltip("Seconds to fade out at the end of each voice clip. Set to zero to disable.")]
    [SerializeField, Range(0f, 3f)] private float girlVoiceFadeOut = 0.45f;

    private AudioSource girlVoiceSource;
    private Coroutine girlVoiceRoutine;
    private AudioSource successSource;
    private float musicVolume;
    private Coroutine musicTransition;
    private AudioSource stage3MusicSource;
    private Coroutine stage3MusicTransition;
    private AudioClip stage3RuntimeLoopClip;
    private bool stage3SeekLoop;
    private int stage3LoopStartSample;
    private int stage3LoopEndSample;
    private bool stage3LightBlinkRunning;
    private enum Stage3BlinkPhase { On, FadeOut, Off, FadeIn }
    private Stage3BlinkPhase stage3BlinkPhase;
    private float stage3LightBlinkElapsed;
    private float stage3LastLightBrightness = -1f;

    [Header("Current Progress")]
    public int currentStage = 1;

    // Kept only across the trip through DeathScene, then consumed by Retry.
    private static int pendingRetryStage;

    public static bool HasPendingRetry => pendingRetryStage >= 2;

    public static void RecordDeathCheckpoint()
    {
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Carnival_Combined") return;
        CarnivalProgressManager progress = FindFirstObjectByType<CarnivalProgressManager>();
        if (progress != null && progress.currentStage >= 2 && progress.currentStage <= 4)
            pendingRetryStage = Mathf.Min(progress.currentStage, 3);
    }

    public static void ClearRetryCheckpoint() { pendingRetryStage = 0; }

    public bool CanExit =>
        currentStage == 4 && circuitPuzzle.IsSolved && codePanel.IsSolved;

    public bool CanEnterCode => currentStage >= 3;

    void SetCodeClues(bool visible)
    {
        if (codeClues == null) return;
        foreach (GameObject clue in codeClues)
        {
            if (clue == null) continue;

            // The carousel's painted 7 belongs to the ride and stays visible from the start.
            bool isCarouselNumber = clue.name == "carousel code";
            clue.SetActive(visible || isCarouselNumber);
            if (isCarouselNumber)
            {
                var decal = clue.GetComponent<UnityEngine.Rendering.Universal.DecalProjector>();
                if (decal != null)
                {
                    // The number occupies only a small part of its transparent texture.
                    decal.uvScale = new Vector2(0.18f, 0.22f);
                    decal.uvBias = new Vector2(0.39f, 0.33f);
                }
            }
        }
    }

    void Start()
    {
        FogSceneTransition.FadeInCarnivalEntry();
        currentStage = 1;
        InitializeSuccessSounds();
        InitializeMusic();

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
        ChangeMusic(stage1Music, false);

        StartCoroutine(ShowFirstInstruction());
        StartPuzzleOneVoices();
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
        if (FogSceneTransition.IsCarnivalDeathTransition) return;

        // Keep fading the active line even after the puzzle has been solved.
        UpdateGirlVoiceFade();
        UpdateStage3MusicLoop();
        UpdateStage3LightBlink();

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
        StopPuzzleOneVoiceSchedule();
        circuitInteractor.enabled = false;
        // The success audio lives on this manager, so disabling the ticket manager
        // no longer interrupts the chime.
        stage3TicketManager.SetActive(false);
        ChangeMusic(stage2Music, !fromRetry);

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
        StartStage3Music(fromRetry);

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
        UpdateStage3LightBlink();

        Debug.Log("Carnival Stage 3 started.");
    }

    void UpdateStage3LightBlink()
    {
        // Continue after the code is solved (stage 4), until Carnival unloads.
        if (currentStage < 3 || circuitPuzzle == null)
            return;

        if (!stage3LightBlinkEnabled)
        {
            if (stage3LightBlinkRunning)
            {
                circuitPuzzle.SetMonsterBlinkLighting(1f);
                stage3LightBlinkRunning = false;
                stage3LastLightBrightness = -1f;
            }
            return;
        }

        if (!stage3LightBlinkRunning)
        {
            stage3LightBlinkRunning = true;
            stage3BlinkPhase = Stage3BlinkPhase.On;
            stage3LightBlinkElapsed = 0f;
            stage3LastLightBrightness = -1f;
            ApplyStage3BlinkBrightness(1f);
            return;
        }

        // Keep the full on/off holds, with independent fades between them.
        // Gameplay time pauses with the player; sliders can be edited live.
        stage3LightBlinkElapsed += Time.deltaTime;
        float duration = GetStage3BlinkPhaseDuration();

        while (stage3LightBlinkElapsed >= duration)
        {
            stage3LightBlinkElapsed -= duration;
            stage3BlinkPhase = (Stage3BlinkPhase)(((int)stage3BlinkPhase + 1) % 4);
            duration = GetStage3BlinkPhaseDuration();
        }

        float brightness;
        switch (stage3BlinkPhase)
        {
            case Stage3BlinkPhase.FadeOut:
                brightness = 1f - Mathf.SmoothStep(0f, 1f, stage3LightBlinkElapsed / duration);
                break;
            case Stage3BlinkPhase.Off:
                brightness = 0f;
                break;
            case Stage3BlinkPhase.FadeIn:
                brightness = Mathf.SmoothStep(0f, 1f, stage3LightBlinkElapsed / duration);
                break;
            default:
                brightness = 1f;
                break;
        }
        ApplyStage3BlinkBrightness(brightness);
    }

    float GetStage3BlinkPhaseDuration()
    {
        switch (stage3BlinkPhase)
        {
            case Stage3BlinkPhase.FadeOut: return Mathf.Max(0f, stage3LightsFadeOutSeconds);
            case Stage3BlinkPhase.Off: return Mathf.Max(0.25f, stage3LightsOffSeconds);
            case Stage3BlinkPhase.FadeIn: return Mathf.Max(0f, stage3LightsFadeInSeconds);
            default: return Mathf.Max(0.25f, stage3LightsOnSeconds);
        }
    }

    void ApplyStage3BlinkBrightness(float brightness)
    {
        // Only update the environmental material blocks during changing light.
        if (Mathf.Approximately(stage3LastLightBrightness, brightness)) return;
        stage3LastLightBrightness = brightness;
        circuitPuzzle.SetMonsterBlinkLighting(brightness);
    }

    void StartPuzzleOneVoices()
    {
        AudioClip[] clips =
        {
            girlVoice01, girlVoice02, girlVoice03, girlVoice04,
            girlVoice05, girlVoice06, girlVoice07
        };

        // Empty slots are skipped; no source or routine is needed if all are empty.
        bool hasClip = false;
        foreach (AudioClip clip in clips)
            if (clip != null) hasClip = true;
        if (!hasClip) return;

        girlVoiceSource = gameObject.AddComponent<AudioSource>();
        girlVoiceSource.playOnAwake = false;
        girlVoiceSource.spatialBlend = 0f;
        girlVoiceSource.loop = false;
        girlVoiceRoutine = StartCoroutine(PlayPuzzleOneVoices(clips));
    }

    IEnumerator PlayPuzzleOneVoices(AudioClip[] clips)
    {
        foreach (AudioClip clip in clips)
        {
            if (clip == null) continue;

            // Wait 15 gameplay seconds from the start of the previous line (or scene).
            yield return new WaitForSeconds(Mathf.Max(0.1f, girlVoiceInterval));

            // Longer lines finish before another starts.
            while (girlVoiceSource.isPlaying && currentStage == 1 && !circuitPuzzle.IsSolved)
                yield return null;

            // The stage transition may not have run yet on this frame.
            if (currentStage != 1 || circuitPuzzle.IsSolved)
                break;

            girlVoiceSource.volume = girlVoiceFadeIn > 0f ? 0f : girlVoiceVolume;
            girlVoiceSource.clip = clip;
            girlVoiceSource.Play();
        }
        girlVoiceRoutine = null;
    }

    void UpdateGirlVoiceFade()
    {
        if (girlVoiceSource == null || !girlVoiceSource.isPlaying || girlVoiceSource.clip == null)
            return;

        AudioClip clip = girlVoiceSource.clip;
        float duration = (float)clip.samples / clip.frequency;
        float elapsed = (float)girlVoiceSource.timeSamples / clip.frequency;
        float remaining = Mathf.Max(0f, duration - elapsed);

        float fadeIn = Mathf.Max(0f, girlVoiceFadeIn);
        float fadeOut = Mathf.Max(0f, girlVoiceFadeOut);

        // Fit both fades inside short clips rather than letting them overlap.
        float fadeTotal = fadeIn + fadeOut;
        if (fadeTotal > duration && fadeTotal > 0f)
        {
            float scale = duration / fadeTotal;
            fadeIn *= scale;
            fadeOut *= scale;
        }

        float gain = 1f;
        if (fadeIn > 0f)
            gain = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / fadeIn));
        if (fadeOut > 0f)
            gain = Mathf.Min(gain, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(remaining / fadeOut)));

        girlVoiceSource.volume = girlVoiceVolume * gain;
    }

    void StopPuzzleOneVoiceSchedule()
    {
        if (girlVoiceRoutine != null)
        {
            StopCoroutine(girlVoiceRoutine);
            girlVoiceRoutine = null;
        }
        // Do not stop the AudioSource: the current phrase must finish naturally.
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
        {
            musicVolume = backgroundMusic.volume;
            backgroundMusic.playOnAwake = false;
            backgroundMusic.Stop();
            backgroundMusic.clip = null;
        }
    }

    void ChangeMusic(AudioClip nextClip, bool fade)
    {
        if (backgroundMusic == null)
            return;

        if (musicTransition != null)
        {
            StopCoroutine(musicTransition);
            musicTransition = null;
        }

        // An unassigned stage is silent, even when the previous one had music.
        if (nextClip == null)
        {
            backgroundMusic.Stop();
            backgroundMusic.clip = null;
            backgroundMusic.volume = musicVolume;
            return;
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

    void StartStage3Music(bool fromRetry)
    {
        // Puzzle 3 starts immediately on its own source, even if Puzzle 2 has no music.
        if (stage3Music == null)
        {
            ChangeMusic(null, false);
            return;
        }

        if (musicTransition != null)
        {
            StopCoroutine(musicTransition);
            musicTransition = null;
        }

        // Preserve the earlier music's outgoing fade if it was playing.
        if (backgroundMusic != null && backgroundMusic.isPlaying &&
            !fromRetry && musicFadeSeconds > 0f)
            musicTransition = StartCoroutine(FadeOutEarlierMusic());
        else
            ChangeMusic(null, false);

        AudioClip loopClip = PrepareStage3Loop();
        if (loopClip == null)
            return;

        stage3MusicSource = gameObject.AddComponent<AudioSource>();
        stage3MusicSource.playOnAwake = false;
        stage3MusicSource.spatialBlend = 0f;
        stage3MusicSource.loop = true;
        if (backgroundMusic != null)
            stage3MusicSource.outputAudioMixerGroup = backgroundMusic.outputAudioMixerGroup;

        stage3MusicSource.clip = loopClip;
        stage3MusicSource.volume = stage3MusicFadeIn > 0f ? 0f : stage3MusicVolume;
        if (stage3SeekLoop)
            stage3MusicSource.timeSamples = stage3LoopStartSample;
        stage3MusicSource.Play();

        if (stage3MusicFadeIn > 0f)
            stage3MusicTransition = StartCoroutine(FadeStage3Music(
                stage3MusicVolume, stage3MusicFadeIn, false));
    }

    AudioClip PrepareStage3Loop()
    {
        AudioClip clip = stage3Music;
        if (clip == null || clip.samples <= 0 || clip.frequency <= 0)
            return null;

        float startSeconds = Mathf.Max(0, stage3MusicStartMinute) * 60f +
            Mathf.Clamp(stage3MusicStartSecond, 0f, 59.99f);
        float endSeconds = Mathf.Max(0, stage3MusicEndMinute) * 60f +
            Mathf.Clamp(stage3MusicEndSecond, 0f, 59.99f);

        stage3LoopStartSample = Mathf.Clamp(
            Mathf.RoundToInt(Mathf.Min(startSeconds, clip.length) * clip.frequency), 0, clip.samples);
        stage3LoopEndSample = endSeconds <= 0f ? clip.samples : Mathf.Clamp(
            Mathf.RoundToInt(Mathf.Min(endSeconds, clip.length) * clip.frequency), 0, clip.samples);
        stage3SeekLoop = false;

        int length = stage3LoopEndSample - stage3LoopStartSample;
        if (length <= 0)
        {
            Debug.LogWarning("Puzzle 3 music loop: end time must be after start time.", this);
            return null;
        }

        // Use the original clip for an untrimmed loop.
        if (stage3LoopStartSample == 0 && stage3LoopEndSample == clip.samples)
            return clip;

        // A decoded runtime clip loops the selected samples natively without
        // playing outside the range or relying on frame-based seeking.
        if (clip.loadType == AudioClipLoadType.DecompressOnLoad)
        {
            if (clip.loadState == AudioDataLoadState.Unloaded)
                clip.LoadAudioData();

            if (clip.loadState == AudioDataLoadState.Loaded)
            {
                stage3RuntimeLoopClip = AudioClip.Create(
                    clip.name + " (Puzzle 3 Loop)", length, clip.channels, clip.frequency, false);

                if (stage3RuntimeLoopClip != null && CopyLoopSamples(clip, stage3RuntimeLoopClip, length))
                    return stage3RuntimeLoopClip;

                if (stage3RuntimeLoopClip != null)
                    Destroy(stage3RuntimeLoopClip);
                stage3RuntimeLoopClip = null;
            }
        }

        // Compressed/streamed clips cannot be copied as PCM. Fall back to
        // seeking at loop boundaries without changing the imported audio asset.
        stage3SeekLoop = true;
        return clip;
    }

    bool CopyLoopSamples(AudioClip source, AudioClip destination, int length)
    {
        const int blockFrames = 16384;
        float[] data = new float[Mathf.Min(blockFrames, length) * source.channels];
        for (int offset = 0; offset < length; offset += blockFrames)
        {
            int frames = Mathf.Min(blockFrames, length - offset);
            if (data.Length != frames * source.channels)
                data = new float[frames * source.channels];

            if (!source.GetData(data, stage3LoopStartSample + offset) ||
                !destination.SetData(data, offset))
                return false;
        }
        return true;
    }

    void UpdateStage3MusicLoop()
    {
        if (!stage3SeekLoop || stage3MusicSource == null || !stage3MusicSource.isPlaying)
            return;

        int position = stage3MusicSource.timeSamples;
        if (position >= stage3LoopEndSample || position < stage3LoopStartSample)
            stage3MusicSource.timeSamples = stage3LoopStartSample;
    }

    void OnDestroy()
    {
        if (stage3RuntimeLoopClip != null)
            Destroy(stage3RuntimeLoopClip);
    }

    IEnumerator FadeOutEarlierMusic()
    {
        yield return FadeMusicVolume(backgroundMusic, 0f, musicFadeSeconds * 0.5f);
        backgroundMusic.Stop();
        backgroundMusic.clip = null;
        backgroundMusic.volume = musicVolume;
        musicTransition = null;
    }

    void StopStage3Music()
    {
        if (stage3MusicSource == null) return;

        if (stage3MusicTransition != null)
        {
            StopCoroutine(stage3MusicTransition);
            stage3MusicTransition = null;
        }

        if (stage3MusicFadeOut <= 0f)
        {
            stage3MusicSource.volume = 0f;
            stage3MusicSource.Stop();
            return;
        }

        // Fade from the current volume, even if the player solves it during fade-in.
        stage3MusicTransition = StartCoroutine(FadeStage3Music(
            0f, stage3MusicFadeOut, true));
    }

    IEnumerator FadeStage3Music(float target, float seconds, bool stopAfter)
    {
        yield return FadeMusicVolume(stage3MusicSource, target, seconds);
        if (stopAfter)
            stage3MusicSource.Stop();
        stage3MusicTransition = null;
    }

    IEnumerator FadeMusicVolume(AudioSource source, float target, float seconds)
    {
        float startVolume = source.volume;
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / seconds);
            source.volume = Mathf.Lerp(startVolume, target, Mathf.SmoothStep(0f, 1f, t));
        }
        source.volume = target;
    }

    void CompleteCarnival()
    {
        currentStage = 4;
        StopStage3Music();
        if (patrolEnemies != null)
        {
            BeastBreathingAudio breathing = patrolEnemies.GetComponentInChildren<BeastBreathingAudio>(true);
            if (breathing != null) breathing.FadeForExit();
        }
        if (codeSuccessSound != null && successSource != null)
            successSource.PlayOneShot(codeSuccessSound, successVolume);

        // Prevent resetting the completed circuit.
        circuitInteractor.enabled = false;

        FogFeedbackOverlay.ShowNotice(
            "Code accepted. The exit is unlocked.", 5f);

        Debug.Log("All carnival puzzles completed.");
    }
}
