using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// One place for how the on-screen (non-diegetic) text looks.
//
//  - Fonts live in Assets/Resources/Fonts and are turned into TextMeshPro font
//    assets at runtime, so no Font Asset Creator step is needed.
//  - When a scene loads, every TextMeshProUGUI on a screen-space canvas gets the
//    Default look. Scripts then give their own texts a more specific preset in Start.
//  - To pick a preset for one text by hand, or to leave it alone, add
//    UITextStyleOverride to it.
//  - World-space canvases and 3D TextMeshPro objects are never touched (diegetic text).
public static class UIStyle
{
    public enum Preset
    {
        None,       // leave the text as it is in the scene
        Default,    // any other HUD text
        Prompt,     // interaction prompt next to the crosshair
        Hud,        // status lines: rat hunt status/timer, cleanliness
        Banner,     // big short messages: "A rat! Catch it!", "Too hard!"
        Tip,        // tutorial tip
        Subtitle,   // spoken lines
        Note,       // handwriting on the task list note
    }

    // Colours used across the UI
    public static readonly Color Cream = new Color32(0xFF, 0xF6, 0xE6, 0xFF);
    public static readonly Color Ink = new Color32(0x2A, 0x2A, 0x44, 0xFF);
    public static readonly Color DarkOutline = new Color32(0x1C, 0x12, 0x0C, 0xFF);
    public static readonly Color Shadow = new Color(0f, 0f, 0f, 0.55f);
    public const string KeyColor = "#FFC857";
    public const string WarnColor = "#FF6B5E";

    const string MainFontPath = "Fonts/Fredoka-SemiBold";
    const string DisplayFontPath = "Fonts/LilitaOne-Regular";
    const string HandFontPath = "Fonts/PatrickHand-Regular";
    const string VariantMaterialPath = "Fonts/UITextVariants";

    static TMP_FontAsset mainFont, displayFont, handFont;
    static Sprite roundedSprite;

    public static TMP_FontAsset MainFont => Load(ref mainFont, MainFontPath);
    public static TMP_FontAsset DisplayFont => Load(ref displayFont, DisplayFontPath);
    public static TMP_FontAsset HandFont => Load(ref handFont, HandFontPath);

    // ---------- Applying a preset ----------

    public static void Apply(TMP_Text text, Preset preset)
    {
        if (text == null || preset == Preset.None) return;

        switch (preset)
        {
            case Preset.Prompt:
                Setup(text, MainFont, Cream, 2f);
                Effects(text, 0.2f, DarkOutline, true);
                break;

            case Preset.Hud:
                Setup(text, MainFont, Cream, 1.5f);
                Effects(text, 0.22f, DarkOutline, true);
                break;

            case Preset.Banner:
                Setup(text, DisplayFont, Color.white, 3f);
                text.enableVertexGradient = true;
                text.colorGradient = new VertexGradient(
                    new Color32(0xFF, 0xF1, 0xB8, 0xFF), new Color32(0xFF, 0xF1, 0xB8, 0xFF),
                    new Color32(0xFF, 0xB3, 0x47, 0xFF), new Color32(0xFF, 0xB3, 0x47, 0xFF));
                Effects(text, 0.28f, DarkOutline, true);
                break;

            case Preset.Tip:
                Setup(text, MainFont, Cream, 1f);
                text.lineSpacing = 8f;
                Effects(text, 0.2f, DarkOutline, true);
                break;

            case Preset.Subtitle:
                Setup(text, MainFont, Color.white, 1f);
                Effects(text, 0.12f, Color.black, true);
                break;

            case Preset.Note:
                Setup(text, HandFont, Ink, 0f);
                text.lineSpacing = 10f;
                Effects(text, 0f, Color.clear, false);
                break;

            default:
                Setup(text, MainFont, text.color, 1f);
                Effects(text, 0.18f, DarkOutline, true);
                break;
        }
    }

    static void Setup(TMP_Text text, TMP_FontAsset font, Color color, float spacing)
    {
        if (font != null) text.font = font;     // resets the material to the font's own
        text.enableVertexGradient = false;
        text.color = color;
        text.characterSpacing = spacing;
    }

    // Outline plus a soft drop shadow, on this text's own material instance
    static void Effects(TMP_Text text, float outline, Color outlineColor, bool shadow)
    {
        Material m = text.fontMaterial;     // instanced per text, so others aren't affected

        if (outline > 0f)
        {
            m.EnableKeyword(ShaderUtilities.Keyword_Outline);
            text.outlineWidth = outline;
            text.outlineColor = outlineColor;
        }
        else
        {
            m.DisableKeyword(ShaderUtilities.Keyword_Outline);
            text.outlineWidth = 0f;
        }

        if (shadow)
        {
            m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            m.SetColor(ShaderUtilities.ID_UnderlayColor, Shadow);
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.6f);
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.6f);
            m.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.15f);
            m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.35f);
        }
        else
        {
            m.DisableKeyword(ShaderUtilities.Keyword_Underlay);
        }

        text.UpdateMeshPadding();
        text.SetAllDirty();
    }

    // ---------- Small helpers ----------

    // "[E] Inspect" -> the key drawn in the accent colour
    public static string Keys(string message)
    {
        return Regex.Replace(message, @"\[(.+?)\]", "<color=" + KeyColor + ">[$1]</color>");
    }

    // A quick scale "pop" when a message appears
    public static IEnumerator Pop(Transform target, float from = 1.25f, float time = 0.18f)
    {
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / time, 3f);    // ease out
            target.localScale = Vector3.one * Mathf.Lerp(from, 1f, k);
            yield return null;
        }
        target.localScale = Vector3.one;
    }

    // Rounded rectangle for backgrounds, 9-sliced so it fits any size
    public static Sprite RoundedSprite
    {
        get
        {
            if (roundedSprite != null) return roundedSprite;

            const int size = 64, radius = 24;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontUnloadUnusedAsset,
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    // distance outside the inner (un-rounded) square
                    float dx = Mathf.Max(radius - x - 0.5f, x + 0.5f - (size - radius), 0f);
                    float dy = Mathf.Max(radius - y - 0.5f, y + 0.5f - (size - radius), 0f);
                    float a = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(pixels);
            tex.Apply();

            roundedSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                                          100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
            roundedSprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return roundedSprite;
        }
    }

    // ---------- Font loading ----------

    static TMP_FontAsset Load(ref TMP_FontAsset cache, string path)
    {
        if (cache != null) return cache;

        Font font = Resources.Load<Font>(path);
        if (font == null)
        {
            Debug.LogWarning("[UIStyle] Font not found at Resources/" + path + ". Keeping the old font.");
            return null;
        }

        cache = TMP_FontAsset.CreateFontAsset(font, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,
                                              1024, 1024, AtlasPopulationMode.Dynamic, true);
        if (cache == null) return null;

        cache.name = font.name + " (runtime)";
        cache.hideFlags = HideFlags.DontUnloadUnusedAsset;

        // Use a shader that is sure to be in builds (the variant material below references it)
        Material variants = Resources.Load<Material>(VariantMaterialPath);
        if (variants != null) cache.material.shader = variants.shader;

        // Anything the font is missing (symbols etc.) falls back to the TMP default font
        if (TMP_Settings.defaultFontAsset != null)
            cache.fallbackFontAssetTable = new List<TMP_FontAsset> { TMP_Settings.defaultFontAsset };

        return cache;
    }

    // ---------- Scene-wide default pass ----------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // Runs after Awake and before Start, so scripts can still pick their own preset in Start
    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        foreach (var text in Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (text.gameObject.scene != scene || !IsScreenSpace(text)) continue;

            var styleOverride = text.GetComponent<UITextStyleOverride>();
            Apply(text, styleOverride != null ? styleOverride.preset : Preset.Default);
        }
    }

    static bool IsScreenSpace(TMP_Text text)
    {
        Canvas canvas = text.GetComponentInParent<Canvas>(true);
        return canvas != null && canvas.rootCanvas.renderMode != RenderMode.WorldSpace;
    }

    // For scripts: use the override on the text if there is one, otherwise the given preset
    public static void ApplyUnlessOverridden(TMP_Text text, Preset preset)
    {
        if (text == null) return;
        var styleOverride = text.GetComponent<UITextStyleOverride>();
        Apply(text, styleOverride != null ? styleOverride.preset : preset);
    }
}
