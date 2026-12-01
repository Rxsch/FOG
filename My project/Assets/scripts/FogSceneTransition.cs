using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Small real-time fade around existing scene loads. Does not replace scene objects or prefabs.
public sealed class FogSceneTransition : MonoBehaviour
{
    private static bool transitionInProgress;
    private const float FadeSeconds = 0.35f;

    public static void LoadScene(string sceneName)
    {
        if (transitionInProgress) return;

        if (string.IsNullOrWhiteSpace(sceneName) ||
            !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError("Cannot transition: target scene is missing from Build Profiles: " + sceneName);
            return;
        }

        transitionInProgress = true;
        GameObject root = new GameObject("FOG Scene Fade", typeof(RectTransform),
            typeof(Canvas), typeof(CanvasGroup));
        Object.DontDestroyOnLoad(root);

        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32001;

        CanvasGroup group = root.GetComponent<CanvasGroup>();
        group.alpha = 0f;

        GameObject black = new GameObject("Black Overlay", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image));
        black.transform.SetParent(root.transform, false);
        RectTransform rect = black.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image image = black.GetComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = false;

        FogSceneTransition transition = root.AddComponent<FogSceneTransition>();
        transition.StartCoroutine(transition.Fade(sceneName, group));
    }

    private IEnumerator Fade(string sceneName, CanvasGroup group)
    {
        yield return FadeTo(group, 0f, 1f);
        SceneManager.LoadScene(sceneName);
        yield return null;
        yield return FadeTo(group, 1f, 0f);
        Destroy(gameObject);
    }

    private IEnumerator FadeTo(CanvasGroup group, float start, float end)
    {
        float elapsed = 0f;
        while (elapsed < FadeSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(start, end, Mathf.Clamp01(elapsed / FadeSeconds));
            yield return null;
        }
        group.alpha = end;
    }

    private void OnDestroy()
    {
        transitionInProgress = false;
    }
}
