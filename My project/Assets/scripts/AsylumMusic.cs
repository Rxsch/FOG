using System.Collections;
using UnityEngine;

/// <summary>Optional music for the Asylum gameplay scene only.</summary>
[DisallowMultipleComponent]
public sealed class AsylumMusic : MonoBehaviour
{
    [Header("Asylum - Loop Music")]
    [Tooltip("Leave empty for silence.")]
    [SerializeField] private AudioClip musicClip;

    [Header("Loop Range")]
    [Tooltip("Minute where the music loop begins.")]
    [SerializeField, Min(0)] private int startMinute;
    [SerializeField, Range(0f, 59.99f)] private float startSecond;
    [Tooltip("End 0:00 uses the end of the audio clip.")]
    [SerializeField, Min(0)] private int endMinute;
    [SerializeField, Range(0f, 59.99f)] private float endSecond;

    [Header("Volume and Fades")]
    [SerializeField, Range(0f, 1f)] private float volume = 0.2f;
    [Tooltip("Seconds to fade in when entering Asylum, including Retry.")]
    [SerializeField, Range(0f, 10f)] private float fadeIn = 2f;
    [Tooltip("Seconds to fade out before leaving Asylum, including death.")]
    [SerializeField, Range(0f, 10f)] private float fadeOut = 2f;

    private AudioSource source;
    private AudioClip runtimeLoopClip;
    private Coroutine fadeRoutine;
    private int loopStartSample;
    private int loopEndSample;
    private bool seekLoop;
    private bool exiting;

    public bool IsFadingOut { get; private set; }

    private IEnumerator Start()
    {
        if (musicClip == null || exiting) yield break;

        // Wait for background-loaded clips before attempting to extract PCM.
        if (musicClip.loadType == AudioClipLoadType.DecompressOnLoad &&
            musicClip.loadState == AudioDataLoadState.Unloaded)
            musicClip.LoadAudioData();
        while (!exiting && musicClip.loadState == AudioDataLoadState.Loading)
            yield return null;
        if (exiting) yield break;

        AudioClip clip = PrepareLoop();
        if (clip == null) yield break;

        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.loop = true;
        source.clip = clip;
        source.volume = fadeIn > 0f ? 0f : volume;
        if (seekLoop) source.timeSamples = loopStartSample;
        source.Play();

        if (fadeIn > 0f)
            fadeRoutine = StartCoroutine(FadeVolume(volume, fadeIn, false));
    }

    private AudioClip PrepareLoop()
    {
        AudioClip clip = musicClip;
        if (clip == null || clip.samples <= 0 || clip.frequency <= 0 ||
            clip.loadState == AudioDataLoadState.Failed)
            return null;

        float startTime = Mathf.Max(0, startMinute) * 60f + Mathf.Clamp(startSecond, 0f, 59.99f);
        float endTime = Mathf.Max(0, endMinute) * 60f + Mathf.Clamp(endSecond, 0f, 59.99f);

        loopStartSample = Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(startTime, clip.length) * clip.frequency),
            0, clip.samples);
        loopEndSample = endTime <= 0f ? clip.samples : Mathf.Clamp(
            Mathf.RoundToInt(Mathf.Min(endTime, clip.length) * clip.frequency), 0, clip.samples);
        int length = loopEndSample - loopStartSample;
        if (length <= 0)
        {
            Debug.LogWarning("Asylum music: loop end must be after loop start.", this);
            return null;
        }

        // A full clip can loop natively without allocating another audio clip.
        if (loopStartSample == 0 && loopEndSample == clip.samples)
            return clip;

        if (clip.loadType == AudioClipLoadType.DecompressOnLoad &&
            clip.loadState == AudioDataLoadState.Loaded)
        {
            runtimeLoopClip = AudioClip.Create(clip.name + " (Asylum Loop)", length,
                clip.channels, clip.frequency, false);
            if (runtimeLoopClip != null && CopyLoopSamples(clip, runtimeLoopClip, length))
                return runtimeLoopClip;

            if (runtimeLoopClip != null) Destroy(runtimeLoopClip);
            runtimeLoopClip = null;
        }

        // Compressed or streamed music uses sample seeking, just like Puzzle 3.
        seekLoop = true;
        return clip;
    }

    private bool CopyLoopSamples(AudioClip original, AudioClip loop, int length)
    {
        const int blockFrames = 16384;
        float[] buffer = new float[Mathf.Min(blockFrames, length) * original.channels];
        for (int offset = 0; offset < length; offset += blockFrames)
        {
            int frames = Mathf.Min(blockFrames, length - offset);
            if (buffer.Length != frames * original.channels)
                buffer = new float[frames * original.channels];
            if (!original.GetData(buffer, loopStartSample + offset) ||
                !loop.SetData(buffer, offset))
                return false;
        }
        return true;
    }

    private void Update()
    {
        if (!seekLoop || source == null || !source.isPlaying) return;

        int sample = source.timeSamples;
        if (sample < loopStartSample || sample >= loopEndSample)
            source.timeSamples = loopStartSample;
    }

    public void FadeForExit()
    {
        if (exiting) return;
        exiting = true;

        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
            fadeRoutine = null;
        }

        if (source == null || !source.isPlaying || fadeOut <= 0f || source.volume <= 0f)
        {
            StopMusic();
            return;
        }

        IsFadingOut = true;
        fadeRoutine = StartCoroutine(FadeVolume(0f, fadeOut, true));
    }

    private IEnumerator FadeVolume(float target, float duration, bool stopAfter)
    {
        float initial = source.volume;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
            source.volume = Mathf.Lerp(initial, target,
                Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration)));
        }
        source.volume = target;
        if (stopAfter) StopMusic();
        fadeRoutine = null;
    }

    private void StopMusic()
    {
        if (source != null)
        {
            source.volume = 0f;
            source.Stop();
        }
        IsFadingOut = false;
    }

    private void OnDisable()
    {
        exiting = true;
        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
            fadeRoutine = null;
        }
        StopMusic();
    }

    private void OnDestroy()
    {
        if (runtimeLoopClip != null) Destroy(runtimeLoopClip);
    }
}
