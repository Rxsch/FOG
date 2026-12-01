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
    private readonly char[] uvClues = { '?', '?', '?', '?', '?' };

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

    public static void RecordNote()
    {
        Ensure().notes++;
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

    private void OnGUI()
    {
        string scene = SceneManager.GetActiveScene().name;
        if (scene == "mainMenu" || scene == "DeathScene" ||
            FogCodePanel.IsModalOpen || Time.timeScale == 0f) return;

        string content = "EVIDENCE";
        if (hasKey) content += "\n  Key";
        if (hasLantern) content += "\n  Lantern";
        if (hasUV) content += "\n  UV Light (F)";
        if (requiredTickets > 0) content += "\n  Tickets: " + tickets + "/" + requiredTickets;
        if (notes > 0) content += "\n  Notes read: " + notes;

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
