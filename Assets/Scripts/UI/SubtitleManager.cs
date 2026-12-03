using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Subtitles at the bottom of the screen. Needs no scene setup: the first call
// to SubtitleManager.Show builds its own canvas.
//
//   SubtitleManager.Show("Where's that alarm?", 2.5f);
//   SubtitleManager.Show("[Yawns]", 2f);    // [..] lines are sound cues, shown in italics
public class SubtitleManager : MonoBehaviour
{
    const float MaxTextWidth = 1100f;     // reference units (1920x1080)
    const float FadeTime = 0.2f;
    static readonly Vector2 Padding = new Vector2(30f, 14f);

    static SubtitleManager instance;

    CanvasGroup group;
    RectTransform box;
    TextMeshProUGUI label;
    Coroutine running;

    public static void Show(string line, float duration)
    {
        if (string.IsNullOrEmpty(line)) return;
        if (instance == null) instance = Create();
        instance.Display(line, duration);
    }

    public static void Hide()
    {
        if (instance == null) return;
        if (instance.running != null) instance.StopCoroutine(instance.running);
        instance.running = instance.StartCoroutine(instance.FadeTo(0f));
    }

    // ---------- Building the UI ----------

    static SubtitleManager Create()
    {
        var root = new GameObject("Subtitles", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;     // above the eyelids and every other HUD

        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var manager = root.AddComponent<SubtitleManager>();
        manager.group = root.GetComponent<CanvasGroup>();
        manager.group.alpha = 0f;
        manager.group.blocksRaycasts = false;
        manager.group.interactable = false;

        // Dark rounded box, anchored bottom centre
        var boxGo = new GameObject("Box", typeof(RectTransform), typeof(Image));
        manager.box = boxGo.GetComponent<RectTransform>();
        manager.box.SetParent(root.transform, false);
        manager.box.anchorMin = manager.box.anchorMax = new Vector2(0.5f, 0f);
        manager.box.pivot = new Vector2(0.5f, 0f);
        manager.box.anchoredPosition = new Vector2(0f, 90f);

        var image = boxGo.GetComponent<Image>();
        image.sprite = UIStyle.RoundedSprite;
        image.type = Image.Type.Sliced;
        image.color = new Color(0.05f, 0.04f, 0.06f, 0.62f);
        image.raycastTarget = false;

        var textGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        var textRect = textGo.GetComponent<RectTransform>();
        textRect.SetParent(manager.box, false);
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Padding;
        textRect.offsetMax = -Padding;

        manager.label = textGo.GetComponent<TextMeshProUGUI>();
        manager.label.fontSize = 36f;
        manager.label.alignment = TextAlignmentOptions.Center;
        manager.label.textWrappingMode = TextWrappingModes.Normal;
        manager.label.raycastTarget = false;
        UIStyle.Apply(manager.label, UIStyle.Preset.Subtitle);

        return manager;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    // ---------- Showing a line ----------

    void Display(string line, float duration)
    {
        // [Sound cues] in italics and a softer colour, as is usual for subtitles
        string shown = line.StartsWith("[") ? "<i><color=#D9D2C5>" + line + "</color></i>" : line;
        label.text = shown;

        // Size the box to the text, wrapping long lines
        Vector2 size = label.GetPreferredValues(shown, MaxTextWidth, 0f);
        box.sizeDelta = new Vector2(Mathf.Min(size.x, MaxTextWidth), size.y) + Padding * 2f;

        if (running != null) StopCoroutine(running);
        running = StartCoroutine(ShowFor(duration));
    }

    IEnumerator ShowFor(float duration)
    {
        yield return FadeTo(1f);
        yield return new WaitForSeconds(Mathf.Max(0f, duration - FadeTime * 2f));
        yield return FadeTo(0f);
        running = null;
    }

    IEnumerator FadeTo(float target)
    {
        float start = group.alpha;
        for (float t = 0f; t < FadeTime; t += Time.unscaledDeltaTime)
        {
            group.alpha = Mathf.Lerp(start, target, t / FadeTime);
            yield return null;
        }
        group.alpha = target;
    }
}
