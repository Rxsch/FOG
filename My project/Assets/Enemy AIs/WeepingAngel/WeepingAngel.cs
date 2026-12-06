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

    [Header("Spread Out (different paths)")]
    [Tooltip("How far (meters) to the side of the player each clown aims. 0 = everyone goes straight at the player.")]
    public float flankDistance = 5f;
    [Tooltip("When closer than this to the player, the clown stops flanking and goes straight for the catch.")]
    public float straightChaseDistance = 4f;
    [Tooltip("Every this many seconds the clown picks a new side to approach from (with some randomness).")]
    public float changeSideInterval = 5f;
    [Tooltip("Each clown gets a slightly different speed: speed +/- this amount. 0 = all the same speed.")]
    public float speedVariation = 0.5f;

    [Header("Visibility")]
    [Tooltip("ON: a clown standing behind another clown still counts as SEEN. Only walls and props can hide a clown.")]
    public bool otherClownsDontBlockView = true;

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

    // Spread-out state
    static int clownCount = 0;
    float mySpeed;
    float mySide;          // -1 = approach from the left, +1 = from the right
    float sideTimer;
    Vector3 chaseTarget;

    void Start()
    {
        // GetComponentInChildren so it works when the mesh is a child of the root (typical for rigged models)
        rend = GetComponentInChildren<Renderer>();
        if (ai == null) ai = GetComponent<NavMeshAgent>();
        if (playerCam == null) playerCam = Camera.main;
        if (animator == null) animator = GetComponentInChildren<Animator>();

        if (animator != null)
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // poses change while off-screen, so never skip updates

        // Give each clown its own speed, side and avoidance priority so they don't stack up
        mySpeed = Mathf.Max(0.5f, speed + Random.Range(-speedVariation, speedVariation));
        mySide = (clownCount % 2 == 0 ? 1f : -1f) * Random.Range(0.4f, 1f); // alternate left/right
        clownCount++;
        sideTimer = Random.Range(0f, changeSideInterval);                    // don't all switch at once
        ai.avoidancePriority = Random.Range(30, 70);                         // lets them push past each other
        ai.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;

        if (debugLogs)
        {
            Debug.Log($"[WeepingAngel] {name} Renderer: {(rend ? rend.name : "NONE")}, " +
                      $"Animator: {(animator ? animator.name : "NONE")}, " +
                      $"Controller: {(animator && animator.runtimeAnimatorController ? animator.runtimeAnimatorController.name : "NONE")}, " +
                      $"Camera: {(playerCam ? playerCam.name : "NONE")}, Speed: {mySpeed:0.0}, Side: {mySide:0.0}");
        }

        SetRandomPose();
    }

    void Update()
    {
        if (hasCaughtPlayer || FogSceneTransition.IsClownDeathTransition) return;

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
            Debug.Log(isSeen ? $"[WeepingAngel] {name}: Player is LOOKING at me" : $"[WeepingAngel] {name}: Player looked AWAY");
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
            // Chase the player, each clown along its own path
            ai.isStopped = false;
            ai.speed = mySpeed;
            ai.SetDestination(GetChaseTarget());

            // Change pose once per look-away
            unseenTimer += Time.deltaTime;
            if (seenSinceLastPoseChange && unseenTimer >= poseChangeDelay)
            {
                SetRandomPose();
                seenSinceLastPoseChange = false;
            }
        }
    }

    // Aims at a point beside the player instead of the player itself, so the clowns fan out
    // and surround the player. Close to the player they go straight in for the catch.
    Vector3 GetChaseTarget()
    {
        sideTimer += Time.deltaTime;
        if (changeSideInterval > 0f && sideTimer >= changeSideInterval)
        {
            sideTimer = 0f;
            // Usually keep the same side, sometimes switch, always a bit different
            float sign = Random.value < 0.25f ? -Mathf.Sign(mySide) : Mathf.Sign(mySide);
            mySide = sign * Random.Range(0.4f, 1f);
        }

        Vector3 fromPlayer = transform.position - player.position;
        fromPlayer.y = 0f;
        float dist = fromPlayer.magnitude;

        if (flankDistance <= 0f || dist <= straightChaseDistance || dist < 0.01f)
            return player.position;

        // Sideways direction relative to the line between player and clown
        Vector3 sideways = Vector3.Cross(Vector3.up, fromPlayer / dist);

        // Flank less as the clown gets closer, so they all converge smoothly on the player
        float fade = Mathf.Clamp01((dist - straightChaseDistance) / Mathf.Max(straightChaseDistance, 0.01f));
        Vector3 target = player.position + sideways * mySide * flankDistance * fade;

        // Make sure the point is on the NavMesh (not inside a wall); otherwise just chase the player
        if (NavMesh.SamplePosition(target, out NavMeshHit hit, flankDistance, ai.areaMask))
            return hit.position;
        return player.position;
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
            if (IsPointVisible(p))
                return true;
        }
        return false;
    }

    // True if nothing (except optionally other clowns) blocks the line from the camera to this point
    bool IsPointVisible(Vector3 point)
    {
        Vector3 origin = playerCam.transform.position;
        Vector3 dir = point - origin;
        float dist = dir.magnitude;
        if (dist < 0.01f) return true;

        RaycastHit[] hits = Physics.RaycastAll(origin, dir / dist, dist, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            // Hit this clown (or one of its child colliders): it's visible
            if (hit.transform.IsChildOf(transform))
                return true;

            // Ignore the player's own collider
            if (player != null && hit.transform.IsChildOf(player))
                continue;

            // Look "through" other clowns
            if (otherClownsDontBlockView && hit.collider.GetComponentInParent<WeepingAngel>() != null)
                continue;

            // Anything else (wall, tent, prop) blocks the view
            return false;
        }
        return true; // nothing in the way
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

        CarnivalProgressManager.RecordDeathCheckpoint();
        if (!FogSceneTransition.TryLoadClownDeath(deathSceneName))
            SceneManager.LoadScene(deathSceneName);
    }

    // Shows the catch and straight-chase distances in the Scene view when the clown is selected
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, catchDistance);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, straightChaseDistance);
    }
}