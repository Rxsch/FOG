using UnityEngine;

public class BedroomCardiacMonitor : MonoBehaviour
{
    [SerializeField] private Renderer screenRenderer;
    [SerializeField] private Texture2D displayArtwork;
    [SerializeField] private AudioClip beepClip;
    [SerializeField, Range(40, 160)] private int heartRate = 72;
    [SerializeField, Range(0f, 1f)] private float beepVolume = 0.48f;
    [SerializeField, Min(2f)] private float audibleDistance = 15f;

    const int Width = 384;
    const int Height = 192;
    const int GraphLeft = 12;
    const int GraphRight = 257;
    const int GraphBottom = 30;
    const int GraphTop = 149;

    private static readonly Color32 Dark = new Color32(4, 12, 10, 255);
    private static readonly Color32 Graph = new Color32(8, 23, 16, 255);
    private static readonly Color32 MinorGrid = new Color32(15, 36, 24, 255);
    private static readonly Color32 MajorGrid = new Color32(28, 57, 38, 255);
    private static readonly Color32 TraceGlow = new Color32(32, 114, 56, 255);
    private static readonly Color32 Trace = new Color32(114, 255, 149, 255);
    private static readonly Color32 DigitOn = new Color32(134, 255, 165, 255);
    private static readonly Color32 DigitOff = new Color32(9, 25, 17, 255);
    private static readonly int[] DigitMasks = { 63, 6, 91, 79, 102, 109, 125, 7, 127, 111 };
    private static readonly RectInt[] Segments =
    {
        new RectInt(4, 44, 18, 5), new RectInt(21, 27, 5, 17),
        new RectInt(21, 4, 5, 18), new RectInt(4, 0, 18, 5),
        new RectInt(0, 4, 5, 18), new RectInt(0, 27, 5, 17),
        new RectInt(4, 23, 18, 5)
    };

    private Color32[] background;
    private Color32[] pixels;
    private Texture2D runtimeDisplay;
    private AudioSource emitter;
    private float phase;
    private float refreshTime;

    public int HeartRate => heartRate;

    public void SetHeartRate(int beatsPerMinute)
    {
        int newRate = Mathf.Clamp(beatsPerMinute, 40, 160);
        if (newRate == heartRate) return;
        heartRate = newRate;

        // Preserve the ECG phase so the audible beats accelerate naturally.
        // Refresh the screen immediately when the director changes the BPM.
        if (runtimeDisplay != null)
        {
            DrawDisplay();
            refreshTime = 0f;
        }
    }

    private void Start()
    {
        if (beepClip != null)
        {
            emitter = gameObject.AddComponent<AudioSource>();
            emitter.playOnAwake = false;
            emitter.spatialBlend = 1f;
            emitter.rolloffMode = AudioRolloffMode.Linear;
            emitter.minDistance = 1.5f;
            emitter.maxDistance = Mathf.Max(2f, audibleDistance);
            emitter.dopplerLevel = 0f;
            emitter.priority = 112;
            emitter.PlayOneShot(beepClip, beepVolume);
        }

        if (screenRenderer == null || displayArtwork == null || !displayArtwork.isReadable ||
            displayArtwork.width != Width || displayArtwork.height != Height) return;

        background = displayArtwork.GetPixels32();
        pixels = new Color32[background.Length];
        runtimeDisplay = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
        {
            name = "Live ECG",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        // The artwork includes a demo trace for scene view; clear just the animated regions.
        for (int y = GraphBottom; y <= GraphTop; y++)
            for (int x = GraphLeft; x <= GraphRight; x++)
                background[y * Width + x] = (x - GraphLeft) % 40 == 0 || (y - GraphBottom) % 40 == 0
                    ? MajorGrid : (x - GraphLeft) % 10 == 0 || (y - GraphBottom) % 10 == 0 ? MinorGrid : Graph;
        for (int y = 76; y < 129; y++)
            for (int x = 275; x < 375; x++)
                background[y * Width + x] = Dark;

        MaterialPropertyBlock properties = new MaterialPropertyBlock();
        screenRenderer.GetPropertyBlock(properties);
        properties.SetTexture("_BaseMap", runtimeDisplay);
        properties.SetTexture("_MainTex", runtimeDisplay);
        screenRenderer.SetPropertyBlock(properties);
        DrawDisplay();
    }

    private void Update()
    {
        if (Time.deltaTime <= 0f) return;

        float advanced = phase + Time.deltaTime * Mathf.Clamp(heartRate, 40, 160) / 60f;
        phase = Mathf.Repeat(advanced, 1f);
        if (advanced >= 1f && emitter != null)
            emitter.PlayOneShot(beepClip, beepVolume);

        refreshTime += Time.deltaTime;
        if (runtimeDisplay != null && refreshTime >= 1f / 24f)
        {
            refreshTime %= 1f / 24f;
            DrawDisplay();
        }
    }

    private static float Pulse(float p)
    {
        p = Mathf.Repeat(p + 0.34f, 1f);
        return 0.10f * Bell(p, 0.16f, 0.045f)
            - 0.13f * Bell(p, 0.30f, 0.022f)
            + 0.90f * Bell(p, 0.34f, 0.018f)
            - 0.25f * Bell(p, 0.39f, 0.027f)
            + 0.22f * Bell(p, 0.61f, 0.075f);
    }

    private static float Bell(float p, float center, float width)
    {
        float d = (p - center) / width;
        return Mathf.Exp(-d * d);
    }

    private void DrawDisplay()
    {
        System.Array.Copy(background, pixels, background.Length);
        float cycles = 4.4f * Mathf.Clamp(heartRate, 40, 160) / 60f;
        int previousY = 68 + Mathf.RoundToInt(67f * Pulse(phase - cycles));

        for (int x = GraphLeft + 1; x <= GraphRight; x++)
        {
            float t = (float)(x - GraphLeft) / (GraphRight - GraphLeft);
            int y = 68 + Mathf.RoundToInt(67f * Pulse(phase - cycles * (1f - t)));
            DrawTraceSegment(x - 1, previousY, x, y);
            previousY = y;
        }

        string number = Mathf.Clamp(heartRate, 40, 160).ToString();
        int left = number.Length == 3 ? 276 : 287;
        for (int i = 0; i < number.Length; i++)
            DrawDigit(number[i] - '0', left + i * 32, 78);

        runtimeDisplay.SetPixels32(pixels);
        runtimeDisplay.Apply(false, false);
    }

    private void DrawTraceSegment(int x0, int y0, int x1, int y1)
    {
        int steps = Mathf.Max(1, Mathf.Abs(y1 - y0));
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            int x = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t));
            int y = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
            if (x < GraphLeft || x > GraphRight || y < GraphBottom + 1 || y > GraphTop - 1)
                continue;

            pixels[(y + 1) * Width + x] = TraceGlow;
            pixels[(y - 1) * Width + x] = TraceGlow;
            pixels[y * Width + x] = Trace;
        }
    }

    private void DrawDigit(int digit, int x, int y)
    {
        int mask = DigitMasks[digit];
        for (int i = 0; i < Segments.Length; i++)
        {
            RectInt rect = Segments[i];
            Color32 color = (mask & (1 << i)) != 0 ? DigitOn : DigitOff;
            for (int dy = rect.yMin; dy < rect.yMax; dy++)
                for (int dx = rect.xMin; dx < rect.xMax; dx++)
                    pixels[(y + dy) * Width + x + dx] = color;
        }
    }

    private void OnDisable()
    {
        if (emitter != null) emitter.Stop();
    }

    private void OnDestroy()
    {
        if (screenRenderer != null) screenRenderer.SetPropertyBlock(null);
        if (runtimeDisplay != null) Destroy(runtimeDisplay);
    }
}
