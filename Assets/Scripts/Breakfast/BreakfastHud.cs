using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Screen UI for the breakfast game. Built in code when the game needs it (nothing to set up):
//  - recipe card, top right: the steps, current one highlighted, done ones crossed out
//  - feedback, top centre: short messages ("Cracked!", "It's burning!")
//  - action bar, under the crosshair: the cracking timing bar and the whisking progress
public class BreakfastHud : MonoBehaviour
{
    RectTransform card;
    TextMeshProUGUI steps;
    TextMeshProUGUI title;
    TextMeshProUGUI feedback;
    float feedbackTimer;
    Coroutine feedbackPop;

    RectTransform action, zone, fill, marker;
    TextMeshProUGUI actionLabel;
    int actionFrame = -10;

    static readonly Color BarBack = new Color(0f, 0f, 0f, 0.6f);
    static readonly Color ZoneGreen = new Color(0.3f, 0.85f, 0.35f, 0.95f);
    static readonly Color FillYellow = new Color(1f, 0.78f, 0.25f, 0.95f);

    public static BreakfastHud Create()
    {
        var root = new GameObject("BreakfastHud", typeof(Canvas), typeof(CanvasScaler));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;   // under the subtitles (1000)

        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var hud = root.AddComponent<BreakfastHud>();
        hud.Build(root.transform);
        return hud;
    }

    void Build(Transform root)
    {
        // ----- Recipe card -----
        card = new GameObject("RecipeCard", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        card.SetParent(root, false);
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(1f, 1f);
        card.anchoredPosition = new Vector2(-36f, -110f);
        card.sizeDelta = new Vector2(620f, 0f);

        var background = card.GetComponent<Image>();
        background.sprite = UIStyle.RoundedSprite;
        background.type = Image.Type.Sliced;
        background.color = new Color(1f, 0.965f, 0.9f, 0.95f);
        background.raycastTarget = false;

        var layout = card.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(34, 34, 24, 28);
        layout.spacing = 6f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandHeight = false;
        card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        title = Text("Title", card, 48f, TextAlignmentOptions.Left);
        UIStyle.Apply(title, UIStyle.Preset.Note);
        title.fontStyle = FontStyles.Bold;
        title.text = "Breakfast";

        steps = Text("Steps", card, 33f, TextAlignmentOptions.TopLeft);
        UIStyle.Apply(steps, UIStyle.Preset.Note);
        steps.lineSpacing = 2f;

        card.gameObject.SetActive(false);

        // ----- Feedback -----
        feedback = Text("Feedback", root, 54f, TextAlignmentOptions.Center);
        var fb = feedback.rectTransform;
        fb.anchorMin = fb.anchorMax = new Vector2(0.5f, 1f);
        fb.pivot = new Vector2(0.5f, 1f);
        fb.anchoredPosition = new Vector2(0f, -150f);
        fb.sizeDelta = new Vector2(1300f, 120f);
        UIStyle.Apply(feedback, UIStyle.Preset.Banner);
        feedback.text = "";

        // ----- Action bar -----
        action = new GameObject("ActionBar", typeof(RectTransform)).GetComponent<RectTransform>();
        action.SetParent(root, false);
        action.anchorMin = action.anchorMax = action.pivot = new Vector2(0.5f, 0.5f);
        action.anchoredPosition = new Vector2(0f, -190f);
        action.sizeDelta = new Vector2(640f, 100f);

        actionLabel = Text("Label", action, 32f, TextAlignmentOptions.Center);
        UIStyle.Apply(actionLabel, UIStyle.Preset.Hud);
        var lr = actionLabel.rectTransform;
        lr.anchorMin = new Vector2(0f, 1f);
        lr.anchorMax = new Vector2(1f, 1f);
        lr.pivot = new Vector2(0.5f, 1f);
        lr.anchoredPosition = Vector2.zero;
        lr.sizeDelta = new Vector2(0f, 46f);

        RectTransform bar = Panel("Bar", action, BarBack);
        bar.anchorMin = new Vector2(0f, 0f);
        bar.anchorMax = new Vector2(1f, 0f);
        bar.pivot = new Vector2(0.5f, 0f);
        bar.anchoredPosition = new Vector2(0f, 6f);
        bar.sizeDelta = new Vector2(0f, 38f);

        zone = Panel("Zone", bar, ZoneGreen);
        fill = Panel("Fill", bar, FillYellow);
        marker = Panel("Marker", bar, Color.white);
        marker.sizeDelta = new Vector2(12f, 58f);

        action.gameObject.SetActive(false);
    }

    static RectTransform Panel(string name, Transform parent, Color color)
    {
        var rt = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        var img = rt.GetComponent<Image>();
        img.sprite = UIStyle.RoundedSprite;
        img.type = Image.Type.Sliced;
        img.color = color;
        img.raycastTarget = false;
        return rt;
    }

    static void SpanX(RectTransform rt, float from, float to)
    {
        rt.anchorMin = new Vector2(Mathf.Clamp01(from), 0f);
        rt.anchorMax = new Vector2(Mathf.Clamp01(to), 1f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    // A bar with a green zone and a moving marker (cracking). Call every frame to keep it up.
    public void ShowTiming(string label, float markerPos, float zoneFrom, float zoneTo)
    {
        actionFrame = Time.frameCount;
        action.gameObject.SetActive(true);
        actionLabel.text = UIStyle.Keys(label);
        zone.gameObject.SetActive(true);
        fill.gameObject.SetActive(false);
        marker.gameObject.SetActive(true);
        SpanX(zone, zoneFrom, zoneTo);
        marker.anchorMin = marker.anchorMax = new Vector2(Mathf.Clamp01(markerPos), 0.5f);
        marker.anchoredPosition = Vector2.zero;
    }

    // A bar filling up (whisking). Call every frame to keep it up.
    public void ShowProgress(string label, float progress)
    {
        actionFrame = Time.frameCount;
        action.gameObject.SetActive(true);
        actionLabel.text = UIStyle.Keys(label);
        zone.gameObject.SetActive(false);
        marker.gameObject.SetActive(false);
        fill.gameObject.SetActive(progress > 0.01f);
        SpanX(fill, 0f, progress);
    }

    // The action bar goes away by itself the first frame nobody asks for it
    void LateUpdate()
    {
        if (action != null && action.gameObject.activeSelf && Time.frameCount > actionFrame)
            action.gameObject.SetActive(false);
    }

    static TextMeshProUGUI Text(string name, Transform parent, float size, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<TextMeshProUGUI>();
        text.fontSize = size;
        text.alignment = align;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.raycastTarget = false;
        return text;
    }

    public void SetCardVisible(bool visible)
    {
        card.gameObject.SetActive(visible);
    }

    // The card's heading ("Breakfast" unless changed; the key hunt reuses this HUD)
    public void SetTitle(string text)
    {
        title.text = text;
    }

    public void SetSteps(string richText)
    {
        if (steps.text != richText) steps.text = richText;
    }

    public void Say(string message, float duration)
    {
        if (string.IsNullOrEmpty(message)) return;

        // Pop only when the message changes, so repeats don't jitter
        bool isNew = feedback.text != message || feedbackTimer <= 0f;
        feedback.text = message;
        feedback.alpha = 1f;
        feedbackTimer = duration;
        if (isNew)
        {
            if (feedbackPop != null) StopCoroutine(feedbackPop);
            feedbackPop = StartCoroutine(UIStyle.Pop(feedback.transform));
        }
    }

    void Update()
    {
        if (feedbackTimer <= 0f) return;
        feedbackTimer -= Time.deltaTime;
        feedback.alpha = Mathf.Clamp01(feedbackTimer / 0.3f);
        if (feedbackTimer <= 0f) feedback.text = "";
    }
}
