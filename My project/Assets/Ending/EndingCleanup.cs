// FOG — removes leftover gameplay objects (HUD, player, managers...) that were
// carried over with DontDestroyOnLoad, so they don't show up in the ending.
// Put this on any object in the Ending scene.
//
// It cleans up several times during the first seconds, because some managers
// create their HUD a frame or two AFTER the scene loads.

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EndingCleanup : MonoBehaviour
{
    [Tooltip("Names of DontDestroyOnLoad objects to KEEP (e.g. a music manager). Everything else is removed.")]
    public List<string> keepNames = new List<string>();

    [Tooltip("Also hide any Canvas that is NOT part of the ending (catches HUDs that live somewhere else).")]
    public bool hideOtherCanvases = true;

    [Tooltip("How long (real seconds) to keep checking for leftovers.")]
    public float keepCheckingFor = 2f;

    public bool logRemoved = true;

    void Awake()
    {
        Time.timeScale = 1f;          // in case gameplay paused the game when it ended
        AudioListener.pause = false;
        Cleanup();
    }

    IEnumerator Start()
    {
        float end = Time.realtimeSinceStartup + keepCheckingFor;
        while (Time.realtimeSinceStartup < end)
        {
            Cleanup();
            yield return null;
        }
    }

    void Cleanup()
    {
        // Reach the hidden DontDestroyOnLoad scene by moving a temporary object into it.
        var probe = new GameObject("_ddol_probe");
        DontDestroyOnLoad(probe);
        foreach (var root in probe.scene.GetRootGameObjects())
        {
            if (root == probe || root == gameObject) continue;
            if (keepNames.Contains(root.name)) continue;
            if (logRemoved) Debug.Log($"EndingCleanup: removed '{root.name}' (DontDestroyOnLoad)");
            Destroy(root);
        }
        Destroy(probe);

        if (hideOtherCanvases)
        {
            foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas) continue;
                if (canvas.GetComponentInParent<WakeUpCinematic>() != null) continue; // the ending's own overlay
                if (keepNames.Contains(canvas.gameObject.name)) continue;
                if (logRemoved) Debug.Log($"EndingCleanup: hid canvas '{canvas.gameObject.name}'");
                canvas.gameObject.SetActive(false);
            }
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}