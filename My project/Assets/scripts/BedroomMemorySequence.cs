using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// This director belongs to Bedroom only. The crash is a staged memory, not a physics puzzle.
public sealed class BedroomMemorySequence : MonoBehaviour
{
    [SerializeField] private Camera playerCamera;
    [SerializeField] private Transform room;
    [SerializeField] private Transform note;
    [SerializeField] private Transform drawingOne;
    [SerializeField] private Transform drawingTwo;
    [SerializeField] private Transform whiskyBottle;
    [SerializeField] private Vector3 whiskyFloorPosition = new Vector3(10.8f, 4.04f, 82.45f);
    [SerializeField] private Collider woodenDoor;
    [SerializeField] private BedroomTrafficLoop traffic;
    [SerializeField] private BedroomCardiacMonitor cardiacMonitor;
    [SerializeField] private BedroomExteriorWeather weather;
    [Tooltip("Fallback tyre sound, used only when Screech And Crash is not assigned.")]
    [SerializeField] private AudioClip tyreScreech;
    [Tooltip("Fallback collision sound, used only when Screech And Crash is not assigned.")]
    [SerializeField] private AudioClip collision;
    [SerializeField] private AudioClip doorKnocks;

    [Header("Crash audio and timing")]
    [Tooltip("A single recording with both tyre screech and collision. Overrides the two separate clips.")]
    [SerializeField] private AudioClip screechAndCrash;
    [Tooltip("Time, in seconds, at which the tyres begin to screech in the combined recording.")]
    [SerializeField, Min(0f)] private float screechCue = 0.66f;
    [Tooltip("Time, in seconds, of the first metal/glass impact in the combined recording.")]
    [SerializeField, Min(0.1f)] private float impactCue = 2.60f;
    [SerializeField, Min(1f)] private float approachSpeed = 13.5f;
    [SerializeField] private AudioClip approachEngine;
    [SerializeField, Range(40, 160)] private int crashHeartRate = 150;
    [Header("Tree impact (existing Bedroom objects)")]
    [Tooltip("The existing tree in front of the window. Its trunk collider determines contact.")]
    [SerializeField] private Transform crashTree;
    [Tooltip("Smoke-only particle prefab, emitted from the damaged hood at the impact cue.")]
    [SerializeField] private GameObject engineSmokePrefab;
    [Header("Bedroom exit")]
    [SerializeField] private GameObject doorHand;
    [SerializeField] private GameObject oldDoorText;
    [SerializeField] private string nextScene = "Carnival_Combined";

    private const string Message =
        "You promised the kids you'd be here tonight.\n\n" +
        "They're still waiting for you.\n\n" +
        "Please, just come home safely.";

    private enum Stage { Explore, Reading, WaitingForWindow, Crash, AfterCrash, Exit, Leaving }
    private Stage stage;
    private NoteUI noteUI;
    private BedroomTrafficCarFactory carFactory;
    private Transform crashCar;
    private AudioSource roadSound, doorSound, crashEngine;
    private Vector3 windowCentre, windowInward, windowRight, crashCentre, roadDirection, roadRight;
    private float windowHalfWidth = 1.40f, windowHalfHeight = 1.08f;
    private float gazeSeconds;
    private float lane;
    private Vector3 impactHeading, impactCarPosition;
    private int impactSide = -1;
    private const float FrontBumper = 2.165f;
    private bool effectsPaused;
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

        FindWindow();
        PlaceBottle();
        roadDirection = (traffic.RoadEnd - traffic.RoadStart).normalized;
        roadRight = Vector3.Cross(Vector3.up, roadDirection).normalized;
        lane = traffic.LaneOffset;
        if (!FindTreeImpact())
        {
            Debug.LogError("The Bedroom crash tree needs a trunk collider.", this);
            enabled = false;
            return;
        }
        roadSound = CreateEmitter("Memory road audio", crashCentre + Vector3.up, 17f, 90f, 0.95f);
        roadSound.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 4800f;
        weather.Initialize(windowCentre, -windowInward, Mathf.Min(traffic.RoadStart.y, crashTree.position.y));
        PreloadClip(screechAndCrash);
        PreloadClip(tyreScreech);
        PreloadClip(collision);
        PreloadClip(doorKnocks);
        PreloadClip(approachEngine);
        doorSound = CreateEmitter("Wooden door knocks", woodenDoor.bounds.center, 3f, 16f, 1f);
        BuildNoteUI();
        pauseMenu = FindFirstObjectByType<PauseMenu>();
        StartCoroutine(OpeningHint());
    }

    private IEnumerator OpeningHint()
    {
        yield return new WaitForSeconds(2f);
        if (stage == Stage.Explore)
            FogFeedbackOverlay.ShowNotice("There is a message by the window.", 4f);
    }

    private void FindWindow()
    {
        windowCentre = room.TransformPoint(new Vector3(0.5f, 1.48f, -3.06f));
        windowInward = room.forward;
        windowRight = room.right;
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
        windowHalfWidth = Mathf.Max(0.5f, Vector3.Dot(glass.extents,
            new Vector3(Mathf.Abs(windowRight.x), 0, Mathf.Abs(windowRight.z))));
        windowHalfHeight = glass.extents.y;

        // Put the paper just inside the wall face, on the two sides of the actual imported window.
        Vector3 wall = windowCentre + windowInward * 0.245f;
        note.position = wall - windowRight * (windowHalfWidth + 0.90f) - Vector3.up * 0.12f;
        if (drawingOne != null)
            drawingOne.position = wall + windowRight * (windowHalfWidth + 0.87f) + Vector3.up * 0.35f;
        if (drawingTwo != null)
            drawingTwo.position = wall + windowRight * (windowHalfWidth + 0.86f) - Vector3.up * 0.40f;
    }

    private void PlaceBottle()
    {
        if (whiskyBottle == null) return;
        Renderer[] renderers = whiskyBottle.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
        whiskyBottle.position += new Vector3(whiskyFloorPosition.x - bounds.center.x,
            whiskyFloorPosition.y - bounds.min.y, whiskyFloorPosition.z - bounds.center.z);
    }

    private void Update()
    {
        bool paused = Time.timeScale <= 0f || PauseMenu.IsPaused;
        if (effectsPaused != paused)
        {
            effectsPaused = paused;
            SetAudioPaused(roadSound, paused);
            SetAudioPaused(doorSound, paused);
            SetAudioPaused(crashEngine, paused);
        }
        if (stage == Stage.Reading)
        {
            if (noteUI != null && !noteUI.IsOpen)
            {
                if (restorePauseMenu && pauseMenu != null) pauseMenu.enabled = true;
                restorePauseMenu = false;
                stage = Stage.WaitingForWindow;
                traffic.BeginSilence();
                FogFeedbackOverlay.ShowNotice("Something is wrong outside.", 3f);
            }
            return;
        }
        if (Time.timeScale <= 0f || PauseMenu.IsPaused || FogInventoryHUD.IsJournalOpen ||
            FogCodePanel.IsModalOpen || (noteUI != null && noteUI.IsOpen)) return;

        switch (stage)
        {
            case Stage.Explore:
                if (IsLookingAt(note))
                {
                    FogFeedbackOverlay.RequestPrompt("E  READ MESSAGE", 35);
                    if (Input.GetButtonDown("Interact"))
                    {
                        stage = Stage.Reading;
                        restorePauseMenu = pauseMenu != null && pauseMenu.enabled;
                        if (restorePauseMenu) pauseMenu.enabled = false;
                        FogInventoryHUD.RecordNote(Message);
                        noteUI.Show(Message);
                    }
                }
                else if (IsLookingAt(woodenDoor.transform))
                    FogFeedbackOverlay.RequestPrompt("THE DOOR IS LOCKED", 30);
                break;
            case Stage.WaitingForWindow:
                if (!traffic.IsSilent)
                {
                    FogFeedbackOverlay.RequestPrompt("LOOK OUT THE WINDOW", 25);
                    return;
                }
                FogFeedbackOverlay.RequestPrompt("LOOK OUT THE WINDOW", 25);
                gazeSeconds = CanSeeCrash() ? gazeSeconds + Time.deltaTime : 0f;
                if (gazeSeconds >= 0.65f)
                {
                    stage = Stage.Crash;
                    StartCoroutine(PlayCrash());
                }
                break;
            case Stage.Crash:
            case Stage.AfterCrash:
                if (IsLookingAt(woodenDoor.transform))
                    FogFeedbackOverlay.RequestPrompt("THE DOOR IS LOCKED", 30);
                break;
            case Stage.Exit:
                if (IsLookingAt(woodenDoor.transform))
                {
                    FogFeedbackOverlay.RequestPrompt("E  OPEN DOOR", 35);
                    if (Input.GetButtonDown("Interact"))
                    {
                        if (Application.CanStreamedLevelBeLoaded(nextScene))
                        {
                            stage = Stage.Leaving;
                            FogSceneTransition.LoadScene(nextScene);
                        }
                        else Debug.LogError("Bedroom exit scene is missing from Build Profiles: " + nextScene, this);
                    }
                }
                else FogFeedbackOverlay.RequestPrompt("SOMEONE IS AT THE DOOR", 20);
                break;
        }
    }

    private bool IsLookingAt(Transform target)
    {
        if (target == null) return false;
        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        return Physics.Raycast(ray, out RaycastHit hit, 3.3f, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore) &&
            (hit.transform == target || hit.transform.IsChildOf(target));
    }

    private bool CanSeeCrash()
    {
        // Require both a sightline through the glass and the impact point in the camera's view.
        Vector3 target = crashCentre + Vector3.up * 1.1f;
        Vector3 viewport = playerCamera.WorldToViewportPoint(target);
        if (viewport.z <= 0f || viewport.x < 0.14f || viewport.x > 0.86f ||
            viewport.y < 0.12f || viewport.y > 0.88f) return false;
        Vector3 eye = playerCamera.transform.position;
        Vector3 direction = (target - eye).normalized;
        Plane glass = new Plane(windowInward, windowCentre);
        if (!glass.Raycast(new Ray(eye, direction), out float distance)) return false;
        Vector3 point = eye + direction * distance - windowCentre;
        return distance < 7f && Mathf.Abs(Vector3.Dot(point, windowRight)) < windowHalfWidth + 0.12f &&
            Mathf.Abs(point.y) < windowHalfHeight + 0.12f;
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
        carFactory = new BedroomTrafficCarFactory();
        crashCar = BuildCar("Memory - car losing control", 1);

        // The only memory car spawns in its normal lane at the current Road Start.
        Vector3 start = traffic.RoadStart + roadRight * lane + Vector3.up * traffic.RideHeight;
        Quaternion roadHeading = Quaternion.LookRotation(roadDirection, Vector3.up);
        Quaternion hitHeading = Quaternion.LookRotation(impactHeading, Vector3.up);
        crashCar.SetPositionAndRotation(start, roadHeading);

        // Preserve Daniel's original MP3 cue times and fallback clips.
        bool combined = screechAndCrash != null && screechAndCrash.loadState != AudioDataLoadState.Failed
            && screechAndCrash.length > 0.15f;
        float hitCue = combined
            ? Mathf.Clamp(impactCue, 0.10f, Mathf.Max(0.10f, screechAndCrash.length - 0.03f))
            : Mathf.Max(0.5f, tyreScreech != null ? tyreScreech.length : 1.85f);
        float skidCue = combined ? Mathf.Clamp(screechCue, 0f, hitCue - 0.10f) : 0f;
        float brakeDuration = hitCue - skidCue;
        const float finalSpeed = 0.44f;
        float brakeTravelTime = brakeDuration * (1f + finalSpeed) * 0.5f;

        // Stay in the lane until the screech, then cross the road, miss the street lamp
        // and follow a curved slide to the trunk. Aim the nose into the actual collider.
        float longitudinal = Mathf.Max(0.1f, Vector3.Dot(impactCarPosition - start, roadDirection));
        float skidRun = Mathf.Min(approachSpeed * brakeDuration * 0.62f, longitudinal * 0.78f);
        float straightDistance = longitudinal - skidRun;
        Vector3 skidStart = start + roadDirection * straightDistance;
        SkidPath skid = new SkidPath(skidStart, skidStart + roadDirection * (skidRun * 0.52f),
            impactCarPosition - impactHeading * Mathf.Min(4.2f, skidRun * 0.4f), impactCarPosition);
        float speed = skid.Length / brakeTravelTime;
        float preBrakeTime = straightDistance / speed;
        float soundStart = Mathf.Max(0f, preBrakeTime - skidCue);
        float contactTime = preBrakeTime + brakeDuration;
        // Account for edited road endpoints very close to the tree: start with
        // the recording's lead-in, then begin movement instead of losing the cue.
        float approachDelay = Mathf.Max(0f, skidCue - preBrakeTime);
        preBrakeTime += approachDelay;
        contactTime += approachDelay;
        int restingHeartRate = cardiacMonitor.HeartRate;

        crashEngine = StartEngine(crashCar, approachEngine, 0.96f);
        bool soundStarted = false, brakesOn = false;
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
                // Lock the animation to the playback position, including the MP3 lead-in.
                elapsed = soundStart;
                soundStarted = true;
                roadSound.clip = combined ? screechAndCrash : tyreScreech;
                roadSound.transform.position = crashCar.position + Vector3.up * 0.4f;
                if (roadSound.clip != null) roadSound.Play();
            }

            if (combined && soundStarted && roadSound.isPlaying)
            {
                float audioSeconds = (float)roadSound.timeSamples / screechAndCrash.frequency;
                if (audioSeconds > previousAudioSeconds + 0.001f)
                {
                    previousAudioSeconds = audioSeconds;
                    stalledAudioSeconds = 0f;
                    elapsed = Mathf.Max(elapsed, soundStart + audioSeconds);
                }
                else
                {
                    stalledAudioSeconds += Time.deltaTime;
                    if (stalledAudioSeconds > 0.25f) elapsed += Time.deltaTime;
                }
            }

            float current = Mathf.Min(elapsed, contactTime);
            float braking = Mathf.Clamp(current - preBrakeTime, 0f, brakeDuration);
            float phase = braking / brakeDuration;
            float distance;
            Vector3 position, tangent;
            Quaternion rotation;
            float steering = 0f;
            if (current < preBrakeTime)
            {
                distance = Mathf.Clamp((current - approachDelay) * speed, 0f, straightDistance);
                position = start + roadDirection * distance;
                rotation = roadHeading;
            }
            else
            {
                float skidDistance = speed * (braking - (1f - finalSpeed) * braking * braking / (2f * brakeDuration));
                position = skid.Evaluate(skidDistance, out tangent);
                distance = straightDistance + skidDistance;
                // Brief oversteer: the body slides sideways, then the nose strikes head-on.
                float slip = slipSign * 14f * Mathf.Sin(Mathf.PI * phase);
                rotation = Quaternion.AngleAxis(slip, Vector3.up) * Quaternion.LookRotation(tangent, Vector3.up);
                steering = Mathf.Clamp(-slip * 1.5f, -28f, 28f);
                // The heart-rate readout and the beeps follow the same MP3 clock.
                // The rate reaches 150 BPM exactly as the bumper strikes the tree.
                int bpm = Mathf.RoundToInt(Mathf.Lerp(restingHeartRate, crashHeartRate,
                    Mathf.SmoothStep(0f, 1f, phase)));
                cardiacMonitor.SetHeartRate(bpm);
                if (!brakesOn)
                {
                    brakesOn = true;
                    carFactory.SetBrakes(crashCar, true);
                }
            }

            crashCar.SetPositionAndRotation(position, rotation);
            carFactory.RollWheels(crashCar, distance, steering);
            if (soundStarted) roadSound.transform.position = crashCar.position + Vector3.up * 0.4f;
            UpdateEngine(crashEngine, crashCar, phase);

            if (current >= contactTime) break;
            yield return null;
            if (!effectsPaused && Time.timeScale > 0f &&
                (!combined || !soundStarted || !roadSound.isPlaying))
                elapsed += Time.deltaTime;
        }

        // The audio's impact sample is the exact moment the nose meets the trunk.
        // No second car, no explosion and no post-impact spin across the road.
        crashCar.SetPositionAndRotation(impactCarPosition, hitHeading);
        roadSound.transform.position = crashCentre + Vector3.up * 0.75f;
        cardiacMonitor.SetHeartRate(crashHeartRate);
        if (crashEngine != null) crashEngine.Stop();
        if (!combined && collision != null)
        {
            roadSound.Stop();
            roadSound.clip = collision;
            roadSound.Play();
        }

        carFactory.ApplyCrashDamage(crashCar, 0.94f, impactSide);
        StartEngineSmoke(crashCar);
        float tailDuration = combined ? Mathf.Max(0f, screechAndCrash.length - hitCue)
            : collision != null ? collision.length : 0f;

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

        // Finish the metal/glass audio before the outdoor mist rolls in.
        // The door remains locked for the complete three-second fog fade and the knocks.
        stage = Stage.AfterCrash;
        yield return new WaitForSeconds(Mathf.Max(0f, tailDuration - settleTime));
        while (effectsPaused || roadSound.isPlaying) yield return null;
        yield return weather.FadeInFog();
        if (doorKnocks != null)
        {
            doorSound.clip = doorKnocks;
            doorSound.Play();
            yield return new WaitForSeconds(doorKnocks.length + 0.35f);
            while (effectsPaused || doorSound.isPlaying) yield return null;
        }

        // The memory director owns the exit; there is deliberately no key requirement.
        stage = Stage.Exit;
        FogFeedbackOverlay.ShowNotice("Something is calling you.", 3f);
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
        if (restorePauseMenu && pauseMenu != null) pauseMenu.enabled = true;
        carFactory?.Dispose();
    }
}

