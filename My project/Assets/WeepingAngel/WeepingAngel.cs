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

    [Header("Poses")]
    [Tooltip("Animator on the clown model (found automatically if left empty).")]
    public Animator animator;
    [Tooltip("Animator state names to pull poses from (use the state names in the clown's Animator Controller).")]
    public string[] poseStates = { "Pose0", "Pose1", "Pose2", "Pose3" };
    [Tooltip("Freeze each animation at a random point in it, so one animation gives many different poses.")]
    public bool randomTimeInAnimation = true;
    [Tooltip("Range of the animation to pick from (0 = start, 1 = end). Narrow it to skip boring frames.")]
    [Range(0f, 1f)] public float minTime = 0f;
    [Range(0f, 1f)] public float maxTime = 1f;
    [Tooltip("How long the player must look away before the pose changes (stops flicker at screen edges).")]
    public float poseChangeDelay = 0.15f;
    [Tooltip("Print messages to the Console to help find setup problems.")]
    public bool debugLogs = true;

    bool lastSeen = false;

    Renderer rend;
    bool hasCaughtPlayer = false;

    int currentPose = -1;
    bool seenSinceLastPoseChange = false;
    float unseenTimer = 0f;

    void Start()
    {
        // GetComponentInChildren so it works when the mesh is a child of the root (typical for rigged models)
        rend = GetComponentInChildren<Renderer>();
        if (ai == null) ai = GetComponent<NavMeshAgent>();
        if (playerCam == null) playerCam = Camera.main;
        if (animator == null) animator = GetComponentInChildren<Animator>();

        if (animator != null)
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // poses change while off-screen, so never skip updates

        if (debugLogs)
        {
            Debug.Log($"[WeepingAngel] Renderer: {(rend ? rend.name : "NONE")}, " +
                      $"Animator: {(animator ? animator.name : "NONE")}, " +
                      $"Controller: {(animator && animator.runtimeAnimatorController ? animator.runtimeAnimatorController.name : "NONE")}, " +
                      $"Camera: {(playerCam ? playerCam.name : "NONE")}");
        }

        SetRandomPose();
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

        bool isSeen = IsSeenByPlayer();

        if (debugLogs && isSeen != lastSeen)
            Debug.Log(isSeen ? "[WeepingAngel] Player is LOOKING at me" : "[WeepingAngel] Player looked AWAY");
        lastSeen = isSeen;

        if (isSeen)
        {
            // Freeze instantly
            ai.speed = 0;
            ai.velocity = Vector3.zero;
            ai.isStopped = true;

            seenSinceLastPoseChange = true;
            unseenTimer = 0f;
        }
        else
        {
            // Chase the player
            ai.isStopped = false;
            ai.speed = speed;
            ai.SetDestination(player.position);

            // Change pose once per look-away
            unseenTimer += Time.deltaTime;
            if (seenSinceLastPoseChange && unseenTimer >= poseChangeDelay)
            {
                SetRandomPose();
                seenSinceLastPoseChange = false;
            }
        }
    }

    bool IsSeenByPlayer()
    {
        Plane[] planes = GeometryUtility.CalculateFrustumPlanes(playerCam);
        if (!GeometryUtility.TestPlanesAABB(planes, rend.bounds))
            return false;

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

        foreach (Vector3 p in points)
        {
            // IsChildOf so hitting a collider on a child (head, arm, etc.) still counts as seeing the clown
            if (!Physics.Linecast(playerCam.transform.position, p, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore)
                || hit.transform.IsChildOf(transform))
            {
                return true;
            }
        }
        return false;
    }

    void SetRandomPose()
    {
        if (animator == null || poseStates.Length == 0)
        {
            if (debugLogs) Debug.LogWarning("[WeepingAngel] Can't change pose: no Animator found or Pose States is empty.");
            return;
        }

        int next = Random.Range(0, poseStates.Length);
        // Only avoid repeats when every pose is a fixed frame; with random times, the same animation still looks different
        if (poseStates.Length > 1 && !randomTimeInAnimation)
            while (next == currentPose) next = Random.Range(0, poseStates.Length);

        currentPose = next;
        float time = randomTimeInAnimation ? Random.Range(minTime, maxTime) : 0f;

        if (debugLogs && !animator.HasState(0, Animator.StringToHash(poseStates[currentPose])))
            Debug.LogWarning($"[WeepingAngel] Animator has no state named '{poseStates[currentPose]}'. Check spelling.");
        if (debugLogs) Debug.Log($"[WeepingAngel] New pose: {poseStates[currentPose]} at {time:0.00}");

        animator.speed = 1f;
        animator.Play(poseStates[currentPose], 0, time);
        animator.Update(0f);   // apply the pose this frame
        animator.speed = 0f;   // hold it perfectly still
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