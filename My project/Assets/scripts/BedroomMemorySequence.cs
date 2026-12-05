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
    [SerializeField] private AudioClip horn;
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
    [SerializeField] private AudioClip oncomingEngine;
    [SerializeField] private GameObject doorHand;
    [SerializeField] private GameObject oldDoorText;
    [SerializeField] private string nextScene = "Carnival_Puzzle1";

    private const string Message =
        "You promised the kids you'd be here tonight.\n\n" +
        "They're still waiting for you.\n\n" +
        "Please, just come home safely.";

    private enum Stage { Explore, Reading, WaitingForWindow, Crash, AfterCrash, Exit, Leaving }
    private Stage stage;
    private NoteUI noteUI;
    private BedroomTrafficCarFactory carFactory;
    private Transform firstCar, secondCar;
    private AudioSource roadSound, doorSound, hornSound, firstEngine, secondEngine;
    private Vector3 windowCentre, windowInward, windowRight, crashCentre, roadDirection, roadRight;
    private float windowHalfWidth = 1.40f, windowHalfHeight = 1.08f;
    private float gazeSeconds;
    private float lane;
    private Light impactLight;
    private bool effectsPaused;
    private PauseMenu pauseMenu;
    private bool restorePauseMenu;

    private void Start()
    {
        if (playerCamera == null) playerCamera = Camera.main;
        if (doorHand != null) doorHand.SetActive(false);
        if (oldDoorText != null) oldDoorText.SetActive(false);
        if (playerCamera == null || room == null || note == null || woodenDoor == null || traffic == null)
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
        float distance = Vector3.Dot(windowCentre - traffic.RoadStart, roadDirection);
        crashCentre = traffic.RoadStart + roadDirection * Mathf.Clamp(distance, 24f,
            Vector3.Distance(traffic.RoadStart, traffic.RoadEnd) - 24f) + Vector3.up * traffic.RideHeight;
        roadSound = CreateEmitter("Memory road audio", crashCentre + Vector3.up, 17f, 90f, 0.95f);
        roadSound.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 4800f;
        hornSound = CreateEmitter("Oncoming car horn", traffic.RoadEnd, 14f, 90f, 0.85f);
        hornSound.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 3800f;
        PreloadClip(horn);
        PreloadClip(screechAndCrash);
        PreloadClip(tyreScreech);
        PreloadClip(collision);
        PreloadClip(doorKnocks);
        PreloadClip(approachEngine);
        PreloadClip(oncomingEngine);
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
            SetAudioPaused(hornSound, paused);
            SetAudioPaused(doorSound, paused);
            SetAudioPaused(firstEngine, paused);
            SetAudioPaused(secondEngine, paused);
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
            case Stage.Exit:
                if (IsLookingAt(woodenDoor.transform))
                {
                    FogFeedbackOverlay.RequestPrompt("E  OPEN DOOR", 35);
                    if (Input.GetButtonDown("Interact"))
                    {
                        stage = Stage.Leaving;
                        FogSceneTransition.LoadScene(nextScene);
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

    private IEnumerator PlayCrash()
    {
        carFactory = new BedroomTrafficCarFactory();
        firstCar = BuildCar("Memory - out of control car", 1);
        secondCar = BuildCar("Memory - oncoming car", 2);

        // Both cars enter from the exact Inspector road endpoints, in their own lanes.
        Vector3 height = Vector3.up * traffic.RideHeight;
        Vector3 aStart = traffic.RoadStart + roadRight * lane + height;
        Vector3 bStart = traffic.RoadEnd - roadRight * lane + height;
        Vector3 impactPoint = crashCentre - roadRight * lane;
        const float nose = 2.165f;
        Vector3 aHit = impactPoint - roadDirection * nose + roadRight * 0.35f;
        Vector3 bHit = impactPoint + roadDirection * nose - roadRight * 0.10f;
        Quaternion aHeading = Quaternion.LookRotation(roadDirection, Vector3.up);
        Quaternion bHeading = Quaternion.LookRotation(-roadDirection, Vector3.up);
        firstCar.SetPositionAndRotation(aStart, aHeading);
        secondCar.SetPositionAndRotation(bStart, bHeading);

        float aDistance = Vector3.Dot(aHit - aStart, roadDirection);
        float bDistance = Vector3.Dot(bStart - bHit, roadDirection);
        Vector3 aLateral = aHit - aStart - roadDirection * aDistance;
        Vector3 bLateral = bHit - bStart + roadDirection * bDistance;

        // The supplied MP3 has a quiet lead-in, then the screech, then the actual hit.
        // The separate clips remain a fallback for scenes using the previous setup.
        bool combined = screechAndCrash != null && screechAndCrash.loadState != AudioDataLoadState.Failed
            && screechAndCrash.length > 0.15f;
        float hitCue = combined
            ? Mathf.Clamp(impactCue, 0.10f, Mathf.Max(0.10f, screechAndCrash.length - 0.03f))
            : Mathf.Max(0.5f, tyreScreech != null ? tyreScreech.length : 1.85f);
        float skidCue = combined ? Mathf.Clamp(screechCue, 0f, hitCue - 0.10f) : 0f;
        float brakeDuration = hitCue - skidCue;
        const float finalSpeed = 0.43f;
        float brakeTravelTime = brakeDuration * (1f + finalSpeed) * 0.5f;
        float preBrakeTime = Mathf.Max(2.5f, Mathf.Max(aDistance, bDistance) /
            Mathf.Max(1f, approachSpeed) - brakeTravelTime);
        float soundStart = preBrakeTime - skidCue;
        if (soundStart < 0f) { preBrakeTime += -soundStart; soundStart = 0f; }
        float contactTime = preBrakeTime + brakeDuration;
        float totalTravelTime = preBrakeTime + brakeTravelTime;
        float hornStart = horn != null ? Mathf.Max(0f, preBrakeTime - horn.length + 0.45f) : 0f;

        firstEngine = StartEngine(firstCar, approachEngine, 0.96f);
        secondEngine = StartEngine(secondCar, oncomingEngine != null ? oncomingEngine : approachEngine, 1.04f);
        bool hornStarted = false;
        bool soundStarted = false;
        bool brakesOn = false;
        float elapsed = 0f;
        float previousAudioSeconds = -1f;
        float stalledAudioSeconds = 0f;

        while (elapsed < contactTime)
        {
            if (effectsPaused || Time.timeScale <= 0f)
            {
                yield return null;
                continue;
            }

            if (!hornStarted && horn != null && elapsed >= hornStart)
            {
                hornStarted = true;
                hornSound.transform.position = secondCar.position + Vector3.up * 0.65f;
                hornSound.clip = horn;
                hornSound.Play();
            }

            if (!soundStarted && elapsed >= soundStart)
            {
                // Anchor the visual timeline to the recording, including its initial silence.
                elapsed = soundStart;
                soundStarted = true;
                roadSound.clip = combined ? screechAndCrash : tyreScreech;
                roadSound.transform.position = firstCar.position + Vector3.up * 0.4f;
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
                    // If a platform temporarily cannot report the playback cursor, keep moving.
                    stalledAudioSeconds += Time.deltaTime;
                    if (stalledAudioSeconds > 0.25f) elapsed += Time.deltaTime;
                }
            }

            float current = Mathf.Min(elapsed, contactTime);
            float braking = Mathf.Clamp(current - preBrakeTime, 0f, brakeDuration);
            float brakePhase = braking / brakeDuration;
            float travelClock = Mathf.Min(current, preBrakeTime) + braking -
                (1f - finalSpeed) * braking * braking / (2f * brakeDuration);
            float progress = Mathf.Clamp01(travelClock / totalTravelTime);

            // The first car crosses into the oncoming lane only once the audible skid begins.
            // Smooth lateral velocity returns to zero before the fronts make contact.
            float swervePhase = Mathf.Clamp01(brakePhase / 0.88f);
            float swerve = Mathf.SmoothStep(0f, 1f, swervePhase);
            float lateralRate = 6f * swervePhase * (1f - swervePhase) / (brakeDuration * 0.88f);
            float aSpeed = aDistance / totalTravelTime * Mathf.Lerp(1f, finalSpeed, brakePhase);
            Vector3 heading = roadDirection * Mathf.Max(aSpeed, 0.1f) + aLateral * lateralRate;

            firstCar.SetPositionAndRotation(aStart + roadDirection * (aDistance * progress) +
                aLateral * swerve, Quaternion.LookRotation(heading, Vector3.up));
            secondCar.SetPositionAndRotation(bStart - roadDirection * (bDistance * progress) +
                bLateral * brakePhase, bHeading);

            float steering = Vector3.SignedAngle(roadDirection, heading, Vector3.up);
            carFactory.RollWheels(firstCar, aDistance * progress, Mathf.Clamp(steering, -28f, 28f));
            carFactory.RollWheels(secondCar, bDistance * progress, 0f);
            if (!brakesOn && current >= preBrakeTime)
            {
                brakesOn = true;
                carFactory.SetBrakes(firstCar, true);
                carFactory.SetBrakes(secondCar, true);
            }

            if (hornSound != null) hornSound.transform.position = secondCar.position + Vector3.up * 0.65f;
            if (soundStarted) roadSound.transform.position = firstCar.position + Vector3.up * 0.4f;
            UpdateEngine(firstEngine, firstCar, brakePhase);
            UpdateEngine(secondEngine, secondCar, brakePhase);

            if (current >= contactTime) break;
            yield return null;
            if (!effectsPaused && Time.timeScale > 0f &&
                (!combined || !soundStarted || !roadSound.isPlaying))
                elapsed += Time.deltaTime;
        }

        // At the measured impact cue, place both bumpers at their contact positions.
        firstCar.SetPositionAndRotation(aHit, aHeading);
        secondCar.SetPositionAndRotation(bHit, bHeading);
        roadSound.transform.position = impactPoint + Vector3.up * 0.75f;
        hornSound.Stop();
        if (firstEngine != null) firstEngine.Stop();
        if (secondEngine != null) secondEngine.Stop();
        if (!combined && collision != null)
        {
            roadSound.Stop();
            roadSound.clip = collision;
            roadSound.Play();
        }

        // Only these two cars get unique crumpled body meshes; ordinary traffic stays intact.
        carFactory.ApplyCrashDamage(firstCar, 0.9f, -1);
        carFactory.ApplyCrashDamage(secondCar, 0.65f, -1);
        GameObject flash = new GameObject("Impact flash");
        flash.transform.SetParent(transform);
        flash.transform.position = impactPoint + Vector3.up * 0.9f;
        impactLight = flash.AddComponent<Light>();
        impactLight.type = LightType.Point;
        impactLight.color = new Color(1f, 0.72f, 0.37f);
        impactLight.range = 12f;
        impactLight.intensity = 9f;
        float tailDuration = combined ? Mathf.Max(0f, screechAndCrash.length - hitCue)
            : collision != null ? collision.length : 0f;
        float slide = Mathf.Clamp(tailDuration * 0.85f, 0.70f, 1.45f);
        float slideElapsed = 0f;
        Vector3 aRest = aHit - roadDirection * 1.3f + roadRight * 0.95f;
        Vector3 bRest = bHit + roadDirection * 1.0f - roadRight * 0.40f;
        Quaternion aRestRotation = aHeading * Quaternion.Euler(0f, 28f, 0f);
        Quaternion bRestRotation = bHeading * Quaternion.Euler(0f, -16f, 0f);

        while (slideElapsed < slide)
        {
            if (effectsPaused || Time.timeScale <= 0f) { yield return null; continue; }
            float t = Mathf.Clamp01(slideElapsed / slide);
            float eased = 1f - (1f - t) * (1f - t);
            firstCar.SetPositionAndRotation(Vector3.Lerp(aHit, aRest, eased),
                Quaternion.Slerp(aHeading, aRestRotation, eased));
            secondCar.SetPositionAndRotation(Vector3.Lerp(bHit, bRest, eased),
                Quaternion.Slerp(bHeading, bRestRotation, eased));
            impactLight.intensity = 9f * Mathf.Clamp01(1f - slideElapsed / 0.20f);
            yield return null;
            if (!effectsPaused && Time.timeScale > 0f) slideElapsed += Time.deltaTime;
        }
        firstCar.SetPositionAndRotation(aRest, aRestRotation);
        secondCar.SetPositionAndRotation(bRest, bRestRotation);
        Destroy(flash);
        carFactory.SetBrakes(firstCar, false);
        carFactory.SetBrakes(secondCar, false);

        // Allow the entire metal/glass tail to finish before the silence and the actual door audio.
        stage = Stage.AfterCrash;
        yield return new WaitForSeconds(Mathf.Max(0f, tailDuration - slide) + 3f);
        if (doorKnocks != null)
        {
            doorSound.clip = doorKnocks;
            doorSound.Play();
            yield return new WaitForSeconds(doorKnocks.length + 0.35f);
        }
        stage = Stage.Exit;
        FogFeedbackOverlay.ShowNotice("Something is calling you.", 3f);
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
        engine.volume = Mathf.Lerp(0.24f, 0.05f, braking);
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

