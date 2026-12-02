using UnityEngine;
using UnityEngine.Events;

public class NoteItem : MonoBehaviour
{
    [TextArea(4, 10)]
    public string noteText;

    [Header("First-read highlight")]
    public Light highlightLight;
    public float pulseSpeed = 2f;
    public float minIntensity = 0.8f;
    public float maxIntensity = 2.5f;

    [Header("Door")]
    public DoorController doorToOpen;      // drag your door here

    [Header("Extra events (optional)")]
    public UnityEvent onFirstRead;

    bool hasBeenRead;

    void Update()
    {
        if (hasBeenRead || highlightLight == null) return;
        float t = (Mathf.Sin(Time.time * pulseSpeed) + 1f) / 2f;
        highlightLight.intensity = Mathf.Lerp(minIntensity, maxIntensity, t);
    }

    public void Read()
    {
        if (NoteUI.Instance == null || !NoteUI.Instance.IsReady)
        {
            Debug.LogWarning("Cannot display note: NoteUI or its references are missing.", this);
            return;
        }
        NoteUI.Instance.Show(noteText);

        if (hasBeenRead) return;
        hasBeenRead = true;
        FogInventoryHUD.RecordNote(noteText);

        if (highlightLight != null) highlightLight.enabled = false;

        if (doorToOpen != null) doorToOpen.Open();
        onFirstRead?.Invoke();
    }
}