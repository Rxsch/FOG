using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

/// <summary>
/// Aggressive "stalker" enemy for FOG.
/// Lifecycle: Dormant (invisible) -> Appearing (spawn sound) -> Roaming / Chasing / Searching -> Vanishing (vanish sound) -> Dormant ...
///
/// Behaviour:
///  - Roaming: walks in short legs in the player's general direction (with some randomness) until it sees or hears them.
///  - Chasing: runs at the player once it senses them.
///  - Searching: after losing the player it checks around the last known position, then goes back to roaming.
///  - Standing still out of sight makes it roam randomly instead of toward you, so freezing behind cover is how you hide.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(AudioSource))]
public class StalkerAI : MonoBehaviour
{
    public enum State { Dormant, Appearing, Roaming, Chasing, Searching, Vanishing }

    [Header("References")]
    [Tooltip("Leave empty to find the object tagged 'Player'.")]
    public Transform player;
    [Tooltip("Used to spawn out of the player's view. Leave empty to use Camera.main.")]
    public Camera playerCamera;
    [Tooltip("Child object holding the monster's mesh and colliders. It is switched off while the monster is gone.")]
    public GameObject body;
    [Tooltip("Optional.")]
    public Animator animator;
    [Tooltip("Float parameter set to the agent's speed. Leave empty to skip.")]
    public string speedParam = "Speed";

    [Header("Debug")]
    [Tooltip("Print what the monster is doing to the Console.")]
    public bool debugLogs = true;

    [Header("Spawn Timing (seconds)")]
    [Tooltip("Random wait between vanishing and the next appearance (min, max).")]
    public Vector2 spawnDelayRange = new Vector2(30f, 90f);
    [Tooltip("Random wait before the very first appearance (min, max).")]
    public Vector2 firstSpawnDelayRange = new Vector2(20f, 40f);

    [Header("Spawn Placement")]
    public float minSpawnDistance = 12f;
    public float maxSpawnDistance = 25f;
    [Tooltip("Try to spawn where the player's camera can't see it.")]
    public bool preferSpawnOutOfView = true;
    [Tooltip("Max height difference (m) between the spawn point and the player's floor. Keep it below the height of one storey so it always spawns on the player's floor.")]
    public float maxFloorHeightDifference = 1.5f;
    public int spawnAttempts = 30;

    [Header("Active Time (seconds)")]
    [Tooltip("How long it hunts before vanishing (min, max).")]
    public Vector2 activeTimeRange = new Vector2(20f, 40f);

    [Header("Movement")]
    [Tooltip("Speed while wandering toward the player.")]
    public float roamSpeed = 2f;
    [Tooltip("Speed while checking around where it lost the player.")]
    public float searchSpeed = 2.5f;
    [Tooltip("Speed once it has seen or heard the player.")]
    public float chaseSpeed = 4.5f;
    [Tooltip("How long it stands still on appearing while the spawn sound plays.")]
    public float appearPause = 1.2f;
    [Tooltip("Picks its next roam/search point when this close to the current one, so it keeps moving without stopping.")]
    public float arriveDistance = 1.5f;
    [Tooltip("Distance at which the player counts as caught.")]
    public float catchDistance = 1.5f;
    [Tooltip("Sanity the player loses when caught. Needs PlayerSanity on the player.")]
    public float sanityDamage = 25f;

    [Header("Sanity Aggression")]
    [Tooltip("Lower player sanity = shorter waits between appearances and faster movement.")]
    public bool scaleWithSanity = true;
    [Tooltip("Spawn waits are multiplied by this at 0 sanity (full sanity = x1). 0.35 = waits are about a third as long.")]
    [Range(0.1f, 1f)] public float spawnDelayMultiplierAtZero = 0.35f;
    [Tooltip("Movement speeds are multiplied by this at 0 sanity (full sanity = x1). 1.3 = 30% faster.")]
    [Range(1f, 2f)] public float speedMultiplierAtZero = 1.3f;
    [Tooltip("Also speed up the animations so the feet keep up with the faster movement.")]
    public bool scaleAnimationSpeed = true;

    [Header("Senses")]
    public float sightRange = 30f;
    [Range(0f, 360f)] public float sightAngle = 140f;
    public float eyeHeight = 1.6f;
    [Tooltip("Layers that block sight (walls, props). Exclude the monster's own layer.")]
    public LayerMask sightBlockers = ~0;
    [Tooltip("After losing sight it still 'sees which way you went' for this long.")]
    public float pursuitMemory = 1f;
    public float hearingRadius = 12f;
    [Tooltip("Player moving faster than this (m/s) makes noise. Set it just above walk speed so only sprinting is heard.")]
    public float noiseSpeedThreshold = 4.5f;
    [Tooltip("Always senses the player inside this radius.")]
    public float closeSenseRadius = 2.5f;
    [Tooltip("Player moving slower than this (m/s) counts as standing still: out of sight and still = hidden.")]
    public float stillSpeedThreshold = 0.3f;

    [Header("Roaming")]
    [Tooltip("How far it walks before picking its next wander point.")]
    public float roamStepDistance = 6f;
    [Tooltip("How far (degrees) each step can drift from the player's direction. 0 = straight at you, 90 = very loose.")]
    [Range(0f, 180f)] public float roamAngle = 50f;

    [Header("Searching")]
    [Tooltip("How long it searches around the last known position before going back to roaming.")]
    public float searchDuration = 6f;
    public float searchWanderRadius = 6f;

    [Header("Audio")]
    public AudioClip spawnClip;
    public AudioClip vanishClip;
    [Tooltip("Optional looping source (footsteps, breathing) played while it hunts.")]
    public AudioSource huntLoopSource;
    [Tooltip("How long after the vanish sound starts the body disappears.")]
    public float vanishDelay = 0.4f;

    [Header("Events")]
    public UnityEvent onAppear;
    public UnityEvent onPlayerCaught;
    public UnityEvent onVanish;

    public State CurrentState => state;

    NavMeshAgent agent;
    AudioSource audioSource;
    PlayerSanity playerSanity;
    State state = State.Dormant;

    float activeUntil;
    float lastSeenTime = -999f;
    Vector3 lastKnownPos;
    Vector3 searchCenter;
    float searchEndTime;

    Vector3 lastPlayerPos;
    float playerSpeed;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        audioSource = GetComponent<AudioSource>();
        agent.autoBraking = false; // don't slow down before each point, so it never drops to idle mid-search
    }

    void Start()
    {
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }
        if (playerCamera == null) playerCamera = Camera.main;
        if (player != null)
        {
            lastPlayerPos = player.position;
            playerSanity = player.GetComponentInParent<PlayerSanity>();
            if (playerSanity == null) playerSanity = player.GetComponentInChildren<PlayerSanity>();
        }
        else Debug.LogError("[StalkerAI] No player found. Tag your player object 'Player' or drag it into the Player slot.", this);
        if (body == null) Debug.LogWarning("[StalkerAI] Body slot is empty, so the monster will never be visible.", this);
        Log("Started. First appearance in " + firstSpawnDelayRange.x + "-" + firstSpawnDelayRange.y + " seconds.");

        SetPresent(false);
        StartCoroutine(Lifecycle());
    }

    // ---------------------------------------------------------------- Lifecycle

    IEnumerator Lifecycle()
    {
        bool first = true;
        while (true)
        {
            state = State.Dormant;
            Vector2 delay = first ? firstSpawnDelayRange : spawnDelayRange;
            first = false;
            float wait = Random.Range(delay.x, delay.y) * SpawnDelayMultiplier();
            Log("Next appearance in " + wait.ToString("0.0") + "s (aggression " + Aggression().ToString("0.00") + ")");
            yield return new WaitForSeconds(wait);

            Vector3 spawnPos;
            Log("Looking for a spawn point...");
            while (!TryFindSpawnPoint(out spawnPos))
            {
                Log("No valid spawn point found. Retrying in 2 seconds.");
                yield return new WaitForSeconds(2f); // no valid spot right now, retry shortly
            }
            Log("Appearing at " + spawnPos);

            Appear(spawnPos);
            yield return new WaitForSeconds(appearPause);

            activeUntil = Time.time + Random.Range(activeTimeRange.x, activeTimeRange.y);
            EnterRoam();

            // Update() drives the hunt; caught -> state becomes Vanishing.
            while (Time.time < activeUntil && state != State.Vanishing)
                yield return null;

            yield return Vanish();
        }
    }

    void Appear(Vector3 pos)
    {
        state = State.Appearing;
        SetPresent(true);
        agent.Warp(pos);
        agent.isStopped = true;

        if (player != null)
        {
            Vector3 look = player.position - pos;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);
        }

        if (spawnClip != null) audioSource.PlayOneShot(spawnClip);
        onAppear.Invoke();
    }

    IEnumerator Vanish()
    {
        state = State.Vanishing;
        if (agent.enabled) agent.isStopped = true;
        if (huntLoopSource != null) huntLoopSource.Stop();
        if (vanishClip != null) audioSource.PlayOneShot(vanishClip);

        yield return new WaitForSeconds(vanishDelay);

        Log("Vanished.");
        SetPresent(false);
        lastSeenTime = -999f;
        onVanish.Invoke();
    }

    void SetPresent(bool present)
    {
        if (body != null) body.SetActive(present);
        agent.enabled = present;
    }

    // ---------------------------------------------------------------- Hunting

    void Update()
    {
        TrackPlayerSpeed();

        if (state == State.Roaming || state == State.Chasing || state == State.Searching)
            TickHunt();

        if (animator != null)
        {
            // Divide by the multiplier so the blend tree still picks walk/run correctly.
            float mult = SpeedMultiplier();
            if (!string.IsNullOrEmpty(speedParam))
                animator.SetFloat(speedParam, agent.enabled ? agent.velocity.magnitude / mult : 0f);
            animator.speed = scaleAnimationSpeed ? mult : 1f;
        }
    }

    void TickHunt()
    {
        if (player == null) return;

        bool senses = CanSensePlayer();
        if (senses)
        {
            lastKnownPos = player.position;
            lastSeenTime = Time.time;
            if (state != State.Chasing) EnterChase();
        }
        else if (Time.time - lastSeenTime < pursuitMemory)
        {
            // Just lost sight: it still saw which way you turned.
            lastKnownPos = player.position;
        }

        if (state == State.Chasing)
        {
            agent.speed = chaseSpeed * SpeedMultiplier();
            agent.SetDestination(lastKnownPos);

            if (senses && Vector3.Distance(transform.position, player.position) <= catchDistance)
            {
                Log("Caught the player.");
                if (playerSanity != null) playerSanity.LoseSanity(sanityDamage);
                onPlayerCaught.Invoke();
                state = State.Vanishing; // Lifecycle picks this up and vanishes
                return;
            }

            if (!senses && ReachedDestination())
                EnterSearch(lastKnownPos);
        }
        else if (state == State.Roaming)
        {
            agent.speed = roamSpeed * SpeedMultiplier();
            if (ReachedDestination()) PickRoamPoint();
        }
        else // Searching
        {
            agent.speed = searchSpeed * SpeedMultiplier();

            if (Time.time >= searchEndTime)
            {
                EnterRoam();
            }
            else if (ReachedDestination())
            {
                Vector2 off = Random.insideUnitCircle * searchWanderRadius;
                if (NavMesh.SamplePosition(searchCenter + new Vector3(off.x, 0f, off.y), out NavMeshHit hit, 3f, NavMesh.AllAreas))
                    agent.SetDestination(hit.position);
            }
        }
    }

    void EnterRoam()
    {
        state = State.Roaming;
        agent.isStopped = false;
        if (huntLoopSource != null && !huntLoopSource.isPlaying) huntLoopSource.Play();
        PickRoamPoint();
    }

    void PickRoamPoint()
    {
        for (int i = 0; i < 6; i++)
        {
            Vector3 dir;
            // Moving player: drift toward them. Still player: wander randomly.
            if (player != null && playerSpeed > stillSpeedThreshold)
            {
                Vector3 toPlayer = player.position - transform.position;
                toPlayer.y = 0f;
                dir = Quaternion.Euler(0f, Random.Range(-roamAngle, roamAngle), 0f) * toPlayer.normalized;
            }
            else
            {
                Vector2 r = Random.insideUnitCircle.normalized;
                dir = new Vector3(r.x, 0f, r.y);
            }

            Vector3 target = transform.position + dir * roamStepDistance;
            if (NavMesh.SamplePosition(target, out NavMeshHit hit, 4f, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
                return;
            }
        }
    }

    void EnterChase()
    {
        state = State.Chasing;
        agent.isStopped = false;
        if (player != null) lastKnownPos = player.position;
        if (huntLoopSource != null && !huntLoopSource.isPlaying) huntLoopSource.Play();
    }

    void EnterSearch(Vector3 center)
    {
        state = State.Searching;
        agent.isStopped = false;
        if (NavMesh.SamplePosition(center, out NavMeshHit hit, 4f, NavMesh.AllAreas))
            center = hit.position;
        searchCenter = center;
        searchEndTime = Time.time + searchDuration;
        agent.SetDestination(center);
    }

    bool ReachedDestination()
    {
        return !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + arriveDistance;
    }

    // ---------------------------------------------------------------- Sanity aggression

    /// <summary>0 at full sanity, 1 at zero sanity.</summary>
    float Aggression()
    {
        if (!scaleWithSanity || playerSanity == null) return 0f;
        return 1f - playerSanity.Normalized;
    }

    float SpawnDelayMultiplier() => Mathf.Lerp(1f, spawnDelayMultiplierAtZero, Aggression());
    float SpeedMultiplier() => Mathf.Lerp(1f, speedMultiplierAtZero, Aggression());

    // ---------------------------------------------------------------- Senses

    bool CanSensePlayer()
    {
        float dist = Vector3.Distance(transform.position, player.position);
        if (dist <= closeSenseRadius) return true;
        if (dist <= hearingRadius && playerSpeed > noiseSpeedThreshold) return true;
        return CanSeePlayer(dist);
    }

    bool CanSeePlayer(float dist)
    {
        if (dist > sightRange) return false;

        Vector3 eye = transform.position + Vector3.up * eyeHeight;
        Vector3 target = player.position + Vector3.up * eyeHeight;
        Vector3 dir = target - eye;

        Vector3 flatDir = new Vector3(dir.x, 0f, dir.z);
        if (Vector3.Angle(transform.forward, flatDir) > sightAngle * 0.5f) return false;

        if (Physics.Raycast(eye, dir.normalized, out RaycastHit hit, dir.magnitude, sightBlockers, QueryTriggerInteraction.Ignore))
            return hit.transform == player || hit.transform.IsChildOf(player);

        return true; // nothing in the way
    }

    void TrackPlayerSpeed()
    {
        if (player == null || Time.deltaTime <= 0f) return;
        Vector3 delta = player.position - lastPlayerPos;
        delta.y = 0f;
        playerSpeed = delta.magnitude / Time.deltaTime;
        lastPlayerPos = player.position;
    }

    // ---------------------------------------------------------------- Spawning

    bool TryFindSpawnPoint(out Vector3 result)
    {
        result = Vector3.zero;
        if (player == null) return false;

        bool haveFallback = false;
        Vector3 fallback = Vector3.zero;
        NavMeshPath path = new NavMeshPath();

        if (!NavMesh.SamplePosition(player.position, out NavMeshHit playerHit, 3f, NavMesh.AllAreas))
        {
            Log("Player is not standing on the NavMesh (nothing within 3m of " + player.position + "). Is the NavMesh baked here?");
            return false;
        }
        int noNavMesh = 0, noPath = 0, inView = 0, wrongFloor = 0;

        for (int i = 0; i < spawnAttempts; i++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            float d = Random.Range(minSpawnDistance, maxSpawnDistance);
            Vector3 candidate = player.position + new Vector3(dir.x, 0f, dir.y) * d;

            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 3f, NavMesh.AllAreas)) { noNavMesh++; continue; }

            // Must be on the same floor as the player.
            if (Mathf.Abs(hit.position.y - playerHit.position.y) > maxFloorHeightDifference) { wrongFloor++; continue; }

            // Must be able to actually reach the player from here.
            if (!NavMesh.CalculatePath(hit.position, playerHit.position, NavMesh.AllAreas, path) ||
                path.status != NavMeshPathStatus.PathComplete) { noPath++; continue; }

            if (preferSpawnOutOfView && IsVisibleToPlayer(hit.position))
            {
                if (!haveFallback) { fallback = hit.position; haveFallback = true; }
                inView++;
                continue;
            }

            result = hit.position;
            return true;
        }

        if (!haveFallback)
            Log("Spawn attempts failed: " + noNavMesh + " had no NavMesh nearby, " + wrongFloor + " were on another floor, " + noPath + " couldn't reach the player.");
        result = fallback;
        return haveFallback;
    }

    bool IsVisibleToPlayer(Vector3 point)
    {
        if (playerCamera == null) return false;
        Vector3 chest = point + Vector3.up * (eyeHeight * 0.75f);
        Vector3 vp = playerCamera.WorldToViewportPoint(chest);
        if (vp.z <= 0f || vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f) return false;
        return !Physics.Linecast(playerCamera.transform.position, chest, sightBlockers, QueryTriggerInteraction.Ignore);
    }

    // ---------------------------------------------------------------- Debug

    void Log(string msg)
    {
        if (debugLogs) Debug.Log("[StalkerAI] " + msg, this);
    }

    void OnDrawGizmosSelected()
    {
        Vector3 center = player != null ? player.position : transform.position;
        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(center, minSpawnDistance);
        Gizmos.DrawWireSphere(center, maxSpawnDistance);

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, hearingRadius);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, closeSenseRadius);

        Vector3 eye = transform.position + Vector3.up * eyeHeight;
        Vector3 left = Quaternion.Euler(0f, -sightAngle * 0.5f, 0f) * transform.forward;
        Vector3 right = Quaternion.Euler(0f, sightAngle * 0.5f, 0f) * transform.forward;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(eye, eye + left * sightRange);
        Gizmos.DrawLine(eye, eye + right * sightRange);
    }
}