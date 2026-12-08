using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// This director belongs to Bedroom only. The crash is a staged memory, not a physics puzzle.
public sealed class BedroomMemorySequence : MonoBehaviour
{
    [SerializeField] private Camera playerCamera;
    [SerializeField] private Transform room;
    [SerializeField] private Transform note;
    [SerializeField] private Transform whiskyBottle;
    [SerializeField] private Vector3 whiskyFloorPosition = new Vector3(10.8f, 4.04f, 82.45f);
    [SerializeField] private Transform[] extraWhiskyBottles;
    [SerializeField] private Vector3[] extraWhiskyFloorPositions;
    [SerializeField] private Transform[] floorClutter;
    [SerializeField] private Collider woodenDoor;
    [SerializeField] private BedroomTrafficLoop traffic;
    [SerializeField] private BedroomCardiacMonitor cardiacMonitor;
    [SerializeField] private BedroomExteriorWeather weather;
    [Tooltip("Separate tyre screech recording.")]
    [SerializeField] private AudioClip tyreScreech;
    [Tooltip("Crash.mp3: final tyre squeal followed by the impact and its tail.")]
    [SerializeField] private AudioClip collision;
    [SerializeField] private AudioClip doorKnocks;

    [Header("Crash audio and timing")]
    [Tooltip("First audible squeal; skip the quiet lead-in of Screech.mp3.")]
    [SerializeField, Min(0f)] private float screechStartSeconds = 1.90f;
    [Tooltip("The loud final squeal, when the car starts its turn toward the tree.")]
    [SerializeField, Min(0f)] private float screechFinalTurnSeconds = 4.48f;
    [Tooltip("Reference end of the original tyre squeal. Keeps the existing driving timing.")]
    [SerializeField, Min(0.1f)] private float screechEndSeconds = 6.22f;
    [Tooltip("Start position in Crash.mp3, skipping its nearly silent introduction.")]
    [SerializeField, Min(0f)] private float collisionStartSeconds = 0.65f;
    [Tooltip("Position of the main boom in Crash.mp3. The bumper contacts the tree at this sample.")]
    [SerializeField, Min(0f)] private float collisionImpactSeconds = 1.80f;
    [SerializeField, Min(1f)] private float approachSpeed = 13.5f;
    [Tooltip("Approach speed multiplier. The two sound effects play at normal pitch.")]
    [SerializeField, Range(1f, 3f)] private float crashPlaybackSpeed = 2f;
    [SerializeField] private AudioClip approachEngine;
    [SerializeField, Range(40, 160)] private int crashHeartRate = 150;

    [Header("Crash steering")]
    [Tooltip("Sideways offset of the first skid curve control point, in metres.")]
    [SerializeField, Range(-8f, 8f)] private float skidDeviation = 4.5f;
    [Tooltip("How far the car sways from its lane before the screech, in metres.")]
    [SerializeField, Range(0f, 2.5f)] private float wobbleDistance = 1.2f;
    [Tooltip("Maximum body rotation from side to side during the wobble, in degrees.")]
    [SerializeField, Range(0f, 45f)] private float wobbleYaw = 21f;
    [Tooltip("Actual gameplay seconds of wobble before the final skid.")]
    [SerializeField, Range(0.5f, 8f)] private float wobbleDurationSeconds = 4.2f;

    [Header("Tree impact (existing Bedroom objects)")]
    [Tooltip("The existing tree in front of the window. Its trunk collider determines contact.")]
    [SerializeField] private Transform crashTree;
    [Tooltip("Smoke-only particle prefab, emitted from the damaged hood at the impact cue.")]
    [SerializeField] private GameObject engineSmokePrefab;
    [Header("Post-crash music")]
    [Tooltip("Optional. Starts when the outdoor fog begins to appear.")]
    [SerializeField] private AudioClip afterCrashMusic;
    [Tooltip("Start position inside the clip, in seconds (e.g. 90 = 1:30).")]
    [SerializeField, Min(0f)] private float musicStartSeconds;
    [Tooltip("End position inside the clip, in seconds. Zero plays to the end.")]
    [SerializeField, Min(0f)] private float musicEndSeconds;
    [SerializeField, Range(0f, 10f)] private float musicFadeIn = 1f;
    [SerializeField, Range(0f, 10f)] private float musicFadeOut = 1.5f;
    [SerializeField, Range(0f, 1f)] private float musicVolume = 0.35f;
    [Tooltip("Remaining volume of other sounds during music. Zero mutes them; one leaves them unchanged.")]
    [SerializeField, Range(0f, 1f)] private float otherSoundsVolumeDuringMusic = 0.25f;

    [Header("Bedroom exit")]
    [SerializeField] private GameObject doorHand;
    [SerializeField] private GameObject defaultCrosshair;
    [SerializeField] private GameObject oldDoorText;
    [SerializeField] private string nextScene = "Carnival_Combined";
    [Tooltip("Maximum distance for an aimed door interaction.")]
    [SerializeField, Min(0.5f)] private float doorReach = 3.3f;
    [Tooltip("The door also responds to E at close range, without a precise raycast.")]
    [SerializeField, Min(0.5f)] private float doorCloseReach = 1.6f;

    private const string Message =
        "You promised the kids you'd be here tonight.\n\n" +
        "They're still waiting for you.\n\n" +
        "Please, just come home safely.";

    private enum Stage { Explore, Reading, WaitingForTraffic, Crash, AfterCrash, Exit, Leaving }
    private Stage stage;
    private NoteUI noteUI;
    private Collider noteCollider;
    private const float NoteReach = 3.3f;
    private BedroomTrafficCarFactory carFactory;
    private Transform crashCar;
    private AudioSource roadSound, collisionSound, doorSound, crashEngine;
    private AudioSource afterCrashMusicSource;
    private bool afterCrashMusicPending;
    private bool musicDuckingActive;
    private float musicDuckingWeight;
    private const float AmbientRestoreSeconds = 2f;
    private readonly Dictionary<AudioSource, float> originalSoundVolumes = new Dictionary<AudioSource, float>();
    private Vector3 windowCentre, windowInward, crashCentre, roadDirection, roadRight;
    private float lane;
    private Vector3 impactHeading, impactCarPosition;
    private int impactSide = -1;
    private const float FrontBumper = 2.165f;
    // Keep the existing curve's control points independent of the new clip lengths.
    private const float SkidPathReferenceSeconds = 2.60f - 0.66f;
    private bool effectsPaused;
    private bool zoomHintDismissed;
    private bool hidDefaultCrosshair;
    private PauseMenu pauseMenu;
    private bool restorePauseMenu;

    private void Start()
    {
        if (playerCamera == null) playerCamera = Camera.main;
        if (doorHand != null) doorHand.SetActive(false);
        if (oldDoorText != null) oldDoorText.SetActive(false);
        if (playerCamera == null || room == null || note == null || woodenDoor == null || traffic == null || crashTree == null || engineSmokePrefab == null ||
            cardiacMonitor == null || weather == null)
        {
            Debug.LogError("Bedroom memory sequence is missing scene references.", this);
            enabled = false;
            return;
        }

        noteCollider = note.GetComponent<Collider>();
        FindWindow();
        PlaceBottle();
        roadDirection = (traffic.RoadEnd - traffic.RoadStart).normalized;
        roadRight = Vector3.Cross(Vector3.up, roadDirection).normalized;
        lane = traffic.LaneOffset;
        Physics.SyncTransforms();
        if (!FindTreeImpact())
        {
            Debug.LogError("The Bedroom crash tree needs a trunk collider.", this);
            enabled = false;
            return;
        }
        roadSound = CreateEmitter("Memory road audio", crashCentre + Vector3.up, 17f, 90f, 0.95f);
        roadSound.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 4800f;
        collisionSound = CreateEmitter("Memory crash audio", crashCentre + Vector3.up, 17f, 90f, 0.95f);
        collisionSound.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 4800f;
        // The note UI must exist before optional exterior effects and audio initialization.
        BuildNoteUI();
        pauseMenu = FindFirstObjectByType<PauseMenu>();
        doorSound = CreateEmitter("Wooden door knocks", woodenDoor.bounds.center, 3f, 16f, 1f);
        weather.Initialize(windowCentre, -windowInward, Mathf.Min(traffic.RoadStart.y, crashTree.position.y));
        PreloadClip(tyreScreech);
        PreloadClip(collision);
        PreloadClip(doorKnocks);
        PreloadClip(approachEngine);
        PreloadClip(afterCrashMusic);
    }

    private void FindWindow()
    {
        windowCentre = room.TransformPoint(new Vector3(0.5f, 1.48f, -3.06f));
        windowInward = room.forward;
        Bounds glass = new Bounds();
        bool found = false;
        foreach (Renderer renderer in room.GetComponentsInChildren<Renderer>(true))
        {
            if (!renderer.name.StartsWith("Window_Glass", System.StringComparison.OrdinalIgnoreCase)) continue;
            if (found) glass.Encapsulate(renderer.bounds);
            else { glass = renderer.bounds; found = true; }
        }
        if (!found) return;
        windowCentre = glass.center;
        // Discover the exterior without moving any authored notes or wall drawings.
    }

    private void PlaceBottle()
    {
        PlaceProp(whiskyBottle, whiskyFloorPosition, true);
        if (extraWhiskyBottles != null && extraWhiskyFloorPositions != null)
        {
            int count = Mathf.Min(extraWhiskyBottles.Length, extraWhiskyFloorPositions.Length);
            for (int i = 0; i < count; i++)
                PlaceProp(extraWhiskyBottles[i], extraWhiskyFloorPositions[i], true);
        }
        if (floorClutter != null)
            foreach (Transform prop in floorClutter)
                if (prop != null) PlaceProp(prop, new Vector3(prop.position.x, whiskyFloorPosition.y, prop.position.z), false);
    }

    private static void PlaceProp(Transform prop, Vector3 position, bool alignCentre)
    {
        if (prop == null) return;
        Renderer[] renderers = prop.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
        prop.position += new Vector3(alignCentre ? position.x - bounds.center.x : 0f,
            position.y - bounds.min.y, alignCentre ? position.z - bounds.center.z : 0f);
    }

    private void Update()
    {
        bool paused = Time.timeScale <= 0f || PauseMenu.IsPaused;
        if (effectsPaused != paused)
        {
            effectsPaused = paused;
            SetAudioPaused(roadSound, paused);
            SetAudioPaused(collisionSound, paused);
            SetAudioPaused(doorSound, paused);
            SetAudioPaused(crashEngine, paused);
            SetAudioPaused(afterCrashMusicSource, paused);
        }
        if (stage == Stage.Reading)
        {
            if (noteUI != null && !noteUI.IsOpen)
            {
                if (restorePauseMenu && pauseMenu != null) pauseMenu.enabled = true;
                restorePauseMenu = false;
                // Closing the message arms the memory exactly once. Looking at a
                // particular point in the window is not an additional trigger.
                zoomHintDismissed = false;
                stage = Stage.WaitingForTraffic;
                traffic.BeginSilence();
            }
            return;
        }
        if (Time.timeScale <= 0f || PauseMenu.IsPaused ||
            FogCodePanel.IsModalOpen || (noteUI != null && noteUI.IsOpen)) return;

        if (Input.GetMouseButton(1)) zoomHintDismissed = true;

        switch (stage)
        {
            case Stage.Explore:
                if (IsLookingAtNote())
                {
                    FogFeedbackOverlay.RequestPrompt("PRESS E TO READ", 35);
                    if (Input.GetKeyDown(KeyCode.E) || Input.GetButtonDown("Interact"))
                        OpenBedroomMessage();
                }
                else if (IsDoorInReach())
                    FogFeedbackOverlay.RequestPrompt("THE DOOR IS LOCKED", 30);
                break;
            case Stage.WaitingForTraffic:
                if (!zoomHintDismissed)
                    FogFeedbackOverlay.RequestPrompt("RIGHT CLICK TO ZOOM", 25);
                // Let the existing cars clear the road, then run automatically,
                // even if the player is facing away or walking toward the door.
                if (traffic.IsSilent)
                {
                    stage = Stage.Crash;
                    StartCoroutine(PlayCrash());
                }
                break;
            case Stage.Crash:
                if (!zoomHintDismissed)
                    FogFeedbackOverlay.RequestPrompt("RIGHT CLICK TO ZOOM", 25);
                if (IsDoorInReach())
                    FogFeedbackOverlay.RequestPrompt("THE DOOR IS LOCKED", 30);
                break;
            case Stage.AfterCrash:
                if (IsDoorInReach())
                    FogFeedbackOverlay.RequestPrompt("THE DOOR IS LOCKED", 30);
                break;
            case Stage.Exit:
                if (IsDoorInReach())
                {
                    FogFeedbackOverlay.RequestPrompt("E  OPEN DOOR", 90);
                    if (Input.GetKeyDown(KeyCode.E) || Input.GetButtonDown("Interact"))
                    {
                        if (Application.CanStreamedLevelBeLoaded(nextScene))
                        {
                            stage = Stage.Leaving;
                            FogSceneTransition.LoadScene(nextScene);
                        }
                        else Debug.LogError("Bedroom exit scene is missing from Build Profiles: " + nextScene, this);
                    }
                }
                break;
        }
    }

    // Run after legacy interaction scripts so the grab icon matches the actual exit state.
    private void LateUpdate()
    {
        bool showHand = stage == Stage.Exit && Time.timeScale > 0f && !PauseMenu.IsPaused &&
            !FogCodePanel.IsModalOpen &&
            (noteUI == null || !noteUI.IsOpen) && IsDoorInReach();
        if (doorHand != null && doorHand.activeSelf != showHand) doorHand.SetActive(showHand);
        if (defaultCrosshair == null) return;
        if (showHand && defaultCrosshair.activeSelf)
        {
            defaultCrosshair.SetActive(false);
            hidDefaultCrosshair = true;
        }
        else if (!showHand && hidDefaultCrosshair)
        {
            defaultCrosshair.SetActive(true);
            hidDefaultCrosshair = false;
        }
    }

    private void OpenBedroomMessage()
    {
        if (noteUI == null) BuildNoteUI();
        if (!noteUI.IsReady) return;

        noteUI.Show(Message);
        if (!noteUI.IsOpen) return;

        // Arm the sequence only after the panel really opened.
        stage = Stage.Reading;
        restorePauseMenu = pauseMenu != null && pauseMenu.enabled;
        if (restorePauseMenu) pauseMenu.enabled = false;
    }

    private bool IsLookingAtNote()
    {
        if (note == null || playerCamera == null || !note.gameObject.activeInHierarchy) return false;

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        bool hasHit = Physics.Raycast(ray, out RaycastHit hit, NoteReach,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (hasHit && (hit.transform == note || hit.transform.IsChildOf(note))) return true;

        // The paper sits on the imported room mesh. Its wall can be hit a few
        // centimetres before the paper's thin collider. Test the paper itself,
        // but never reach through furniture or a wall farther in front of it.
        if (noteCollider == null || !noteCollider.enabled ||
            !noteCollider.Raycast(ray, out RaycastHit noteHit, NoteReach)) return false;

        return !hasHit || hit.distance >= noteHit.distance ||
            (room != null && (hit.transform == room || hit.transform.IsChildOf(room)) &&
             noteHit.distance - hit.distance <= 0.25f);
    }

    private bool IsDoorInReach()
    {
        if (woodenDoor == null || playerCamera == null || !woodenDoor.enabled) return false;
        Vector3 origin = playerCamera.transform.position;
        Bounds bounds = woodenDoor.bounds;
        float distance = Vector3.Distance(origin, bounds.ClosestPoint(origin));
        if (distance <= Mathf.Min(doorCloseReach, doorReach)) return true;
        if (distance > doorReach) return false;

        // Test the door itself, not the first collider in the room. The imported
        // bedroom mesh and the old door trigger can otherwise mask this collider.
        Ray ray = new Ray(origin, playerCamera.transform.forward);
        if (woodenDoor.Raycast(ray, out RaycastHit hit, doorReach)) return true;

        // Allow aiming at the doorway instead of a particular part of the mesh.
        Vector3 towardDoor = bounds.center - origin;
        return distance <= Mathf.Min(2.4f, doorReach) &&
            Vector3.Dot(playerCamera.transform.forward, towardDoor.normalized) >= 0.5f;
    }

    // Use the existing trunk's collider, including its offset, rotation and scale.
    // The car's forward bumper (not its pivot) reaches the tree at the audio impact.
    private bool FindTreeImpact()
    {
        Collider trunk = crashTree.GetComponentInChildren<Collider>();
        if (trunk == null || !trunk.enabled || trunk.isTrigger) return false;

        Vector3 towardsTree = crashTree.position - traffic.RoadStart;
        float side = Vector3.Dot(towardsTree, roadRight) < 0f ? -1f : 1f;
        impactHeading = (roadDirection * 0.5f + roadRight * (side * 0.866f)).normalized;
        float groundY = crashTree.position.y + traffic.RideHeight;
        Vector3 trunkCentre = trunk.bounds.center;
        trunkCentre.y = Mathf.Clamp(groundY + 0.43f, trunk.bounds.min.y + 0.01f, trunk.bounds.max.y - 0.01f);

        float rayLength = trunk.bounds.extents.magnitude + 3f;
        Vector3 bumperRight = Vector3.Cross(Vector3.up, impactHeading).normalized;
        float earliest = float.PositiveInfinity;
        // Sweep across the width of the bumper, not just its centre, so the
        // rotated box collider cannot pass through the corners of the car.
        for (int i = -12; i <= 12; i++)
        {
            float offset = i * 0.06f;
            Vector3 origin = trunkCentre + bumperRight * offset - impactHeading * rayLength;
            if (!trunk.Raycast(new Ray(origin, impactHeading), out RaycastHit hit, rayLength + 0.1f)
                || hit.distance >= earliest) continue;
            earliest = hit.distance;
            crashCentre = new Vector3(hit.point.x, groundY, hit.point.z);
            impactCarPosition = crashCentre - bumperRight * offset - impactHeading * FrontBumper;
            impactSide = offset > 0f ? 1 : -1;
        }
        return !float.IsPositiveInfinity(earliest);
    }

    // A distance-sampled cubic gives a continuous skid speed even as the car turns.
    // The first tangent is the road; the last points straight into the selected trunk.
    private sealed class SkidPath
    {
        private const int Samples = 128;
        private readonly Vector3 p0, p1, p2, p3;
        private readonly float[] distances = new float[Samples + 1];

        public float Length => distances[Samples];

        public SkidPath(Vector3 start, Vector3 startControl, Vector3 endControl, Vector3 end)
        {
            p0 = start;
            p1 = startControl;
            p2 = endControl;
            p3 = end;
            Vector3 previous = p0;
            for (int i = 1; i <= Samples; i++)
            {
                Vector3 point = Point((float)i / Samples);
                distances[i] = distances[i - 1] + Vector3.Distance(previous, point);
                previous = point;
            }
        }

        private Vector3 Point(float t)
        {
            float u = 1f - t;
            return u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
        }

        public Vector3 Evaluate(float distance, out Vector3 heading)
        {
            distance = Mathf.Clamp(distance, 0f, Length);
            int low = 0, high = Samples;
            while (high - low > 1)
            {
                int mid = (low + high) / 2;
                if (distances[mid] < distance) low = mid;
                else high = mid;
            }
            float t = (low + Mathf.InverseLerp(distances[low], distances[high], distance)) / Samples;
            float u = 1f - t;
            Vector3 tangent = 3f * u * u * (p1 - p0) + 6f * u * t * (p2 - p1) + 3f * t * t * (p3 - p2);
            heading = Vector3.ProjectOnPlane(tangent, Vector3.up).normalized;
            return Point(t);
        }
    }

    private IEnumerator PlayCrash()
    {
        float playbackSpeed = Mathf.Clamp(crashPlaybackSpeed, 1f, 3f);
        roadSound.pitch = 1f;
        roadSound.loop = false;
        carFactory = new BedroomTrafficCarFactory();
        crashCar = BuildCar("Memory - car losing control", 1);

        // The only memory car spawns in its normal lane at the current Road Start.
        Vector3 start = traffic.RoadStart + roadRight * lane + Vector3.up * traffic.RideHeight;
        Quaternion roadHeading = Quaternion.LookRotation(roadDirection, Vector3.up);
        Quaternion hitHeading = Quaternion.LookRotation(impactHeading, Vector3.up);
        crashCar.SetPositionAndRotation(start, roadHeading);

        // Keep the earlier squeals and original skid timing. The final part of
        // the skid transitions into Crash.mp3, which has its own squeal and boom.
        bool hasScreech = tyreScreech != null && tyreScreech.loadState != AudioDataLoadState.Failed &&
            tyreScreech.length >= 0.25f;
        float clipLength = hasScreech ? tyreScreech.length : Mathf.Max(6.22f, screechEndSeconds);
        float startCue = Mathf.Clamp(screechStartSeconds, 0f, clipLength - 0.25f);
        float endCue = Mathf.Clamp(screechEndSeconds, startCue + 0.25f, clipLength);
        float turnCue = Mathf.Clamp(screechFinalTurnSeconds, startCue, endCue - 0.25f);
        float screechDuration = endCue - startCue;
        float brakeDuration = endCue - turnCue;
        float wobbleWithScreech = turnCue - startCue;
        int screechStartSample = hasScreech
            ? Mathf.Clamp(Mathf.RoundToInt(startCue * tyreScreech.frequency), 0, tyreScreech.samples - 1) : 0;
        bool hasCollision = collision != null && collision.loadState != AudioDataLoadState.Failed &&
            collision.frequency > 0 && collision.samples > 0;
        int impactSample = hasCollision
            ? Mathf.Clamp(Mathf.RoundToInt(collisionImpactSeconds * collision.frequency), 0, collision.samples - 1) : 0;
        // Limit the lead-in to the available driving time, preserving the authored path.
        int collisionStartSample = hasCollision
            ? Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(collisionStartSeconds,
                (float)impactSample / collision.frequency - screechDuration) * collision.frequency), 0, impactSample) : 0;
        float impactLead = hasCollision ? (float)(impactSample - collisionStartSample) / collision.frequency : 0f;
        float crossfadeDuration = Mathf.Min(0.55f, impactLead * 0.6f);
        const float roadVolume = 0.95f;
        const float finalSpeed = 0.44f;
        float brakeTravelTime = brakeDuration * (1f + finalSpeed) * 0.5f;

        // Keep the existing road start, skid geometry and tree contact. Only the
        // times along that path change to match the new sound effects.
        float longitudinal = Mathf.Max(0.1f, Vector3.Dot(impactCarPosition - start, roadDirection));
        float skidRun = Mathf.Min(approachSpeed * SkidPathReferenceSeconds * 0.62f, longitudinal * 0.78f);
        float straightDistance = longitudinal - skidRun;
        Vector3 skidStart = start + roadDirection * straightDistance;
        SkidPath skid = new SkidPath(skidStart, skidStart + roadDirection * (skidRun * 0.52f) + roadRight * skidDeviation,
            impactCarPosition - impactHeading * Mathf.Min(4.2f, skidRun * 0.4f), impactCarPosition);
        float speed = skid.Length / brakeTravelTime;
        // Allow the full authored wobble and enough approach for the first two
        // squeals. Match the approach's ending velocity to the final skid.
        float approachTravelTime = Mathf.Max(straightDistance / Mathf.Max(0.1f, Mathf.Min(speed, approachSpeed * playbackSpeed)),
            wobbleDurationSeconds + 0.25f, wobbleWithScreech + 0.05f);
        float averageApproachSpeed = straightDistance / approachTravelTime;
        float accelerationPower = Mathf.Max(3f, speed / Mathf.Max(0.001f, averageApproachSpeed));
        float approachInitialSpeed = Mathf.Max(0f,
            (averageApproachSpeed * (accelerationPower + 1f) - speed) / accelerationPower);
        float wobbleDuration = Mathf.Min(Mathf.Max(wobbleDurationSeconds, wobbleWithScreech), approachTravelTime);
        float preBrakeTime = approachTravelTime;
        float contactTime = preBrakeTime + brakeDuration;
        float soundStart = contactTime - screechDuration;
        float collisionSoundStart = contactTime - impactLead;
        int restingHeartRate = cardiacMonitor.HeartRate;

        crashEngine = StartEngine(crashCar, approachEngine, 0.96f);
        bool soundStarted = false, collisionStarted = false, followAudio = false, brakesOn = false;
        AudioSource clockSource = null;
        int clockStartSample = 0;
        float clockAnchor = 0f;
        float elapsed = 0f;
        float previousAudioSeconds = -1f, stalledAudioSeconds = 0f;
        float slipSign = Mathf.Sign(Vector3.SignedAngle(impactHeading, roadDirection, Vector3.up));

        while (true)
        {
            if (effectsPaused || Time.timeScale <= 0f)
            {
                yield return null;
                continue;
            }

            if (!soundStarted && elapsed >= soundStart)
            {
                elapsed = soundStart;
                soundStarted = true;
                roadSound.transform.position = crashCar.position + Vector3.up * 0.4f;
                if (hasScreech)
                {
                    roadSound.clip = tyreScreech;
                    roadSound.volume = roadVolume;
                    roadSound.Play();
                    roadSound.timeSamples = screechStartSample;
                    clockSource = roadSound;
                    clockStartSample = screechStartSample;
                    clockAnchor = soundStart;
                    followAudio = true;
                }
            }

            if (followAudio)
            {
                // Follow whichever clip currently drives the movement. The final
                // skid follows Crash.mp3's samples all the way to its main boom.
                float audioSeconds = Mathf.Max(0f,
                    (float)(clockSource.timeSamples - clockStartSample) / clockSource.clip.frequency);
                if (clockSource.isPlaying && audioSeconds > previousAudioSeconds + 0.001f)
                {
                    previousAudioSeconds = audioSeconds;
                    stalledAudioSeconds = 0f;
                    elapsed = Mathf.Max(elapsed, clockAnchor + audioSeconds);
                    if (clockSource == collisionSound && clockSource.timeSamples >= impactSample)
                        elapsed = contactTime;
                }
                else
                {
                    stalledAudioSeconds += Time.deltaTime;
                    if (stalledAudioSeconds > 0.25f) followAudio = false;
                }
            }

            // Begin the new clip BEFORE contact; never replay its lead-in at impact.
            if (!collisionStarted && hasCollision && impactLead > 0f && elapsed >= collisionSoundStart)
            {
                elapsed = collisionSoundStart;
                collisionStarted = true;
                collisionSound.transform.position = crashCar.position + Vector3.up * 0.4f;
                collisionSound.clip = collision;
                collisionSound.pitch = 1f;
                collisionSound.loop = false;
                collisionSound.volume = hasScreech && roadSound.isPlaying ? 0f : roadVolume;
                collisionSound.Play();
                collisionSound.timeSamples = collisionStartSample;
                clockSource = collisionSound;
                clockStartSample = collisionStartSample;
                clockAnchor = collisionSoundStart;
                previousAudioSeconds = -1f;
                stalledAudioSeconds = 0f;
                followAudio = true;
            }

            float current = Mathf.Min(elapsed, contactTime);
            if (collisionStarted)
            {
                float blend = crossfadeDuration > 0f && roadSound.isPlaying
                    ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((current - collisionSoundStart) / crossfadeDuration)) : 1f;
                collisionSound.volume = roadVolume * blend;
                roadSound.volume = roadVolume * (1f - blend);
                if (blend >= 1f && roadSound.isPlaying) roadSound.Stop();
            }
            float braking = Mathf.Clamp(current - preBrakeTime, 0f, brakeDuration);
            float phase = braking / brakeDuration;
            float distance;
            Vector3 position, tangent;
            Quaternion rotation;
            float steering = 0f;
            if (current < preBrakeTime)
            {
                float travelTime = Mathf.Clamp(current, 0f, approachTravelTime);
                float approachProgress = travelTime / approachTravelTime;
                distance = Mathf.Clamp(approachInitialSpeed * travelTime +
                    (speed - approachInitialSpeed) * approachTravelTime *
                    Mathf.Pow(approachProgress, accelerationPower + 1f) / (accelerationPower + 1f),
                    0f, straightDistance);
                position = start + roadDirection * distance;

                // Two larger steering corrections, with a smooth entry and exit.
                float wobblePhase = Mathf.Clamp01((current - preBrakeTime + wobbleDuration) / wobbleDuration);
                float envelope = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(wobblePhase / 0.18f)) *
                    Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - wobblePhase) / 0.15f));
                float wave = Mathf.Sin(wobblePhase * Mathf.PI * 4f);
                position += roadRight * (wobbleDistance * envelope * wave);
                float yaw = wobbleYaw * envelope * wave;
                rotation = Quaternion.AngleAxis(yaw, Vector3.up) * roadHeading;
                steering = Mathf.Clamp(yaw * 1.8f, -28f, 28f);
            }
            else
            {
                float skidDistance = speed * (braking - (1f - finalSpeed) * braking * braking / (2f * brakeDuration));
                position = skid.Evaluate(skidDistance, out tangent);
                distance = straightDistance + skidDistance;
                // Brief oversteer: the body slides sideways, then the nose strikes head-on.
                float slip = slipSign * 14f * Mathf.Sin(Mathf.PI * phase);
                Quaternion skidHeading = Quaternion.Slerp(roadHeading,
                    Quaternion.LookRotation(tangent, Vector3.up), Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(phase / 0.18f)));
                rotation = Quaternion.AngleAxis(slip, Vector3.up) * skidHeading;
                steering = Mathf.Clamp(-slip * 1.5f, -28f, 28f);
            }

            if (soundStarted)
            {
                // Start the heart-rate rise and brake lights at the first squeal.
                // The rate reaches 150 BPM exactly as the bumper strikes the tree.
                float panic = Mathf.InverseLerp(soundStart, contactTime, current);
                cardiacMonitor.SetHeartRate(Mathf.RoundToInt(Mathf.Lerp(restingHeartRate, crashHeartRate,
                    Mathf.SmoothStep(0f, 1f, panic))));
                if (!brakesOn)
                {
                    brakesOn = true;
                    carFactory.SetBrakes(crashCar, true);
                }
            }

            crashCar.SetPositionAndRotation(position, rotation);
            carFactory.RollWheels(crashCar, distance, steering);
            if (soundStarted) roadSound.transform.position = crashCar.position + Vector3.up * 0.4f;
            if (collisionStarted) collisionSound.transform.position = crashCar.position + Vector3.up * 0.4f;
            UpdateEngine(crashEngine, crashCar, phase);

            if (current >= contactTime) break;
            yield return null;
            if (!effectsPaused && Time.timeScale > 0f && !followAudio)
                elapsed += Time.deltaTime;
        }

        // Contact is now the boom cue inside Crash.mp3, not the start of the file.
        // Damage, smoke and 150 BPM appear on the same frame as tree contact.
        crashCar.SetPositionAndRotation(impactCarPosition, hitHeading);
        collisionSound.transform.position = crashCentre + Vector3.up * 0.75f;
        cardiacMonitor.SetHeartRate(crashHeartRate);
        if (crashEngine != null) crashEngine.Stop();
        roadSound.Stop();
        collisionSound.volume = roadVolume;
        if (hasCollision)
        {
            if (!collisionStarted || !collisionSound.isPlaying)
            {
                // Missing/stalled lead-in: still play the boom at contact.
                collisionSound.clip = collision;
                collisionSound.Play();
                collisionSound.timeSamples = impactSample;
            }
            else if (!followAudio)
            {
                // If the sample clock stalled, realign the continuing audio to contact.
                collisionSound.timeSamples = impactSample;
            }
            // Otherwise the clip is already at the boom. Let its tail play naturally.
        }

        carFactory.ApplyCrashDamage(crashCar, 0.94f, impactSide);
        StartEngineSmoke(crashCar);
        stage = Stage.AfterCrash;

        // Short compression and settle, remaining nose-first against the same tree.
        const float settleTime = 0.28f;
        float settle = 0f;
        while (settle < settleTime)
        {
            if (effectsPaused || Time.timeScale <= 0f) { yield return null; continue; }
            float t = Mathf.Clamp01(settle / settleTime);
            float compression = 0.08f * t + 0.05f * Mathf.Sin(Mathf.PI * t);
            crashCar.position = impactCarPosition + impactHeading * compression;
            yield return null;
            if (!effectsPaused && Time.timeScale > 0f) settle += Time.deltaTime;
        }
        crashCar.position = impactCarPosition + impactHeading * 0.08f;
        carFactory.SetBrakes(crashCar, false);

        // Finish the impact before the three-second outdoor fog fade and knocks.
        // Bounded waits ensure a stalled audio source cannot keep the door locked.
        yield return WaitForAudioEnd(collisionSound, hasCollision ? collision.length + 0.5f : 0f);
        // Start the optional music alongside the fog.
        if (afterCrashMusic != null)
            StartCoroutine(PlayAfterCrashMusic());
        yield return weather.FadeInFog();

        // Only knock after the music stops and the original sound mix is fully restored.
        while (afterCrashMusicPending || effectsPaused || Time.timeScale <= 0f)
            yield return null;

        if (doorKnocks != null && doorKnocks.loadState != AudioDataLoadState.Failed)
        {
            doorSound.clip = doorKnocks;
            doorSound.loop = false;
            doorSound.Play();
            yield return WaitForAudioEnd(doorSound, doorKnocks.length + 0.5f);
        }

        // The memory director owns the exit; there is deliberately no key requirement.
        stage = Stage.Exit;
        FogFeedbackOverlay.ShowNotice("The door is unlocked.", 3f);
    }

    private IEnumerator PlayAfterCrashMusic()
    {
        afterCrashMusicPending = true;
        try
        {
            AudioClip clip = afterCrashMusic;
            if (clip == null) yield break;

            PreloadClip(clip);
            float loadWait = 0f;
            while (clip.loadState == AudioDataLoadState.Loading && loadWait < 5f)
            {
                if (!effectsPaused && Time.timeScale > 0f)
                    loadWait += Time.unscaledDeltaTime;
                yield return null;
            }
            if (clip.loadState != AudioDataLoadState.Loaded || clip.samples <= 0 || clip.frequency <= 0)
            {
                Debug.LogWarning("Post-crash music could not load; the Bedroom exit will not be blocked.", this);
                yield break;
            }

            int frequency = clip.frequency;
            float clipDuration = (float)clip.samples / frequency;
            int startSample = Mathf.Clamp(Mathf.RoundToInt(
                Mathf.Clamp(musicStartSeconds, 0f, clipDuration) * frequency), 0, clip.samples);
            int endSample = musicEndSeconds <= 0f ? clip.samples : Mathf.Clamp(Mathf.RoundToInt(
                Mathf.Clamp(musicEndSeconds, 0f, clipDuration) * frequency), 0, clip.samples);

            if (endSample <= startSample)
            {
                Debug.LogWarning("Post-crash music needs an end time after its start time.", this);
                yield break;
            }

            while (effectsPaused || Time.timeScale <= 0f)
                yield return null;

            // A dedicated 2D source keeps music independent of the crash and door effects.
            GameObject musicObject = new GameObject("Post-crash music");
            musicObject.transform.SetParent(transform, false);
            afterCrashMusicSource = musicObject.AddComponent<AudioSource>();
            afterCrashMusicSource.playOnAwake = false;
            afterCrashMusicSource.spatialBlend = 0f;
            afterCrashMusicSource.priority = 0;
            afterCrashMusicSource.loop = false;
            afterCrashMusicSource.clip = clip;
            afterCrashMusicSource.volume = musicFadeIn > 0f ? 0f : musicVolume;
            BeginMusicDucking();
            ApplyMusicDucking(musicFadeIn > 0f ? 0f : 1f);
            afterCrashMusicSource.Play();
            afterCrashMusicSource.timeSamples = startSample;

            float duration = (float)(endSample - startSample) / frequency;
            float activeSeconds = 0f;
            while (true)
            {
                if (effectsPaused || Time.timeScale <= 0f)
                {
                    yield return null;
                    continue;
                }

                int currentSample = afterCrashMusicSource.timeSamples;
                if (!afterCrashMusicSource.isPlaying || currentSample >= endSample ||
                    activeSeconds >= duration + 1f)
                    break;

                float elapsed = Mathf.Clamp((float)(currentSample - startSample) / frequency, 0f, duration);
                float remaining = duration - elapsed;
                float fadeIn = Mathf.Max(0f, musicFadeIn);
                float fadeOut = Mathf.Max(0f, musicFadeOut);
                // Scale oversized fades to fit short selected fragments.
                float fadeTotal = fadeIn + fadeOut;
                if (fadeTotal > duration)
                {
                    fadeIn *= duration / fadeTotal;
                    fadeOut *= duration / fadeTotal;
                }

                float duckWeight = fadeIn > 0f
                    ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / fadeIn)) : 1f;
                float gain = duckWeight;
                if (fadeOut > 0f)
                    gain = Mathf.Min(gain, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(remaining / fadeOut)));
                afterCrashMusicSource.volume = musicVolume * gain;
                // Keep the ambience ducked through the music's fade-out.
                ApplyMusicDucking(duckWeight);

                // Bound the wait even if an audio device or streaming clip stalls.
                activeSeconds += Time.unscaledDeltaTime;
                yield return null;
            }

            // Release the music's priority first, then bring every sound back over two seconds.
            afterCrashMusicSource.Stop();
            afterCrashMusicSource.priority = 128;
            yield return RestoreMusicDuckingGradually();
        }
        finally
        {
            if (afterCrashMusicSource != null)
            {
                afterCrashMusicSource.Stop();
                afterCrashMusicSource.priority = 128;
            }
            RestoreMusicDucking();
            // The knock coroutine stays blocked until the original mix is restored.
            afterCrashMusicPending = false;
        }
    }

    private void BeginMusicDucking()
    {
        originalSoundVolumes.Clear();
        foreach (AudioSource source in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
        {
            if (source == afterCrashMusicSource || source == doorSound ||
                source.gameObject.scene != gameObject.scene ||
                (weather != null && source == weather.RainAudio))
                continue;

            originalSoundVolumes[source] = source.volume;
        }
        musicDuckingActive = true;
    }

    private void ApplyMusicDucking(float musicGain)
    {
        if (!musicDuckingActive) return;

        musicDuckingWeight = Mathf.Clamp01(musicGain);
        float multiplier = Mathf.Lerp(1f, otherSoundsVolumeDuringMusic, musicDuckingWeight);
        foreach (var entry in originalSoundVolumes)
            if (entry.Key != null) entry.Key.volume = entry.Value * multiplier;

        // Rain has its own volume update, so apply the multiplier in its controller.
        if (weather != null) weather.SetMusicDucking(multiplier);
    }

    private IEnumerator RestoreMusicDuckingGradually()
    {
        if (!musicDuckingActive) yield break;
        float startWeight = musicDuckingWeight;
        float elapsed = 0f;
        while (elapsed < AmbientRestoreSeconds)
        {
            yield return null;
            if (effectsPaused || Time.timeScale <= 0f) continue;

            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / AmbientRestoreSeconds));
            ApplyMusicDucking(Mathf.Lerp(startWeight, 0f, progress));
        }
        RestoreMusicDucking();
    }

    private void RestoreMusicDucking()
    {
        if (!musicDuckingActive) return;
        ApplyMusicDucking(0f);
        originalSoundVolumes.Clear();
        musicDuckingActive = false;
    }

    private IEnumerator WaitForAudioEnd(AudioSource source, float maxSeconds)
    {
        float elapsed = 0f;
        while (elapsed < maxSeconds)
        {
            if (!effectsPaused && Time.timeScale > 0f)
            {
                if (source == null || !source.isPlaying) break;
                elapsed += Time.deltaTime;
            }
            yield return null;
        }
        if (source != null) source.Stop();
    }

    private void StartEngineSmoke(Transform car)
    {
        // Reuse the project's existing SmokeEffect prefab and its URP flipbook texture.
        // Configure only this runtime instance; do not edit the shared particle asset.
        GameObject smoke = Instantiate(engineSmokePrefab, car, false);
        smoke.name = "Engine smoke - damaged hood";
        smoke.transform.localPosition = new Vector3(0f, 0.94f, 1.40f);
        smoke.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        smoke.transform.localScale = Vector3.one;

        ParticleSystem particles = smoke.GetComponent<ParticleSystem>();
        if (particles == null) { Destroy(smoke); return; }
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.prewarm = false;
        main.playOnAwake = false;
        main.loop = true;
        main.useUnscaledTime = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4.6f, 6.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.70f, 1.20f);
        main.startSize3D = false;
        main.startSize = new ParticleSystem.MinMaxCurve(0.65f, 1.00f);
        main.startColor = new Color(0.76f, 0.79f, 0.83f, 0.96f);
        main.gravityModifier = -0.012f;
        main.maxParticles = 250;

        var shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 23f;
        shape.radius = 0.32f;
        shape.position = Vector3.zero;
        shape.rotation = Vector3.zero;
        shape.scale = Vector3.one;

        var emission = particles.emission;
        emission.enabled = true;
        emission.rateOverTime = 35f;
        emission.rateOverDistance = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)15) });

        var size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.72f), new Keyframe(0.35f, 1.4f), new Keyframe(1f, 2.5f)));

        var colour = particles.colorOverLifetime;
        colour.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f),
            new GradientColorKey(new Color(0.68f, 0.70f, 0.74f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.07f),
            new GradientAlphaKey(0.57f, 0.65f), new GradientAlphaKey(0f, 1f) });
        colour.color = new ParticleSystem.MinMaxGradient(fade);

        var noise = particles.noise;
        noise.enabled = true;
        noise.separateAxes = false;
        noise.strength = 0.21f;
        noise.frequency = 0.55f;
        noise.scrollSpeed = 0.28f;
        var collisionModule = particles.collision;
        collisionModule.enabled = false;
        ParticleSystemRenderer renderer = smoke.GetComponent<ParticleSystemRenderer>();
        if (renderer != null) renderer.pivot = Vector3.zero;
        particles.Play(true);
    }

    private static void PreloadClip(AudioClip clip)
    {
        if (clip != null && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
    }

    private static void SetAudioPaused(AudioSource source, bool paused)
    {
        if (source == null) return;
        if (paused) source.Pause();
        else source.UnPause();
    }

    private AudioSource StartEngine(Transform car, AudioClip clip, float pitch)
    {
        if (clip == null) return null;
        AudioSource engine = CreateEmitter(car.name + " engine", car.position + Vector3.up * 0.45f,
            7f, 62f, 0.24f);
        engine.clip = clip;
        engine.loop = true;
        engine.pitch = pitch;
        engine.priority = 150;
        engine.dopplerLevel = 0.65f;
        engine.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 2100f;
        engine.Play();
        return engine;
    }

    private static void UpdateEngine(AudioSource engine, Transform car, float braking)
    {
        if (engine == null) return;
        engine.transform.position = car.position + Vector3.up * 0.45f;
        engine.volume = 0.24f * (1f - Mathf.Clamp01(braking * 4f));
    }

    private Transform BuildCar(string objectName, int colour)
    {
        GameObject car = new GameObject(objectName);
        car.transform.SetParent(transform, false);
        carFactory.Create(car.transform, colour, true);
        return car.transform;
    }

    private AudioSource CreateEmitter(string objectName, Vector3 position, float min, float max, float volume)
    {
        GameObject emitter = new GameObject(objectName);
        emitter.transform.SetParent(transform);
        emitter.transform.position = position;
        AudioSource source = emitter.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = min;
        source.maxDistance = max;
        source.dopplerLevel = 0f;
        source.priority = 80;
        source.volume = volume;
        return source;
    }

    private void BuildNoteUI()
    {
        GameObject root = new GameObject("Bedroom message UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(transform, false);
        root.SetActive(false);
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 31990;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        GameObject panel = new GameObject("Message panel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(root.transform, false);
        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        panel.GetComponent<Image>().color = new Color(0.045f, 0.035f, 0.025f, 0.94f);
        MakeText(panel.transform, "Header", "A MESSAGE", new Vector2(0.2f, 0.76f), new Vector2(0.8f, 0.85f), 32f,
            new Color(0.72f, 0.65f, 0.53f));
        TextMeshProUGUI body = MakeText(panel.transform, "Body", Message, new Vector2(0.15f, 0.27f),
            new Vector2(0.85f, 0.73f), 40f, new Color(0.93f, 0.89f, 0.80f));
        MakeText(panel.transform, "Continue", "[ E ]   CLOSE", new Vector2(0.2f, 0.12f), new Vector2(0.8f, 0.20f), 24f,
            new Color(0.72f, 0.65f, 0.53f));
        noteUI = root.AddComponent<NoteUI>();
        noteUI.panel = panel;
        noteUI.bodyText = body;
        root.SetActive(true);
    }

    private static TextMeshProUGUI MakeText(Transform parent, string objectName, string text, Vector2 min, Vector2 max,
        float size, Color colour)
    {
        GameObject item = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
        item.transform.SetParent(parent, false);
        RectTransform rect = item.GetComponent<RectTransform>();
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        TextMeshProUGUI label = item.GetComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = size;
        label.alignment = TextAlignmentOptions.Center;
        label.color = colour;
        label.raycastTarget = false;
        return label;
    }

    private void OnDestroy()
    {
        RestoreMusicDucking();
        if (restorePauseMenu && pauseMenu != null) pauseMenu.enabled = true;
        carFactory?.Dispose();
    }
}


