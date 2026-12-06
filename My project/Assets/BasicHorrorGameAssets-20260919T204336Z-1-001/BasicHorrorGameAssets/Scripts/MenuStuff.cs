using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MenuStuff : MonoBehaviour
{
    public string nextSceneName; // Name of the next scene to load

    [Header("Carnival Puzzle 2 - Clown Death")]
    [SerializeField] private RawImage clownDeathBackground;
    [Tooltip("Optional one-shot knife sound for the clown death screen.")]
    [SerializeField] private AudioClip clownDeathStab;
    [Tooltip("Seconds after entering the black death screen before the stabbing sound plays. Zero plays immediately.")]
    [SerializeField, Range(0f, 10f)] private float clownDeathStabDelay = 0f;
    [SerializeField, Range(0f, 1f)] private float clownDeathStabVolume = 1f;
    [Tooltip("Optional audio that loops until Retry or Quit.")]
    [SerializeField] private AudioClip clownDeathLoop;
    [SerializeField, Range(0f, 1f)] private float clownDeathLoopVolume = 0.5f;
    [Tooltip("Loop fade-in duration in seconds.")]
    [SerializeField, Range(0f, 10f)] private float clownDeathLoopFadeIn = 1.5f;
    [Tooltip("Loop fade-out duration in seconds.")]
    [SerializeField, Range(0f, 10f)] private float clownDeathLoopFadeOut = 1f;

    private bool clownDeathActive;
    private bool leavingClownDeath;
    private AudioSource clownLoopSource;
    private Coroutine clownLoopFade;
    private Coroutine clownStabDelayRoutine;

    private void Awake()
    {
        clownDeathActive = gameObject.scene.name == "DeathScene" &&
            FogSceneTransition.ConsumeClownDeathScreen();

        if (!clownDeathActive || clownDeathBackground == null) return;

        clownDeathBackground.color = Color.black;
        clownDeathBackground.texture = null;
        RectTransform rect = clownDeathBackground.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private void Start()
    {
        // Makes sure the mouse works when returning from the game
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 1f;

        if (!clownDeathActive) return;

        if (clownDeathStab != null)
        {
            if (clownDeathStabDelay <= 0f)
                PlayClownStab();
            else
                clownStabDelayRoutine = StartCoroutine(PlayClownStabDelayed());
        }

        if (clownDeathLoop != null)
        {
            clownLoopSource = CreateDeathSource(true);
            clownLoopSource.clip = clownDeathLoop;
            clownLoopSource.volume = 0f;
            clownLoopSource.Play();
            clownLoopFade = StartCoroutine(FadeClownLoop(clownDeathLoopVolume, clownDeathLoopFadeIn));
        }
    }

    private IEnumerator PlayClownStabDelayed()
    {
        yield return new WaitForSecondsRealtime(clownDeathStabDelay);
        clownStabDelayRoutine = null;
        if (!leavingClownDeath)
            PlayClownStab();
    }

    private void PlayClownStab()
    {
        AudioSource stabSource = CreateDeathSource(false);
        stabSource.PlayOneShot(clownDeathStab, clownDeathStabVolume);
    }

    private AudioSource CreateDeathSource(bool loop)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.loop = loop;
        return source;
    }

    private IEnumerator FadeClownLoop(float target, float seconds)
    {
        if (clownLoopSource == null) yield break;

        float start = clownLoopSource.volume;
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / seconds);
            clownLoopSource.volume = Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t));
        }

        clownLoopSource.volume = target;
    }

    private void BeginClownExit(string sceneName, bool clearCheckpoint)
    {
        if (leavingClownDeath) return;
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError("Cannot transition: target scene is missing from Build Profiles: " + sceneName);
            return;
        }

        leavingClownDeath = true;
        if (clownStabDelayRoutine != null)
        {
            StopCoroutine(clownStabDelayRoutine);
            clownStabDelayRoutine = null;
        }
        StartCoroutine(FadeOutAndLeave(sceneName, clearCheckpoint));
    }

    private IEnumerator FadeOutAndLeave(string sceneName, bool clearCheckpoint)
    {
        if (clownLoopFade != null)
        {
            StopCoroutine(clownLoopFade);
            clownLoopFade = null;
        }

        if (clownLoopSource != null)
        {
            yield return FadeClownLoop(0f, clownDeathLoopFadeOut);
            clownLoopSource.Stop();
        }

        // Retry/Quit may be pressed during the visual entry fade.
        while (FogSceneTransition.IsTransitionInProgress)
            yield return null;

        if (clearCheckpoint)
            CarnivalProgressManager.ClearRetryCheckpoint();

        FogSceneTransition.LoadScene(sceneName);
    }

    public void B_LoadScene()
    {
        FogSceneTransition.LoadScene(nextSceneName);
    }

    public void B_QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
    
    // DeathScene buttons
    public void RetryCarnivalPuzzle2()
    {
        string target = CarnivalProgressManager.HasPendingRetry
            ? "Carnival_Combined" : "Carnival_Puzzle2";
        if (clownDeathActive)
        {
            BeginClownExit(target, false);
            return;
        }

        FogSceneTransition.LoadScene(target);
    }

    public void GoToMainMenu()
    {
        if (clownDeathActive)
        {
            BeginClownExit("mainMenu", true);
            return;
        }

        CarnivalProgressManager.ClearRetryCheckpoint();
        FogSceneTransition.LoadScene("mainMenu");
    }
}
