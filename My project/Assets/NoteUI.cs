using UnityEngine;
using TMPro;

public class NoteUI : MonoBehaviour
{
    public static NoteUI Instance;

    public GameObject panel;
    public TMP_Text bodyText;

    [HideInInspector] public int closedFrame = -1;
    int openedFrame;

    public bool IsOpen => panel.activeSelf;

    void Awake()
    {
        Instance = this;
        panel.SetActive(false);
    }

    public void Show(string text)
    {
        bodyText.text = text;
        panel.SetActive(true);
        openedFrame = Time.frameCount;
        Time.timeScale = 0f;
    }

    public void Hide()
    {
        panel.SetActive(false);
        Time.timeScale = 1f;
        closedFrame = Time.frameCount;
    }

    void Update()
    {
        if (!IsOpen || Time.frameCount == openedFrame) return;
        if (Input.GetKeyDown(KeyCode.E)) Hide();
    }
}