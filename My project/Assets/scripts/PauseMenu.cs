using UnityEngine;
using UnityEngine.UI;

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
    private const string SensitivityPreference = "FOG.CameraSensitivity";
    private const string MovementSpeedPreference = "FOG.PlayerMovementSpeed";

    private const float MinSensitivity = 0.25f;
    private const float MaxSensitivity = 3f;
    private const float MinMovementSpeed = 0.5f;
    private const float MaxMovementSpeed = 2f;

    public static bool IsPaused { get; private set; }

    private Slider cameraSensitivitySlider;
    private Slider movementSpeedSlider;
    private Text cameraSensitivityValueLabel;
    private Text movementSpeedValueLabel;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RestoreSavedVolumeAtLaunch()
    {
        AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumePreference, 1f));
    }

    private void Start()
    {
        if (pausePanel == null || optionsPanel == null)
        {
            Debug.LogError("Assign Pause Panel and Options Panel on this object.", this);
            enabled = false;
            return;
        }

        volumeSlider = volumeSlider != null
            ? volumeSlider
            : optionsPanel.transform.Find("slider")?.GetComponent<Slider>();

        float savedVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumePreference, AudioListener.volume));
        AudioListener.volume = savedVolume;
        if (volumeSlider != null)
        {
            volumeSlider.SetValueWithoutNotify(savedVolume);
            volumeSlider.onValueChanged.AddListener(SetVolume);
        }

        BuildCameraOptions();
        ApplyPlayerSettings();
        Resume();
    }

    private void Update()
    {
        if (FogInventoryHUD.IsJournalOpen || FogCodePanel.IsModalOpen ||
            !Input.GetKeyDown(KeyCode.Escape)) return;

        if (!IsPaused) Pause();
        else if (optionsPanel.activeSelf) CloseOptions();
        else Resume();
    }

    private void BuildCameraOptions()
    {
        float sensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(SensitivityPreference, 1f), MinSensitivity, MaxSensitivity);
        float movementSpeed = Mathf.Clamp(PlayerPrefs.GetFloat(MovementSpeedPreference, 1f), MinMovementSpeed, MaxMovementSpeed);

        cameraSensitivitySlider = CreateOptionSlider(
            "CameraSensitivitySlider", "Camera Sensitivity", -65f,
            MinSensitivity, MaxSensitivity, sensitivity, out cameraSensitivityValueLabel);
        movementSpeedSlider = CreateOptionSlider(
            "PlayerMovementSpeedSlider", "Player Movement Speed", -155f,
            MinMovementSpeed, MaxMovementSpeed, movementSpeed, out movementSpeedValueLabel);

        if (cameraSensitivitySlider != null)
        {
            cameraSensitivitySlider.onValueChanged.AddListener(value =>
            {
                SetCameraSensitivity(value);
                if (cameraSensitivityValueLabel != null) cameraSensitivityValueLabel.text = value.ToString("0.00") + "x";
            });
            if (cameraSensitivityValueLabel != null) cameraSensitivityValueLabel.text = sensitivity.ToString("0.00") + "x";
        }

        if (movementSpeedSlider != null)
        {
            movementSpeedSlider.onValueChanged.AddListener(value =>
            {
                SetPlayerMovementSpeed(value);
                if (movementSpeedValueLabel != null) movementSpeedValueLabel.text = value.ToString("0.00") + "x";
            });
            if (movementSpeedValueLabel != null) movementSpeedValueLabel.text = movementSpeed.ToString("0.00") + "x";
        }

        Transform backButton = optionsPanel.transform.Find("BackButton");
        if (backButton != null)
        {
            RectTransform backRect = backButton.GetComponent<RectTransform>();
            if (backRect != null) backRect.anchoredPosition = new Vector2(0f, -320f);
        }

        CreateResetButton();
    }

    private void CreateResetButton()
    {
        if (optionsPanel.transform.Find("ResetOptionsButton") != null) return;

        GameObject buttonObject = new GameObject(
            "ResetOptionsButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(optionsPanel.transform, false);

        RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
        buttonRect.anchorMin = new Vector2(0.5f, 0.5f);
        buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
        buttonRect.anchoredPosition = new Vector2(0f, -245f);
        buttonRect.sizeDelta = new Vector2(250f, 48f);

        Image buttonImage = buttonObject.GetComponent<Image>();
        buttonImage.color = new Color(0.48f, 0.2f, 0.16f, 1f);

        Button button = buttonObject.GetComponent<Button>();
        button.onClick.AddListener(ResetOptionsToDefaults);

        GameObject labelObject = new GameObject(
            "Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        labelObject.transform.SetParent(buttonObject.transform, false);

        RectTransform labelRect = labelObject.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        Text label = labelObject.GetComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 18;
        label.fontStyle = FontStyle.Bold;
        label.color = Color.white;
        label.alignment = TextAnchor.MiddleCenter;
        label.text = "RESET TO DEFAULTS";
    }

    private void ResetOptionsToDefaults()
    {
        PlayerPrefs.SetFloat(VolumePreference, 1f);
        PlayerPrefs.SetFloat(SensitivityPreference, 1f);
        PlayerPrefs.SetFloat(MovementSpeedPreference, 1f);
        PlayerPrefs.Save();

        AudioListener.volume = 1f;
        if (volumeSlider != null) volumeSlider.SetValueWithoutNotify(1f);
        if (cameraSensitivitySlider != null) cameraSensitivitySlider.SetValueWithoutNotify(1f);
        if (movementSpeedSlider != null) movementSpeedSlider.SetValueWithoutNotify(1f);
        if (cameraSensitivityValueLabel != null) cameraSensitivityValueLabel.text = "1.00x";
        if (movementSpeedValueLabel != null) movementSpeedValueLabel.text = "1.00x";

        ApplyPlayerSettings();
    }

    private Slider CreateOptionSlider(
        string objectName,
        string label,
        float y,
        float minValue,
        float maxValue,
        float value,
        out Text valueLabel)
    {
        valueLabel = null;
        Transform existing = optionsPanel.transform.Find(objectName);
        Slider existingSlider = existing != null ? existing.GetComponent<Slider>() : null;

        if (existingSlider != null)
        {
            existingSlider.minValue = minValue;
            existingSlider.maxValue = maxValue;
            existingSlider.SetValueWithoutNotify(value);
            valueLabel = existing.Find(objectName + "Value")?.GetComponent<Text>();
            return existingSlider;
        }

        CreateOptionText(objectName + "Label", label, new Vector2(-235f, y),
            new Vector2(290f, 38f), TextAnchor.MiddleLeft, 22);
        valueLabel = CreateOptionText(objectName + "Value", value.ToString("0.00") + "x",
            new Vector2(365f, y), new Vector2(85f, 38f), TextAnchor.MiddleCenter, 20);

        GameObject sliderObject = new GameObject(
            objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Slider));
        sliderObject.transform.SetParent(optionsPanel.transform, false);

        RectTransform sliderRect = sliderObject.GetComponent<RectTransform>();
        sliderRect.anchorMin = new Vector2(0.5f, 0.5f);
        sliderRect.anchorMax = new Vector2(0.5f, 0.5f);
        sliderRect.anchoredPosition = new Vector2(115f, y);
        sliderRect.sizeDelta = new Vector2(280f, 28f);

        Image background = sliderObject.GetComponent<Image>();
        background.color = new Color(0.16f, 0.13f, 0.15f, 1f);

        GameObject fillObject = new GameObject(
            "Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        fillObject.transform.SetParent(sliderObject.transform, false);
        RectTransform fillRect = fillObject.GetComponent<RectTransform>();
        fillRect.anchorMin = new Vector2(0f, 0.35f);
        fillRect.anchorMax = new Vector2(1f, 0.65f);
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        fillObject.GetComponent<Image>().color = new Color(0.92f, 0.48f, 0.16f, 1f);

        GameObject handleObject = new GameObject(
            "Handle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        handleObject.transform.SetParent(sliderObject.transform, false);
        RectTransform handleRect = handleObject.GetComponent<RectTransform>();
        handleRect.anchorMin = new Vector2(0f, 0.5f);
        handleRect.anchorMax = new Vector2(0f, 0.5f);
        handleRect.sizeDelta = new Vector2(22f, 38f);

        Image handleImage = handleObject.GetComponent<Image>();
        handleImage.color = Color.white;

        Slider slider = sliderObject.GetComponent<Slider>();
        slider.minValue = minValue;
        slider.maxValue = maxValue;
        slider.wholeNumbers = false;
        slider.direction = Slider.Direction.LeftToRight;
        slider.fillRect = fillRect;
        slider.handleRect = handleRect;
        slider.targetGraphic = handleImage;
        slider.SetValueWithoutNotify(value);
        return slider;
    }

    private Text CreateOptionText(
        string objectName,
        string value,
        Vector2 position,
        Vector2 size,
        TextAnchor alignment,
        int fontSize)
    {
        GameObject textObject = new GameObject(
            objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        textObject.transform.SetParent(optionsPanel.transform, false);

        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        Text text = textObject.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = fontSize;
        text.color = Color.white;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.text = value;
        return text;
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

    private void SetCameraSensitivity(float value)
    {
        PlayerPrefs.SetFloat(SensitivityPreference, Mathf.Clamp(value, MinSensitivity, MaxSensitivity));
        PlayerPrefs.Save();
        ApplyPlayerSettings();
    }

    private void SetPlayerMovementSpeed(float value)
    {
        PlayerPrefs.SetFloat(MovementSpeedPreference, Mathf.Clamp(value, MinMovementSpeed, MaxMovementSpeed));
        PlayerPrefs.Save();
        ApplyPlayerSettings();
    }

    private void ApplyPlayerSettings()
    {
        StarterAssets.FirstPersonController controller =
            FindFirstObjectByType<StarterAssets.FirstPersonController>();
        if (controller == null) return;

        controller.ApplyCameraSettings(
            PlayerPrefs.GetFloat(SensitivityPreference, 1f),
            PlayerPrefs.GetFloat(MovementSpeedPreference, 1f));
    }
}