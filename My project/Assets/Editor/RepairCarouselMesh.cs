using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class RepairCarouselMesh
{
    private const string ModelPath = "Assets/Carnival Area 1 LeartesStudios/TheCarnival/HDRP/Art/Meshes/SK_Carousel_Animated_AsStaticMesh.fbx";
    private const string PrefabPath = "Assets/Carnival Area 1 LeartesStudios/TheCarnival/HDRP/Art/Prefabs/SK_Carousel_Animated_AsStaticMesh.prefab";

    [MenuItem("Tools/FOG/Repair Carousel Mesh")]
    public static void Repair()
    {
        AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceUpdate);

        Mesh mesh = null;
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(ModelPath))
        {
            Mesh candidate = asset as Mesh;
            if (candidate != null && (mesh == null || candidate.vertexCount > mesh.vertexCount))
                mesh = candidate;
        }

        if (mesh == null || mesh.vertexCount == 0)
        {
            Debug.LogError("Carousel FBX did not import a mesh. Check the FBX import errors in the Console: " + ModelPath);
            return;
        }

        GameObject prefab = PrefabUtility.LoadPrefabContents(PrefabPath);
        if (prefab == null)
        {
            Debug.LogError("Carousel prefab was not found: " + PrefabPath);
            return;
        }

        try
        {
            MeshFilter filter = prefab.GetComponentInChildren<MeshFilter>(true);
            if (filter == null)
            {
                Debug.LogError("The carousel prefab has no Mesh Filter: " + PrefabPath);
                return;
            }

            filter.sharedMesh = mesh;
            PrefabUtility.SaveAsPrefabAsset(prefab, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefab);
        }

        Scene scene = SceneManager.GetActiveScene();
        int repairedColliders = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name != "CarnivalArea") continue;

            Transform carousel = root.transform.Find("Carousel/SK_Carousel_Animated_AsStaticMesh_2/SK_Carousel_Animated_AsStaticMesh");
            if (carousel == null) continue;

            MeshFilter filter = carousel.GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh == null)
            {
                filter.sharedMesh = mesh;
                PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
                EditorSceneManager.MarkSceneDirty(scene);
            }

            MeshCollider collider = carousel.GetComponent<MeshCollider>();
            if (collider != null && collider.sharedMesh == null)
            {
                collider.sharedMesh = mesh;
                EditorSceneManager.MarkSceneDirty(scene);
                repairedColliders++;
            }
        }

        Debug.Log("Carousel mesh restored from imported FBX (" + mesh.vertexCount + " vertices). " +
                  "Repaired " + repairedColliders + " collider(s) in " + scene.name + ". Save the scene with Ctrl+S.");
    }
}
