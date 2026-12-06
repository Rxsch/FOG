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

    private bool clownDeathActive;
    private bool leavingClownDeath;
    private AudioSource clownLoopSource;
    private Coroutine clownLoopFade;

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
            PlayClownStab();

        if (clownDeathLoop != null)
        {
            clownLoopSource = CreateDeathSource(true);
            clownLoopSource.clip = clownDeathLoop;
            clownLoopSource.volume = 0f;
            clownLoopSource.Play();
            clownLoopFade = StartCoroutine(FadeClownLoop(clownDeathLoopVolume, clownDeathLoopFadeIn));
        }
    }

    private void PlayClownStab()
    {
        if (clownDeathStab == null || clownDeathStab.samples <= 0)
            return;

        float startSeconds = Mathf.Clamp(clownDeathStabStartSeconds, 0f, clownDeathStab.length);
        // Starting at the exact end leaves no audio to play.
        if (startSeconds >= clownDeathStab.length)
            return;

        AudioSource stabSource = CreateDeathSource(false);
        stabSource.clip = clownDeathStab;
        stabSource.volume = clownDeathStabVolume;
        stabSource.timeSamples = Mathf.Clamp(
            Mathf.RoundToInt(startSeconds * clownDeathStab.frequency),
            0, clownDeathStab.samples - 1);
        stabSource.Play();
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
                DrawStabStartSlider(property);
            }
            else
            {
                using (new UnityEditor.EditorGUI.DisabledScope(property.name == "m_Script"))
                    UnityEditor.EditorGUILayout.PropertyField(property, true);
            }
        }

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawStabStartSlider(UnityEditor.SerializedProperty property)
    {
        AudioClip clip = serializedObject.FindProperty("clownDeathStab").objectReferenceValue as AudioClip;
        GUIContent label = new GUIContent("Clown Death Stab Start (Seconds)",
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
