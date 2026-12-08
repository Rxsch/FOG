using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Objective and clue tracking. Item pickups remain handled by their existing systems.
public sealed class FogInventoryHUD : MonoBehaviour
{
    private static FogInventoryHUD instance;
    private int tickets;
    private int requiredTickets;
    private readonly char[] uvClues = { '?', '?', '?', '?', '?' };

    private Coroutine asylumInstruction;
    private bool showAsylumObjectives = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        FogInventoryHUD hud = Ensure();
        string scene = SceneManager.GetActiveScene().name;
        hud.ScheduleAsylumInstruction(scene);
    }

    private static FogInventoryHUD Ensure()
    {
        if (instance != null) return instance;
        GameObject root = new GameObject("FOG Objective HUD");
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

    public static void RecordTicket(int count, int total)
    {
        FogInventoryHUD hud = Ensure();
        hud.tickets = Mathf.Max(0, count);
        hud.requiredTickets = Mathf.Max(0, total);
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
        heading.font = FogTypography.FontFor(FogTextRole.Body);
        heading.fontSize = 12;
        heading.fontStyle = FontStyle.Normal;
        heading.normal.textColor = new Color(0.85f, 0.76f, 0.58f);
        return heading;
    }

    private static GUIStyle CreateClueBodyStyle()
    {
        GUIStyle body = new GUIStyle(GUI.skin.label);
        body.font = FogTypography.FontFor(FogTextRole.Body);
        body.fontSize = 14;
        body.wordWrap = true;
        body.normal.textColor = Color.white;
        return body;
    }

    private void DrawAsylumObjectives()
    {
        int count = CountUVClues();
        float width = Mathf.Min(310f, Screen.width - 36f);
        const float height = 158f;
        Rect panel = new Rect(Screen.width - width - 18f, 18f, width, height);
        Color gold = new Color(0.85f, 0.76f, 0.58f);
        Color border = new Color(0.55f, 0.49f, 0.36f, 0.9f);

        GUIStyle heading = CreateClueHeadingStyle();
        GUIStyle body = CreateClueBodyStyle();
        GUIStyle digitStyle = new GUIStyle(GUI.skin.label);
        digitStyle.font = FogTypography.FontFor(FogTextRole.Body);
        digitStyle.fontSize = 22;
        digitStyle.fontStyle = FontStyle.Normal;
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
        string scene = SceneManager.GetActiveScene().name;
        if (scene == "mainMenu" || scene == "DeathScene" ||
            FogCodePanel.IsModalOpen || Time.timeScale == 0f) return;

        DrawObjectives(scene);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
