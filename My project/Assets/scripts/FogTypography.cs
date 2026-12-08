using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public enum FogTextRole { Body, Button, Title, Note }

// One source for TMP, legacy UI and immediate-mode text. Fonts ship in Resources.
public sealed class FogTypography : MonoBehaviour
{
    private static readonly string[] Names = { "Cinzel-Medium", "Cinzel-SemiBold", "Bloodcrow", "SpecialElite" };
    private static Font[] fonts = new Font[4];
    private static TMP_FontAsset[] assets = new TMP_FontAsset[4];
    private static bool applying;
    private static bool[] failedRoles = new bool[4];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache()
    {
        fonts = new Font[4];
        assets = new TMP_FontAsset[4];
        failedRoles = new bool[4];
        applying = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        var root = new GameObject("FOG Typography");
        DontDestroyOnLoad(root);
        root.AddComponent<FogTypography>();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += SceneLoaded;
        TMPro_EventManager.TEXT_CHANGED_EVENT.Add(TextChanged);
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= SceneLoaded;
        TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(TextChanged);
    }

    private void SceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyScene(scene);
        StartCoroutine(AfterStart(scene));
    }

    private IEnumerator AfterStart(Scene scene)
    {
        yield return null;
        ApplyScene(scene);
    }

    private static void ApplyScene(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Text text in root.GetComponentsInChildren<Text>(true)) Apply(text);
            foreach (TextMeshProUGUI text in root.GetComponentsInChildren<TextMeshProUGUI>(true)) Apply(text);
        }
    }

    private static void TextChanged(Object obj)
    {
        if (!applying && obj is TextMeshProUGUI text) Apply(text);
    }

    public static Font FontFor(FogTextRole role)
    {
        int index = (int)role;
        if (fonts[index] == null) fonts[index] = Resources.Load<Font>("FogFonts/" + Names[index]);
        return fonts[index];
    }

    private static TMP_FontAsset AssetFor(FogTextRole role)
    {
        int index = (int)role;
        if (assets[index] != null) return assets[index];
        Font font = FontFor(role);
        if (font == null) return null;
        var asset = TMP_FontAsset.CreateFontAsset(font);
        if (asset == null) return null;
        asset.name = Names[index] + " Runtime SDF";
        asset.isMultiAtlasTexturesEnabled = true;
        if (TMP_Settings.defaultFontAsset != null)
        {
            // Newly created runtime font assets may not have a fallback list.
            if (asset.fallbackFontAssetTable == null)
                asset.fallbackFontAssetTable = new List<TMP_FontAsset>();
            asset.fallbackFontAssetTable.Add(TMP_Settings.defaultFontAsset);
        }
        assets[index] = asset;
        return asset;
    }

    private static FogTextRole Resolve(Component label, string value)
    {
        if (label.GetComponentInParent<Button>(true) != null) return FogTextRole.Button;
        NoteUI note = label.GetComponentInParent<NoteUI>(true);
        if (note != null && note.bodyText == label) return FogTextRole.Note;
        string title = (value ?? "").Trim().ToUpperInvariant();
        if (title == "FOG" || title == "YOU DIED" || title == "GAME OVER" || title == "YOU ESCAPED")
            return FogTextRole.Title;
        return FogTextRole.Body;
    }

    public static void Apply(TMP_Text label)
    {
        if (label == null) return;
        Apply(label, Resolve(label, label.text));
    }

    public static void Apply(TMP_Text label, FogTextRole role)
    {
        if (label == null || applying || failedRoles[(int)role]) return;
        applying = true;
        TMP_FontAsset previousFont = null;
        Material previousMaterial = null;
        try
        {
            previousFont = label.font;
            previousMaterial = label.fontSharedMaterial;
            TMP_FontAsset font = AssetFor(role);
            if (font == null || label.font == font) return;
            label.font = font;
            label.fontSharedMaterial = font.material;
            label.fontStyle &= ~FontStyles.Bold;
            if (!label.enableAutoSizing)
            {
                label.fontSizeMax = label.fontSize;
                label.fontSizeMin = Mathf.Max(10f, label.fontSize * 0.7f);
                label.enableAutoSizing = true;
            }
        }
        catch (System.Exception error)
        {
            // A cosmetic font failure must not abort a note or interaction.
            // Keep the label's existing font and avoid retrying every frame.
            failedRoles[(int)role] = true;
            Debug.LogWarning("FOG typography: retaining the existing font for " +
                role + ". " + error.Message, label);
            if (previousFont != null && label.font != previousFont)
            {
                try
                {
                    label.font = previousFont;
                    label.fontSharedMaterial = previousMaterial;
                }
                catch (System.Exception restoreError)
                {
                    Debug.LogWarning("FOG typography: " + restoreError.Message, label);
                }
            }
        }
        finally { applying = false; }
    }

    public static void Apply(Text label)
    {
        if (label == null) return;
        Font font = FontFor(Resolve(label, label.text));
        if (font == null) return;
        label.font = font;
        label.fontStyle = FontStyle.Normal;
        if (!label.resizeTextForBestFit)
        {
            label.resizeTextMaxSize = label.fontSize;
            label.resizeTextMinSize = Mathf.Max(10, Mathf.RoundToInt(label.fontSize * 0.7f));
            label.resizeTextForBestFit = true;
        }
    }
}
