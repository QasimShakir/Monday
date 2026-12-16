using System.Collections.Generic;
using UnityEngine;

// Esc pauses and resumes the game. Put this on the PauseMenu canvas, not on the panel it hides.
public class PauseMenu : MonoBehaviour
{
    public static bool IsPaused { get; private set; }

    [SerializeField] GameObject content;   // everything that shows while paused

    readonly List<Behaviour> switchedOff = new List<Behaviour>();
    CursorLockMode previousLock;
    bool previousVisible;
    bool listWasOpen;

    void Awake() { content.SetActive(false); }

    // Never leave the game frozen when the scene reloads
    void OnDestroy() { Unfreeze(); }

    // LateUpdate, so the task list gets Esc first: that press closes the list instead of pausing
    void LateUpdate()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (IsPaused) Resume();
            else if (!MainMenu.IsOpen && !listWasOpen) Pause();
        }
        listWasOpen = TaskListPopup.Instance != null && TaskListPopup.Instance.IsOpen;
    }

    public void Pause()
    {
        if (IsPaused) return;
        IsPaused = true;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        content.SetActive(true);

        // These read the mouse and keys even while time is stopped
        SwitchOff<FirstPersonController>();
        SwitchOff<PlayerLook>();
        SwitchOff<PlayerInteractor>();
        SwitchOff<TaskListPopup>();
        SwitchOff<BrushingMinigame>();
        SwitchOff<RatHuntMinigame>();

        previousLock = Cursor.lockState;
        previousVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // Resume button
    public void Resume()
    {
        if (!IsPaused) return;
        Unfreeze();
        content.SetActive(false);

        foreach (var script in switchedOff)
            if (script != null) script.enabled = true;
        switchedOff.Clear();

        Cursor.lockState = previousLock;
        Cursor.visible = previousVisible;
    }

    void Unfreeze()
    {
        IsPaused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }

    // Only scripts that are on now, so resuming doesn't start one that was already off
    void SwitchOff<T>() where T : Behaviour
    {
        foreach (var script in FindObjectsByType<T>(FindObjectsSortMode.None))
        {
            if (!script.enabled) continue;
            script.enabled = false;
            switchedOff.Add(script);
        }
    }
}