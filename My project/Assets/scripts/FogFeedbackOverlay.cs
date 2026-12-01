using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Contextual text UI created at runtime; does not depend on scene or prefab references.
public sealed class FogFeedbackOverlay : MonoBehaviour
{
    private static FogFeedbackOverlay instance;

    private TextMeshProUGUI promptLabel;
    private TextMeshProUGUI noticeLabel;
    private int promptFrame = -1;
    private int promptPriority = int.MinValue;
    private string promptMessage;
    private float noticeUntil;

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
        return label;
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
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
