using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using TMPro;

public class PuzzleManager : MonoBehaviour
{
    public static PuzzleManager Instance;

    [Header("Setup")]
    public TorchStand[] stands;
    public int[] correctOrder = { 1, 2, 3, 4 };

    [Header("Fail fade")]
    public float failFadeTime = 4f;
    public float darkHoldTime = 2.5f;
    public float recoverTime = 3f;
    public float fogDarkMultiplier = 2f;
    public Light[] sceneLights;

    [Header("Blackout overlay")]
    public CanvasGroup blackout;
    public float maxBlackout = 0.92f;

    [Header("Fail message")]
    public TMP_Text failMessage;
    public string[] failLines = {
        "That's not how it happened.",
        "Explore the memories.",
        "light the correct sequence."
    };
    public float messageFadeTime = 0.8f;
    public float messageHoldTime = 2.5f;

    [Header("Puzzle Success Sound")]
    [SerializeField] private AudioClip successSound;
    [SerializeField, Range(0f, 1f)] private float successVolume = 0.35f;

    [Header("Events (story content plugs in here)")]
    public UnityEvent onTorchLit;
    public UnityEvent onFail;
    public UnityEvent onSolved;

    [HideInInspector] public int failCount;

    List<int> attempt = new List<int>();
    bool busy, solved;
    float[] sceneLightBase;
    Color baseAmbient;
    float baseFogDensity;
    float baseReflection;

    void Awake() { Instance = this; }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        baseAmbient = RenderSettings.ambientLight;
        baseFogDensity = RenderSettings.fogDensity;
        baseReflection = RenderSettings.reflectionIntensity;

        if (sceneLights == null) sceneLights = new Light[0];
        sceneLightBase = new float[sceneLights.Length];
        for (int i = 0; i < sceneLights.Length; i++)
            if (sceneLights[i] != null) sceneLightBase[i] = sceneLights[i].intensity;

        if (blackout != null) blackout.alpha = 0f;
        SetMessageAlpha(0f);
    }

    public bool IsSolved => solved;
    public bool CanInteract => !solved && !busy;

    public void OnTorchPressed(TorchStand stand)
    {
        if (stand == null || solved || busy ||
            correctOrder == null || correctOrder.Length == 0) return;

        if (stand.IsLit)
        {
            stand.SetLit(false);
            attempt.Remove(stand.torchId);
            return;
        }

        stand.SetLit(true);
        attempt.Add(stand.torchId);
        onTorchLit?.Invoke();

        if (attempt.Count < correctOrder.Length) return;

        if (IsCorrect())
        {
            solved = true;
            PlaySuccessSound();
            FogFeedbackOverlay.ShowNotice("THE EXIT IS UNLOCKED", 2.5f);
            onSolved?.Invoke();
        }
        else
        {
            StartCoroutine(FailRoutine());
        }
    }

    void PlaySuccessSound()
    {
        if (successSound == null) return;

        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.loop = false;
        source.PlayOneShot(successSound, successVolume);
    }

    bool IsCorrect()
    {
        for (int i = 0; i < correctOrder.Length; i++)
            if (attempt[i] != correctOrder[i]) return false;
        return true;
    }

    IEnumerator FailRoutine()
    {
        busy = true;

        // 1. Fade to darkness
        float t = 0f;
        while (t < failFadeTime)
        {
            t += Time.deltaTime;
            ApplyBrightness(1f - Mathf.Clamp01(t / failFadeTime), true);
            yield return null;
        }

        // 2. Darkness: torches out, event fires
        if (stands != null)
            foreach (var s in stands)
                if (s != null) s.SetLit(false);
        attempt.Clear();
        ApplyBrightness(0f, false);
        onFail?.Invoke();

        // 3. Show the message in the dark
        if (failMessage != null && failLines != null && failLines.Length > 0)
        {
            failMessage.text = failLines[Mathf.Min(failCount, failLines.Length - 1)];
            yield return FadeMessage(0f, 1f, messageFadeTime);
            yield return new WaitForSeconds(messageHoldTime);
            yield return FadeMessage(1f, 0f, messageFadeTime);
        }
        else
        {
            yield return new WaitForSeconds(darkHoldTime);
        }

        failCount++;

        // 4. Light returns
        t = 0f;
        while (t < recoverTime)
        {
            t += Time.deltaTime;
            ApplyBrightness(Mathf.Clamp01(t / recoverTime), false);
            yield return null;
        }

        ApplyBrightness(1f, false);
        busy = false;
    }

    IEnumerator FadeMessage(float from, float to, float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            SetMessageAlpha(Mathf.Lerp(from, to, t / duration));
            yield return null;
        }
        SetMessageAlpha(to);
    }

    void SetMessageAlpha(float a)
    {
        if (failMessage == null) return;
        Color c = failMessage.color;
        c.a = a;
        failMessage.color = c;
    }

    void ApplyBrightness(float b, bool flicker)
    {
        if (stands != null)
            foreach (var s in stands)
                if (s != null) s.SetBrightness(flicker ? b * Random.Range(0.5f, 1f) : b);

        for (int i = 0; i < sceneLights.Length; i++)
            if (sceneLights[i] != null) sceneLights[i].intensity = sceneLightBase[i] * b;

        RenderSettings.ambientLight = baseAmbient * b;
        RenderSettings.reflectionIntensity = baseReflection * b;
        RenderSettings.fogDensity = baseFogDensity * Mathf.Lerp(fogDarkMultiplier, 1f, b);

        if (blackout != null)
            blackout.alpha = (1f - b) * maxBlackout;
    }
}