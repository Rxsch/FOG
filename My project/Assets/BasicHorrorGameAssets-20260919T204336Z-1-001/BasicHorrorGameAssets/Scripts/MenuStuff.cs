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
    [Tooltip("Start position inside the stabbing audio clip, in seconds. Playback begins immediately on the death screen.")]
    [SerializeField] private float clownDeathStabStartSeconds = 0f;
    [SerializeField, Range(0f, 1f)] private float clownDeathStabVolume = 1f;
    [Tooltip("Optional audio that loops until Retry or Quit.")]
    [SerializeField] private AudioClip clownDeathLoop;
    [SerializeField, Range(0f, 1f)] private float clownDeathLoopVolume = 0.5f;
    [Tooltip("Loop fade-in duration in seconds.")]
    [SerializeField, Range(0f, 10f)] private float clownDeathLoopFadeIn = 1.5f;
    [Tooltip("Loop fade-out duration in seconds.")]
    [SerializeField, Range(0f, 10f)] private float clownDeathLoopFadeOut = 1f;

    [Header("Carnival Puzzle 3 - Monster Death")]
    [Tooltip("Optional one-shot sound when the monster death screen appears.")]
    [SerializeField] private AudioClip monsterDeathInitial;
    [Tooltip("Start position inside the initial sound, in seconds.")]
    [SerializeField] private float monsterDeathInitialStartSeconds = 0f;
    [SerializeField, Range(0f, 1f)] private float monsterDeathInitialVolume = 1f;
    [Tooltip("Optional sound that loops until Retry or Quit.")]
    [SerializeField] private AudioClip monsterDeathLoop;
    [SerializeField, Range(0f, 1f)] private float monsterDeathLoopVolume = 0.5f;
    [SerializeField, Range(0f, 10f)] private float monsterDeathLoopFadeIn = 1.5f;
    [SerializeField, Range(0f, 10f)] private float monsterDeathLoopFadeOut = 1f;

    [Header("Asylum - Woman Death")]
    [Tooltip("Optional one-shot sound when the woman death screen appears.")]
    [SerializeField] private AudioClip asylumDeathInitial;
    [Tooltip("Start position inside the initial sound, in seconds.")]
    [SerializeField] private float asylumDeathInitialStartSeconds = 0f;
    [SerializeField, Range(0f, 1f)] private float asylumDeathInitialVolume = 1f;
    [Tooltip("Optional sound that loops until Retry or Quit.")]
    [SerializeField] private AudioClip asylumDeathLoop;
    [SerializeField, Range(0f, 1f)] private float asylumDeathLoopVolume = 0.5f;
    [SerializeField, Range(0f, 10f)] private float asylumDeathLoopFadeIn = 1.5f;
    [SerializeField, Range(0f, 10f)] private float asylumDeathLoopFadeOut = 1f;

    private FogSceneTransition.DeathScreenKind deathKind;
    private bool leavingDeathScreen;
    private AudioSource deathLoopSource;
    private Coroutine deathLoopFade;

    private bool CustomDeathActive => deathKind != FogSceneTransition.DeathScreenKind.None;
    private bool MonsterDeathActive => deathKind == FogSceneTransition.DeathScreenKind.Monster;
    private bool AsylumDeathActive => deathKind == FogSceneTransition.DeathScreenKind.AsylumWoman;

    private void Awake()
    {
        deathKind = gameObject.scene.name == "DeathScene"
            ? FogSceneTransition.ConsumeDeathScreen()
            : FogSceneTransition.DeathScreenKind.None;

        if (!CustomDeathActive || clownDeathBackground == null) return;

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

        if (!CustomDeathActive) return;

        AudioClip initial = MonsterDeathActive ? monsterDeathInitial : clownDeathStab;
        float initialStart = MonsterDeathActive ? monsterDeathInitialStartSeconds : clownDeathStabStartSeconds;
        float initialVolume = MonsterDeathActive ? monsterDeathInitialVolume : clownDeathStabVolume;
        AudioClip loop = MonsterDeathActive ? monsterDeathLoop : clownDeathLoop;
        float loopVolume = MonsterDeathActive ? monsterDeathLoopVolume : clownDeathLoopVolume;
        float fadeIn = MonsterDeathActive ? monsterDeathLoopFadeIn : clownDeathLoopFadeIn;

        if (AsylumDeathActive)
        {
            initial = asylumDeathInitial;
            initialStart = asylumDeathInitialStartSeconds;
            initialVolume = asylumDeathInitialVolume;
            loop = asylumDeathLoop;
            loopVolume = asylumDeathLoopVolume;
            fadeIn = asylumDeathLoopFadeIn;
        }

        PlayDeathInitial(initial, initialStart, initialVolume);
        if (loop != null)
        {
            deathLoopSource = CreateDeathSource(true);
            deathLoopSource.clip = loop;
            deathLoopSource.volume = fadeIn > 0f ? 0f : loopVolume;
            deathLoopSource.Play();
            if (fadeIn > 0f)
                deathLoopFade = StartCoroutine(FadeDeathLoop(loopVolume, fadeIn));
        }
    }

    private void PlayDeathInitial(AudioClip clip, float startSeconds, float volume)
    {
        if (clip == null || clip.samples <= 0)
            return;

        startSeconds = Mathf.Clamp(startSeconds, 0f, clip.length);
        // Starting at the exact end leaves no audio to play.
        if (startSeconds >= clip.length)
            return;

        AudioSource source = CreateDeathSource(false);
        source.clip = clip;
        source.volume = volume;
        source.timeSamples = Mathf.Clamp(
            Mathf.RoundToInt(startSeconds * clip.frequency), 0, clip.samples - 1);
        source.Play();
    }

    private AudioSource CreateDeathSource(bool loop)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.loop = loop;
        return source;
    }

    private IEnumerator FadeDeathLoop(float target, float seconds)
    {
        if (deathLoopSource == null) yield break;

        float start = deathLoopSource.volume;
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / seconds);
            deathLoopSource.volume = Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t));
        }

        deathLoopSource.volume = target;
    }

    private void BeginDeathScreenExit(string sceneName, bool clearCheckpoint)
    {
        if (leavingDeathScreen) return;
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError("Cannot transition: target scene is missing from Build Profiles: " + sceneName);
            return;
        }

        leavingDeathScreen = true;
        StartCoroutine(FadeOutAndLeave(sceneName, clearCheckpoint));
    }

    private IEnumerator FadeOutAndLeave(string sceneName, bool clearCheckpoint)
    {
        if (deathLoopFade != null)
        {
            StopCoroutine(deathLoopFade);
            deathLoopFade = null;
        }

        if (deathLoopSource != null)
        {
            float fadeOut = AsylumDeathActive ? asylumDeathLoopFadeOut :
                (MonsterDeathActive ? monsterDeathLoopFadeOut : clownDeathLoopFadeOut);
            yield return FadeDeathLoop(0f, fadeOut);
            deathLoopSource.Stop();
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
        // Keep the existing button binding, but retry the actual scene where the player died.
        if (AsylumDeathActive)
        {
            BeginDeathScreenExit("Asylum", true);
            return;
        }

        string target = CarnivalProgressManager.HasPendingRetry
            ? "Carnival_Combined" : (MonsterDeathActive ? "Carnival_Puzzle3" : "Carnival_Puzzle2");
        if (CustomDeathActive)
        {
            BeginDeathScreenExit(target, false);
            return;
        }

        FogSceneTransition.LoadScene(target);
    }

    public void GoToMainMenu()
    {
        if (CustomDeathActive)
        {
            BeginDeathScreenExit("mainMenu", true);
            return;
        }

        CarnivalProgressManager.ClearRetryCheckpoint();
        FogSceneTransition.LoadScene("mainMenu");
    }
}

#if UNITY_EDITOR
// Preserve the normal Inspector, with a clip-length slider for the start position.
[UnityEditor.CustomEditor(typeof(MenuStuff))]
public sealed class MenuStuffEditor : UnityEditor.Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        UnityEditor.SerializedProperty property = serializedObject.GetIterator();
        bool enterChildren = true;

        while (property.NextVisible(enterChildren))
        {
            enterChildren = false;

            if (property.name == "clownDeathStabStartSeconds")
            {
                DrawStartSlider(property, "clownDeathStab", "Clown Death Stab Start (Seconds)");
            }
            else if (property.name == "monsterDeathInitialStartSeconds")
            {
                DrawStartSlider(property, "monsterDeathInitial", "Monster Death Initial Start (Seconds)");
            }
            else if (property.name == "asylumDeathInitialStartSeconds")
            {
                DrawStartSlider(property, "asylumDeathInitial", "Asylum Death Initial Start (Seconds)");
            }
            else
            {
                using (new UnityEditor.EditorGUI.DisabledScope(property.name == "m_Script"))
                    UnityEditor.EditorGUILayout.PropertyField(property, true);
            }
        }

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawStartSlider(UnityEditor.SerializedProperty property, string clipField, string labelText)
    {
        AudioClip clip = serializedObject.FindProperty(clipField).objectReferenceValue as AudioClip;
        GUIContent label = new GUIContent(labelText,
            "Seconds to skip at the beginning of the audio. Playback starts immediately.");

        if (clip == null || clip.length <= 0f)
        {
            using (new UnityEditor.EditorGUI.DisabledScope(true))
                UnityEditor.EditorGUILayout.FloatField(label, property.floatValue);
            return;
        }

        property.floatValue = UnityEditor.EditorGUILayout.Slider(label,
            Mathf.Clamp(property.floatValue, 0f, clip.length), 0f, clip.length);
    }
}
#endif
