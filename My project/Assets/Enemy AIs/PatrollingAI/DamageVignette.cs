using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Call of Duty style "blood frame" that flashes around the screen edges when the player is hit.
/// Drop this on any GameObject in the scene (e.g. the Player). It builds its own overlay canvas
/// and generates the blood texture at runtime, so no extra assets are required.
///
/// From any script:  DamageVignette.Instance?.Flash();
/// </summary>
public class DamageVignette : MonoBehaviour
{
    public static DamageVignette Instance { get; private set; }

    [Header("Look")]
    [Tooltip("Optional: your own blood-frame PNG (transparent middle). Leave empty to auto-generate one.")]
    [SerializeField] private Texture2D customTexture;
    [SerializeField] private Color tint = new Color(0.55f, 0f, 0f, 1f);
    [Tooltip("How much of the screen centre stays clean. Lower = blood reaches further in.")]
    [SerializeField, Range(0.2f, 0.9f)] private float clearCenter = 0.55f;
    [Tooltip("Change for a different blood splatter pattern.")]
    [SerializeField] private int seed = 1337;

    [Header("Hit timing")]
    [SerializeField, Range(0f, 1f)] private float hitStrength = 0.85f;
    [Tooltip("Extra strength added when you get hit again before it fades.")]
    [SerializeField, Range(0f, 0.5f)] private float stackPerHit = 0.15f;
    [SerializeField] private float fadeInTime = 0.06f;
    [SerializeField] private float holdTime = 0.3f;
    [SerializeField] private float fadeOutTime = 1.6f;

    [Header("Rush-in effect")]
    [Tooltip("Frame starts this much bigger and snaps inward, so the blood 'rushes in' from the edges.")]
    [SerializeField] private float rushScale = 1.15f;
    [SerializeField] private float rushTime = 0.15f;

    [Header("Heartbeat (optional, for low health/sanity)")]
    [SerializeField] private float heartbeatSpeed = 1.2f;
    [SerializeField] private float heartbeatAmount = 0.12f;

    private RawImage image;
    private RectTransform rect;
    private float targetAlpha;   // where the flash wants to be
    private float shownAlpha;    // what is actually displayed
    private float holdTimer;
    private float rushTimer;
    private float baseline;      // persistent minimum (e.g. low sanity)

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; } // only remove the duplicate component, never the object it's on
        Instance = this;
        BuildOverlay();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>Flash the blood frame. strength 0-1 (1 = default hit strength).</summary>
    public void Flash(float strength = 1f)
    {
        float hit = hitStrength * Mathf.Clamp01(strength);
        bool alreadyBleeding = targetAlpha > 0.05f;
        targetAlpha = Mathf.Min(1f, Mathf.Max(targetAlpha, hit) + (alreadyBleeding ? stackPerHit : 0f));
        holdTimer = holdTime;
        rushTimer = rushTime;
    }

    /// <summary>Keep some blood on screen permanently (0 = none). Good for low sanity/health.</summary>
    public void SetBaseline(float amount)
    {
        baseline = Mathf.Clamp01(amount);
    }

    [ContextMenu("Test Flash")]
    private void TestFlash() => Flash();

    private void Update()
    {
        float dt = Time.deltaTime;

        // Hold, then fade the flash back out
        if (holdTimer > 0f) holdTimer -= dt;
        else targetAlpha = Mathf.MoveTowards(targetAlpha, 0f, dt / Mathf.Max(0.01f, fadeOutTime));

        // Heartbeat pulse on the persistent baseline
        float beat = 0f;
        if (baseline > 0f)
        {
            float t = Time.time * heartbeatSpeed * Mathf.PI * 2f;
            beat = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t)), 8f) * heartbeatAmount * baseline; // sharp "thump"
        }

        float goal = Mathf.Max(targetAlpha, baseline + beat);

        // Snap in fast, fade out smoothly
        if (goal > shownAlpha)
            shownAlpha = Mathf.MoveTowards(shownAlpha, goal, dt / Mathf.Max(0.01f, fadeInTime));
        else
            shownAlpha = goal;

        Color c = tint;
        c.a = shownAlpha;
        image.color = c;
        image.enabled = shownAlpha > 0.001f;

        // Rush-in: scale from big to normal right after a hit
        if (rushTimer > 0f)
        {
            rushTimer -= dt;
            float k = 1f - Mathf.Clamp01(rushTimer / Mathf.Max(0.01f, rushTime));
            k = 1f - (1f - k) * (1f - k); // ease out
            rect.localScale = Vector3.one * Mathf.Lerp(rushScale, 1f, k);
        }
        else rect.localScale = Vector3.one;
    }

    // ---------- Setup ----------

    private void BuildOverlay()
    {
        var canvasGO = new GameObject("DamageVignetteCanvas", typeof(Canvas));
        canvasGO.transform.SetParent(transform, false);
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; // works in URP, no camera setup needed
        canvas.sortingOrder = 500;                         // above your normal HUD

        var imgGO = new GameObject("BloodFrame", typeof(RectTransform), typeof(RawImage));
        imgGO.transform.SetParent(canvasGO.transform, false);
        rect = imgGO.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        image = imgGO.GetComponent<RawImage>();
        image.raycastTarget = false; // never block clicks
        image.texture = customTexture != null ? customTexture : GenerateBloodTexture(512);
        image.color = new Color(tint.r, tint.g, tint.b, 0f);
        image.enabled = false;
    }

    /// <summary>Procedural blood frame: clean centre, ragged splotchy edges, heavier in the corners.</summary>
    private Texture2D GenerateBloodTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            name = "GeneratedBloodFrame"
        };

        var px = new Color[size * size];
        float ox = seed * 0.1373f, oy = seed * 0.2711f;

        for (int y = 0; y < size; y++)
        {
            float v = y / (float)(size - 1) * 2f - 1f;
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)(size - 1) * 2f - 1f;

                // "Squircle" distance: 0 centre, 1 at edge midpoints, ~1.26 in corners
                float d = Mathf.Pow(Mathf.Pow(Mathf.Abs(u), 3f) + Mathf.Pow(Mathf.Abs(v), 3f), 1f / 3f);

                float blobs = Fbm(u * 2.5f + ox, v * 2.5f + oy);              // big ragged shapes
                float splat = Fbm(u * 8f + ox + 50f, v * 8f + oy + 50f);       // small droplets/texture

                float edge = d + (blobs - 0.5f) * 0.45f + (splat - 0.5f) * 0.15f;

                float a = Mathf.InverseLerp(clearCenter, 1.05f, edge);
                a = Mathf.SmoothStep(0f, 1f, a);
                a = Mathf.Pow(a, 1.3f);

                // Darker, thicker blood toward the very edge; slight variation inside
                float shade = Mathf.Lerp(1f, 0.35f, Mathf.InverseLerp(clearCenter + 0.2f, 1.3f, edge));
                shade *= 0.8f + 0.35f * splat;
                shade = Mathf.Clamp01(shade);

                px[y * size + x] = new Color(shade, shade, shade, a);
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    private static float Fbm(float x, float y)
    {
        float sum = 0f, amp = 0.5f, freq = 1f;
        for (int i = 0; i < 4; i++)
        {
            sum += Mathf.PerlinNoise(x * freq, y * freq) * amp;
            freq *= 2f;
            amp *= 0.5f;
        }
        return sum / 0.9375f; // normalise to ~0-1
    }
}