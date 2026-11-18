using UnityEngine;

public class HayBaleSearch : MonoBehaviour
{
    public CarnivalTicketManager ticketManager;
    public GameObject handUI;
    public bool containsTicket;

    private bool inReach;
    private bool searched;
    private Light goldGlow;
    private BoxCollider searchCollider;

    void Awake()
    {
        searchCollider = GetComponent<BoxCollider>();
        if (searchCollider == null)
        {
            searchCollider = gameObject.AddComponent<BoxCollider>();
        }
        searchCollider.isTrigger = true;
        searchCollider.center = new Vector3(0f, 0.65f, 0f);
        searchCollider.size = new Vector3(3.4f, 2.8f, 2.2f);

        Rigidbody body = GetComponent<Rigidbody>();
        if (body == null)
        {
            body = gameObject.AddComponent<Rigidbody>();
        }
        body.isKinematic = true;
        body.useGravity = false;

        goldGlow = GetComponent<Light>();
        if (goldGlow == null)
        {
            goldGlow = gameObject.AddComponent<Light>();
        }
        goldGlow.type = LightType.Point;
        goldGlow.color = new Color(1f, 0.65f, 0.12f);
        goldGlow.intensity = 2.2f;
        goldGlow.range = 5.5f;
        goldGlow.shadows = LightShadows.None;
        goldGlow.enabled = false;
    }

    void Start()
    {
        if (ticketManager == null)
        {
            ticketManager = FindFirstObjectByType<CarnivalTicketManager>();
        }
        if (handUI != null)
        {
            handUI.SetActive(false);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Reach") || searched)
        {
            return;
        }

        inReach = true;
        if (handUI != null)
        {
            handUI.SetActive(true);
        }
        goldGlow.enabled = true;
    }

    void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Reach"))
        {
            return;
        }

        inReach = false;
        if (handUI != null)
        {
            handUI.SetActive(false);
        }
        goldGlow.enabled = false;
    }

    void Update()
    {
        if (!inReach || searched || !Input.GetKeyDown(KeyCode.E))
        {
            return;
        }

        searched = true;
        if (containsTicket)
        {
            if (ticketManager != null)
            {
                ticketManager.CollectTicket();
            }
        }
        else if (ticketManager != null)
        {
            ticketManager.ShowEmptyBale();
        }

        if (handUI != null)
        {
            handUI.SetActive(false);
        }
        goldGlow.enabled = false;
        searchCollider.enabled = false;
    }
}