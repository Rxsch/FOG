using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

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
    public float maxBlackout = 0.92f;   // 1 = fully black

    [Header("Events (story content plugs in here)")]
    public UnityEvent onTorchLit;
    public UnityEvent onFail;           // fires at the darkest moment
    public UnityEvent onSolved;

    List<int> attempt = new List<int>();
    bool busy, solved;
    float[] sceneLightBase;
    Color baseAmbient;
    float baseFogDensity;
    float baseReflection;

    void Awake() { Instance = this; }

    void Start()
    {
        baseAmbient = RenderSettings.ambientLight;
        baseFogDensity = RenderSettings.fogDensity;
        baseReflection = RenderSettings.reflectionIntensity;

        sceneLightBase = new float[sceneLights.Length];
        for (int i = 0; i < sceneLights.Length; i++)
            sceneLightBase[i] = sceneLights[i].intensity;

        if (blackout != null) blackout.alpha = 0f;
    }

    public void OnTorchPressed(TorchStand stand)
    {
        if (solved || busy || stand.IsLit) return;

        stand.SetLit(true);
        attempt.Add(stand.torchId);
        onTorchLit.Invoke();

        if (attempt.Count < correctOrder.Length) return;

        if (IsCorrect())
        {
            solved = true;
            Debug.Log("Puzzle solved");
            onSolved.Invoke();
        }
        else
        {
            Debug.Log("Wrong order: fading out");
            StartCoroutine(FailRoutine());
        }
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

        float t = 0f;
        while (t < failFadeTime)
        {
            t += Time.deltaTime;
            ApplyBrightness(1f - Mathf.Clamp01(t / failFadeTime), true);
            yield return null;
        }

        foreach (var s in stands) s.SetLit(false);
        attempt.Clear();
        ApplyBrightness(0f, false);
        onFail.Invoke();

        yield return new WaitForSeconds(darkHoldTime);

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

    void ApplyBrightness(float b, bool flicker)
    {
        foreach (var s in stands)
            s.SetBrightness(flicker ? b * Random.Range(0.5f, 1f) : b);

        for (int i = 0; i < sceneLights.Length; i++)
            sceneLights[i].intensity = sceneLightBase[i] * b;

        RenderSettings.ambientLight = baseAmbient * b;
        RenderSettings.reflectionIntensity = baseReflection * b;
        RenderSettings.fogDensity = baseFogDensity * Mathf.Lerp(fogDarkMultiplier, 1f, b);

        if (blackout != null)
            blackout.alpha = (1f - b) * maxBlackout;
    }
}