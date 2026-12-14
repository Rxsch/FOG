using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Contextual UI created at runtime; no scene or prefab references required.
public sealed class FogFeedbackOverlay : MonoBehaviour
{
    private static FogFeedbackOverlay instance;

    private TextMeshProUGUI promptLabel;
    private TextMeshProUGUI noticeLabel;
    private TextMeshProUGUI smokeLabel;
    private Image[] smokePuffs;
    private Vector2[] puffOrigins;
    private float smokeStart;
    private float smokeHold;
    private bool smokeActive;

    private const float SmokeFormSeconds = 1.1f;
    private const float SmokeDissolveSeconds = 1.2f;

    private int promptFrame = -1;
    private int promptPriority = int.MinValue;
    private string promptMessage;
    private float noticeUntil;

    // Hide gameplay feedback before revealing the clown death menu.
    public static void ClearTransientMessages()
    {
        if (instance == null) return;
        instance.promptFrame = -1;
        instance.promptPriority = int.MinValue;
        instance.promptMessage = null;
        instance.noticeUntil = 0f;
        instance.smokeActive = false;

        if (instance.promptLabel != null) instance.promptLabel.gameObject.SetActive(false);
        if (instance.noticeLabel != null) instance.noticeLabel.gameObject.SetActive(false);
        if (instance.smokeLabel != null) instance.smokeLabel.gameObject.SetActive(false);
        if (instance.smokePuffs != null)
            foreach (Image puff in instance.smokePuffs)
                if (puff != null) puff.color = Color.clear;
    }

    // The highest-priority prompt wins when two interactables are in range.
    public static void RequestPrompt(string message, int priority = 0)
    {
        if (string.IsNullOrEmpty(message) || Time.timeScale <= 0f) return;

        FogFeedbackOverlay overlay = GetOrCreate();
        if (overlay.promptFrame != Time.frameCount)
            overlay.promptPriority = int.MinValue;

        if (priority < overlay.promptPriority) return;
        overlay.promptFrame = Time.frameCount;
        overlay.promptPriority = priority;
        overlay.promptMessage = message;
    }

    public static void ShowNotice(string message, float seconds = 2f)
    {
        if (string.IsNullOrEmpty(message)) return;
        FogFeedbackOverlay overlay = GetOrCreate();
        overlay.noticeLabel.text = message;
        overlay.noticeUntil = Time.unscaledTime + Mathf.Max(0.1f, seconds);
    }

    // "seconds" is the time the fully formed letters remain readable.
    public static void ShowSmokeMessage(string message, float seconds = 3f)
    {
        if (string.IsNullOrEmpty(message)) return;
        FogFeedbackOverlay overlay = GetOrCreate();
        overlay.EnsureSmokeUI();
        overlay.smokeLabel.text = message;
        overlay.smokeHold = Mathf.Max(0.5f, seconds);
        overlay.smokeStart = Time.unscaledTime;
        overlay.smokeActive = true;
        overlay.smokeLabel.gameObject.SetActive(true);
    }

    private static FogFeedbackOverlay GetOrCreate()
    {
        if (instance != null) return instance;

        GameObject root = new GameObject("FOG Feedback Overlay", typeof(RectTransform),
            typeof(Canvas), typeof(CanvasScaler));
        Object.DontDestroyOnLoad(root);
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);

        instance = root.AddComponent<FogFeedbackOverlay>();
        instance.promptLabel = instance.CreateLabel("Interaction", 0.22f, 26f);
        instance.noticeLabel = instance.CreateLabel("Notice", 0.37f, 30f);
        return instance;
    }

    private TextMeshProUGUI CreateLabel(string objectName, float height, float fontSize)
    {
        GameObject item = new GameObject(objectName, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        item.transform.SetParent(transform, false);

        RectTransform rect = item.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, height);
        rect.sizeDelta = new Vector2(1100f, 90f);
        rect.anchoredPosition = Vector2.zero;

        TextMeshProUGUI label = item.GetComponent<TextMeshProUGUI>();
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = fontSize;
        label.color = new Color(0.94f, 0.94f, 0.94f, 0.94f);
        label.raycastTarget = false;
        label.text = "";
        label.gameObject.SetActive(false);
        FogTypography.Apply(label, FogTextRole.Body);
        return label;
    }

    private void EnsureSmokeUI()
    {
        if (smokeLabel != null) return;

        Sprite puffSprite = CreateSmokeSprite();
        smokePuffs = new Image[28];
        puffOrigins = new Vector2[smokePuffs.Length];
        for (int i = 0; i < smokePuffs.Length; i++)
        {
            GameObject puff = new GameObject("Smoke Puff", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image));
            puff.transform.SetParent(transform, false);
            RectTransform rect = puff.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.82f);
            rect.sizeDelta = Vector2.one * Random.Range(55f, 130f);
            puffOrigins[i] = new Vector2(Random.Range(-490f, 490f), Random.Range(-44f, 44f));
            Image image = puff.GetComponent<Image>();
            image.sprite = puffSprite;
            image.raycastTarget = false;
            image.color = Color.clear;
            smokePuffs[i] = image;
        }

        smokeLabel = CreateLabel("Smoke Message", 0.82f, 48f);
        smokeLabel.rectTransform.sizeDelta = new Vector2(1300f, 180f);
        smokeLabel.fontStyle = FontStyles.Normal;
        smokeLabel.color = new Color(0.86f, 0.88f, 0.89f, 1f);
    }

    private static Sprite CreateSmokeSprite()
    {
        const int size = 64;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "FOG Smoke Puff";
        texture.wrapMode = TextureWrapMode.Clamp;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x - (size - 1) * 0.5f) / (size * 0.5f);
            float dy = (y - (size - 1) * 0.5f) / (size * 0.5f);
            float radius = Mathf.Sqrt(dx * dx + dy * dy);
            float alpha = Mathf.Pow(Mathf.Clamp01(1f - radius), 1.6f);
            pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
        }
        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f), 100f);
    }

    private void LateUpdate()
    {
        if (promptLabel != null)
        {
            bool showPrompt = promptFrame == Time.frameCount &&
                Time.timeScale > 0f && !string.IsNullOrEmpty(promptMessage);
            if (showPrompt) promptLabel.text = promptMessage;
            promptLabel.gameObject.SetActive(showPrompt);
        }

        if (noticeLabel != null)
            noticeLabel.gameObject.SetActive(Time.unscaledTime < noticeUntil);

        if (smokeActive)
            UpdateSmokeMessage();
    }

    private void UpdateSmokeMessage()
    {
        float elapsed = Time.unscaledTime - smokeStart;
        float dissolveStart = SmokeFormSeconds + smokeHold;
        if (elapsed >= dissolveStart + SmokeDissolveSeconds)
        {
            smokeActive = false;
            smokeLabel.gameObject.SetActive(false);
            foreach (Image puff in smokePuffs) puff.color = Color.clear;
            return;
        }

        float form = Mathf.Clamp01(elapsed / SmokeFormSeconds);
        float dissolve = Mathf.Clamp01((elapsed - dissolveStart) / SmokeDissolveSeconds);

        smokeLabel.ForceMeshUpdate();
        TMP_TextInfo info = smokeLabel.textInfo;
        for (int i = 0; i < info.characterCount; i++)
        {
            TMP_CharacterInfo character = info.characterInfo[i];
            if (!character.isVisible) continue;
            int mesh = character.materialReferenceIndex;
            int vertex = character.vertexIndex;
            float stagger = info.characterCount <= 1 ? 0f : (float)i / (info.characterCount - 1);
            float appear = Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01((form - stagger * 0.32f) / 0.68f));
            float vanish = Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01((dissolve - stagger * 0.35f) / 0.65f));
            float alpha = appear * (1f - vanish);
            Vector3 drift = new Vector3(
                Mathf.Sin(i * 12.7f) * (1f - appear) * 55f + Mathf.Sin(i * 3.1f) * vanish * 62f,
                (1f - appear) * 24f + vanish * 42f, 0f);
            Vector3[] vertices = info.meshInfo[mesh].vertices;
            Color32[] colors = info.meshInfo[mesh].colors32;
            for (int corner = 0; corner < 4; corner++)
            {
                vertices[vertex + corner] += drift;
                Color32 color = colors[vertex + corner];
                color.a = (byte)(color.a * alpha);
                colors[vertex + corner] = color;
            }
        }
        smokeLabel.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices |
            TMP_VertexDataUpdateFlags.Colors32);

        float mist = form < 1f ? form : 1f - dissolve;
        for (int i = 0; i < smokePuffs.Length; i++)
        {
            float phase = i * 2.39996f;
            RectTransform rect = smokePuffs[i].rectTransform;
            rect.anchoredPosition = puffOrigins[i] +
                new Vector2(Mathf.Sin(phase) * 35f, elapsed * (12f + i % 5 * 6f));
            smokePuffs[i].color = new Color(0.62f, 0.67f, 0.69f,
                mist * (0.08f + (i % 4) * 0.025f));
        }
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
