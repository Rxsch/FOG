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
    [SerializeField] private AudioClip tyreScreech;
    [SerializeField] private AudioClip collision;
    [SerializeField] private AudioClip doorKnocks;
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
    private AudioSource roadSound, doorSound;
    private Vector3 windowCentre, windowInward, windowRight, crashCentre, roadDirection, roadRight;
    private float windowHalfWidth = 1.40f, windowHalfHeight = 1.08f;
    private float gazeSeconds, waitingSeconds, nextHorn;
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
        roadSound.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 3800f;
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
            if (paused) { roadSound.Pause(); doorSound.Pause(); }
            else { roadSound.UnPause(); doorSound.UnPause(); }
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
                waitingSeconds += Time.deltaTime;
                if (!traffic.IsSilent)
                {
                    FogFeedbackOverlay.RequestPrompt("LOOK OUT THE WINDOW", 25);
                    return;
                }
                if (waitingSeconds >= nextHorn)
                {
                    roadSound.PlayOneShot(horn, 0.85f);
                    nextHorn = waitingSeconds + 9f;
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
        Vector3 impactPoint = crashCentre - roadRight * lane;
        Vector3 aStart = crashCentre - roadDirection * 23f + roadRight * lane;
        Vector3 bStart = impactPoint + roadDirection * 20f;
        Vector3 aHit = impactPoint - roadDirection * 2.15f;
        Vector3 bHit = impactPoint + roadDirection * 2.15f;
        Quaternion aHeading = Quaternion.LookRotation(roadDirection);
        Quaternion bHeading = Quaternion.LookRotation(-roadDirection);
        firstCar.SetPositionAndRotation(aStart, aHeading);
        secondCar.SetPositionAndRotation(bStart, bHeading);

        roadSound.PlayOneShot(tyreScreech, 1f);
        float elapsed = 0f;
        const float approach = 1.85f;
        while (elapsed < approach)
        {
            float t = Mathf.Clamp01(elapsed / approach);
            float drift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.28f, 0.86f, t));
            Vector3 a = Vector3.Lerp(aStart, aHit, t);
            a += roadRight * (2f * lane * (t - drift));
            firstCar.SetPositionAndRotation(a, aHeading * Quaternion.Euler(0f, -15f * Mathf.Sin(drift * Mathf.PI), 0f));
            secondCar.SetPositionAndRotation(Vector3.Lerp(bStart, bHit, t), bHeading);
            yield return null;
            elapsed += Time.deltaTime;
        }
        firstCar.SetPositionAndRotation(aHit, aHeading);
        secondCar.SetPositionAndRotation(bHit, bHeading);

        // Single short flash, then the wrecks skid to rest. Normal traffic never resumes.
        roadSound.PlayOneShot(collision, 1f);
        GameObject flash = new GameObject("Impact flash");
        flash.transform.SetParent(transform);
        flash.transform.position = impactPoint + Vector3.up * 0.9f;
        impactLight = flash.AddComponent<Light>();
        impactLight.type = LightType.Point;
        impactLight.color = new Color(1f, 0.72f, 0.37f);
        impactLight.range = 15f;
        impactLight.intensity = 12f;
        elapsed = 0f;
        const float slide = 0.9f;
        while (elapsed < slide)
        {
            float t = Mathf.Clamp01(elapsed / slide);
            float eased = 1f - (1f - t) * (1f - t);
            firstCar.SetPositionAndRotation(aHit - roadDirection * eased * 1.8f + roadRight * eased * 1.0f,
                aHeading * Quaternion.Euler(0f, 33f * eased, 0f));
            secondCar.SetPositionAndRotation(bHit + roadDirection * eased * 1.3f - roadRight * eased * 0.35f,
                bHeading * Quaternion.Euler(0f, -13f * eased, 0f));
            impactLight.intensity = 12f * Mathf.Clamp01(1f - elapsed / 0.24f);
            yield return null;
            elapsed += Time.deltaTime;
        }
        Destroy(flash);
        foreach (Light headlight in firstCar.GetComponentsInChildren<Light>())
            headlight.enabled = false;

        stage = Stage.AfterCrash;
        yield return new WaitForSeconds(3f);
        doorSound.PlayOneShot(doorKnocks);
        yield return new WaitForSeconds(doorKnocks.length + 0.35f);
        stage = Stage.Exit;
        FogFeedbackOverlay.ShowNotice("Something is calling you.", 3f);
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
