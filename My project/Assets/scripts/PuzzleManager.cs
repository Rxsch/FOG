using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class PuzzleManager : MonoBehaviour
{
    public static PuzzleManager Instance;

    [Header("Setup")]
    public TorchStand[] stands;
    public int[] correctOrder = { 1, 2, 3, 4 };   // torch IDs in the correct order

    [Header("Fail fade")]
    public float failFadeTime = 4f;   // seconds from "all lit" to darkness
    public Light[] sceneLights;       // optional

    [Header("Events (story content plugs in here)")]
    public UnityEvent onTorchLit;     // every press, no hint about correctness
    public UnityEvent onFail;         // play the memory hint here
    public UnityEvent onSolved;       // open the door here

    List<int> attempt = new List<int>();
    bool busy, solved;
    float[] sceneLightBase;
    Color baseAmbient;

    void Awake() { Instance = this; }

    void Start()
    {
        baseAmbient = RenderSettings.ambientLight;
        sceneLightBase = new float[sceneLights.Length];
        for (int i = 0; i < sceneLights.Length; i++)
            sceneLightBase[i] = sceneLights[i].intensity;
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
            float b = 1f - (t / failFadeTime);
            ApplyBrightness(b, true);
            yield return null;
        }

        foreach (var s in stands) s.SetLit(false);
        attempt.Clear();
        ApplyBrightness(1f, false);
        busy = false;
        onFail.Invoke();
    }

    void ApplyBrightness(float b, bool flicker)
    {
        foreach (var s in stands)
            s.SetBrightness(flicker ? b * Random.Range(0.5f, 1f) : b);

        for (int i = 0; i < sceneLights.Length; i++)
            sceneLights[i].intensity = sceneLightBase[i] * b;

        RenderSettings.ambientLight = baseAmbient * b;
    }
}