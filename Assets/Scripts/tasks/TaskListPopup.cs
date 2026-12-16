using System.Text;
using TMPro;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class TaskListPopup : MonoBehaviour
{
    public static TaskListPopup Instance { get; private set; }

    [SerializeField] GameObject panel;                  // the note image (child of this object)
    [SerializeField] TMP_Text taskText;                 // text inside the note
    [SerializeField] MonoBehaviour[] disableWhileOpen;  // player move + look scripts
    [SerializeField] GameObject[] hideWhileOpen;        // crosshair, interact prompt, etc.

    bool isOpen;
    public bool IsOpen => isOpen;
    bool[] hiddenPrevActive;
    int openedFrame = -1;
    CursorLockMode prevLock;
    bool prevVisible;

    void Awake()
    {
        Instance = this;
        panel.SetActive(false);
    }

    void Start()
    {
        TaskManager.Instance.Changed += Refresh;
        UIStyle.ApplyUnlessOverridden(taskText, UIStyle.Preset.Note);
    }
    void OnDestroy() { if (TaskManager.Instance != null) TaskManager.Instance.Changed -= Refresh; }

    void Update()
    {
        if (Time.frameCount == openedFrame) return;
        if (isOpen && (KeyDown("esc") || KeyDown("tab"))) Close();
        else if (!isOpen && KeyDown("tab") &&
                 (TutorialManager.Instance == null || TutorialManager.Instance.QuickAccessUnlocked))
        {
            Open();
            if (TutorialManager.Instance != null) TutorialManager.Instance.NotifyOpenedWithTab();
        }
    }

    public void Open()
    {
        if (isOpen) return;
        isOpen = true;
        openedFrame = Time.frameCount;
        Refresh();
        panel.SetActive(true);
        prevLock = Cursor.lockState;
        prevVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        foreach (var m in disableWhileOpen) if (m) m.enabled = false;

        // Hide crosshair / interact text, remembering their prior state
        hiddenPrevActive = new bool[hideWhileOpen.Length];
        for (int i = 0; i < hideWhileOpen.Length; i++)
        {
            var go = hideWhileOpen[i];
            if (!go) continue;
            hiddenPrevActive[i] = go.activeSelf;
            go.SetActive(false);
        }
    }

    public void Close()
    {
        if (!isOpen) return;
        isOpen = false;
        panel.SetActive(false);
        Cursor.lockState = prevLock;
        Cursor.visible = prevVisible;
        foreach (var m in disableWhileOpen) if (m) m.enabled = true;

        // Restore only what was visible before opening
        for (int i = 0; i < hideWhileOpen.Length; i++)
        {
            var go = hideWhileOpen[i];
            if (go && hiddenPrevActive != null && hiddenPrevActive[i])
                go.SetActive(true);
        }

        if (TutorialManager.Instance != null) TutorialManager.Instance.NotifyTaskListClosed();
    }

    void Refresh()
    {
        var sb = new StringBuilder();
        foreach (var t in TaskManager.Instance.Tasks)
        {
            if (t.done)
                sb.AppendLine("<color=" + DoneColor + "><s>· " + t.title + "</s></color>");
            else if (t.unlocked)
                sb.AppendLine("<mark=" + HighlightColor + "><b>· " + t.title + "</b></mark>");
            else
                sb.AppendLine("<color=" + LockedColor + ">· " + t.title + " <size=75%>(locked)</size></color>");
        }
        taskText.text = sb.ToString();
    }

    const string DoneColor = "#C0392B";        // red, struck out
    const string HighlightColor = "#FFD54A66"; // highlighter-pen yellow behind the active tasks
    const string LockedColor = "#2A2A4466";    // faded ink

    static bool KeyDown(string name)
    {
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb == null) return false;
        if (name == "esc") return kb.escapeKey.wasPressedThisFrame;
        if (name == "tab") return kb.tabKey.wasPressedThisFrame;
        return false;
#else
        if (name == "esc") return Input.GetKeyDown(KeyCode.Escape);
        if (name == "tab") return Input.GetKeyDown(KeyCode.Tab);
        return false;
#endif
    }
}