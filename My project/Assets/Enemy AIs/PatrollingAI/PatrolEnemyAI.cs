using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Patrolling enemy with a vision cone.
/// Patrol -> (sees player) -> Chase -> (loses player) -> Investigate last seen spot -> Patrol
/// Requires: a baked NavMesh, a NavMeshAgent on this object, and the player tagged "Player".
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class PatrolEnemyAI : MonoBehaviour
{
    public enum State { Patrol, Chase, Investigate }

    [Header("References")]
    [Tooltip("Leave empty to auto-find the object tagged 'Player'.")]
    public Transform player;
    [Tooltip("Where the enemy 'sees' from. Use an empty child at head height. Defaults to this transform.")]
    public Transform eyes;

    public enum PatrolMode { RoamTowardPlayer, PatrolPoints }

    [Header("Patrol")]
    [Tooltip("RoamTowardPlayer: wanders toward the player's general area (no points needed).\nPatrolPoints: walks the points below.")]
    public PatrolMode patrolMode = PatrolMode.RoamTowardPlayer;
    public Transform[] patrolPoints;
    public float patrolSpeed = 2f;
    public float waitAtPointTime = 1.5f;
    public bool randomPatrolOrder = false;

    [Header("Roam Toward Player (only used in RoamTowardPlayer mode)")]
    [Tooltip("How far from the player's REAL position each guess can land. Bigger = vaguer sense of direction.")]
    public float guessRadius = 12f;
    [Tooltip("Each new guess gets this much more accurate, so the enemy slowly closes in.")]
    public float guessShrinkPerPick = 1.5f;
    [Tooltip("The guess never gets more accurate than this (so it never walks straight to the player).")]
    public float minGuessRadius = 4f;
    [Tooltip("Pick a fresh guess at least this often, even if the enemy hasn't reached the last one (the player moves).")]
    public float repickInterval = 8f;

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
    [Tooltip("How close the enemy must be to hit the player.")]
    public float attackRange = 1.8f;
    [Tooltip("Seconds between attacks. Gives the player a chance to run after the first hit.")]
    public float attackCooldown = 1.5f;
    [Tooltip("Animator that plays the attack animation. Its clip needs a 'DealHit' Animation Event on the impact frame.")]
    public Animator animator;
    public string attackTrigger = "Attack";
    [Tooltip("Float parameter set to the enemy's current movement speed (drives walking <-> run).")]
    public string speedParameter = "Speed";
    [Tooltip("Safety net: if no 'EndAttack' event fires, the enemy can move again after this many seconds.")]
    public float maxAttackDuration = 1.5f;

    [Header("Attack Sound")]
    public AudioSource audioSource;
    [Tooltip("Played when the attack animation starts. Add several to pick one at random.")]
    public AudioClip[] attackSounds;
    [Tooltip("Optional: played when the hit actually lands on the player.")]
    public AudioClip hitSound;
    [Range(0f, 1f)] public float attackVolume = 1f;
    [Tooltip("Small random pitch change so repeated swings don't sound identical.")]
    [Range(0f, 0.3f)] public float pitchVariation = 0.1f;
    [Tooltip("Turn OFF if you'd rather trigger the sound with a 'PlayAttackSound' Animation Event instead.")]
    public bool playSoundOnAttackStart = true;

    [Header("Chase Audio")]
    [Tooltip("Optional dedicated source. If empty, one is created on this enemy when chase clips are assigned.")]
    public AudioSource chaseAudioSource;
    [Tooltip("Random clips played one at a time while chasing. The current clip finishes after chase ends.")]
    public AudioClip[] chaseSounds;
    [Range(0f, 1f)] public float chaseVolume = 0.8f;
    [Range(0.1f, 3f)] public float chasePitch = 1f;
    [Range(0f, 0.3f)] public float chasePitchVariation = 0f;

    [Header("Investigate")]
    public float investigateSpeed = 3f;
    [Tooltip("How long the enemy looks around at the last seen location before giving up.")]
    public float searchDuration = 3f;
    public float lookAroundSpeed = 120f;

    [Header("Debug")]
    public bool drawGizmos = true;

    public State CurrentState { get; private set; } = State.Patrol;

    NavMeshAgent agent;
    int patrolIndex;
    float waitTimer;
    float searchTimer;
    float lastSeenTime;
    Vector3 lastSeenPosition;
    bool canSeePlayer;
    float nextAttackTime;
    bool isAttacking;
    float attackStartTime;
    float currentGuessRadius;
    float nextRoamPickTime;
    PlayerHealth playerHealth;
    bool hitThisAttack;
    int lastChaseSoundIndex = -1;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        if (eyes == null) eyes = transform;
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }
        if (player != null) playerHealth = player.GetComponentInParent<PlayerHealth>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
    }

    void Start()
    {
        EnterPatrol();
    }

    void Update()
    {
        // Safety net: never stay stuck "attacking" (e.g. if the state changed mid-swing).
        if (isAttacking && Time.time - attackStartTime >= maxAttackDuration) isAttacking = false;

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

        if (CurrentState == State.Chase && (playerHealth == null || !playerHealth.IsDead) &&
            chaseSounds != null && chaseSounds.Length > 0 &&
            (chaseAudioSource == null || !chaseAudioSource.isPlaying))
            PlayNextChaseSound();

        // Send the real movement speed to the Animator (walking below 4, run above 4).
        if (animator != null && !string.IsNullOrEmpty(speedParameter))
            animator.SetFloat(speedParameter, agent.velocity.magnitude, 0.1f, Time.deltaTime);
    }

    private void PlayNextChaseSound()
    {
        if (chaseAudioSource == null)
        {
            // Do not reuse the enemy's attack or ambience source.
            chaseAudioSource = gameObject.AddComponent<AudioSource>();
            chaseAudioSource.spatialBlend = 1f;
            chaseAudioSource.minDistance = 3f;
            chaseAudioSource.maxDistance = 25f;
        }

        chaseAudioSource.playOnAwake = false;
        chaseAudioSource.loop = false;

        int first = Random.Range(0, chaseSounds.Length);
        for (int offset = 0; offset < chaseSounds.Length; offset++)
        {
            int index = (first + offset) % chaseSounds.Length;
            if (chaseSounds[index] == null || (chaseSounds.Length > 1 && index == lastChaseSoundIndex))
                continue;

            lastChaseSoundIndex = index;
            chaseAudioSource.clip = chaseSounds[index];
            chaseAudioSource.volume = chaseVolume;
            chaseAudioSource.pitch = Mathf.Clamp(chasePitch +
                Random.Range(-chasePitchVariation, chasePitchVariation), 0.1f, 3f);
            chaseAudioSource.Play();
            return;
        }

        // A single populated clip may be the only usable choice.
        for (int i = 0; i < chaseSounds.Length; i++)
        {
            if (chaseSounds[i] == null) continue;
            lastChaseSoundIndex = i;
            chaseAudioSource.clip = chaseSounds[i];
            chaseAudioSource.volume = chaseVolume;
            chaseAudioSource.pitch = Mathf.Clamp(chasePitch +
                Random.Range(-chasePitchVariation, chasePitchVariation), 0.1f, 3f);
            chaseAudioSource.Play();
            return;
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

        if (patrolMode == PatrolMode.RoamTowardPlayer)
        {
            currentGuessRadius = guessRadius;   // start vague again after each chase
            PickRoamTarget();
            return;
        }

        if (patrolPoints != null && patrolPoints.Length > 0)
        {
            // Resume from the nearest point instead of walking back across the map.
            patrolIndex = NearestPatrolIndex();
            agent.SetDestination(patrolPoints[patrolIndex].position);
        }
    }

    void UpdatePatrol()
    {
        if (canSeePlayer) { EnterChase(); return; }

        if (patrolMode == PatrolMode.RoamTowardPlayer)
        {
            UpdateRoam();
            return;
        }

        if (patrolPoints == null || patrolPoints.Length == 0) return;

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

    void UpdateRoam()
    {
        if (Time.time >= nextRoamPickTime) { PickRoamTarget(); return; }

        if (ReachedDestination())
        {
            waitTimer += Time.deltaTime;
            if (waitTimer >= waitAtPointTime) PickRoamTarget();
        }
    }

    /// <summary>
    /// Picks a random walkable spot somewhere around the player. The enemy knows the
    /// general area, not the exact position, and the guess tightens a little each time.
    /// </summary>
    void PickRoamTarget()
    {
        waitTimer = 0f;
        if (player == null) return;

        for (int attempt = 0; attempt < 5; attempt++)
        {
            Vector2 offset = Random.insideUnitCircle * currentGuessRadius;
            Vector3 guess = player.position + new Vector3(offset.x, 0f, offset.y);

            if (NavMesh.SamplePosition(guess, out NavMeshHit hit, currentGuessRadius, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
                currentGuessRadius = Mathf.Max(minGuessRadius, currentGuessRadius - guessShrinkPerPick);
                nextRoamPickTime = Time.time + repickInterval;
                return;
            }
        }

        // Nothing walkable found near the guesses; try again shortly.
        nextRoamPickTime = Time.time + 0.5f;
    }

    int NearestPatrolIndex()
    {
        int best = 0;
        float bestDist = float.MaxValue;
        for (int i = 0; i < patrolPoints.Length; i++)
        {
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
        if (playerHealth != null && playerHealth.IsDead) { agent.isStopped = true; return; }

        // Close enough to attack?
        float distToPlayer = Vector3.Distance(transform.position, player.position);
        if (canSeePlayer && distToPlayer <= attackRange)
        {
            agent.isStopped = true;
            FacePlayer();
            if (!isAttacking && Time.time >= nextAttackTime)
                StartAttack();
            return;
        }

        // Safety net in case the EndAttack event is missing.
        if (isAttacking && Time.time - attackStartTime >= maxAttackDuration) isAttacking = false;
        if (isAttacking) return;      // finish the swing before moving again
        agent.isStopped = false;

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

    void StartAttack()
    {
        isAttacking = true;
        hitThisAttack = false;
        attackStartTime = Time.time;

        // The combined scene's imported attack clip may not carry a DealHit event.
        // A single delayed impact keeps the two-hit mechanic working either way.
        if (SceneManager.GetActiveScene().name == "Carnival_Combined")
            Invoke(nameof(DealHit), 0.5f);
        nextAttackTime = Time.time + attackCooldown;

        if (animator != null && !string.IsNullOrEmpty(attackTrigger))
            animator.SetTrigger(attackTrigger);
        else
            Debug.LogWarning("PatrolEnemyAI: No Animator assigned, so DealHit will never be called.");

        if (playSoundOnAttackStart) PlayAttackSound();
    }

    // ---------------- ANIMATION EVENTS ----------------
    // Add these as Animation Events on the attack clip. The Animator must be on the SAME
    // GameObject as this script; if it's on a child model, add EnemyAnimationEvents to that child.

    /// <summary>Animation Event: put on the impact frame of the attack clip.</summary>
    public void DealHit()
    {
        // Only land the hit if the player is still in range (they can dodge by backing off).
        if (hitThisAttack || player == null) return;
        if (Vector3.Distance(transform.position, player.position) > attackRange + 0.3f) return;
        hitThisAttack = true;

        if (playerHealth != null)
        {
            playerHealth.TakeHit();
            if (hitSound != null && audioSource != null) audioSource.PlayOneShot(hitSound, attackVolume);
        }
        else Debug.LogWarning("PatrolEnemyAI: Player has no PlayerHealth component.");
    }

    /// <summary>Animation Event (optional): put on the last frame so the enemy can move again right away.</summary>
    public void EndAttack()
    {
        isAttacking = false;
    }

    /// <summary>Plays a random attack sound. Can also be used as an Animation Event.</summary>
    public void PlayAttackSound()
    {
        if (audioSource == null || attackSounds == null || attackSounds.Length == 0) return;
        AudioClip clip = attackSounds[Random.Range(0, attackSounds.Length)];
        if (clip == null) return;
        audioSource.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        audioSource.PlayOneShot(clip, attackVolume);
    }

    void FacePlayer()
    {
        Vector3 dir = player.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) return;
        Quaternion target = Quaternion.LookRotation(dir);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, 360f * Time.deltaTime);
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

        if (Application.isPlaying && CurrentState != State.Patrol)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(lastSeenPosition, 0.4f);
        }
    }
}