using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public class WeepingAngel : MonoBehaviour
{
    public NavMeshAgent ai;
    public Transform player;
    public Camera playerCam;
    public float speed = 4f;

    [Header("Death")]
    public string deathSceneName = "DeathScene";
    public float catchDistance = 1.5f;

    Renderer rend;
    bool hasCaughtPlayer = false;

    void Start()
    {
        rend = GetComponent<Renderer>();
        if (ai == null) ai = GetComponent<NavMeshAgent>();
        if (playerCam == null) playerCam = Camera.main;
    }

    void Update()
    {
        if (hasCaughtPlayer) return;

        // Check if the angel reached the player
        Vector3 toPlayer = player.position - transform.position;
        toPlayer.y = 0f;
        if (toPlayer.magnitude <= catchDistance)
        {
            CatchPlayer();
            return;
        }

        Plane[] planes = GeometryUtility.CalculateFrustumPlanes(playerCam);
        bool inView = GeometryUtility.TestPlanesAABB(planes, rend.bounds);
        Vector3 c = rend.bounds.center;
        Vector3 e = rend.bounds.extents;
        Vector3[] points =
        {
            c,                                           
            c + Vector3.up * e.y * 0.9f,
            c - Vector3.up * e.y * 0.9f,
            c + playerCam.transform.right * e.x * 0.9f,
            c - playerCam.transform.right * e.x * 0.9f
        };

        bool canSeeAnyPart = false;
        foreach (Vector3 p in points)
        {
            if (!Physics.Linecast(playerCam.transform.position, p, out RaycastHit hit) || hit.transform == transform)
            {
                canSeeAnyPart = true;
                break;
            }
        }

        bool isSeen = inView && canSeeAnyPart;

        if (isSeen)
        {
            // Freeze instantly
            ai.speed = 0;
            ai.velocity = Vector3.zero;
            ai.isStopped = true;
        }
        else
        {
            // Chase the player
            ai.isStopped = false;
            ai.speed = speed;
            ai.SetDestination(player.position);
        }
    }

    void CatchPlayer()
    {
        hasCaughtPlayer = true;

        ai.isStopped = true;
        ai.velocity = Vector3.zero;

        // Free the mouse so the death scene's buttons (e.g. Retry) can be clicked
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        SceneManager.LoadScene(deathSceneName);
    }
}