using UnityEngine;

public class CarnivalTicketManager : MonoBehaviour
{
    public int requiredTickets = 3;
    public GameObject doorUnlockObject;
    public string completionMessage = "All tickets found. The exit is unlocked.";
    [SerializeField] private AudioClip successSound;
    [SerializeField, Range(0f, 1f)] private float successVolume = 0.35f;
    private AudioClip generatedSuccessSound;
    private AudioSource successSource;

    private int ticketsCollected;
    private string statusMessage;
    private float statusMessageUntil;

    public CarnivalTicketManager ticketManager;

    private bool ticketAwarded = false;

    void Start()
    {
        ticketsCollected = 0;
        FogInventoryHUD.RecordTicket(0, requiredTickets);
        if (doorUnlockObject != null)
        {
            doorUnlockObject.SetActive(false);
        }
    }

    public void CollectTicket()
    {
        if (ticketsCollected >= requiredTickets)
        {
            return;
        }

        ticketsCollected++;
        FogInventoryHUD.RecordTicket(ticketsCollected, requiredTickets);
        statusMessage = ticketsCollected >= requiredTickets
            ? completionMessage
            : "Carnival ticket found!";
        statusMessageUntil = Time.unscaledTime + 3f;

        if (ticketsCollected >= requiredTickets)
        {
            if (doorUnlockObject != null) doorUnlockObject.SetActive(true);
            PlaySuccessSound();
        }
    }

    // In the combined scene, a shared source keeps playing after this object is disabled.
    public void ConfigureSuccessPlayback(AudioSource source, AudioClip clip, float volume)
    {
        successSource = source;
        if (clip != null)
            successSound = clip;
        successVolume = Mathf.Clamp01(volume);
    }

    private void PlaySuccessSound()
    {
        if (successSource == null)
        {
            successSource = gameObject.AddComponent<AudioSource>();
            successSource.playOnAwake = false;
            successSource.spatialBlend = 0f;
        }
        if (successSound == null && generatedSuccessSound == null)
        {
            // A quiet ascending chime; replace with an authored clip in the Inspector.
            const int sampleRate = 44100;
            float[] notes = { 523.25f, 659.25f, 783.99f };
            float[] samples = new float[sampleRate];
            for (int i = 0; i < samples.Length; i++)
            {
                float time = (float)i / sampleRate;
                float value = 0f;
                for (int n = 0; n < notes.Length; n++)
                {
                    float t = time - n * 0.18f;
                    if (t < 0f || t > 0.55f) continue;
                    float envelope = Mathf.Min(t / 0.015f, 1f) * Mathf.Pow(1f - t / 0.55f, 2f);
                    value += Mathf.Sin(2f * Mathf.PI * notes[n] * t) * envelope * 0.3f;
                }
                samples[i] = value;
            }
            generatedSuccessSound = AudioClip.Create("Ticket completion", samples.Length, 1, sampleRate, false);
            generatedSuccessSound.SetData(samples, 0);
        }
        successSource.PlayOneShot(successSound != null ? successSound : generatedSuccessSound, successVolume);
    }

    private void OnDestroy()
    {
        if (generatedSuccessSound != null) Destroy(generatedSuccessSound);
    }

    public void CollectAllTickets()
    {
        while (ticketsCollected < requiredTickets) CollectTicket();
    }

    public void ShowEmptyBale()
    {
        statusMessage = "This hay bale is empty.";
        statusMessageUntil = Time.unscaledTime + 3f;
    }

    void OnGUI()
    {
        if (PauseMenu.IsPaused || Time.timeScale <= 0f) return;
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Carnival_Combined")
        {
            CarnivalProgressManager progress = FindFirstObjectByType<CarnivalProgressManager>();
            if (progress == null || progress.currentStage != 2 ||
                progress.stage2TicketManager != gameObject) return;
        }
        GUIStyle style = new GUIStyle(GUI.skin.box);
        style.fontSize = 20;
        style.font = FogTypography.FontFor(FogTextRole.Body);
        style.alignment = TextAnchor.MiddleLeft;
        style.normal.textColor = Color.white;

        GUI.Box(new Rect(18, 18, 245, 42), $"Tickets: {ticketsCollected}/{requiredTickets}", style);

        if (Time.unscaledTime < statusMessageUntil && !string.IsNullOrEmpty(statusMessage))
        {
            GUI.Box(new Rect(18, 66, 420, 42), statusMessage, style);
        }
    }
}