using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The noticeboard beside the desk. Put this on the board (the object with its collider).
//
//  - Every time a task is completed, the next paper piece appears on the board, with a
//    "Note 1/5" counter on screen. The pieces are Quads you place on the board yourself,
//    switched off in the scene; their words are written on them at runtime.
//    The first piece waits until the player has tried the Tab hint (TutorialManager).
//  - Once every piece is up, the guide arrow points at the board.
//  - Reading it (E) shows the full message, the player realises they're late,
//    the main door may now be opened and the arrow moves to it.
//
// Needs an Interactable on the board whose On Interact calls NoticeBoard.Read.
public class NoticeBoard : MonoBehaviour
{
    public static NoticeBoard Instance { get; private set; }

    [Header("Pieces")]
    [Tooltip("The paper Quads on the board, in reading order. Switch them off in the scene.")]
    [SerializeField] private Transform[] pieces;
    [Tooltip("The word written on each piece, same order as Pieces.")]
    [SerializeField] private string[] words = { "You", "are", "late", "for", "work" };
    [SerializeField] private Color inkColor = new Color32(0x2A, 0x1A, 0x14, 0xFF);
    [Tooltip("Seconds after a task is completed before its piece is pinned, so it doesn't overlap the task's own messages.")]
    [SerializeField] private float pinDelay = 2f;

    [Header("Guide arrow")]
    [SerializeField] private GuideMarker marker;
    [Tooltip("Where the arrow floats once every piece is up. Empty = this board.")]
    [SerializeField] private Transform boardPoint;
    [Tooltip("Where the arrow floats after the board is read: the main door.")]
    [SerializeField] private Transform doorPoint;

    [Header("Sounds (optional)")]
    [SerializeField] private AudioClip pinSound;
    [SerializeField] private AudioClip revealSting;

    [Header("Lines")]
    [SerializeField] private string firstPinLine = "Huh? Something just got pinned to the noticeboard...";
    [SerializeField] private string counterFormat = "Note {0}/{1}";
    [SerializeField] private string allPinnedLine = "The noticeboard... it's complete now.";
    [Tooltip("Reading the board before every piece is up. {0} = the words so far.")]
    [SerializeField] private string partialReadLine = "\"{0}...\" What is this?";
    [SerializeField] private string emptyReadLine = "Just an empty noticeboard.";
    [SerializeField] private string realiseLine = "Wait... WORK! I'm late for work! I have to go, NOW!";

    private int pinned;
    private int waitingPins;    // tasks completed whose piece isn't up yet
    private bool read;
    private AudioSource audioSource;
    private TextMeshProUGUI counterText, revealText;
    private CanvasGroup counterGroup, revealGroup;
    private Coroutine counterRoutine;

    public bool AllPinned => pieces != null && pinned >= pieces.Length;
    public bool IsRead => read;

    private void Awake()
    {
        Instance = this;
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
    }

    private void Start()
    {
        if (pieces == null || pieces.Length == 0)
        {
            Debug.LogError("[NoticeBoard] No paper pieces assigned.", this);
            enabled = false;
            return;
        }

        for (int i = 0; i < pieces.Length; i++)
        {
            if (pieces[i] == null) continue;
            WriteWord(pieces[i], i < words.Length ? words[i] : "");
            pieces[i].gameObject.SetActive(false);
        }

        if (TaskManager.Instance != null) TaskManager.Instance.TaskCompleted += OnTaskCompleted;
        BuildUI();
    }

    private void OnDestroy()
    {
        if (TaskManager.Instance != null) TaskManager.Instance.TaskCompleted -= OnTaskCompleted;
        if (Instance == this) Instance = null;
    }

    // ---------- Pinning ----------

    private void OnTaskCompleted(string id)
    {
        if (!enabled) return;
        waitingPins++;
        if (waitingPins == 1) StartCoroutine(PinWaiting());
    }

    // Pins the waiting pieces one at a time, so each gets its own "Note 1/5" moment
    private IEnumerator PinWaiting()
    {
        while (waitingPins > 0)
        {
            yield return new WaitForSeconds(pinDelay);
            while (TutorialManager.Instance != null && TutorialManager.Instance.WaitingForQuickAccess) yield return null;
            PinNext();
            waitingPins--;
        }
    }

    // Testing: in Play mode, click the ⋮ on this component and pick "Pin next piece"
    [ContextMenu("Pin next piece")]
    public void PinNext()
    {
        if (AllPinned) return;

        Transform piece = pieces[pinned];
        pinned++;
        if (piece != null) StartCoroutine(PopIn(piece));
        if (pinSound != null) audioSource.PlayOneShot(pinSound);

        ShowCounter(string.Format(counterFormat, pinned, pieces.Length));
        if (pinned == 1) SubtitleManager.Show(firstPinLine, 3.5f);

        if (AllPinned)
        {
            SubtitleManager.Show(allPinnedLine, 3.5f);
            if (marker != null) marker.SetTarget(boardPoint != null ? boardPoint : transform);
        }
    }

    // Grows the piece in from nothing, keeping whatever size it has in the scene
    private IEnumerator PopIn(Transform piece)
    {
        Vector3 size = piece.localScale;
        piece.localScale = Vector3.zero;
        piece.gameObject.SetActive(true);
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            float k = t / 0.3f;
            float overshoot = 1f + 0.15f * Mathf.Sin(k * Mathf.PI);   // a little bounce
            piece.localScale = size * (k * overshoot);
            yield return null;
        }
        piece.localScale = size;
    }

    // ---------- Reading ----------

    // Hooked to the board's Interactable (On Interact)
    public void Read()
    {
        if (!AllPinned)
        {
            if (pinned == 0) SubtitleManager.Show(emptyReadLine, 2.5f);
            else SubtitleManager.Show(string.Format(partialReadLine, WordsSoFar()), 3f);
            return;
        }
        if (read) { SubtitleManager.Show(realiseLine, 3f); return; }

        read = true;
        StartCoroutine(Reveal());
    }

    private IEnumerator Reveal()
    {
        if (marker != null) marker.Hide();
        List<Canvas> hidden = ClearScreen();
        if (revealSting != null) audioSource.PlayOneShot(revealSting);

        revealText.text = string.Join(" ", words).ToUpperInvariant();
        yield return Fade(revealGroup, 1f, 0.6f);
        yield return new WaitForSeconds(2.5f);
        yield return Fade(revealGroup, 0f, 0.6f);

        foreach (Canvas canvas in hidden) if (canvas != null) canvas.enabled = true;
        SubtitleManager.Show(realiseLine, 4f);
        if (KeyHuntMinigame.Instance != null) KeyHuntMinigame.Instance.AllowLeaving();
        if (marker != null && doorPoint != null) marker.SetTarget(doorPoint);
    }

    // Leaves only the board's message on screen: ends the messages that are up, and switches off
    // every other screen canvas (crosshair, prompt, notes...). Returns those, to switch back on after.
    private List<Canvas> ClearScreen()
    {
        if (TutorialManager.Instance != null) TutorialManager.Instance.HideTip();
        SubtitleManager.Hide();
        if (counterRoutine != null) StopCoroutine(counterRoutine);
        counterRoutine = null;
        counterGroup.alpha = 0f;

        var hidden = new List<Canvas>();
        Canvas own = revealText.canvas.rootCanvas;
        foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (!canvas.enabled || !canvas.isRootCanvas || canvas == own || canvas.renderMode == RenderMode.WorldSpace) continue;
            canvas.enabled = false;
            hidden.Add(canvas);
        }
        return hidden;
    }

    private string WordsSoFar()
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < pinned && i < words.Length; i++)
        {
            if (i > 0) sb.Append(' ');
            sb.Append(words[i]);
        }
        return sb.ToString();
    }

    // ---------- Building the words and the UI ----------

    // Writes the word on a Quad with the handwriting font, sized to fit the paper
    private void WriteWord(Transform piece, string word)
    {
        var go = new GameObject("Word", typeof(RectTransform));
        go.transform.SetParent(piece, false);

        // Undo the Quad's own stretch so the letters aren't squashed
        Vector3 s = piece.localScale;
        float sx = Mathf.Approximately(s.x, 0f) ? 1f : s.x;
        float sy = Mathf.Approximately(s.y, 0f) ? 1f : s.y;
        go.transform.localScale = new Vector3(1f / sx, 1f / sy, 1f);
        go.transform.localPosition = new Vector3(0f, 0f, -0.01f);   // just in front of the paper

        var text = go.AddComponent<TextMeshPro>();
        text.font = UIStyle.HandFont;
        text.text = word;
        text.color = inkColor;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.enableAutoSizing = true;
        text.fontSizeMin = 0.1f;
        text.fontSizeMax = 100f;
        text.rectTransform.sizeDelta = new Vector2(Mathf.Abs(sx), Mathf.Abs(sy)) * 0.8f;
    }

    private void BuildUI()
    {
        var root = new GameObject("NoticeBoardUI", typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(transform, false);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // "Note 2/5", top centre
        counterText = MakeText(root.transform, "Counter", out counterGroup);
        var rt = counterText.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -40f);
        rt.sizeDelta = new Vector2(600f, 80f);
        UIStyle.Apply(counterText, UIStyle.Preset.Hud);
        counterText.fontSize = 44f;

        // The full message, over a dark screen
        var dim = new GameObject("RevealDim", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        dim.transform.SetParent(root.transform, false);
        var drt = dim.GetComponent<RectTransform>();
        drt.anchorMin = Vector2.zero; drt.anchorMax = Vector2.one;
        drt.offsetMin = drt.offsetMax = Vector2.zero;
        dim.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.75f);
        dim.GetComponent<Image>().raycastTarget = false;
        revealGroup = dim.GetComponent<CanvasGroup>();
        revealGroup.alpha = 0f;
        revealGroup.blocksRaycasts = false;

        revealText = MakeText(dim.transform, "RevealText", out _);
        var rrt = revealText.rectTransform;
        rrt.anchorMin = Vector2.zero; rrt.anchorMax = Vector2.one;
        rrt.offsetMin = rrt.offsetMax = Vector2.zero;
        UIStyle.Apply(revealText, UIStyle.Preset.Note);
        revealText.color = new Color32(0xF2, 0xE8, 0xD5, 0xFF);
        revealText.fontSize = 110f;
    }

    private static TextMeshProUGUI MakeText(Transform parent, string name, out CanvasGroup group)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
        go.transform.SetParent(parent, false);
        group = go.GetComponent<CanvasGroup>();
        var text = go.AddComponent<TextMeshProUGUI>();
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return text;
    }

    private void ShowCounter(string message)
    {
        if (counterRoutine != null) StopCoroutine(counterRoutine);
        counterRoutine = StartCoroutine(CounterRoutine(message));
    }

    private IEnumerator CounterRoutine(string message)
    {
        counterText.text = message;
        counterGroup.alpha = 1f;
        StartCoroutine(UIStyle.Pop(counterText.transform));
        yield return new WaitForSeconds(3f);
        yield return Fade(counterGroup, 0f, 0.5f);
        counterRoutine = null;
    }

    private static IEnumerator Fade(CanvasGroup group, float to, float time)
    {
        float from = group.alpha;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            group.alpha = Mathf.Lerp(from, to, t / time);
            yield return null;
        }
        group.alpha = to;
    }
}
