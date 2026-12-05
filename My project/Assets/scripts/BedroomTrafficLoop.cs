using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class BedroomTrafficLoop : MonoBehaviour
{
    [Header("Road (world coordinates)")]
    [SerializeField] private Vector3 roadStart = new Vector3(38.670143f, 3.003113f, 161.4595f);
    [SerializeField] private Vector3 roadEnd = new Vector3(41.607147f, 3.003113f, 34.837852f);
    [SerializeField, Min(0f)] private float laneOffset = 1.25f;
    [SerializeField] private float rideHeight = 0.04f;
    [SerializeField] private bool loadRoadScene = true;

    [Header("Traffic")]
    [SerializeField, Range(1, 8)] private int carsPerLane = 3;
    [SerializeField, Min(0.1f)] private float speed = 10.5f;
    [SerializeField, Min(0f)] private float endPadding = 3f;
    [SerializeField] private bool headlights = true;

    [Header("Optional replacement car prefabs (forward = +Z)")]
    [SerializeField] private GameObject[] carPrefabs;
    [SerializeField] private float prefabYawOffset;

    private const string RoadScenePath = "Assets/EasyRoads3D scenes/Demo Scene.unity";
    private readonly List<Car> cars = new List<Car>();
    private BedroomTrafficCarFactory carFactory;

    private class Car
    {
        public Transform root;
        public float phase;
        public float travelled;
        public int lane;
    }

    private IEnumerator Start()
    {
        if (loadRoadScene)
        {
            Scene roadScene = SceneManager.GetSceneByPath(RoadScenePath);
            if (!roadScene.isLoaded)
            {
                int index = SceneUtility.GetBuildIndexByScenePath(RoadScenePath);
                if (index < 0)
                {
                    Debug.LogWarning("Bedroom traffic: add the EasyRoads demo scene to the build list.", this);
                    yield break;
                }

                yield return SceneManager.LoadSceneAsync(index, LoadSceneMode.Additive);
                roadScene = SceneManager.GetSceneByPath(RoadScenePath);
            }

            // Keep the Bedroom lighting; the road demo has its own directional light.
            if (roadScene.isLoaded)
            {
                foreach (GameObject root in roadScene.GetRootGameObjects())
                {
                    foreach (Light sceneLight in root.GetComponentsInChildren<Light>(true))
                    {
                        if (sceneLight.type == LightType.Directional)
                            sceneLight.enabled = false;
                    }
                }
            }
        }

        if (Vector3.Distance(roadStart, roadEnd) < 12f)
            yield break;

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
                cars.Add(new Car { root = root.transform, phase = offset, lane = lane });
            }
        }

        UpdateTraffic(0f);
    }

    private void Update()
    {
        UpdateTraffic(Time.deltaTime);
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
            float laneSpeed = speed * (car.lane == 0 ? 1f : 0.85f);
            car.travelled = Mathf.Repeat(car.travelled + laneSpeed * deltaTime, travelLength);
            float distance = padding + Mathf.Repeat(car.phase * travelLength + car.travelled, travelLength);
            bool forward = car.lane == 0;
            Vector3 position = forward
                ? roadStart + direction * distance + right * laneOffset
                : roadEnd - direction * distance - right * laneOffset;

            car.root.SetPositionAndRotation(position + Vector3.up * rideHeight,
                Quaternion.LookRotation(forward ? direction : -direction, Vector3.up));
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
