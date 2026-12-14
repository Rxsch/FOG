using UnityEngine;

// A small keyboard/mouse code-entry panel. Attach only to explicitly gated exit doors.
public class FogCodePanel : MonoBehaviour
{
    public string correctCode = "462";
    public string heading = "LOCKED EXIT";
    [TextArea(2, 5)] public string clueText = "Find the hidden numbers.";
    public bool requireUvEvidence;
    public bool completeGameOnSolve;

    [Header("Optional Visual Hints")]
    public Texture2D[] hintIcons;

    public bool IsSolved { get; private set; }
    public static bool IsModalOpen => active != null;

    private static FogCodePanel active;
    private string entry = "";
    private string message = "";
    private float previousTimeScale;
    private CursorLockMode previousLock;
    private bool previousCursorVisible;
    private bool endingVisible;

    public void Open()
    {
        if (active != null || IsSolved || Time.timeScale == 0f) return;

        active = this;
        entry = "";
        message = "";
        previousTimeScale = Time.timeScale;
        previousLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 0f;
    }

    private void Update()
    {
        if (active != this || endingVisible) return;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            Close();
            return;
        }

        string input = Input.inputString;
        foreach (char character in input)
        {
            if (character >= '0' && character <= '9') AddDigit(character);
        }

        if (Input.GetKeyDown(KeyCode.Backspace) && entry.Length > 0)
            entry = entry.Substring(0, entry.Length - 1);

        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            Submit();
    }

    private void AddDigit(char digit)
    {
        if (entry.Length < correctCode.Length) entry += digit;
    }

    private void Submit()
    {
        if (entry != correctCode)
        {
            entry = "";
            message = "INCORRECT CODE";
            return;
        }

        if (requireUvEvidence && !FogInventoryHUD.HasAllUVClues)
        {
            message = "Find all five marks under the UV light first.";
            return;
        }

        IsSolved = true;
        if (completeGameOnSolve)
        {
            // Use the hospital cinematic added on main; keep the original panel as an editor fallback.
            if (Application.CanStreamedLevelBeLoaded("Showcase"))
            {
                Close();
                Time.timeScale = 0f; // Keep the enemy paused during the real-time fade. EndingCleanup resumes time.
                FogSceneTransition.LoadScene("Showcase");
                return;
            }

            endingVisible = true;
            return;
        }

        Close();
        FogFeedbackOverlay.ShowNotice("CODE ACCEPTED. EXIT UNLOCKED.", 3f);
    }

    private void Close()
    {
        if (active != this) return;
        active = null;
        endingVisible = false;
        Time.timeScale = previousTimeScale;
        Cursor.lockState = previousLock;
        Cursor.visible = previousCursorVisible;
    }

    private void OnDisable()
    {
        Close();
    }

    private void OnGUI()
    {
        if (active != this) return;

        GUI.depth = -100;
        Color oldColor = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.87f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = oldColor;

        float width = Mathf.Min(520f, Screen.width - 30f);
        float height = endingVisible ? 300f : 545f;
        Rect panel = new Rect((Screen.width - width) / 2f, (Screen.height - height) / 2f, width, height);
        GUI.Box(panel, "");

        GUIStyle title = new GUIStyle(GUI.skin.label);
        title.fontSize = 25;
        title.font = FogTypography.FontFor(endingVisible ? FogTextRole.Title : FogTextRole.Body);
        title.fontStyle = FontStyle.Normal;
        title.alignment = TextAnchor.MiddleCenter;
        title.normal.textColor = Color.white;

        GUIStyle body = new GUIStyle(GUI.skin.label);
        body.fontSize = 18;
        body.font = FogTypography.FontFor(FogTextRole.Body);
        GUIStyle button = new GUIStyle(GUI.skin.button);
        button.font = FogTypography.FontFor(FogTextRole.Button);
        button.fontSize = 16;
        body.wordWrap = true;
        body.alignment = TextAnchor.MiddleCenter;
        body.normal.textColor = new Color(0.9f, 0.9f, 0.86f);

        if (endingVisible)
        {
            GUI.Label(new Rect(panel.x + 20f, panel.y + 28f, width - 40f, 60f),
                "YOU ESCAPED", title);
            GUI.Label(new Rect(panel.x + 30f, panel.y + 95f, width - 60f, 95f),
                "The memories finally make sense.\nThe nightmare is over.", body);
            if (GUI.Button(new Rect(panel.x + 95f, panel.y + 215f, width - 190f, 50f),
                "RETURN TO MAIN MENU", button))
            {
                Close();
                FogSceneTransition.LoadScene("mainMenu");
            }
            return;
        }

        GUI.Label(new Rect(panel.x + 20f, panel.y + 16f, width - 40f, 48f), heading, title);
        if (hintIcons != null && hintIcons.Length > 0)
        {
            float iconSize = Mathf.Min(
                55f, (width - 80f) / hintIcons.Length - 8f);

            float spacing = 8f;

            float totalWidth =
                hintIcons.Length * iconSize +
                (hintIcons.Length - 1) * spacing;

            float startX =
                panel.x + (width - totalWidth) / 2f;

            for (int i = 0; i < hintIcons.Length; i++)
            {
                if (hintIcons[i] != null)
                {
                    GUI.DrawTexture(
                        new Rect(
                            startX + i * (iconSize + spacing),
                            panel.y + 70f,
                            iconSize,
                            iconSize),
                        hintIcons[i],
                        ScaleMode.ScaleToFit);
                }
            }
        }
        else
        {
            GUI.Label(new Rect(panel.x + 34f,
                panel.y + 66f, width - 68f, 66f),
                clueText, body);
        }
        GUI.Label(new Rect(panel.x + 40f, panel.y + 140f, width - 80f, 47f),
            entry.PadRight(correctCode.Length, '_'), title);

        float buttonWidth = (width - 104f) / 3f;
        for (int n = 0; n < 9; n++)
        {
            float bx = panel.x + 38f + (n % 3) * (buttonWidth + 14f);
            float by = panel.y + 202f + (n / 3) * 60f;
            if (GUI.Button(new Rect(bx, by, buttonWidth, 49f), (n + 1).ToString(), button))
                AddDigit((char)('1' + n));
        }

        float bottomY = panel.y + 388f;
        if (GUI.Button(new Rect(panel.x + 38f, bottomY, buttonWidth, 49f), "CLEAR", button))
            entry = "";
        if (GUI.Button(new Rect(panel.x + 52f + buttonWidth, bottomY, buttonWidth, 49f), "0", button))
            AddDigit('0');
        if (GUI.Button(new Rect(panel.x + 66f + 2f * buttonWidth, bottomY, buttonWidth, 49f), "ENTER", button))
            Submit();

        GUI.Label(new Rect(panel.x + 20f, panel.y + 446f, width - 40f, 38f), message, body);
        if (GUI.Button(new Rect(panel.x + 125f, panel.y + 493f, width - 250f, 36f),
            "CANCEL  (ESC)", button))
            Close();
    }
}
