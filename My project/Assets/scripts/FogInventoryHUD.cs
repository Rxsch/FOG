using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Small, scene-local evidence display. Does not replace the actual chest/key/ticket logic.
public sealed class FogInventoryHUD : MonoBehaviour
{
    private static FogInventoryHUD instance;
    private bool hasKey;
    private bool hasLantern;
    private bool hasUV;
    private int tickets;
    private int requiredTickets;
    private int notes;
    private readonly List<string> journalEntries = new List<string>();
    private bool journalOpen;
    private int selectedEntry;
    private float previousTimeScale;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;
    private readonly char[] uvClues = { '?', '?', '?', '?', '?' };

    public static bool IsJournalOpen => instance != null && instance.journalOpen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        Ensure();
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
        hasKey = hasLantern = hasUV = false;
        tickets = requiredTickets = notes = 0;
        for (int i = 0; i < uvClues.Length; i++) uvClues[i] = '?';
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
        hud.notes++;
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
        Ensure().uvClues[index - 1] = number;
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

        string content = "EVIDENCE";
        if (hasKey) content += "\n  Key";
        if (hasLantern) content += "\n  Lantern";
        if (hasUV) content += "\n  UV Light (F)";
        if (requiredTickets > 0) content += "\n  Tickets: " + tickets + "/" + requiredTickets;
        if (notes > 0) content += "\n  Notes read: " + notes;
        if (journalEntries.Count > 0) content += "\n  Journal (J)";

        if (scene == "Asylum")
            content += "\n  UV clues: " + new string(uvClues);

        if (content == "EVIDENCE") content += "\n  Explore to find clues";

        int rows = content.Split('\n').Length;
        float width = 275f;
        float height = 20f + rows * 24f;
        GUIStyle style = new GUIStyle(GUI.skin.box);
        style.fontSize = 17;
        style.alignment = TextAnchor.UpperLeft;
        style.normal.textColor = new Color(0.92f, 0.91f, 0.85f);
        GUI.Box(new Rect(Screen.width - width - 18f, 18f, width, height), content, style);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
