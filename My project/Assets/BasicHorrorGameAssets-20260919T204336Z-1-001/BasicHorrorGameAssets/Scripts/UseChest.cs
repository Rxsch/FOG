using UnityEngine;

public class UseChest : MonoBehaviour
{
    public GameObject handUI;
    public GameObject objToActivate;

    private bool inReach;
    private Animator animator;

    void Start()
    {
        animator = GetComponent<Animator>();

        if (handUI != null) handUI.SetActive(false);
        if (objToActivate != null) objToActivate.SetActive(false);
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Reach"))
        {
            inReach = true;
            if (handUI != null) handUI.SetActive(true);
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Reach"))
        {
            inReach = false;
            if (handUI != null) handUI.SetActive(false);
        }
    }

    void Update()
    {
        if (Time.timeScale > 0f && inReach && Input.GetKeyDown(KeyCode.E))
        {
            if (handUI != null) handUI.SetActive(false);
            if (objToActivate != null) objToActivate.SetActive(true);
            if (objToActivate != null) FogInventoryHUD.RegisterActivatedItem(objToActivate);

            // First key evokes a fleeting memory of the accident (Bedroom only).
            if (objToActivate != null && objToActivate.name == "Key")
                FogFirstKeyScare.Trigger();

            if (animator != null) animator.SetBool("open", true);

            BoxCollider trigger = GetComponent<BoxCollider>();
            if (trigger != null) trigger.enabled = false;
            inReach = false;
        }
    }
}