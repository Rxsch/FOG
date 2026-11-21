using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class PatrolEnemyAI : MonoBehaviour
{
    public enum State { Patrol, Chase, Investigate }

    [Header("References")]
    [Tooltip("Leave empty to auto-find the object tagged 'Player'.")]
    public Transform player;
    [Tooltip("Where the enemy 'sees' from. Use an empty child at head height. Defaults to this transform.")]
    public Transform eyes;

    [Header("Patrol")]
    public Transform[] patrolPoints;
    public float patrolSpeed = 2f;
    public float waitAtPointTime = 1.5f;
    public bool randomPatrolOrder = false;
    [Tooltip("If no patrol points are set, he wanders to random spots within this distance.")]
    public float wanderRadius = 20f;

    [Header("Hunt (roam near the player)")]
    [Tooltip("If on, he always roams around the player's general area instead of using patrol points.")]
    public bool huntPlayerArea = true;
    [Tooltip("How close to the player his random spots are. Smaller = he finds you faster.")]
    public float huntRadius = 12f;
    [Tooltip("Seconds before he picks a new spot near the player, even if he hasn't reached the last one.")]
    public float huntRefreshTime = 8f;

    [Header("Vision Cone")]
    public float viewDistance = 15f;
    [Range(0f, 360f)] public float viewAngle = 90f;
    [Tooltip("Layers that block sight (walls, props). Do NOT include the player's layer.")]
    public LayerMask obstacleMask = ~0;
    [Tooltip("Height offset on the player to aim the sight ray at (chest/head).")]
    public float playerTargetHeight = 1.0f;

    [Header("Chase")]
    public float chaseSpeed = 4.5f;
    [Tooltip("Seconds the enemy keeps tracking the player's real position after losing sight (feels less robotic).")]
    public float loseSightGraceTime = 0.5f;

    [Header("Attack")]
    public float attackRange = 2f;
    [Tooltip("Seconds between attacks.")]
    public float attackCooldown = 1.5f;
    [Tooltip("How long he stands still while the attack animation plays.")]
    public float attackDuration = 1f;

    [Header("Investigate")]
    public float investigateSpeed = 3f;
    [Tooltip("How long the enemy looks around at the last seen location before giving up.")]
    public float searchDuration = 3f;
    public float lookAroundSpeed = 120f;

    [Header("Debug")]
    public bool drawGizmos = true;

    public State CurrentState { get; private set; } = State.Patrol;

    NavMeshAgent agent;
    Animator animator;
    int patrolIndex;
    float waitTimer;
    float huntTimer;
    float searchTimer;
    float lastSeenTime;
    float lastAttackTime = -999f;
    Vector3 lastSeenPosition;
    bool canSeePlayer;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();
        if (animator == null) Debug.LogWarning(name + ": no Animator found on this object or its children.");

        if (eyes == null) eyes = transform;
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
            else Debug.LogWarning(name + ": no object tagged 'Player' found.");
        }
    }

    void Start()
    {
        EnterPatrol();
    }

    void Update()
    {
        if (animator != null) animator.SetFloat("Speed", agent.velocity.magnitude);

        canSeePlayer = CheckVision();
        if (canSeePlayer)
        {
            lastSeenPosition = player.position;
            lastSeenTime = Time.time;
        }

        switch (CurrentState)
        {
            case State.Patrol:      UpdatePatrol();      break;
            case State.Chase:       UpdateChase();       break;
            case State.Investigate: UpdateInvestigate(); break;
        }
    }

    // ---------------- VISION ----------------

    bool CheckVision()
    {
        if (player == null) return false;

        Vector3 eyePos = eyes.position;
        Vector3 target = player.position + Vector3.up * playerTargetHeight;
        Vector3 toPlayer = target - eyePos;
        float distance = toPlayer.magnitude;

        // 1. Within range?
        if (distance > viewDistance) return false;

        // 2. Within the cone? (flattened so looking up/down doesn't matter)
        Vector3 flatDir = new Vector3(toPlayer.x, 0f, toPlayer.z);
        Vector3 flatForward = new Vector3(eyes.forward.x, 0f, eyes.forward.z);
        if (Vector3.Angle(flatForward, flatDir) > viewAngle * 0.5f) return false;

        // 3. Line of sight not blocked?
        if (Physics.Raycast(eyePos, toPlayer.normalized, out RaycastHit hit, distance, obstacleMask, QueryTriggerInteraction.Ignore))
        {
            // Ignore hits on the enemy's own body.
            if (hit.transform.IsChildOf(transform)) return true;
            // If the ray hits something that isn't the player, sight is blocked.
            if (!hit.transform.IsChildOf(player) && hit.transform != player) return false;
        }

        return true;
    }

    // ---------------- PATROL ----------------

    void EnterPatrol()
    {
        CurrentState = State.Patrol;
        agent.speed = patrolSpeed;
        agent.isStopped = false;
        waitTimer = 0f;
        if (huntPlayerArea && player != null)
        {
            PickHuntSpot();
        }
        else if (patrolPoints != null && patrolPoints.Length > 0)
        {
            // Resume from the nearest point instead of walking back across the map.
            patrolIndex = NearestPatrolIndex();
            agent.SetDestination(patrolPoints[patrolIndex].position);
        }
        else
        {
            agent.SetDestination(RandomNavPoint(transform.position, wanderRadius));
        }
    }

    void UpdatePatrol()
    {
        if (canSeePlayer) { EnterChase(); return; }

        // Hunt mode: keep roaming around the player's general area.
        if (huntPlayerArea && player != null)
        {
            huntTimer += Time.deltaTime;
            if (ReachedDestination())
            {
                waitTimer += Time.deltaTime;
                if (waitTimer >= waitAtPointTime) PickHuntSpot();
            }
            // The player keeps moving, so update the target every so often.
            if (huntTimer >= huntRefreshTime) PickHuntSpot();
            return;
        }

        // No patrol points set: wander around randomly instead.
        if (patrolPoints == null || patrolPoints.Length == 0)
        {
            if (ReachedDestination())
            {
                waitTimer += Time.deltaTime;
                if (waitTimer >= waitAtPointTime)
                {
                    waitTimer = 0f;
                    agent.SetDestination(RandomNavPoint(transform.position, wanderRadius));
                }
            }
            return;
        }

        if (ReachedDestination())
        {
            waitTimer += Time.deltaTime;
            if (waitTimer >= waitAtPointTime)
            {
                waitTimer = 0f;
                patrolIndex = randomPatrolOrder
                    ? Random.Range(0, patrolPoints.Length)
                    : (patrolIndex + 1) % patrolPoints.Length;
                agent.SetDestination(patrolPoints[patrolIndex].position);
            }
        }
    }

    int NearestPatrolIndex()
    {
        int best = 0;
        float bestDist = float.MaxValue;
        for (int i = 0; i < patrolPoints.Length; i++)
        {
            if (patrolPoints[i] == null) continue;
            float d = (patrolPoints[i].position - transform.position).sqrMagnitude;
            if (d < bestDist) { bestDist = d; best = i; }
        }
        return best;
    }

    // ---------------- CHASE ----------------

    void EnterChase()
    {
        CurrentState = State.Chase;
        agent.speed = chaseSpeed;
        agent.isStopped = false;
    }

    void UpdateChase()
    {
        // Still finishing an attack: stand still and wait.
        if (Time.time - lastAttackTime < attackDuration) return;
        agent.isStopped = false;

        // Close enough to the player? Attack.
        if (canSeePlayer && player != null &&
            Vector3.Distance(transform.position, player.position) <= attackRange &&
            Time.time - lastAttackTime >= attackCooldown)
        {
            Attack();
            return;
        }

        bool withinGrace = Time.time - lastSeenTime <= loseSightGraceTime;

        if (canSeePlayer || withinGrace)
        {
            // During the short grace window we still follow the real player,
            // so turning a corner doesn't instantly "lose" them.
            agent.SetDestination(canSeePlayer ? lastSeenPosition : player.position);
            if (!canSeePlayer) lastSeenPosition = player.position;
        }
        else
        {
            EnterInvestigate();
        }
    }

    void Attack()
    {
        lastAttackTime = Time.time;
        agent.isStopped = true;
        agent.velocity = Vector3.zero;

        // Turn to face the player (without tilting up or down).
        Vector3 lookTarget = new Vector3(player.position.x, transform.position.y, player.position.z);
        transform.LookAt(lookTarget);

        if (animator != null) animator.SetTrigger("Attack");

        // Later: damage the player or trigger a jumpscare here.
    }

    // ---------------- INVESTIGATE ----------------

    void EnterInvestigate()
    {
        CurrentState = State.Investigate;
        agent.speed = investigateSpeed;
        agent.isStopped = false;
        searchTimer = 0f;
        agent.SetDestination(lastSeenPosition);
    }

    void UpdateInvestigate()
    {
        if (canSeePlayer) { EnterChase(); return; }

        if (ReachedDestination())
        {
            // Look around at the last seen spot.
            transform.Rotate(0f, lookAroundSpeed * Time.deltaTime, 0f);
            searchTimer += Time.deltaTime;
            if (searchTimer >= searchDuration) EnterPatrol();
        }
    }

    // ---------------- HELPERS ----------------

    void PickHuntSpot()
    {
        waitTimer = 0f;
        huntTimer = 0f;
        // A random spot near the player, not the player's exact position,
        // so he searches the area instead of walking straight to you.
        agent.SetDestination(RandomNavPoint(player.position, huntRadius));
    }

    Vector3 RandomNavPoint(Vector3 center, float radius)
    {
        // Try a few random spots and keep the first one that's on the NavMesh.
        for (int i = 0; i < 10; i++)
        {
            Vector2 circle = Random.insideUnitCircle * radius;
            Vector3 randomSpot = center + new Vector3(circle.x, 0f, circle.y);
            if (NavMesh.SamplePosition(randomSpot, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                return hit.position;
        }
        return center;
    }

    bool ReachedDestination()
    {
        if (agent.pathPending) return false;
        return agent.remainingDistance <= Mathf.Max(agent.stoppingDistance, 0.3f);
    }

    void OnDrawGizmosSelected()
    {
        if (!drawGizmos) return;
        Transform e = eyes != null ? eyes : transform;

        Gizmos.color = Application.isPlaying && canSeePlayer ? Color.red : Color.yellow;
        Vector3 left = Quaternion.Euler(0, -viewAngle * 0.5f, 0) * e.forward;
        Vector3 right = Quaternion.Euler(0, viewAngle * 0.5f, 0) * e.forward;
        Gizmos.DrawRay(e.position, left * viewDistance);
        Gizmos.DrawRay(e.position, right * viewDistance);

        // Arc
        int segments = 20;
        Vector3 prev = e.position + left * viewDistance;
        for (int i = 1; i <= segments; i++)
        {
            float a = -viewAngle * 0.5f + viewAngle * i / segments;
            Vector3 next = e.position + (Quaternion.Euler(0, a, 0) * e.forward) * viewDistance;
            Gizmos.DrawLine(prev, next);
            prev = next;
        }

        // Attack range
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position, attackRange);

        if (Application.isPlaying && CurrentState != State.Patrol)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(lastSeenPosition, 0.4f);
        }
    }
}