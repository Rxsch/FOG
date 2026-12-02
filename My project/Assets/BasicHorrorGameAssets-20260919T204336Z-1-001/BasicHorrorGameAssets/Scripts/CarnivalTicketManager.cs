using UnityEngine;

public class CarnivalTicketManager : MonoBehaviour
{
    public int requiredTickets = 3;
    public GameObject doorUnlockObject;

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
            ? "All tickets found. The exit is unlocked."
            : "Carnival ticket found!";
        statusMessageUntil = Time.unscaledTime + 3f;

        if (ticketsCollected >= requiredTickets && doorUnlockObject != null)
        {
            doorUnlockObject.SetActive(true);
        }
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
        GUIStyle style = new GUIStyle(GUI.skin.box);
        style.fontSize = 20;
        style.alignment = TextAnchor.MiddleLeft;
        style.normal.textColor = Color.white;

        GUI.Box(new Rect(18, 18, 245, 42), $"Tickets: {ticketsCollected}/{requiredTickets}", style);

        if (Time.unscaledTime < statusMessageUntil && !string.IsNullOrEmpty(statusMessage))
        {
            GUI.Box(new Rect(18, 66, 420, 42), statusMessage, style);
        }
    }
}