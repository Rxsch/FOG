using UnityEngine;
using UnityEngine.SceneManagement;

// Scene-local collision bounds follow the shared carnival floor at load time.
public static class CarnivalBoundaries
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "Carnival_Puzzle1" && scene.name != "Carnival_Puzzle2" &&
            scene.name != "Carnival_Puzzle3") return;
        MeshCollider floor = null;
        UseChest anchor = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == "Carnival Invisible Walls") return;
            foreach (MeshCollider candidate in root.GetComponentsInChildren<MeshCollider>())
                if (candidate.name == "SM_Floor0") floor = candidate;
            foreach (UseChest chest in root.GetComponentsInChildren<UseChest>())
                if (chest.name == "UIAnchorChest") anchor = chest;
        }
        if (floor == null || floor.sharedMesh == null)
        {
            Debug.LogError("Carnival floor collider missing; cannot build boundary walls.");
            return;
        }
        Physics.SyncTransforms();
        Bounds bounds = floor.bounds;
        GameObject walls = new GameObject("Carnival Invisible Walls");
        SceneManager.MoveGameObjectToScene(walls, scene);
        const float thickness = 1f;
        const float inset = 0.75f;
        float minX = bounds.min.x + inset;
        float maxX = bounds.max.x - inset;
        float minZ = bounds.min.z + inset;
        float maxZ = bounds.max.z - inset;
        float y = bounds.max.y + 7.5f;
        Wall(walls.transform, "West", new Vector3(minX, y, bounds.center.z),
            new Vector3(thickness, 25f, bounds.size.z));
        Wall(walls.transform, "East", new Vector3(maxX, y, bounds.center.z),
            new Vector3(thickness, 25f, bounds.size.z));
        Wall(walls.transform, "South", new Vector3(bounds.center.x, y, minZ),
            new Vector3(bounds.size.x, 25f, thickness));
        Wall(walls.transform, "North", new Vector3(bounds.center.x, y, maxZ),
            new Vector3(bounds.size.x, 25f, thickness));
        if (anchor != null)
        {
            anchor.transform.position = new Vector3(minX + 2f, bounds.max.y - 0.1f, minZ + 2f);
            anchor.transform.localScale = Vector3.one * 0.001f;
            anchor.objToActivate = null;
            foreach (Collider collider in anchor.GetComponentsInChildren<Collider>())
                collider.enabled = false;
        }
    }

    private static void Wall(Transform parent, string name, Vector3 position, Vector3 size)
    {
        GameObject wall = new GameObject(name);
        wall.transform.SetParent(parent, false);
        wall.transform.position = position;
        BoxCollider collider = wall.AddComponent<BoxCollider>();
        collider.size = size;
        collider.isTrigger = false;
    }
}
