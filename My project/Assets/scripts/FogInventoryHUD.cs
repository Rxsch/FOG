using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Session inventory and objective hints. Item pickups remain handled by their existing systems.
public sealed class FogInventoryHUD : MonoBehaviour
{
    private static FogInventoryHUD instance;
    private bool hasKey;
    private bool hasLantern;
    private bool hasUV;
    private int tickets;
    private int requiredTickets;
    private readonly List<string> journalEntries = new List<string>();
    private bool journalOpen;
    private int selectedEntry;
    private float previousTimeScale;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;
    private readonly char[] uvClues = { '?', '?', '?', '?', '?' };

    private Coroutine asylumInstruction;
    private bool showAsylumObjectives = false;

    public static bool IsJournalOpen => instance != null && instance.journalOpen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        FogInventoryHUD hud = Ensure();
        string scene = SceneManager.GetActiveScene().name;
        hud.hasLantern = scene != "mainMenu" && scene != "DeathScene";
        hud.ScheduleAsylumInstruction(scene);
    }

    private static FogInventoryHUD Ensure()
    {
        if (instance != null) return instance;
        GameObject root = new GameObject("FOG Inventory HUD");
        DontDestroyOnLoad(root);
        instance = root.AddComponent<FogInventoryHUD>();
        return instance;
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        if (journalOpen) CloseJournal();
        hasKey = hasUV = false;
        hasLantern = scene.name != "mainMenu" && scene.name != "DeathScene";
        tickets = requiredTickets = 0;
        for (int i = 0; i < uvClues.Length; i++) uvClues[i] = '?';
        ScheduleAsylumInstruction(scene.name);
    }

    private void ScheduleAsylumInstruction(string scene)
    {
        if (asylumInstruction != null)
        {
            StopCoroutine(asylumInstruction);
            asylumInstruction = null;
        }
        if (scene == "Asylum")
            asylumInstruction = StartCoroutine(ShowAsylumInstruction());
    }

    private IEnumerator ShowAsylumInstruction()
    {
        showAsylumObjectives = false;

        yield return new WaitForSecondsRealtime(2f);

        if (SceneManager.GetActiveScene().name == "Asylum")
        {
            FogFeedbackOverlay.ShowSmokeMessage(
                "USE THE UV LIGHT TO REVEAL FIVE HIDDEN NUMBERS AND UNLOCK THE EXIT",
                7f);

            yield return new WaitForSecondsRealtime(9.5f);

            showAsylumObjectives = true;
        }

        asylumInstruction = null;
    }

    public static void RegisterActivatedItem(GameObject item)
    {
        if (item == null) return;
        FogInventoryHUD hud = Ensure();
        string name = item.name.ToLowerInvariant();
        if (name == "key" || name.StartsWith("key (")) hud.hasKey = true;
        if (name.Contains("lantern")) hud.hasLantern = true;
    }

    public static void RecordTicket(int count, int total)
    {
        FogInventoryHUD hud = Ensure();
        hud.tickets = Mathf.Max(0, count);
        hud.requiredTickets = Mathf.Max(0, total);
    }

    public static void RecordNote(string noteText)
    {
        FogInventoryHUD hud = Ensure();
        if (!string.IsNullOrEmpty(noteText) && !hud.journalEntries.Contains(noteText))
        {
            hud.journalEntries.Add(noteText);
            hud.selectedEntry = hud.journalEntries.Count - 1;
        }
    }

    public static void RecordUVFlashlight()
    {
        Ensure().hasUV = true;
    }

    // A clue is recorded only after the existing UV light has actually revealed it.
    public static void RecordUVClue(string objectName)
    {
        const string prefix = "UV_Number";
        if (string.IsNullOrEmpty(objectName) || !objectName.StartsWith(prefix)) return;
        int separator = objectName.IndexOf('_', prefix.Length);
        if (separator < 0 || separator + 1 >= objectName.Length) return;
        int index;
        if (!int.TryParse(objectName.Substring(prefix.Length, separator - prefix.Length), out index))
            return;
        if (index < 1 || index > 5) return;
        char number = objectName[separator + 1];
        if (number < '0' || number > '9') return;
        FogInventoryHUD hud = Ensure();
        bool newlyDiscovered = hud.uvClues[index - 1] == '?';
        hud.uvClues[index - 1] = number;
        if (newlyDiscovered && SceneManager.GetActiveScene().name == "Asylum")
            FogFeedbackOverlay.ShowNotice(
                "HIDDEN CLUE DISCOVERED - " + hud.CountUVClues() + "/5", 2.5f);
    }

    public static bool HasAllUVClues
    {
        get
        {
            FogInventoryHUD hud = Ensure();
            foreach (char clue in hud.uvClues) if (clue == '?') return false;
            return true;
        }
    }

    private void Update()
    {
        if (journalOpen)
        {
            if (Input.GetKeyDown(KeyCode.J))
                CloseJournal();
            else if (Input.GetKeyDown(KeyCode.LeftArrow))
                selectedEntry = (selectedEntry - 1 + journalEntries.Count) % journalEntries.Count;
            else if (Input.GetKeyDown(KeyCode.RightArrow))
                selectedEntry = (selectedEntry + 1) % journalEntries.Count;
            return;
        }

        string scene = SceneManager.GetActiveScene().name;
        if (journalEntries.Count == 0 || scene == "mainMenu" || scene == "DeathScene" ||
            PauseMenu.IsPaused || NoteUI.Instance?.IsOpen == true ||
            FogCodePanel.IsModalOpen || Time.timeScale <= 0f) return;

        if (Input.GetKeyDown(KeyCode.J))
            OpenJournal();
    }

    private void OpenJournal()
    {
        previousTimeScale = Time.timeScale;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        journalOpen = true;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void CloseJournal()
    {
        journalOpen = false;
        Time.timeScale = previousTimeScale;
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
    }

    private void DrawJournal()
    {
        if (journalEntries.Count == 0) return;
        selectedEntry = Mathf.Clamp(selectedEntry, 0, journalEntries.Count - 1);

        float width = Mathf.Min(780f, Screen.width - 40f);
        float height = Mathf.Min(560f, Screen.height - 40f);
        Rect panel = new Rect((Screen.width - width) / 2f, (Screen.height - height) / 2f, width, height);
        GUI.Box(panel, string.Empty);

        GUIStyle titleStyle = new GUIStyle(GUI.skin.label);
        titleStyle.fontSize = 28;
        titleStyle.fontStyle = FontStyle.Bold;
        titleStyle.alignment = TextAnchor.MiddleCenter;
        titleStyle.normal.textColor = new Color(0.95f, 0.88f, 0.72f);

        GUIStyle bodyStyle = new GUIStyle(GUI.skin.box);
        bodyStyle.fontSize = 20;
        bodyStyle.wordWrap = true;
        bodyStyle.alignment = TextAnchor.UpperLeft;
        bodyStyle.padding = new RectOffset(24, 24, 20, 20);
        bodyStyle.normal.textColor = Color.white;

        GUI.Label(new Rect(panel.x + 30f, panel.y + 20f, panel.width - 60f, 42f), "JOURNAL", titleStyle);
        GUI.Box(new Rect(panel.x + 32f, panel.y + 78f, panel.width - 64f, panel.height - 154f),
            journalEntries[selectedEntry], bodyStyle);

        float buttonY = panel.yMax - 58f;
        if (GUI.Button(new Rect(panel.x + 35f, buttonY, 130f, 38f), "PREVIOUS"))
            selectedEntry = (selectedEntry - 1 + journalEntries.Count) % journalEntries.Count;
        if (GUI.Button(new Rect(panel.xMax - 165f, buttonY, 130f, 38f), "NEXT"))
            selectedEntry = (selectedEntry + 1) % journalEntries.Count;

        GUIStyle hintStyle = new GUIStyle(GUI.skin.label);
        hintStyle.alignment = TextAnchor.MiddleCenter;
        hintStyle.normal.textColor = new Color(0.8f, 0.8f, 0.8f);
        GUI.Label(new Rect(panel.x + 170f, buttonY, panel.width - 340f, 38f),
            (selectedEntry + 1) + " / " + journalEntries.Count + "   |   J to close", hintStyle);
    }

    private void DrawInventory()
    {
        // Hide selected inventory badges without altering item ownership.
        string sceneName = SceneManager.GetActiveScene().name;
        bool showLantern = hasLantern && sceneName != "Asylum" && sceneName != "Bedroom";
        bool showUV = hasUV && sceneName != "Asylum";
        bool showTickets = tickets > 0;
        if (SceneManager.GetActiveScene().name == "Carnival_Combined")
        {
            CarnivalProgressManager progress = FindFirstObjectByType<CarnivalProgressManager>();
            showTickets = showTickets && progress != null && progress.currentStage == 2;
        }
        int itemCount = (showLantern ? 1 : 0) + (showUV ? 1 : 0) +
                        (hasKey ? 1 : 0) + (showTickets ? 1 : 0);
        if (itemCount == 0) return;

        const float slotWidth = 78f;
        const float slotHeight = 90f;
        const float gap = 8f;
        float totalWidth = itemCount * slotWidth + (itemCount - 1) * gap;
        float x = Screen.width - totalWidth - 18f;
        float y = Screen.height - slotHeight - 18f;
        int slot = 0;

        if (showLantern)
            DrawInventorySlot(new Rect(x + slot++ * (slotWidth + gap), y, slotWidth, slotHeight),
                "LANTERN", "lantern");
        if (showUV)
            DrawInventorySlot(new Rect(x + slot++ * (slotWidth + gap), y, slotWidth, slotHeight),
                "UV LIGHT", "uv");
        if (hasKey)
            DrawInventorySlot(new Rect(x + slot++ * (slotWidth + gap), y, slotWidth, slotHeight),
                "KEY", "key");
        if (showTickets)
            DrawInventorySlot(new Rect(x + slot * (slotWidth + gap), y, slotWidth, slotHeight),
                "TICKETS " + tickets, "ticket");
    }

    private void DrawInventorySlot(Rect rect, string label, string iconType)
    {
        Color panel = new Color(0.035f, 0.045f, 0.055f, 0.82f);
        Color border = new Color(0.78f, 0.68f, 0.43f, 0.9f);
        DrawIconRect(rect, panel);
        DrawIconRect(new Rect(rect.x, rect.y, rect.width, 2f), border);
        DrawIconRect(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), border);
        DrawIconRect(new Rect(rect.x, rect.y, 2f, rect.height), border);
        DrawIconRect(new Rect(rect.xMax - 2f, rect.y, 2f, rect.height), border);

        DrawInventoryIcon(iconType, new Rect(rect.x + 12f, rect.y + 5f, 54f, 54f));

        GUIStyle labelStyle = new GUIStyle(GUI.skin.label);
        labelStyle.fontSize = 11;
        labelStyle.fontStyle = FontStyle.Bold;
        labelStyle.alignment = TextAnchor.MiddleCenter;
        labelStyle.normal.textColor = new Color(0.94f, 0.92f, 0.84f);
        GUI.Label(new Rect(rect.x + 3f, rect.y + 61f, rect.width - 6f, 25f), label, labelStyle);
    }

    private void DrawInventoryIcon(string iconType, Rect icon)
    {
        Color metal = new Color(0.78f, 0.81f, 0.78f, 1f);
        float cx = icon.center.x;
        float top = icon.y + 3f;

        if (iconType == "lantern")
        {
            DrawIconRect(new Rect(cx - 5f, top + 1f, 3f, 8f), metal);
            DrawIconRect(new Rect(cx + 2f, top + 1f, 3f, 8f), metal);
            DrawIconRect(new Rect(cx - 7f, top + 7f, 14f, 3f), metal);
            DrawIconRect(new Rect(cx - 13f, top + 12f, 4f, 30f), metal);
            DrawIconRect(new Rect(cx + 9f, top + 12f, 4f, 30f), metal);
            DrawIconRect(new Rect(cx - 8f, top + 14f, 16f, 25f), new Color(1f, 0.5f, 0.12f, 0.78f));
            DrawIconRect(new Rect(cx - 3f, top + 19f, 6f, 15f), new Color(1f, 0.86f, 0.35f, 1f));
            DrawIconRect(new Rect(cx - 14f, top + 40f, 28f, 4f), metal);
            DrawIconRect(new Rect(cx - 9f, top + 45f, 18f, 3f), metal);
            return;
        }

        if (iconType == "uv")
        {
            Color violet = new Color(0.7f, 0.55f, 1f, 1f);
            DrawRotatedIconRect(new Rect(cx - 5f, top + 12f, 10f, 29f), metal, -32f);
            DrawRotatedIconRect(new Rect(cx - 8f, top + 8f, 16f, 7f), violet, -32f);
            DrawRotatedIconRect(new Rect(cx - 4f, top + 37f, 8f, 5f), violet, -32f);
            DrawIconRect(new Rect(cx + 10f, top + 2f, 17f, 2f), new Color(0.55f, 0.35f, 0.95f, 0.75f));
            DrawIconRect(new Rect(cx + 13f, top + 8f, 12f, 2f), new Color(0.55f, 0.35f, 0.95f, 0.55f));
            return;
        }

        if (iconType == "key")
        {
            Color gold = new Color(0.95f, 0.75f, 0.32f, 1f);
            DrawIconRect(new Rect(cx - 15f, top + 11f, 19f, 4f), gold);
            DrawIconRect(new Rect(cx - 15f, top + 24f, 19f, 4f), gold);
            DrawIconRect(new Rect(cx - 15f, top + 11f, 4f, 17f), gold);
            DrawIconRect(new Rect(cx, top + 11f, 4f, 17f), gold);
            DrawIconRect(new Rect(cx + 3f, top + 18f, 20f, 5f), gold);
            DrawIconRect(new Rect(cx + 17f, top + 22f, 5f, 7f), gold);
            DrawIconRect(new Rect(cx + 9f, top + 22f, 5f, 5f), gold);
            return;
        }

        if (iconType == "ticket")
        {
            Color paper = new Color(1f, 0.9f, 0.62f, 1f);
            DrawIconRect(new Rect(cx - 17f, top + 9f, 34f, 31f), paper);
            DrawIconRect(new Rect(cx - 17f, top + 9f, 34f, 6f), new Color(0.78f, 0.28f, 0.24f, 1f));
            DrawIconRect(new Rect(cx - 10f, top + 20f, 20f, 2f), new Color(0.35f, 0.27f, 0.2f, 1f));
            DrawIconRect(new Rect(cx - 10f, top + 26f, 15f, 2f), new Color(0.35f, 0.27f, 0.2f, 1f));
            DrawIconRect(new Rect(cx - 10f, top + 32f, 18f, 2f), new Color(0.35f, 0.27f, 0.2f, 1f));
        }
    }

    private static void DrawRotatedIconRect(Rect rect, Color color, float angle)
    {
        Matrix4x4 oldMatrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(angle, rect.center);
        DrawIconRect(rect, color);
        GUI.matrix = oldMatrix;
    }

    private static void DrawIconRect(Rect rect, Color color)
    {
        Color oldColor = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = oldColor;
    }

    private int CountUVClues()
    {
        int count = 0;
        foreach (char clue in uvClues)
            if (clue != '?') count++;
        return count;
    }

    private static GUIStyle CreateClueHeadingStyle()
    {
        GUIStyle heading = new GUIStyle(GUI.skin.label);
        heading.fontSize = 12;
        heading.fontStyle = FontStyle.Bold;
        heading.normal.textColor = new Color(0.85f, 0.76f, 0.58f);
        return heading;
    }

    private static GUIStyle CreateClueBodyStyle()
    {
        GUIStyle body = new GUIStyle(GUI.skin.label);
        body.fontSize = 14;
        body.wordWrap = true;
        body.normal.textColor = Color.white;
        return body;
    }

    private void DrawAsylumObjectives()
    {
        int count = CountUVClues();
        float width = Mathf.Min(310f, Screen.width - 36f);
        float height = journalEntries.Count > 0 ? 181f : 158f;
        Rect panel = new Rect(Screen.width - width - 18f, 18f, width, height);
        Color gold = new Color(0.85f, 0.76f, 0.58f);
        Color border = new Color(0.55f, 0.49f, 0.36f, 0.9f);

        GUIStyle heading = CreateClueHeadingStyle();
        GUIStyle body = CreateClueBodyStyle();
        GUIStyle digitStyle = new GUIStyle(GUI.skin.label);
        digitStyle.fontSize = 22;
        digitStyle.fontStyle = FontStyle.Bold;
        digitStyle.alignment = TextAnchor.MiddleCenter;

        float x = panel.x + 12f;
        float y = panel.y + 8f;
        float inner = width - 24f;
        GUI.Label(new Rect(x, y, inner, 18f), "OBJECTIVE", heading);
        GUI.Label(new Rect(x, y + 18f, inner, 38f), count == 5
            ? "Find the exit and enter the code."
            : "Reveal hidden numbers using the UV light.", body);
        DrawIconRect(new Rect(x, y + 56f, inner, 1f), border);
        GUI.Label(new Rect(x, y + 59f, inner, 18f), "ESCAPE CODE", heading);
        float gap = 5f;
        float cell = (inner - gap * 4f) / 5f;
        for (int i = 0; i < uvClues.Length; i++)
        {
            Rect slot = new Rect(x + i * (cell + gap), y + 78f, cell, 31f);
            DrawIconRect(slot, new Color(0.15f, 0.17f, 0.18f, 0.25f));
            digitStyle.normal.textColor = uvClues[i] == '?' ? Color.gray : gold;
            GUI.Label(slot, uvClues[i] == '?' ? "-" : uvClues[i].ToString(), digitStyle);
        }
        GUI.Label(new Rect(x, y + 111f, inner, 20f), count + "/5 clues discovered", body);
        DrawIconRect(new Rect(x, y + 135f, inner, 4f), new Color(0.2f, 0.22f, 0.23f));
        if (count > 0)
            DrawIconRect(new Rect(x, y + 135f, inner * count / 5f, 4f), gold);
        if (journalEntries.Count > 0)
            GUI.Label(new Rect(x, y + 146f, inner, 20f), "J  Read journal", body);
    }

    private void DrawObjectives(string scene)
    {
        if (scene == "Asylum")
        {
            if (showAsylumObjectives)
                DrawAsylumObjectives();

            return;
        }
        string content = "CLUES";
        if (scene == "Carnival_Combined")
        {
            CarnivalProgressManager progress = FindFirstObjectByType<CarnivalProgressManager>();
            if (progress == null || progress.currentStage != 3) return;
            content += "\n  Find the hidden numbers";
        }
        else if (requiredTickets > 0)
            content += "\n  Tickets: " + tickets + "/" + requiredTickets;
        if (journalEntries.Count > 0)
            content += "\n  J  Read journal";

        if (content == "CLUES")
            content += "\n  Explore to find clues";

        // Match the Asylum objective HUD's typography, spacing and colors.
        string[] rows = content.Split('\n');
        float width = Mathf.Min(310f, Screen.width - 36f);
        float x = Screen.width - width - 18f + 12f;
        float y = 26f;
        float inner = width - 24f;
        GUIStyle heading = CreateClueHeadingStyle();
        GUIStyle body = CreateClueBodyStyle();

        GUI.Label(new Rect(x, y, inner, 18f), rows[0], heading);
        DrawIconRect(new Rect(x, y + 20f, inner, 1f),
            new Color(0.55f, 0.49f, 0.36f, 0.9f));
        y += 25f;
        for (int i = 1; i < rows.Length; i++)
        {
            string line = rows[i].TrimStart();
            float height = Mathf.Max(20f, body.CalcHeight(new GUIContent(line), inner));
            GUI.Label(new Rect(x, y, inner, height), line, body);
            y += height;
        }
    }

    private void OnGUI()
    {
        if (journalOpen)
        {
            DrawJournal();
            return;
        }

        string scene = SceneManager.GetActiveScene().name;
        if (scene == "mainMenu" || scene == "DeathScene" ||
            FogCodePanel.IsModalOpen || Time.timeScale == 0f) return;

        DrawInventory();
        DrawObjectives(scene);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
