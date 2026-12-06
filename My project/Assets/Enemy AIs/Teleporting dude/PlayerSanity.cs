using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Put this on the player. Enemies call LoseSanity() to drain it.
/// Optionally shows the value on a UI Slider and slowly recovers over time.
/// </summary>
public class PlayerSanity : MonoBehaviour
{
    [Header("Sanity")]
    public float maxSanity = 100f;
    [Tooltip("Sanity regained per second. 0 = never recovers.")]
    public float regenPerSecond = 1f;
    [Tooltip("Seconds after losing sanity before it starts recovering.")]
    public float regenDelay = 10f;

    [Header("When Sanity Hits 0")]
    [Tooltip("Exact name of the scene to load (e.g. the jumpscare scene). Leave empty to do nothing yet. The scene must be in Build Profiles / Build Settings.")]
    public string sceneOnDepleted = "";

    [Header("UI (optional)")]
    [Tooltip("A UI Slider used as the sanity bar.")]
    public Slider sanityBar;

    [Header("Events")]
    [Tooltip("Called every time sanity changes, with the new value from 0 to 1.")]
    public UnityEvent<float> onSanityChanged;
    [Tooltip("Called once when sanity hits 0. Hook up game over here.")]
    public UnityEvent onSanityDepleted;

    public float CurrentSanity { get; private set; }
    public float Normalized => maxSanity > 0f ? CurrentSanity / maxSanity : 0f;

    float lastHitTime = -999f;
    bool depleted;

    void Start()
    {
        CurrentSanity = maxSanity;
        if (sanityBar != null)
        {
            sanityBar.minValue = 0f;
            sanityBar.maxValue = 1f;
            sanityBar.interactable = false;
        }
        Refresh();
    }

    void Update()
    {
        if (depleted || regenPerSecond <= 0f || CurrentSanity >= maxSanity) return;
        if (Time.time - lastHitTime < regenDelay) return;

        CurrentSanity = Mathf.Min(maxSanity, CurrentSanity + regenPerSecond * Time.deltaTime);
        Refresh();
    }

    public void LoseSanity(float amount)
    {
        if (depleted) return;

        CurrentSanity = Mathf.Max(0f, CurrentSanity - amount);
        lastHitTime = Time.time;
        Refresh();

        if (CurrentSanity <= 0f)
        {
            depleted = true;
            onSanityDepleted.Invoke();

            if (!string.IsNullOrEmpty(sceneOnDepleted))
            {
                if (!FogSceneTransition.TryLoadAsylumDeath(sceneOnDepleted))
                {
                    Time.timeScale = 1f; // in case the game was paused
                    SceneManager.LoadScene(sceneOnDepleted);
                }
            }
            else
            {
                Debug.Log("[PlayerSanity] Sanity hit 0, but no scene is set in 'Scene On Depleted'.", this);
            }
        }
    }

    public void RestoreSanity(float amount)
    {
        if (depleted) return;
        CurrentSanity = Mathf.Min(maxSanity, CurrentSanity + amount);
        Refresh();
    }

    void Refresh()
    {
        if (sanityBar != null) sanityBar.value = Normalized;
        onSanityChanged.Invoke(Normalized);
    }
}