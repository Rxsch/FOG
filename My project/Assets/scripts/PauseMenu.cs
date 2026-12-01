using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class PauseMenu : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject optionsPanel;

    [Header("Main Menu Scene")]
    [SerializeField] private string mainMenuSceneName = "mainMenu";

    [Header("Audio (optional UI reference)")]
    [SerializeField] private Slider volumeSlider;

    private const string VolumePreference = "FOG.MasterVolume";
    public static bool IsPaused { get; private set; }

    // Apply the saved setting even if the game starts in a menu without a PauseMenu.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RestoreSavedVolumeAtLaunch()
    {
        AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumePreference, 1f));
    }

    private void Start()
    {
        // Disable this component if its required references are missing.
        if (pausePanel == null || optionsPanel == null)
        {
            Debug.LogError(
                "Assign Pause Panel and Options Panel on this object.",
                this
            );

            enabled = false;
            return;
        }

        float savedVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumePreference, AudioListener.volume));
        AudioListener.volume = savedVolume;
        if (volumeSlider != null) volumeSlider.SetValueWithoutNotify(savedVolume);

        Resume();
    }

    private void Update()
    {
        if (FogCodePanel.IsModalOpen || !Input.GetKeyDown(KeyCode.Escape)) return;

        if (!IsPaused) Pause();
        else if (optionsPanel.activeSelf) CloseOptions();
        else Resume();
    }

    public void Pause()
    {
        pausePanel.SetActive(true);
        optionsPanel.SetActive(false);

        Time.timeScale = 0f;
        IsPaused = true;

        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }

    public void Resume()
    {
        pausePanel.SetActive(false);
        optionsPanel.SetActive(false);

        Time.timeScale = 1f;
        IsPaused = false;

        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
    }

    public void OpenOptions()
    {
        pausePanel.SetActive(false);
        optionsPanel.SetActive(true);
    }

    public void CloseOptions()
    {
        optionsPanel.SetActive(false);
        pausePanel.SetActive(true);
    }

    public void GoToMainMenu()
    {
        Time.timeScale = 1f;
        IsPaused = false;

        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        FogSceneTransition.LoadScene(mainMenuSceneName);
    }

    public void SetVolume(float value)
    {
        float clamped = Mathf.Clamp01(value);
        AudioListener.volume = clamped;
        PlayerPrefs.SetFloat(VolumePreference, clamped);
        PlayerPrefs.Save();
    }
}