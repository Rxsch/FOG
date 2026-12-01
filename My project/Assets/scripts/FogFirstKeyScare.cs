using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// A one-time, self-contained story beat when Bedroom's key is first acquired.
public sealed class FogFirstKeyScare : MonoBehaviour
{
    private static bool triggered;
    private float flashEnd;
    private float flashStart;

    public static void Trigger()
    {
        if (triggered || SceneManager.GetActiveScene().name != "Bedroom") return;
        triggered = true;

        GameObject root = new GameObject("FOG First Key Memory");
        DontDestroyOnLoad(root);
        FogFirstKeyScare scare = root.AddComponent<FogFirstKeyScare>();
        scare.StartCoroutine(scare.PlayMemory());
    }

    private IEnumerator PlayMemory()
    {
        yield return new WaitForSecondsRealtime(0.45f);

        // A restrained, original low horn/impact sound, not an external copyrighted asset.
        const int rate = 22050;
        float[] samples = new float[rate];
        System.Random noise = new System.Random(42);
        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / rate;
            float envelope = Mathf.Exp(-5.5f * t);
            float horn = Mathf.Sin(2f * Mathf.PI * (90f - 35f * t) * t);
            float crackle = (float)(noise.NextDouble() * 2.0 - 1.0);
            samples[i] = envelope * (0.38f * horn + 0.12f * crackle);
        }

        AudioClip clip = AudioClip.Create("FOG Memory - Distant Horn", rate, 1, rate, false);
        clip.SetData(samples, 0);
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = 0.34f;
        source.PlayOneShot(clip);

        flashStart = Time.unscaledTime;
        flashEnd = flashStart + 0.3f;
        FogFeedbackOverlay.ShowNotice("A HORN. HEADLIGHTS. THEN SILENCE.", 2.6f);

        yield return new WaitForSecondsRealtime(2.6f);
        Destroy(gameObject);
    }

    private void OnGUI()
    {
        if (Time.unscaledTime >= flashEnd) return;

        float elapsed = Time.unscaledTime - flashStart;
        float strength = Mathf.Sin(Mathf.Clamp01(elapsed / 0.3f) * Mathf.PI) * 0.52f;
        if (strength <= 0f) return;
        Color previous = GUI.color;
        GUI.depth = -90;
        GUI.color = new Color(1f, 0.91f, 0.73f, strength);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = previous;
    }
}
