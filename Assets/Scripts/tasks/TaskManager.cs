using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class TaskItem
{
    public string id;
    public string title;
    public bool unlockedAtStart;
    [HideInInspector] public bool unlocked;
    [HideInInspector] public bool done;
}

public class TaskManager : MonoBehaviour
{
    public static TaskManager Instance { get; private set; }

    [SerializeField] List<TaskItem> tasks = new List<TaskItem>();
    public IReadOnlyList<TaskItem> Tasks => tasks;

    [Tooltip("Said when the player tries a task that hasn't been unlocked yet.")]
    [SerializeField] string lockedLine = "I should check my task list first.";

    public event Action Changed;
    public event Action<string> TaskCompleted;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        foreach (var t in tasks) { t.unlocked = t.unlockedAtStart; t.done = false; }
    }

    TaskItem Find(string id) => tasks.Find(t => t.id == id);

    public bool Has(string id) => Find(id) != null;
    public bool IsLocked(string id) { var t = Find(id); return t != null && !t.unlocked; }
    public bool IsDone(string id) { var t = Find(id); return t != null && t.done; }

    // Adds a task from code (e.g. a minigame linking itself to the list). Starts locked.
    public void Register(string id, string title)
    {
        if (string.IsNullOrEmpty(id) || Find(id) != null) return;
        tasks.Add(new TaskItem { id = id, title = title });
        Changed?.Invoke();
    }

    public void Unlock(string id)
    {
        var t = Find(id);
        if (t == null || t.unlocked) return;
        t.unlocked = true;
        Changed?.Invoke();
    }

    public void Lock(string id)
    {
        var t = Find(id);
        if (t == null || !t.unlocked || t.done) return;
        t.unlocked = false;
        Changed?.Invoke();
    }

    public void Complete(string id)
    {
        var t = Find(id);
        if (t == null || !t.unlocked || t.done) return;
        t.done = true;
        Changed?.Invoke();
        TaskCompleted?.Invoke(id);
    }

    // Minigames call this before starting. False (plus a subtitle) while their task is still locked.
    public static bool CanStart(string id)
    {
        if (Instance == null || !Instance.IsLocked(id)) return true;
        SubtitleManager.Show(Instance.lockedLine, 2.5f);
        return false;
    }
}
