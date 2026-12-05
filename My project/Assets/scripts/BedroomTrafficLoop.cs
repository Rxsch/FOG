using System.Collections.Generic;
using UnityEngine;

public class BedroomTrafficLoop : MonoBehaviour
{
    [Header("Road (world coordinates)")]
    [SerializeField] private Vector3 roadStart = new Vector3(38.670143f, 3.003113f, 161.4595f);
    [SerializeField] private Vector3 roadEnd = new Vector3(41.607147f, 3.003113f, 34.837852f);
    [SerializeField, Min(0f)] private float laneOffset = 1.25f;
    [SerializeField] private float rideHeight = 0.04f;

    [Header("Traffic")]
    [SerializeField, Range(1, 8)] private int carsPerLane = 3;
    [SerializeField, Min(0.1f)] private float speed = 10.5f;
    [SerializeField, Min(0f)] private float endPadding = 3f;
    [SerializeField] private bool headlights = true;

    [Header("Traffic audio")]
    [SerializeField] private bool trafficAudio = true;
    [SerializeField] private AudioClip[] engineLoops;
    [SerializeField, Range(0f, 1f)] private float trafficVolume = 0.32f;
    [SerializeField, Min(1f)] private float audioMinDistance = 7f;
    [SerializeField, Min(1f)] private float audioMaxDistance = 55f;
    [SerializeField, Range(500f, 6000f)] private float windowLowPass = 1450f;

    [Header("Optional replacement car prefabs (forward = +Z)")]
    [SerializeField] private GameObject[] carPrefabs;
    [SerializeField] private float prefabYawOffset;

    private readonly List<Car> cars = new List<Car>();
    private BedroomTrafficCarFactory carFactory;
    private bool audioPaused;
    private bool draining;

    public Vector3 RoadStart => roadStart;
    public Vector3 RoadEnd => roadEnd;
    public float LaneOffset => laneOffset;
    public float RideHeight => rideHeight;

    // Let ordinary cars leave the road rather than teleporting them back into view.
    public void BeginSilence() => draining = true;

    public bool IsSilent
    {
        get
        {
            if (!draining) return false;
            foreach (Car car in cars)
                if (car.root != null && car.root.gameObject.activeSelf) return false;
            return true;
        }
    }

    private class Car
    {
        public Transform root;
        public float phase;
        public float travelled;
        public int lane;
        public AudioSource audio;
        public float audioGain;
        public float lastProgress = -1f;
    }

    private void Start()
    {
        // The road, terrain, trees and street lights are authored in Bedroom itself.
        if (Vector3.Distance(roadStart, roadEnd) < 12f)
            return;

        carFactory = new BedroomTrafficCarFactory();
        int count = Mathf.Clamp(carsPerLane, 1, 8);

        for (int lane = 0; lane < 2; lane++)
        {
            for (int i = 0; i < count; i++)
            {
                int index = lane * count + i;
                GameObject root = new GameObject("Traffic Car " + (index + 1));
                root.transform.SetParent(transform, false);

                GameObject prefab = carPrefabs != null && carPrefabs.Length > 0
                    ? carPrefabs[index % carPrefabs.Length] : null;

                if (prefab != null)
                {
                    GameObject visual = Instantiate(prefab, root.transform);
                    visual.transform.localPosition = Vector3.zero;
                    visual.transform.localRotation = Quaternion.Euler(0f, prefabYawOffset, 0f);
                }
                else
                {
                    carFactory.Create(root.transform, index, headlights);
                }

                // All cars in one lane share a speed, but opposite lanes are staggered.
                float offset = (i + (lane == 0 ? 0.16f : 0.62f)) / count;
                cars.Add(new Car
                {
                    root = root.transform,
                    phase = offset,
                    lane = lane,
                    audio = CreateTrafficAudio(root.transform, index, lane),
                    audioGain = 0.90f + 0.05f * (index % 4)
                });
            }
        }

        // Position all vehicles before playing their spatial sounds.
        UpdateTraffic(0f);
        foreach (Car car in cars)
        {
            if (car.audio != null)
                car.audio.Play();
        }
        SetAudioPaused(Time.timeScale <= 0f);
    }

    private void Update()
    {
        bool paused = Time.timeScale <= 0f;
        SetAudioPaused(paused);
        if (!paused)
            UpdateTraffic(Time.deltaTime);
    }

    private AudioSource CreateTrafficAudio(Transform root, int index, int lane)
    {
        if (engineLoops == null || engineLoops.Length == 0) return null;

        AudioClip clip = null;
        for (int i = 0; i < engineLoops.Length; i++)
        {
            clip = engineLoops[(index + i) % engineLoops.Length];
            if (clip != null) break;
        }
        if (clip == null) return null;

        GameObject emitter = new GameObject("Engine and Tyres");
        emitter.transform.SetParent(root, false);
        emitter.transform.localPosition = new Vector3(0f, 0.5f, 0f);

        AudioSource source = emitter.AddComponent<AudioSource>();
        source.clip = clip;
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = Mathf.Max(1f, audioMinDistance);
        source.maxDistance = Mathf.Max(source.minDistance + 1f, audioMaxDistance);
        source.dopplerLevel = 0.85f;
        source.velocityUpdateMode = AudioVelocityUpdateMode.Dynamic;
        source.pitch = (0.94f + 0.035f * (index % 5)) * (lane == 0 ? 1f : 0.96f);
        source.priority = 160;
        source.reverbZoneMix = 0.15f;
        source.volume = 0f;

        // Different start positions keep nearby cars from repeating the same sound.
        if (clip.samples > 0)
            source.timeSamples = (int)(clip.samples * Mathf.Repeat(index * 0.381966f + 0.13f, 1f));

        AudioLowPassFilter muffler = emitter.AddComponent<AudioLowPassFilter>();
        muffler.cutoffFrequency = windowLowPass;
        muffler.lowpassResonanceQ = 1f;
        return source;
    }

    private void SetAudioPaused(bool paused)
    {
        if (audioPaused == paused) return;
        audioPaused = paused;
        foreach (Car car in cars)
        {
            if (car.audio == null || !car.root.gameObject.activeSelf) continue;
            if (paused)
                car.audio.Pause();
            else
                car.audio.UnPause();
        }
    }

    private void OnDisable()
    {
        SetAudioPaused(true);
    }

    private void UpdateTraffic(float deltaTime)
    {
        if (cars.Count == 0) return;

        Vector3 direction = roadEnd - roadStart;
        float length = direction.magnitude;
        if (length < 12f) return;
        direction /= length;

        Vector3 right = Vector3.Cross(Vector3.up, direction).normalized;
        float padding = Mathf.Min(endPadding, length * 0.2f);
        float travelLength = length - padding * 2f;

        foreach (Car car in cars)
        {
            if (!car.root.gameObject.activeSelf) continue;
            float laneSpeed = speed * (car.lane == 0 ? 1f : 0.85f);
            if (draining && car.lastProgress >= 0f && car.lastProgress + laneSpeed * deltaTime >= travelLength)
            {
                if (car.audio != null) car.audio.Stop();
                car.root.gameObject.SetActive(false);
                continue;
            }
            car.travelled = Mathf.Repeat(car.travelled + laneSpeed * deltaTime, travelLength);
            float distance = padding + Mathf.Repeat(car.phase * travelLength + car.travelled, travelLength);
            bool forward = car.lane == 0;
            Vector3 position = forward
                ? roadStart + direction * distance + right * laneOffset
                : roadEnd - direction * distance - right * laneOffset;

            car.root.SetPositionAndRotation(position + Vector3.up * rideHeight,
                Quaternion.LookRotation(forward ? direction : -direction, Vector3.up));

            float progress = distance - padding;
            if (car.audio != null)
            {
                // Fade at both ends so teleporting a vehicle cannot make its sound jump.
                float fadeDistance = Mathf.Min(10f, travelLength * 0.2f);
                float edgeDistance = Mathf.Min(progress, travelLength - progress);
                float fade = Mathf.SmoothStep(0f, 1f, edgeDistance / fadeDistance);
                bool wrapped = car.lastProgress >= 0f && progress < car.lastProgress;
                car.audio.dopplerLevel = wrapped ? 0f : 0.85f;
                car.audio.volume = trafficAudio && !wrapped
                    ? trafficVolume * car.audioGain * fade
                    : 0f;
            }
            car.lastProgress = progress;
        }
    }

    private void OnDestroy()
    {
        carFactory?.Dispose();
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 direction = roadEnd - roadStart;
        if (direction.sqrMagnitude < 0.01f) return;

        Vector3 right = Vector3.Cross(Vector3.up, direction.normalized) * laneOffset;
        Gizmos.color = new Color(0.2f, 0.9f, 1f);
        Gizmos.DrawLine(roadStart + right, roadEnd + right);
        Gizmos.DrawSphere(roadStart + right, 0.3f);
        Gizmos.color = new Color(1f, 0.65f, 0.2f);
        Gizmos.DrawLine(roadEnd - right, roadStart - right);
        Gizmos.DrawSphere(roadEnd - right, 0.3f);
    }
}
