// FOG — Ending cinematic: first-person "blink and wake up in a hospital room".
// Put this on the cinematic Camera in your Ending scene (URP).
// It builds its own eyelid overlay, blur/exposure volume and audio muffling at runtime,
// so the only things you have to assign are the Eyelid shader and (optionally) look targets.

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[RequireComponent(typeof(Camera))]
public class WakeUpCinematic : MonoBehaviour
{
    [Serializable]
    public class LookShot
    {
        [Tooltip("What the player turns their head toward (ceiling light, IV drip, window, door, doctor...).")]
        public Transform target;
        [Tooltip("Seconds from the start of the cinematic.")]
        public float startTime = 6f;
        [Tooltip("How long the head turn takes.")]
        public float duration = 2.5f;
    }

    [Serializable]
    public class TimedEvent
    {
        public string label;
        public float time;
        public UnityEvent action;
        [NonSerialized] public bool fired;
    }

    [Header("Eyelids")]
    [Tooltip("Drag the FOG/EyelidMask shader here (keeps it included in builds).")]
    public Shader eyelidShader;
    [Tooltip("0 = closed, 1 = fully open. Each dip back to 0 is a blink.")]
    public AnimationCurve eyeOpenness = DefaultEyeCurve();
    [Range(0.005f, 0.3f)] public float lidSoftness = 0.08f;
    [Range(0f, 1f)] public float lidCurve = 0.7f;
    [Tooltip("Colour of the closed lids. A very dark red reads as light coming through eyelids.")]
    public Color lidColor = new Color(0.05f, 0.008f, 0.008f, 1f);

    [Header("Vision (URP post-processing)")]
    [Tooltip("1 = everything blurry, 0 = sharp.")]
    public AnimationCurve blur = new AnimationCurve(
        new Keyframe(0f, 1f), new Keyframe(5f, 1f), new Keyframe(8.5f, 0.55f),
        new Keyframe(11.5f, 0.15f), new Keyframe(14f, 0f));
    [Tooltip("Post exposure in stops. Starts bright: harsh hospital lights after darkness.")]
    public AnimationCurve exposure = new AnimationCurve(
        new Keyframe(0f, 2.5f), new Keyframe(6f, 1.8f), new Keyframe(12f, 0.3f), new Keyframe(15f, 0f));
    public AnimationCurve vignette = new AnimationCurve(
        new Keyframe(0f, 0.55f), new Keyframe(12f, 0.35f), new Keyframe(16f, 0.25f));

    [Header("Head movement")]
    [Tooltip("Head turns, in order of start time. The camera's starting rotation is the first view (e.g. staring at the ceiling).")]
    public List<LookShot> lookShots = new List<LookShot>();
    [Tooltip("Groggy head sway in degrees. Fades as vision clears.")]
    public float swayDegrees = 1.5f;
    public float swaySpeed = 0.35f;

    [Header("Hearing")]
    [Tooltip("Low-pass cutoff (Hz) on everything the AudioListener hears: muffled -> clear.")]
    public AnimationCurve hearingCutoff = new AnimationCurve(
        new Keyframe(0f, 350f), new Keyframe(5f, 600f), new Keyframe(10f, 4000f), new Keyframe(13f, 22000f));

    [Header("Timed events (sounds, doctor walks in, subtitles...)")]
    public List<TimedEvent> events = new List<TimedEvent>();

    [Header("Ending")]
    [Tooltip("When the fade to black starts (seconds).")]
    public float endTime = 20f;
    public float fadeOutDuration = 3f;
    [Tooltip("Scene to load afterwards (e.g. Credits). Leave empty to stay.")]
    public string nextScene = "";
    public UnityEvent onFinished;
    public bool allowSkip = true;
    public KeyCode skipKey = KeyCode.Escape;

    // runtime
    float t;
    bool finished;
    Material lidMat;
    Image lidImage, fadeImage;
    DepthOfField dof;
    Vignette vig;
    ColorAdjustments colorAdj;
    AudioLowPassFilter lowPass;
    Quaternion baseRot, fromRot, toRot;
    int shotIndex = -1;
    float shotStart, shotDuration;
    float noiseSeed;

    static readonly int OpennessId = Shader.PropertyToID("_Openness");
    static readonly int SoftnessId = Shader.PropertyToID("_Softness");
    static readonly int CurveId = Shader.PropertyToID("_Curve");
    static readonly int LidColorId = Shader.PropertyToID("_LidColor");

    static AnimationCurve DefaultEyeCurve()
    {
        // Closed -> flutter -> half open, blink -> open more, blink -> fully open.
        var c = new AnimationCurve(
            new Keyframe(0.0f, 0f),
            new Keyframe(2.0f, 0f),
            new Keyframe(2.6f, 0.15f),   // first flutter
            new Keyframe(3.1f, 0f),
            new Keyframe(4.5f, 0f),
            new Keyframe(5.2f, 0.35f),   // eyes crack open
            new Keyframe(5.9f, 0.28f),
            new Keyframe(6.15f, 0f),     // heavy blink
            new Keyframe(6.5f, 0.2f),
            new Keyframe(7.8f, 0.55f),
            new Keyframe(8.3f, 0.5f),
            new Keyframe(8.45f, 0f),     // blink
            new Keyframe(8.65f, 0.65f),
            new Keyframe(10.3f, 0.85f),
            new Keyframe(10.42f, 0f),    // quick final blink
            new Keyframe(10.6f, 1f),
            new Keyframe(30f, 1f));
        return c;
    }

    void Awake()
    {
        noiseSeed = UnityEngine.Random.value * 100f;
        baseRot = transform.rotation;
        lookShots.Sort((a, b) => a.startTime.CompareTo(b.startTime));

        BuildOverlay();
        BuildVolume();

        var listener = GetComponent<AudioListener>();
        if (listener != null)
            lowPass = GetComponent<AudioLowPassFilter>() ?? gameObject.AddComponent<AudioLowPassFilter>();

        // Make sure post-processing is on for this camera.
        var camData = GetComponent<Camera>().GetUniversalAdditionalCameraData();
        if (camData != null) camData.renderPostProcessing = true;

        Apply(0f);
    }

    void Update()
    {
        if (finished) return;
        t += Time.deltaTime;

#if ENABLE_LEGACY_INPUT_MANAGER
        if (allowSkip && Input.GetKeyDown(skipKey)) { Finish(); return; }
#endif

        Apply(t);

        foreach (var e in events)
        {
            if (!e.fired && t >= e.time)
            {
                e.fired = true;
                e.action?.Invoke();
            }
        }

        if (t >= endTime)
        {
            float f = fadeOutDuration <= 0f ? 1f : Mathf.Clamp01((t - endTime) / fadeOutDuration);
            SetFade(f);
            if (f >= 1f) Finish();
        }
    }

    void Apply(float time)
    {
        // Eyes
        float open = Mathf.Clamp01(eyeOpenness.Evaluate(time));
        lidMat.SetFloat(OpennessId, open);
        lidMat.SetFloat(SoftnessId, lidSoftness);
        lidMat.SetFloat(CurveId, lidCurve);
        lidMat.SetColor(LidColorId, lidColor);

        // Vision
        float b = Mathf.Clamp01(blur.Evaluate(time));
        if (b <= 0.001f)
        {
            dof.active = false;
        }
        else
        {
            dof.active = true;
            // Pull the blur start/end out into the distance as vision clears (reads like focusing).
            dof.gaussianStart.value = Mathf.Lerp(30f, 0f, b);
            dof.gaussianEnd.value = Mathf.Lerp(60f, 0.6f, b);
            dof.gaussianMaxRadius.value = Mathf.Lerp(0.5f, 1.5f, b);
        }
        colorAdj.postExposure.value = exposure.Evaluate(time);
        vig.intensity.value = Mathf.Clamp01(vignette.Evaluate(time));

        // Hearing
        if (lowPass != null) lowPass.cutoffFrequency = Mathf.Clamp(hearingCutoff.Evaluate(time), 10f, 22000f);

        // Head
        UpdateLook(time);
        float sway = swayDegrees * (0.35f + 0.65f * b);
        float nx = (Mathf.PerlinNoise(noiseSeed, time * swaySpeed) - 0.5f) * 2f;
        float ny = (Mathf.PerlinNoise(noiseSeed + 10f, time * swaySpeed) - 0.5f) * 2f;
        float nz = (Mathf.PerlinNoise(noiseSeed + 20f, time * swaySpeed * 0.7f) - 0.5f) * 2f;
        transform.rotation = baseRot * Quaternion.Euler(nx * sway, ny * sway, nz * sway * 0.5f);
    }

    void UpdateLook(float time)
    {
        // Start the next shot when its time comes.
        int next = shotIndex + 1;
        if (next < lookShots.Count && time >= lookShots[next].startTime && lookShots[next].target != null)
        {
            shotIndex = next;
            fromRot = baseRot;
            Vector3 dir = lookShots[next].target.position - transform.position;
            toRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            shotStart = lookShots[next].startTime;
            shotDuration = Mathf.Max(0.01f, lookShots[next].duration);
        }
        else if (next < lookShots.Count && lookShots[next].target == null && time >= lookShots[next].startTime)
        {
            shotIndex = next; // skip empty entries
        }

        if (shotIndex >= 0 && lookShots[shotIndex].target != null)
        {
            float p = Mathf.Clamp01((time - shotStart) / shotDuration);
            p = p * p * (3f - 2f * p); // ease in/out
            baseRot = Quaternion.Slerp(fromRot, toRot, p);
        }
    }

    void BuildOverlay()
    {
        if (eyelidShader == null) eyelidShader = Shader.Find("FOG/EyelidMask");
        if (eyelidShader == null)
            Debug.LogError("WakeUpCinematic: assign the FOG/EyelidMask shader in the inspector.");

        var canvasGO = new GameObject("WakeUp Overlay");
        canvasGO.transform.SetParent(transform, false);
        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;

        lidMat = new Material(eyelidShader);
        lidImage = MakeFullscreenImage(canvasGO.transform, "Eyelids", Color.white);
        lidImage.material = lidMat;

        fadeImage = MakeFullscreenImage(canvasGO.transform, "Fade", new Color(0, 0, 0, 0));
    }

    static Image MakeFullscreenImage(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        var img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    void BuildVolume()
    {
        var go = new GameObject("WakeUp Volume");
        go.transform.SetParent(transform, false);
        go.layer = gameObject.layer;
        var volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 100f;

        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        volume.profile = profile;

        dof = profile.Add<DepthOfField>(false);
        dof.mode.Override(DepthOfFieldMode.Gaussian);
        dof.gaussianStart.Override(0f);
        dof.gaussianEnd.Override(0.6f);
        dof.gaussianMaxRadius.Override(1.5f);
        dof.highQualitySampling.Override(true);

        vig = profile.Add<Vignette>(false);
        vig.intensity.Override(0.5f);
        vig.smoothness.Override(0.5f);

        colorAdj = profile.Add<ColorAdjustments>(false);
        colorAdj.postExposure.Override(0f);
    }

    void SetFade(float a)
    {
        var c = fadeImage.color;
        c.a = a;
        fadeImage.color = c;
    }

    void Finish()
    {
        if (finished) return;
        finished = true;
        SetFade(1f);
        if (lowPass != null) lowPass.cutoffFrequency = 22000f;
        onFinished?.Invoke();
        if (!string.IsNullOrEmpty(nextScene))
            SceneManager.LoadScene(nextScene);
    }

    void OnDestroy()
    {
        if (lidMat != null) Destroy(lidMat);
    }
}
