using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class TutorialManager : MonoBehaviour
{
    public static TutorialManager Instance { get; private set; }

    enum Step { NotStarted, GoToDesk, GoToTaskList, DoingTasks, Finished }
    Step step = Step.NotStarted;

    [Serializable]
    public class TaskStage
    {
        public string[] taskIds;
        public TaskStage(params string[] ids) { taskIds = ids; }
    }

    [Header("Guide")]
    [SerializeField] Transform player;
    [SerializeField] Transform deskPoint;
    [SerializeField] Transform taskListPoint;
    [SerializeField] float deskRadius = 2.5f;
    [SerializeField] GuideMarker marker;

    [Header("Task order")]
    [Tooltip("Tasks unlock one stage at a time. The first stage unlocks when the task list is found; " +
             "each later stage unlocks once every task in the stage before it is done. All other tasks stay locked.")]
    [SerializeField] List<TaskStage> stages = new List<TaskStage>
    {
        new TaskStage("water_plant"),
        new TaskStage("catch_rat", AnalyticsManager.BrushingTask),
        new TaskStage(AnalyticsManager.BreakfastTask),
        new TaskStage(AnalyticsManager.KeysTask),
    };

    [Header("UI")]
    [SerializeField] GameObject quickAccessButton;   // top-left button
    [SerializeField] TMP_Text tipText;
    [SerializeField] float tipSeconds = 8f;
    [SerializeField] string findListMessage = "Find the task list.";

    [SerializeField] string quickAccessHint = "Open your task list any time with [Tab].";
    [SerializeField] string allDoneMessage = "All tasks done!";

    public bool QuickAccessUnlocked { get; private set; }

    // True from the moment the Tab hint appears until the player has opened the task list
    // with Tab and closed it again. The noticeboard holds its notes back meanwhile.
    public bool WaitingForQuickAccess { get; private set; }
    bool openedWithTab;

    int stageIndex = -1;    // -1 = task list not found yet
    Coroutine tipRoutine;

    void Awake()
    {
        Instance = this;
        if (quickAccessButton) quickAccessButton.SetActive(false);
        if (tipText) tipText.gameObject.SetActive(false);
    }

    void Start()
    {
        var tm = TaskManager.Instance;
        tm.TaskCompleted += OnTaskCompleted;
        UIStyle.ApplyUnlessOverridden(tipText, UIStyle.Preset.Tip);

        // Everything starts locked; stages unlock in order.
        // (Tasks that minigames register later are added locked already.)
        foreach (var t in tm.Tasks) tm.Lock(t.id);
    }
    void OnDestroy() { if (TaskManager.Instance != null) TaskManager.Instance.TaskCompleted -= OnTaskCompleted; }

    // Call this when the morning routine ends
    public void BeginAfterMorningRoutine()
    {
        if (step != Step.NotStarted) return;
        step = Step.GoToDesk;
        marker.SetTarget(deskPoint);
        ShowTip(findListMessage, 0f);
    }

    void Update()
    {
        if (step == Step.GoToDesk && player != null)
        {
            Vector3 a = player.position, b = deskPoint.position;
            a.y = b.y = 0f;
            if (Vector3.Distance(a, b) < deskRadius)
            {
                step = Step.GoToTaskList;
                marker.SetTarget(taskListPoint);
            }
        }
    }

    // Called by the task list before its popup opens
    public void NotifyTaskListInteracted()
    {
        if (stageIndex >= 0) return;
        if (marker) marker.Hide();
        HideTip();
        step = Step.DoingTasks;
        UnlockStage(0);
    }

    // Called by the popup when Tab opens it: the hint has done its job
    public void NotifyOpenedWithTab()
    {
        if (!WaitingForQuickAccess || openedWithTab) return;
        openedWithTab = true;
        HideTip();
    }

    // Called by the popup when it closes
    public void NotifyTaskListClosed()
    {
        if (openedWithTab) WaitingForQuickAccess = false;
    }

    void OnTaskCompleted(string id)
    {
        if (stageIndex < 0 || stageIndex >= stages.Count) return;
        if (Array.IndexOf(stages[stageIndex].taskIds, id) < 0) return;
        if (!StageDone(stages[stageIndex])) return;

        // Finishing the first stage also unlocks Tab for the task list
        if (stageIndex == 0)
        {
            QuickAccessUnlocked = true;
            if (quickAccessButton) quickAccessButton.SetActive(true);
            WaitingForQuickAccess = true;
            ShowTip(quickAccessHint, 0f);    // stays until Tab is pressed
        }

        // Next stage, skipping any with nothing left to do (e.g. ids not on the task list)
        int next = stageIndex + 1;
        while (next < stages.Count && StageDone(stages[next])) next++;

        if (next < stages.Count)
        {
            UnlockStage(next);
        }
        else
        {
            stageIndex = stages.Count;
            step = Step.Finished;
            WaitingForQuickAccess = false;    // never hold the last notes back
            ShowTip(allDoneMessage, tipSeconds);
        }
    }

    void UnlockStage(int index)
    {
        stageIndex = index;
        if (index >= stages.Count) return;
        foreach (var id in stages[index].taskIds) TaskManager.Instance.Unlock(id);
    }

    static bool StageDone(TaskStage stage)
    {
        var tm = TaskManager.Instance;
        foreach (var id in stage.taskIds)
            if (tm.Has(id) && !tm.IsDone(id)) return false;    // ids missing from the list don't block the stage
        return true;
    }

    // seconds <= 0 keeps the tip up until HideTip
    void ShowTip(string message, float seconds)
    {
        if (tipText == null) return;
        if (tipRoutine != null) StopCoroutine(tipRoutine);
        tipText.text = UIStyle.Keys(message);
        tipText.gameObject.SetActive(true);
        tipRoutine = seconds > 0f ? StartCoroutine(HideAfter(seconds)) : null;
    }

    public void HideTip()
    {
        if (tipRoutine != null) StopCoroutine(tipRoutine);
        tipRoutine = null;
        if (tipText) tipText.gameObject.SetActive(false);
    }

    IEnumerator HideAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        tipRoutine = null;
        if (tipText) tipText.gameObject.SetActive(false);
    }
}
