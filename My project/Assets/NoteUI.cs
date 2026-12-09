using UnityEngine;
using TMPro;

public class NoteUI : MonoBehaviour
{
    public static NoteUI Instance;

    public GameObject panel;
    public TMP_Text bodyText;

    [HideInInspector] public int closedFrame = -1;
    int openedFrame;

    public bool IsOpen => panel != null && panel.activeSelf;
    public bool IsReady => panel != null && bodyText != null;

    void Awake()
    {
        Instance = this;
        if (panel != null) panel.SetActive(false);
        else Debug.LogError("NoteUI is missing its Panel reference.", this);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void Show(string text)
    {
        if (!IsReady)
        {
            Debug.LogError("NoteUI needs both Panel and Body Text references.", this);
            return;
        }
        FogTypography.Apply(bodyText, FogTextRole.Note);
        bodyText.text = text;
        panel.SetActive(true);
        openedFrame = Time.frameCount;
        Time.timeScale = 0f;
    }

    public void Hide()
    {
        if (panel == null) return;
        panel.SetActive(false);
        Time.timeScale = 1f;
        closedFrame = Time.frameCount;
    }

    void Update()
    {
        if (!IsOpen || Time.frameCount == openedFrame) return;
        if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Escape)) Hide();
    }
}