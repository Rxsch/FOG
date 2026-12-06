using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Small real-time fade around existing scene loads. Does not replace scene objects or prefabs.
public sealed class FogSceneTransition : MonoBehaviour
{
    private static bool transitionInProgress;
    private static FogSceneTransition activeTransition;
    private static bool clownDeathTransition;
    private static bool pendingClownDeathScreen;

    public static bool IsTransitionInProgress => transitionInProgress;
    public static bool IsClownDeathTransition => clownDeathTransition;

    // One-use marker: a death from another enemy must keep the normal death menu.
    public static bool ConsumeClownDeathScreen()
    {
        bool pending = pendingClownDeathScreen;
        pendingClownDeathScreen = false;
        return pending;
    }

    public static bool TryLoadClownDeath(string sceneName)
    {
        if (clownDeathTransition) return true;

        Scene current = SceneManager.GetActiveScene();
        bool puzzle2 = current.name == "Carnival_Puzzle2";
        if (current.name == "Carnival_Combined")
        {
            CarnivalProgressManager progress = FindFirstObjectByType<CarnivalProgressManager>();
            puzzle2 = progress != null && progress.currentStage == 2;
        }

        if (!puzzle2 || sceneName != "DeathScene" ||
            !Application.CanStreamedLevelBeLoaded(sceneName))
            return false;

        clownDeathTransition = true;
        Time.timeScale = 0f;
        foreach (PauseMenu menu in FindObjectsByType<PauseMenu>(FindObjectsSortMode.None))
            if (menu.gameObject.scene == current) menu.enabled = false;

        FogFeedbackOverlay.ClearTransientMessages();

        // If the retry/entry fade is still playing, fade from its current alpha.
        FogSceneTransition transition = activeTransition;
        if (transition == null)
            transition = CreateOverlay(0f);
        else
            transition.StopAllCoroutines();

        transition.StartCoroutine(transition.FadeClownDeath(sceneName,
            transition.GetComponent<CanvasGroup>()));
        return true;
    }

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

        FogSceneTransition transition = CreateOverlay(0f);
        transition.StartCoroutine(transition.Fade(sceneName, transition.GetComponent<CanvasGroup>()));
    }

    // Also cover direct entry and retry, while avoiding a second fade after Bedroom.
    public static void FadeInCarnivalEntry()
    {
        if (transitionInProgress || SceneManager.GetActiveScene().name != "Carnival_Combined") return;

        FogSceneTransition transition = CreateOverlay(1f);
        transition.StartCoroutine(transition.FadeEntry(transition.GetComponent<CanvasGroup>()));
    }

    private static FogSceneTransition CreateOverlay(float alpha)
    {
        transitionInProgress = true;
        GameObject root = new GameObject("FOG Scene Fade", typeof(RectTransform),
            typeof(Canvas), typeof(CanvasGroup));
        Object.DontDestroyOnLoad(root);

        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32001;

        CanvasGroup group = root.GetComponent<CanvasGroup>();
        group.alpha = alpha;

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

        activeTransition = root.AddComponent<FogSceneTransition>();
        return activeTransition;
    }

    private IEnumerator Fade(string sceneName, CanvasGroup group)
    {
        yield return FadeTo(group, 0f, 1f);
        SceneManager.LoadScene(sceneName);
        if (sceneName == "Carnival_Combined")
        {
            // Keep the overlay black until the destination is active and has rendered.
            while (SceneManager.GetActiveScene().name != sceneName)
                yield return null;
            yield return FadeFromBlackAfterLoad(group);
        }
        else
        {
            yield return null;
            yield return FadeTo(group, 1f, 0f);
        }
        Destroy(gameObject);
    }

    private IEnumerator FadeClownDeath(string sceneName, CanvasGroup group)
    {
        yield return FadeTo(group, group.alpha, 1f);
        FogFeedbackOverlay.ClearTransientMessages();

        pendingClownDeathScreen = true;
        SceneManager.LoadScene(sceneName);
        while (SceneManager.GetActiveScene().name != sceneName)
            yield return null;

        Time.timeScale = 1f;
        yield return FadeFromBlackAfterLoad(group);
        Destroy(gameObject);
    }

    private IEnumerator FadeEntry(CanvasGroup group)
    {
        yield return FadeFromBlackAfterLoad(group);
        Destroy(gameObject);
    }

    private IEnumerator FadeFromBlackAfterLoad(CanvasGroup group)
    {
        group.alpha = 1f;
        yield return null;

        float elapsed = 0f;
        while (elapsed < FadeSeconds)
        {
            yield return null;
            // Do not let a loading hitch consume the entire visible fade in one frame.
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            group.alpha = Mathf.Lerp(1f, 0f, Mathf.Clamp01(elapsed / FadeSeconds));
        }
        group.alpha = 0f;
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
        if (activeTransition != this) return;
        activeTransition = null;
        transitionInProgress = false;
        clownDeathTransition = false;
        pendingClownDeathScreen = false;
    }
}
