using UnityEngine;

// Builds a scene-local perimeter from the actual carnival floor collider.
// The tall invisible colliders stop the player; the low, stationary fog is only visual.
[DisallowMultipleComponent]
public sealed class CarnivalBoundaryFog : MonoBehaviour
{
    [Header("Map reference")]
    [SerializeField] private Transform carnivalArea;
    [SerializeField] private GameObject fogVolumePrefab;

    [Header("Invisible collision")]
    [SerializeField, Min(0.5f)] private float edgeInset = 2f;
    [SerializeField, Min(0.25f)] private float wallThickness = 1f;
    [SerializeField, Min(3f)] private float wallHeight = 20f;

    [Header("Ground fog")]
    [SerializeField, Min(0.2f)] private float fogHeight = 1.6f;
    [SerializeField, Min(1f)] private float fogWidth = 7f;
    [SerializeField, Range(0f, 0.5f)] private float fogDensity = 0.24f;
    [SerializeField] private Color fogColor = new Color(0.14f, 0.16f, 0.19f, 0.85f);
    [SerializeField, Min(0.02f)] private float fogNoiseScale = 0.35f;

    private void Start()
    {
        MeshCollider floor = FindFloor();
        if (floor == null)
        {
            Debug.LogWarning("Carnival boundary: floor collider (SM_Floor0) not found.", this);
            return;
        }

        Physics.SyncTransforms();
        Bounds bounds = floor.bounds;
        float inset = Mathf.Min(edgeInset, Mathf.Min(bounds.extents.x, bounds.extents.z) - 1f);
        if (inset < 0.25f)
        {
            Debug.LogWarning("Carnival boundary: floor bounds are too small.", this);
            return;
        }

        float minX = bounds.min.x + inset;
        float maxX = bounds.max.x - inset;
        float minZ = bounds.min.z + inset;
        float maxZ = bounds.max.z - inset;
        float spanX = maxX - minX;
        float spanZ = maxZ - minZ;

        float bottom = bounds.min.y - 4f;
        float top = bounds.max.y + wallHeight;
        float collisionY = (bottom + top) * 0.5f;
        float collisionHeight = top - bottom;

        // Extend neighbouring colliders into each other so corners cannot be bypassed.
        CreateWall("West", new Vector3(minX, collisionY, bounds.center.z),
            new Vector3(wallThickness, collisionHeight, spanZ + wallThickness * 2f));
        CreateWall("East", new Vector3(maxX, collisionY, bounds.center.z),
            new Vector3(wallThickness, collisionHeight, spanZ + wallThickness * 2f));
        CreateWall("South", new Vector3(bounds.center.x, collisionY, minZ),
            new Vector3(spanX + wallThickness * 2f, collisionHeight, wallThickness));
        CreateWall("North", new Vector3(bounds.center.x, collisionY, maxZ),
            new Vector3(spanX + wallThickness * 2f, collisionHeight, wallThickness));

        // End each bank at the outer edge of its neighbour. Both banks share only
        // the corner square, rather than extending past it and forming a cross.
        float visualY = bounds.max.y + fogHeight * 0.25f;
        float fogSpanX = spanX + fogWidth;
        float fogSpanZ = spanZ + fogWidth;
        CreateFog("West", new Vector3(minX, visualY, bounds.center.z),
            new Vector3(fogWidth, fogHeight, fogSpanZ));
        CreateFog("East", new Vector3(maxX, visualY, bounds.center.z),
            new Vector3(fogWidth, fogHeight, fogSpanZ));
        CreateFog("South", new Vector3(bounds.center.x, visualY, minZ),
            new Vector3(fogSpanX, fogHeight, fogWidth));
        CreateFog("North", new Vector3(bounds.center.x, visualY, maxZ),
            new Vector3(fogSpanX, fogHeight, fogWidth));

        Physics.SyncTransforms();
    }

    private MeshCollider FindFloor()
    {
        if (carnivalArea == null) return null;
        MeshCollider fallback = null;
        foreach (MeshCollider candidate in carnivalArea.GetComponentsInChildren<MeshCollider>())
        {
            if (!candidate.enabled || candidate.sharedMesh == null) continue;
            if (candidate.name == "SM_Floor0") return candidate;
            if (candidate.name == "SM_Floor") fallback = candidate;
        }
        return fallback;
    }

    private void CreateWall(string side, Vector3 position, Vector3 size)
    {
        GameObject wall = new GameObject(side + " - invisible boundary");
        wall.transform.SetParent(transform, false);
        wall.transform.position = position;
        BoxCollider collider = wall.AddComponent<BoxCollider>();
        collider.size = size;
        collider.isTrigger = false;
    }

    private void CreateFog(string side, Vector3 position, Vector3 size)
    {
        if (fogVolumePrefab == null) return;

        GameObject bank = Instantiate(fogVolumePrefab, transform);
        bank.name = side + " - low fog";
        bank.transform.SetPositionAndRotation(position, Quaternion.identity);
        bank.transform.localScale = size;

        // The volume cannot introduce gameplay collisions; only the invisible walls do.
        foreach (Collider collider in bank.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;

        MeshRenderer renderer = bank.GetComponent<MeshRenderer>();
        if (renderer == null) return;

        MaterialPropertyBlock properties = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(properties);
        properties.SetColor("_FogColor", fogColor);
        properties.SetFloat("_FogDensity", fogDensity);
        properties.SetFloat("_NoiseScale", fogNoiseScale);

        // Keep the original side and height feather. Limit the end feather to
        // the width of the bank in world metres, even on very long segments.
        const float defaultFeather = 0.17f;
        properties.SetVector("_FogEdgeFade", new Vector4(
            defaultFeather * Mathf.Min(1f, fogWidth / size.x),
            defaultFeather,
            defaultFeather * Mathf.Min(1f, fogWidth / size.z),
            0f));
        renderer.SetPropertyBlock(properties);
    }
}
