using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class PauseMenu : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject optionsPanel;

    [Header("Main Menu Scene")]
    [SerializeField] private string mainMenuSceneName = "mainMenu";

    [Header("Font")]
    [SerializeField] private Font customFont;

    [Header("Audio (optional UI reference)")]
    [SerializeField] private Slider volumeSlider;

    private const string VolumePreference = "FOG.MasterVolume";
    private const string SensitivityPreference = "FOG.CameraSensitivity";
    private const string MovementSpeedPreference = "FOG.PlayerMovementSpeed";
    private const string InvertLookPreference = "FOG.InvertLookY";
    private const string FullscreenPreference = "FOG.Fullscreen";
    private const string VSyncPreference = "FOG.VSync";

    private const float MinSensitivity = 0.25f;
    private const float MaxSensitivity = 3f;
    private const float MinMovementSpeed = 0.5f;
    private const float MaxMovementSpeed = 2f;

    public static bool IsPaused { get; private set; }

    private Slider cameraSensitivitySlider;
    private Slider movementSpeedSlider;
    private Text cameraSensitivityValueLabel;
    private Text movementSpeedValueLabel;
    private bool invertLookY;
    private bool fullscreenEnabled;
    private bool vSyncEnabled;
    private Text invertLookLabel;
    private Text fullscreenLabel;
    private Text vSyncLabel;
    private bool menuReady;
    private GameObject controlsPanel;
    private GameObject mainMenuConfirmationPanel;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RestoreSavedSettingsAtLaunch()
    {
        AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumePreference, 1f));
        Screen.fullScreen = PlayerPrefs.GetInt(FullscreenPreference, Screen.fullScreen ? 1 : 0) == 1;
        QualitySettings.vSyncCount = PlayerPrefs.GetInt(VSyncPreference, QualitySettings.vSyncCount > 0 ? 1 : 0) == 1 ? 1 : 0;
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

        invertLookY = PlayerPrefs.GetInt(InvertLookPreference, 0) == 1;
        fullscreenEnabled = PlayerPrefs.GetInt(FullscreenPreference, Screen.fullScreen ? 1 : 0) == 1;
        vSyncEnabled = PlayerPrefs.GetInt(VSyncPreference, QualitySettings.vSyncCount > 0 ? 1 : 0) == 1;
        Screen.fullScreen = fullscreenEnabled;
        QualitySettings.vSyncCount = vSyncEnabled ? 1 : 0;

        BuildCameraOptions();
        BuildSystemOptions();
        BuildPauseExtras();
        NormalizeMenuLayout();
        ApplyCustomFont();
        ApplyPlayerSettings();
        Resume();
        menuReady = true;
    }

    private void Update()
    {
        if (IsPaused) NavigateWithTab();
        if (controlsPanel != null && controlsPanel.activeSelf)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) CloseControls();
            return;
        }

        if (mainMenuConfirmationPanel != null && mainMenuConfirmationPanel.activeSelf)
        {
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.N))
                CancelMainMenuConfirmation();
            else if (Input.GetKeyDown(KeyCode.Y))
                ConfirmMainMenuExit();
            return;
        }

        if (FogCodePanel.IsModalOpen ||
            !Input.GetKeyDown(KeyCode.Escape)) return;

        if (!IsPaused) Pause();
        else if (optionsPanel.activeSelf) CloseOptions();
        else Resume();
    }


    // Losing focus never resumes gameplay automatically.
    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus) PauseIfPlaying();
    }

    private void OnApplicationPause(bool suspended)
    {
        if (suspended) PauseIfPlaying();
    }

    private void PauseIfPlaying()
    {
        if (!menuReady || !isActiveAndEnabled || IsPaused || Time.timeScale <= 0f ||
            FogCodePanel.IsModalOpen) return;
        Pause();
    }

    private void NavigateWithTab()
    {
        if (!Input.GetKeyDown(KeyCode.Tab) || EventSystem.current == null) return;
        GameObject panel = mainMenuConfirmationPanel != null && mainMenuConfirmationPanel.activeSelf
            ? mainMenuConfirmationPanel
            : controlsPanel != null && controlsPanel.activeSelf ? controlsPanel
            : optionsPanel.activeSelf ? optionsPanel : pausePanel;
        Selectable[] controls = panel.GetComponentsInChildren<Selectable>();
        if (controls.Length == 0) return;
        int current = -1;
        for (int i = 0; i < controls.Length; i++)
            if (controls[i].gameObject == EventSystem.current.currentSelectedGameObject) current = i;
        bool reverse = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        int next = current < 0 ? (reverse ? controls.Length - 1 : 0)
            : (current + (reverse ? -1 : 1) + controls.Length) % controls.Length;
        for (int i = 0; i < controls.Length; i++)
        {
            if (controls[next].IsActive() && controls[next].IsInteractable())
            {
                EventSystem.current.SetSelectedGameObject(controls[next].gameObject);
                return;
            }
            next = (next + (reverse ? -1 : 1) + controls.Length) % controls.Length;
        }
    }

    private void SelectMenuControl(GameObject panel, string preferredName)
    {
        if (EventSystem.current == null) return;
        Transform preferred = panel.transform.Find(preferredName);
        EventSystem.current.SetSelectedGameObject(preferred != null ? preferred.gameObject : null);
    }


    private void NormalizeMenuLayout()
    {
        Canvas canvas = pausePanel.GetComponentInParent<Canvas>();
        CanvasScaler scaler = canvas != null ? canvas.GetComponent<CanvasScaler>() : null;
        if (scaler != null)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 900f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        }
        foreach (GameObject panel in new[] { pausePanel, optionsPanel })
        {
            Image background = panel.GetComponent<Image>();
            if (background != null)
            {
                background.sprite = null;
                background.color = new Color(0.035f, 0.025f, 0.035f, 0.96f);
            }
        }
        LayoutButton(pausePanel, "ResumeButton", "RESUME", 120f);
        LayoutButton(pausePanel, "OptionsButton", "OPTIONS", 40f);
        LayoutButton(pausePanel, "ControlsButton", "CONTROLS", -40f);
        LayoutButton(pausePanel, "MainMenuButton", "MAIN MENU", -120f);
        LayoutButton(optionsPanel, "ResetOptionsButton", "RESET TO DEFAULTS", -200f);
        LayoutButton(optionsPanel, "BackButton", "BACK", -280f);

        if (volumeSlider != null) volumeSlider.gameObject.SetActive(false);
        Transform oldLabel = optionsPanel.transform.Find("volumetext");
        if (oldLabel != null) oldLabel.gameObject.SetActive(false);
        Text volumeValue;
        volumeSlider = CreateOptionSlider("MasterVolumeSlider", "Volume", 140f,
            0f, 1f, AudioListener.volume, out volumeValue);
        volumeValue.text = Mathf.RoundToInt(AudioListener.volume * 100f) + "%";
        volumeSlider.onValueChanged.AddListener(value =>
        {
            SetVolume(value);
            volumeValue.text = Mathf.RoundToInt(value * 100f) + "%";
        });
        volumeValueLabel = volumeValue;
    }

    private void ApplyCustomFont()
    {
        if (customFont == null) return;
        foreach (GameObject panel in new[] { pausePanel, optionsPanel })
            foreach (Text text in panel.GetComponentsInChildren<Text>(true))
                text.font = customFont;
    }

    private Text volumeValueLabel;

    private void LayoutButton(GameObject panel, string name, string caption, float y)
    {
        Transform existing = panel.transform.Find(name);
        if (existing == null) return;
        // Replace the legacy labels, preserving the existing button's event bindings.
        foreach (TMPro.TMP_Text text in existing.GetComponentsInChildren<TMPro.TMP_Text>(true))
            text.gameObject.SetActive(false);
        foreach (Text text in existing.GetComponentsInChildren<Text>(true))
            if (text.gameObject.name != "Label") text.gameObject.SetActive(false);
        RectTransform rect = existing.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.localScale = Vector3.one;
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(360f, 60f);
        Button button = existing.GetComponent<Button>();
        Image image = existing.GetComponent<Image>();
        image.sprite = null;
        image.color = new Color(0.38f, 0.18f, 0.14f, 1f);
        button.targetGraphic = image;
        Text label = existing.Find("Label")?.GetComponent<Text>();
        if (label == null)
            label = CreateChildText(existing, "Label", caption, Vector2.zero,
                new Vector2(340f, 52f), TextAnchor.MiddleCenter, 22, true);
        label.text = caption;
        label.fontSize = 22;
        label.raycastTarget = false;
    }

    private void BuildCameraOptions()
    {
        float sensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(SensitivityPreference, 1f), MinSensitivity, MaxSensitivity);
        float movementSpeed = Mathf.Clamp(PlayerPrefs.GetFloat(MovementSpeedPreference, 1f), MinMovementSpeed, MaxMovementSpeed);

        cameraSensitivitySlider = CreateOptionSlider(
            "CameraSensitivitySlider", "Camera Sensitivity", 55f,
            MinSensitivity, MaxSensitivity, sensitivity, out cameraSensitivityValueLabel);
        movementSpeedSlider = CreateOptionSlider(
            "PlayerMovementSpeedSlider", "Player Movement Speed", -30f,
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
            if (backRect != null)
            {
                backRect.anchoredPosition = new Vector2(0f, -315f);
                backRect.sizeDelta = new Vector2(300f, 78f);
            }
        }

        CreateResetButton();
    }

    private void BuildSystemOptions()
    {
        CreateOptionToggle("InvertLookYToggle", "INVERT Y", new Vector2(-255f, -120f),
            out invertLookLabel, ToggleInvertLookY, invertLookY);
        CreateOptionToggle("FullscreenToggle", "FULLSCREEN", new Vector2(0f, -120f),
            out fullscreenLabel, ToggleFullscreen, fullscreenEnabled);
        CreateOptionToggle("VSyncToggle", "VSYNC", new Vector2(255f, -120f),
            out vSyncLabel, ToggleVSync, vSyncEnabled);
    }

    private void CreateOptionToggle(
        string objectName,
        string label,
        Vector2 position,
        out Text valueLabel,
        UnityEngine.Events.UnityAction onClick,
        bool value)
    {
        Transform existing = optionsPanel.transform.Find(objectName);
        Button button;
        if (existing != null)
        {
            button = existing.GetComponent<Button>();
            valueLabel = existing.Find("Label")?.GetComponent<Text>();
        }
        else
        {
            GameObject buttonObject = new GameObject(
                objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(optionsPanel.transform, false);
            RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(0.5f, 0.5f);
            buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
            buttonRect.anchoredPosition = position;
            buttonRect.sizeDelta = new Vector2(185f, 42f);
            buttonObject.GetComponent<Image>().color = new Color(0.2f, 0.24f, 0.22f, 1f);
            button = buttonObject.GetComponent<Button>();
            button.targetGraphic = buttonObject.GetComponent<Image>();

            GameObject labelObject = new GameObject(
                "Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            labelObject.transform.SetParent(buttonObject.transform, false);
            RectTransform labelRect = labelObject.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            valueLabel = labelObject.GetComponent<Text>();
            valueLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            valueLabel.fontSize = 16;
            valueLabel.fontStyle = FontStyle.Bold;
            valueLabel.color = Color.white;
            valueLabel.alignment = TextAnchor.MiddleCenter;
        }

        if (button != null)
        {
            button.onClick.RemoveListener(onClick);
            button.onClick.AddListener(onClick);
        }
        if (valueLabel != null) valueLabel.text = label + ": " + (value ? "ON" : "OFF");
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
        buttonRect.anchoredPosition = new Vector2(0f, -255f);
        buttonRect.sizeDelta = new Vector2(250f, 44f);

        Image buttonImage = buttonObject.GetComponent<Image>();
        buttonImage.color = new Color(0.48f, 0.2f, 0.16f, 1f);

        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = buttonImage;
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
        PlayerPrefs.SetInt(InvertLookPreference, 0);
        PlayerPrefs.SetInt(FullscreenPreference, 1);
        PlayerPrefs.SetInt(VSyncPreference, 1);
        PlayerPrefs.Save();

        invertLookY = false;
        fullscreenEnabled = true;
        vSyncEnabled = true;
        Screen.fullScreen = true;
        QualitySettings.vSyncCount = 1;
        UpdateSystemToggleLabels();

        AudioListener.volume = 1f;
        if (volumeValueLabel != null) volumeValueLabel.text = "100%";
        if (volumeSlider != null) volumeSlider.SetValueWithoutNotify(1f);
        if (cameraSensitivitySlider != null) cameraSensitivitySlider.SetValueWithoutNotify(1f);
        if (movementSpeedSlider != null) movementSpeedSlider.SetValueWithoutNotify(1f);
        if (cameraSensitivityValueLabel != null) cameraSensitivityValueLabel.text = "1.00x";
        if (movementSpeedValueLabel != null) movementSpeedValueLabel.text = "1.00x";

        ApplyPlayerSettings();
    }

    private void UpdateSystemToggleLabels()
    {
        if (invertLookLabel != null) invertLookLabel.text = "INVERT Y: " + (invertLookY ? "ON" : "OFF");
        if (fullscreenLabel != null) fullscreenLabel.text = "FULLSCREEN: " + (fullscreenEnabled ? "ON" : "OFF");
        if (vSyncLabel != null) vSyncLabel.text = "VSYNC: " + (vSyncEnabled ? "ON" : "OFF");
    }

    private void ToggleInvertLookY()
    {
        invertLookY = !invertLookY;
        PlayerPrefs.SetInt(InvertLookPreference, invertLookY ? 1 : 0);
        PlayerPrefs.Save();
        UpdateSystemToggleLabels();
        ApplyPlayerSettings();
    }

    private void ToggleFullscreen()
    {
        fullscreenEnabled = !fullscreenEnabled;
        Screen.fullScreen = fullscreenEnabled;
        PlayerPrefs.SetInt(FullscreenPreference, fullscreenEnabled ? 1 : 0);
        PlayerPrefs.Save();
        UpdateSystemToggleLabels();
    }

    private void ToggleVSync()
    {
        vSyncEnabled = !vSyncEnabled;
        QualitySettings.vSyncCount = vSyncEnabled ? 1 : 0;
        PlayerPrefs.SetInt(VSyncPreference, vSyncEnabled ? 1 : 0);
        PlayerPrefs.Save();
        UpdateSystemToggleLabels();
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
        fillRect.sizeDelta = Vector2.zero;
        fillObject.GetComponent<Image>().color = new Color(0.92f, 0.48f, 0.16f, 1f);

        GameObject handleObject = new GameObject(
            "Handle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        handleObject.transform.SetParent(sliderObject.transform, false);
        RectTransform handleRect = handleObject.GetComponent<RectTransform>();
        handleRect.anchorMin = new Vector2(0f, 0.5f);
        handleRect.anchorMax = new Vector2(0f, 0.5f);
        handleRect.sizeDelta = new Vector2(16f, 0f);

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
        FogTypography.Apply(text);
        return text;
    }

    public void Pause()
    {
        ClosePauseOverlays();
        pausePanel.SetActive(true);
        optionsPanel.SetActive(false);
        Time.timeScale = 0f;
        IsPaused = true;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        SelectMenuControl(pausePanel, "ResumeButton");
    }

    public void Resume()
    {
        ClosePauseOverlays();
        pausePanel.SetActive(false);
        optionsPanel.SetActive(false);
        Time.timeScale = 1f;
        IsPaused = false;
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
    }

    public void OpenOptions()
    {
        ClosePauseOverlays();
        pausePanel.SetActive(false);
        optionsPanel.SetActive(true);
        SelectMenuControl(optionsPanel, "BackButton");
    }

    public void CloseOptions()
    {
        ClosePauseOverlays();
        optionsPanel.SetActive(false);
        pausePanel.SetActive(true);
    }

    public void GoToMainMenu()
    {
        if (mainMenuConfirmationPanel != null)
        {
            mainMenuConfirmationPanel.SetActive(true);
            SelectMenuControl(mainMenuConfirmationPanel, "CancelMainMenuButton");
        }
    }

    private void ConfirmMainMenuExit()
    {
        if (mainMenuConfirmationPanel != null) mainMenuConfirmationPanel.SetActive(false);
        Time.timeScale = 1f;
        IsPaused = false;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        FogSceneTransition.LoadScene(mainMenuSceneName);
    }

    private void CancelMainMenuConfirmation()
    {
        if (mainMenuConfirmationPanel != null) mainMenuConfirmationPanel.SetActive(false);
    }

    public void SetVolume(float value)
    {
        float clamped = Mathf.Clamp01(value);
        AudioListener.volume = clamped;
        PlayerPrefs.SetFloat(VolumePreference, clamped);
        PlayerPrefs.Save();
    }

    private void BuildPauseExtras()
    {
        CreateActionButton(pausePanel, "ControlsButton", "CONTROLS",
            new Vector2(0f, -295f), new Vector2(400f, 72f), OpenControls);
        controlsPanel = CreateOverlayPanel("ControlsReferencePanel",
            new Color(0.025f, 0.025f, 0.035f, 0.94f));
        BuildControlsCard(controlsPanel);

        mainMenuConfirmationPanel = CreateOverlayPanel("MainMenuConfirmationPanel",
            new Color(0.015f, 0.015f, 0.025f, 0.88f));
        BuildMainMenuConfirmation(mainMenuConfirmationPanel);
    }

    private GameObject CreateOverlayPanel(string objectName, Color overlayColor)
    {
        Transform existing = pausePanel.transform.Find(objectName);
        if (existing != null)
        {
            existing.gameObject.SetActive(false);
            return existing.gameObject;
        }

        GameObject overlay = new GameObject(
            objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        overlay.transform.SetParent(pausePanel.transform, false);
        RectTransform rect = overlay.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        Image image = overlay.GetComponent<Image>();
        image.color = overlayColor;
        image.raycastTarget = true;
        overlay.SetActive(false);
        return overlay;
    }

    private void BuildControlsCard(GameObject overlay)
    {
        GameObject card = CreateCard(overlay.transform, "ControlsCard", new Vector2(780f, 660f));
        CreateChildText(card.transform, "ControlsTitle", "KEYBOARD & MOUSE CONTROLS",
            new Vector2(0f, 278f), new Vector2(700f, 48f), TextAnchor.MiddleCenter, 27, true);

        string[] keys = {
            "W / A / S / D", "Mouse", "Left Shift", "Space", "E",
            "F", "Escape", "0-9 / Enter"
        };
        string[] actions = {
            "Move", "Look around", "Sprint", "Jump", "Interact, read, or open",
            "Toggle UV light",
            "Pause / resume", "Enter / submit exit code"
        };

        for (int i = 0; i < keys.Length; i++)
        {
            float rowY = 220f - i * 43f;
            CreateChildText(card.transform, "ControlKey" + i, keys[i],
                new Vector2(-230f, rowY), new Vector2(220f, 36f),
                TextAnchor.MiddleRight, 18, true);
            CreateChildText(card.transform, "ControlAction" + i, actions[i],
                new Vector2(100f, rowY), new Vector2(430f, 36f),
                TextAnchor.MiddleLeft, 18, false);
        }

        CreateActionButton(overlay, "ControlsBackButton", "BACK TO PAUSE",
            new Vector2(0f, -282f), new Vector2(250f, 48f), CloseControls);
    }

    private void BuildMainMenuConfirmation(GameObject overlay)
    {
        GameObject card = CreateCard(overlay.transform, "ConfirmCard", new Vector2(640f, 300f));
        CreateChildText(card.transform, "ConfirmTitle", "RETURN TO MAIN MENU?",
            new Vector2(0f, 82f), new Vector2(580f, 48f), TextAnchor.MiddleCenter, 26, true);
        CreateChildText(card.transform, "ConfirmBody", "Your progress in this scene may be lost.\nY to return · Esc/N to cancel.",
            new Vector2(0f, 32f), new Vector2(570f, 58f), TextAnchor.MiddleCenter, 18, false);
        CreateActionButton(overlay, "ConfirmMainMenuButton", "RETURN",
            new Vector2(-145f, -92f), new Vector2(210f, 52f), ConfirmMainMenuExit);
        CreateActionButton(overlay, "CancelMainMenuButton", "CANCEL",
            new Vector2(145f, -92f), new Vector2(210f, 52f), CancelMainMenuConfirmation);
    }

    private GameObject CreateCard(Transform parent, string objectName, Vector2 size)
    {
        GameObject card = new GameObject(
            objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        card.transform.SetParent(parent, false);
        RectTransform rect = card.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;
        card.GetComponent<Image>().color = new Color(0.11f, 0.08f, 0.1f, 1f);
        return card;
    }

    private Button CreateActionButton(
        GameObject parent, string objectName, string text, Vector2 position,
        Vector2 size, UnityEngine.Events.UnityAction onClick)
    {
        Transform existing = parent.transform.Find(objectName);
        GameObject buttonObject = existing != null ? existing.gameObject : new GameObject(
            objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        if (existing == null) buttonObject.transform.SetParent(parent.transform, false);

        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        Image image = buttonObject.GetComponent<Image>();
        image.color = new Color(0.38f, 0.18f, 0.14f, 1f);
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.onClick.RemoveListener(onClick);
        button.onClick.AddListener(onClick);

        Text label = buttonObject.transform.Find("Label")?.GetComponent<Text>();
        if (label == null)
        {
            GameObject labelObject = new GameObject(
                "Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            labelObject.transform.SetParent(buttonObject.transform, false);
            RectTransform labelRect = labelObject.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            label = labelObject.GetComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.color = Color.white;
            label.alignment = TextAnchor.MiddleCenter;
            label.fontStyle = FontStyle.Bold;
            label.fontSize = 20;
        }
        label.text = text;
        FogTypography.Apply(label);
        return button;
    }

    private Text CreateChildText(
        Transform parent, string objectName, string text, Vector2 position,
        Vector2 size, TextAnchor alignment, int fontSize, bool bold)
    {
        GameObject textObject = new GameObject(
            objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Text label = textObject.GetComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = fontSize;
        label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        label.color = Color.white;
        label.alignment = alignment;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        label.text = text;
        FogTypography.Apply(label);
        return label;
    }

    private void OpenControls()
    {
        if (mainMenuConfirmationPanel != null) mainMenuConfirmationPanel.SetActive(false);
        if (controlsPanel != null)
        {
            controlsPanel.SetActive(true);
            SelectMenuControl(controlsPanel, "ControlsBackButton");
        }
    }

    private void ClosePauseOverlays()
    {
        if (controlsPanel != null) controlsPanel.SetActive(false);
        if (mainMenuConfirmationPanel != null) mainMenuConfirmationPanel.SetActive(false);
    }

    private void CloseControls()
    {
        if (controlsPanel != null) controlsPanel.SetActive(false);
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