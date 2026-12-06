using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Small real-time fade around existing scene loads. Does not replace scene objects or prefabs.
public sealed class FogSceneTransition : MonoBehaviour
{
    private static bool transitionInProgress;
    private static FogSceneTransition activeTransition;
    public enum DeathScreenKind { None, Clown, Monster, AsylumWoman }

    private static DeathScreenKind deathTransition;
    private static DeathScreenKind pendingDeathScreen;

    public static bool IsTransitionInProgress => transitionInProgress;
    public static bool IsClownDeathTransition => deathTransition == DeathScreenKind.Clown;
    public static bool IsCarnivalDeathTransition => deathTransition == DeathScreenKind.Clown ||
        deathTransition == DeathScreenKind.Monster;
    private static bool IsDeathScreenTransition => deathTransition != DeathScreenKind.None;

    // One-use marker: other deaths retain their existing death menu.
    public static DeathScreenKind ConsumeDeathScreen()
    {
        DeathScreenKind pending = pendingDeathScreen;
        pendingDeathScreen = DeathScreenKind.None;
        return pending;
    }

    public static bool TryLoadClownDeath(string sceneName)
    {
        return TryLoadDeathScreen(sceneName, DeathScreenKind.Clown);
    }

    public static bool TryLoadMonsterDeath(string sceneName)
    {
        return TryLoadDeathScreen(sceneName, DeathScreenKind.Monster);
    }

    public static bool TryLoadAsylumDeath(string sceneName)
    {
        return TryLoadDeathScreen(sceneName, DeathScreenKind.AsylumWoman);
    }

    private static bool TryLoadDeathScreen(string sceneName, DeathScreenKind kind)
    {
        if (IsDeathScreenTransition) return true;

        Scene current = SceneManager.GetActiveScene();
        bool correctPuzzle;
        if (kind == DeathScreenKind.AsylumWoman)
        {
            correctPuzzle = current.name == "Asylum";
        }
        else
        {
            correctPuzzle = current.name == (kind == DeathScreenKind.Clown
                ? "Carnival_Puzzle2" : "Carnival_Puzzle3");
            if (current.name == "Carnival_Combined")
            {
                CarnivalProgressManager progress = FindFirstObjectByType<CarnivalProgressManager>();
                correctPuzzle = progress != null && (kind == DeathScreenKind.Clown
                    ? progress.currentStage == 2
                    : progress.currentStage == 3 || progress.currentStage == 4);
            }
        }

        if (!correctPuzzle || sceneName != "DeathScene" ||
            !Application.CanStreamedLevelBeLoaded(sceneName))
            return false;

        deathTransition = kind;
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

        transition.StartCoroutine(transition.FadeDeathScreen(sceneName,
            transition.GetComponent<CanvasGroup>(), kind));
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
        yield return FadeOutForSceneExit(group, 0f);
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

    private IEnumerator FadeDeathScreen(string sceneName, CanvasGroup group, DeathScreenKind kind)
    {
        yield return FadeOutForSceneExit(group, group.alpha);
        FogFeedbackOverlay.ClearTransientMessages();

        pendingDeathScreen = kind;
        SceneManager.LoadScene(sceneName);
        while (SceneManager.GetActiveScene().name != sceneName)
            yield return null;

        Time.timeScale = 1f;
        yield return FadeFromBlackAfterLoad(group);
        Destroy(gameObject);
    }

    private IEnumerator FadeOutForSceneExit(CanvasGroup group, float start)
    {
        // Fade scene audio in parallel with the existing black overlay.
        // Finish any active audio fade before loading the next scene.
        AsylumMusic music = null;
        BeastBreathingAudio breathing = null;
        string sceneName = SceneManager.GetActiveScene().name;
        if (sceneName == "Asylum")
        {
            music = FindFirstObjectByType<AsylumMusic>();
            if (music != null) music.FadeForExit();
        }
        else if (sceneName == "Carnival_Combined" || sceneName == "Carnival_Puzzle3")
        {
            breathing = FindFirstObjectByType<BeastBreathingAudio>();
            if (breathing != null) breathing.FadeForExit();
        }

        yield return FadeTo(group, start, 1f);
        while ((music != null && music.IsFadingOut) ||
               (breathing != null && breathing.IsFadingOut))
            yield return null;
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
        deathTransition = DeathScreenKind.None;
        pendingDeathScreen = DeathScreenKind.None;
    }
}
