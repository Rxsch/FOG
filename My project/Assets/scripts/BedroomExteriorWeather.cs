using System.Collections;
using UnityEngine;

// The rain and mist only belong to the Bedroom exterior.
public sealed class BedroomExteriorWeather : MonoBehaviour
{
    [SerializeField] private Material rainMaterial;
    [SerializeField] private GameObject groundFogPrefab;
    [Tooltip("Optional terrain that limits the rain and post-crash fog to its X/Z footprint.")]
    [SerializeField] private Terrain weatherTerrain;
    [SerializeField, Min(0.1f)] private float fogFadeSeconds = 3f;
    [SerializeField, Range(0.02f, 0.09f)] private float finalFogDensity = 0.055f;
    [SerializeField] private Color finalFogColor = new Color(0.095f, 0.115f, 0.145f, 1f);

    [Header("Rain background audio")]
    [Tooltip("Drop your rain recording here. It loops throughout Bedroom.")]
    [SerializeField] private AudioClip rainLoop;
    [SerializeField, Range(0f, 1f)] private float rainVolume = 0.35f;
    private AudioSource rainAudio;
    private bool audioPaused;
    private float musicDuckingMultiplier = 1f;

    public AudioSource RainAudio => rainAudio;

    public void SetMusicDucking(float multiplier)
    {
        musicDuckingMultiplier = Mathf.Clamp01(multiplier);
        if (rainAudio != null) rainAudio.volume = rainVolume * musicDuckingMultiplier;
    }

    private void Start()
    {
        if (rainLoop == null) return;
        GameObject emitter = new GameObject("Rain background audio");
        emitter.transform.SetParent(transform, false);
        rainAudio = emitter.AddComponent<AudioSource>();
        rainAudio.playOnAwake = false;
        rainAudio.clip = rainLoop;
        rainAudio.loop = true;
        rainAudio.spatialBlend = 0f;
        rainAudio.volume = rainVolume * musicDuckingMultiplier;
        rainAudio.Play();
    }

    private void Update()
    {
        if (rainAudio == null) return;
        rainAudio.volume = rainVolume * musicDuckingMultiplier;
        bool paused = PauseMenu.IsPaused || Time.timeScale <= 0f;
        if (paused == audioPaused) return;
        audioPaused = paused;
        if (paused) rainAudio.Pause();
        else rainAudio.UnPause();
    }

    private Vector3 window, outward, across;
    private float ground;
    private Material rainInstance, fogInstance;
    private Texture2D dropTexture;
    private const float BankDensity = 0.075f;
    private bool initialized;
    private bool fogStarted;

    public void Initialize(Vector3 windowCentre, Vector3 exteriorDirection, float groundY)
    {
        if (initialized) return;
        initialized = true;
        window = windowCentre;
        outward = Vector3.ProjectOnPlane(exteriorDirection, Vector3.up).normalized;
        across = Vector3.Cross(Vector3.up, outward);
        ground = groundY;

        if (rainMaterial == null) return;
        rainInstance = new Material(rainMaterial) { name = "Bedroom rain (runtime)" };
        rainInstance.renderQueue = 3200;
        dropTexture = MakeDropTexture();
        rainInstance.SetTexture("_BaseMap", dropTexture);
        rainInstance.SetTexture("_MainTex", dropTexture);
        rainInstance.SetTexture("_EmissionMap", dropTexture);
        rainInstance.SetColor("_BaseColor", new Color(0.69f, 0.78f, 0.88f, 1f));
        rainInstance.SetColor("_EmissionColor", new Color(0.22f, 0.27f, 0.34f, 1f));

        // Both boxes begin outside the glass; wind moves along and away from the building.
        // A closer layer makes the rain readable through the window, even on a dark road.
        CreateRain("Rain - near window", 5.4f, 24f, 8.4f, 1600f, 0.025f, 0.045f);
        CreateRain("Rain - road and woodland", 30f, 96f, 41f, 3600f, 0.03f, 0.055f);
    }

    private static Texture2D MakeDropTexture()
    {
        const int size = 32;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Soft raindrop",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float alpha = Mathf.Pow(Mathf.Clamp01(1f - u * u - v * v), 1.6f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    private void CreateRain(string objectName, float distance, float width, float depth,
        float dropsPerSecond, float minSize, float maxSize)
    {
        const float fallHeight = 13.5f;
        const float fallSpeed = 14.5f;
        Vector3 position = window + outward * distance;
        position.y = ground + fallHeight;
        Vector3 wind = across * 1.65f + outward * 0.35f;
        float originalArea = width * depth;
        // Leave room for wind drift and stretched raindrops during their lifetime.
        if (!FitWeatherFootprint(position, ref width, ref depth, wind.magnitude * fallHeight / fallSpeed + 0.5f))
            return;
        dropsPerSecond *= width * depth / originalArea;

        GameObject layer = new GameObject(objectName);
        layer.transform.SetParent(transform, false);
        layer.transform.SetPositionAndRotation(position, Quaternion.LookRotation(outward, Vector3.up));

        ParticleSystem particles = layer.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.duration = 2f;
        main.loop = true;
        main.prewarm = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.startLifetime = fallHeight / fallSpeed;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.76f, 0.83f, 0.94f, 0.33f), new Color(0.90f, 0.95f, 1f, 0.69f));
        main.gravityModifier = 0f;
        main.maxParticles = Mathf.CeilToInt(dropsPerSecond * 1.15f);

        var shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(width, 0.04f, depth);
        var emission = particles.emission;
        emission.enabled = true;
        emission.rateOverTime = dropsPerSecond;

        var velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = wind.x;
        velocity.y = -fallSpeed;
        velocity.z = wind.z;

        ParticleSystemRenderer renderer = layer.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = rainInstance;
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 14f;
        renderer.velocityScale = 0.016f;
        renderer.cameraVelocityScale = 0f;
        renderer.maxParticleSize = 0.12f;
        renderer.sortMode = ParticleSystemSortMode.Distance;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        // Populate the rain immediately so it is already falling at the beginning.
        particles.Simulate(fallHeight / fallSpeed, true, true, true);
        particles.Play(true);
    }

    public IEnumerator FadeInFog()
    {
        if (fogStarted) yield break;
        fogStarted = true;
        CreateFogBank();

        float startDensity = RenderSettings.fogDensity;
        Color startColor = RenderSettings.fogColor;
        // With a terrain assigned, leave the scene's ambient fog untouched.
        // The post-crash effect is confined to the bounded exterior fog volume.
        if (weatherTerrain == null) RenderSettings.fog = true;
        float elapsed = 0f;
        float duration = Mathf.Max(0.1f, fogFadeSeconds);
        while (elapsed < duration)
        {
            if (!PauseMenu.IsPaused && Time.timeScale > 0f)
            {
                elapsed += Time.deltaTime;
                float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                ApplyFog(blend, startDensity, startColor);
            }
            yield return null;
        }

        ApplyFog(1f, startDensity, startColor);
    }

    private void ApplyFog(float blend, float startDensity, Color startColor)
    {
        if (weatherTerrain == null)
        {
            RenderSettings.fogDensity = Mathf.Lerp(startDensity, finalFogDensity, blend);
            RenderSettings.fogColor = Color.Lerp(startColor, finalFogColor, blend);
        }

        if (fogInstance == null) return;
        fogInstance.SetFloat("_FogDensity", BankDensity * blend);
    }

    private void CreateFogBank()
    {
        if (!initialized || groundFogPrefab == null) return;
        Vector3 position = window + outward * 26f;
        position.y = ground + 3f;
        float width = 96f;
        float depth = 42f;
        if (!FitWeatherFootprint(position, ref width, ref depth, 0f)) return;

        GameObject bank = Instantiate(groundFogPrefab, transform, false);
        bank.name = "Post-crash fog - road and trees";
        bank.transform.SetPositionAndRotation(position, Quaternion.LookRotation(outward, Vector3.up));
        // The volume is fixed in world space and starts outside the bedroom.
        bank.transform.localScale = new Vector3(width, 8f, depth);

        MeshRenderer renderer = bank.GetComponent<MeshRenderer>();
        if (renderer == null || renderer.sharedMaterial == null)
        {
            Destroy(bank);
            return;
        }

        fogInstance = new Material(renderer.sharedMaterial) { name = "Bedroom static fog (runtime)" };
        fogInstance.SetColor("_FogColor", new Color(0.22f, 0.27f, 0.34f, 1f));
        fogInstance.SetFloat("_NoiseScale", 0.16f);
        // Fade the local volume in without increasing scene-wide fog.
        fogInstance.SetFloat("_FogDensity", 0f);
        renderer.sharedMaterial = fogInstance;
    }

    // Keep a window-aligned rectangle inside the selected terrain without
    // moving it toward the bedroom or enlarging its original footprint.
    private bool FitWeatherFootprint(Vector3 centre, ref float width, ref float depth, float margin)
    {
        if (weatherTerrain == null) return true;
        if (!weatherTerrain.isActiveAndEnabled || weatherTerrain.terrainData == null) return false;

        Vector3 origin = weatherTerrain.GetPosition();
        Vector3 size = weatherTerrain.terrainData.size;
        float availableX = Mathf.Min(centre.x - origin.x, origin.x + size.x - centre.x) - margin;
        float availableZ = Mathf.Min(centre.z - origin.z, origin.z + size.z - centre.z) - margin;
        if (availableX <= 0f || availableZ <= 0f) return false;

        float halfX = (Mathf.Abs(across.x) * width + Mathf.Abs(outward.x) * depth) * 0.5f;
        float halfZ = (Mathf.Abs(across.z) * width + Mathf.Abs(outward.z) * depth) * 0.5f;
        float scale = Mathf.Min(1f, availableX / Mathf.Max(halfX, 0.001f),
            availableZ / Mathf.Max(halfZ, 0.001f));
        width *= scale;
        depth *= scale;
        return width > 0f && depth > 0f;
    }

    private void OnDestroy()
    {
        if (rainInstance != null) Destroy(rainInstance);
        if (fogInstance != null) Destroy(fogInstance);
        if (dropTexture != null) Destroy(dropTexture);
    }
}

