using System.Collections;
using UnityEngine;

// Separate from the beast's existing footsteps and attack AudioSources.
[DisallowMultipleComponent]
public sealed class BeastBreathingAudio : MonoBehaviour
{
    [Header("Breathing Loop")]
    [Tooltip("Optional. Leave empty to disable the breathing loop.")]
    [SerializeField] private AudioClip breathingClip;

    [SerializeField, Range(0f, 1f)] private float volume = 0.65f;
    [SerializeField, Range(0f, 10f)] private float fadeInSeconds = 1.5f;
    [SerializeField, Range(0f, 10f)] private float fadeOutSeconds = 2f;

    [Header("3D Sound")]
    [Tooltip("The emitter follows this transform (the beast's head by default).")]
    [SerializeField] private Transform soundOrigin;
    [SerializeField, Range(0.5f, 10f)] private float minDistance = 2f;
    [SerializeField, Range(5f, 60f)] private float maxDistance = 25f;

    private AudioSource source;
    private Coroutine fadeRoutine;
    private float gain;
    private bool exiting;

    public bool IsFadingOut { get; private set; }

    private void OnEnable()
    {
        exiting = false;
        IsFadingOut = false;
        gain = 0f;
        if (breathingClip == null) return;

        if (source == null)
        {
            // A child source avoids changing which source PatrolEnemyAI uses.
            GameObject emitter = new GameObject("Beast Breathing (3D)");
            emitter.transform.SetParent(soundOrigin != null ? soundOrigin : transform, false);
            source = emitter.AddComponent<AudioSource>();
        }

        source.clip = breathingClip;
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = minDistance;
        source.maxDistance = Mathf.Max(minDistance + 0.01f, maxDistance);

        gain = fadeInSeconds > 0f ? 0f : 1f;
        ApplyVolume();
        source.Play();
        if (fadeInSeconds > 0f)
            fadeRoutine = StartCoroutine(FadeGain(1f, fadeInSeconds, false));
    }

    private void Update()
    {
        // The volume slider can also be adjusted in Play Mode.
        ApplyVolume();
    }

    private void ApplyVolume()
    {
        if (source != null)
            source.volume = Mathf.Clamp01(volume) * gain;
    }

    // Idempotent: solving the puzzle and then exiting won't restart the fade.
    public void FadeForExit()
    {
        if (exiting) return;
        exiting = true;
        CancelFade();

        if (source == null || !source.isPlaying || gain <= 0f || volume <= 0f ||
            fadeOutSeconds <= 0f || !isActiveAndEnabled)
        {
            StopBreathing();
            return;
        }

        IsFadingOut = true;
        fadeRoutine = StartCoroutine(FadeGain(0f, fadeOutSeconds, true));
    }

    private IEnumerator FadeGain(float target, float seconds, bool stopAfter)
    {
        float start = gain;
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
            gain = Mathf.SmoothStep(start, target, Mathf.Clamp01(elapsed / seconds));
            ApplyVolume();
        }

        gain = target;
        ApplyVolume();
        fadeRoutine = null;
        if (stopAfter) StopBreathing();
    }

    private void CancelFade()
    {
        if (fadeRoutine == null) return;
        StopCoroutine(fadeRoutine);
        fadeRoutine = null;
    }

    private void StopBreathing()
    {
        gain = 0f;
        ApplyVolume();
        if (source != null) source.Stop();
        IsFadingOut = false;
    }

    private void OnDisable()
    {
        CancelFade();
        StopBreathing();
    }

    private void OnDestroy()
    {
        if (source != null) Destroy(source.gameObject);
    }
}
