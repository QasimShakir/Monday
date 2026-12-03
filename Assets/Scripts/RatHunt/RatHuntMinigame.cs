using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

// Runs the rat hunt. Put this on an empty object that stays active in the scene.
//
//  - The rat starts hidden under a random LookUnderSpot.
//  - Looking under the right spot (F) flushes it out and starts the chase.
//  - Get close, look at it and left click to grab it.
//  - If it gets away it hides again and has to be found again.
public class RatHuntMinigame : MonoBehaviour
{
    public static RatHuntMinigame Instance { get; private set; }

    [Header("Scene References")]
    [SerializeField] private RatAI rat;
    [Tooltip("Leave empty to find every LookUnderSpot in the scene.")]
    [SerializeField] private LookUnderSpot[] spots;
    [SerializeField] private FirstPersonController playerController;

    [Header("HUD (optional)")]
    [SerializeField] private TextMeshProUGUI hudText;       // status and timer
    [SerializeField] private TextMeshProUGUI messageText;   // short messages

    [Header("Rules")]
    [Tooltip("Seconds to catch the rat once found. 0 = no limit.")]
    [SerializeField] private float timeLimit = 90f;
    [Tooltip("Horizontal distance from which the rat can be grabbed.")]
    [SerializeField] private float catchDistance = 4f;
    [Tooltip("How far off the crosshair the rat may be, in degrees.")]
    [SerializeField] private float catchAngle = 25f;
    [Tooltip("Seconds between grab attempts, so clicking can't be spammed.")]
    [SerializeField] private float grabCooldown = 0.6f;

    [Header("Look Under (camera dip)")]
    [SerializeField] private float peekDrop = 0.9f;
    [SerializeField] private float peekMoveTime = 0.25f;
    [SerializeField] private float peekHoldTime = 0.4f;

    [Header("On Win")]
    [Tooltip("Id of the task in TaskManager, also used for analytics.")]
    [SerializeField] private string taskId = "catch_rat";
    [SerializeField] private UnityEvent onRatCaught;

    private Transform cam;
    private bool huntStarted;
    private bool won;
    private float timeLeft;
    private float grabTimer;
    private float messageTimer;
    private Coroutine messagePop;

    private const float MessageFade = 0.35f;
    private const int LowTimeSeconds = 10;

    public bool IsPeeking { get; private set; }
    public bool CanPeek => enabled && !IsPeeking && playerController != null && playerController.enabled;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        if (playerController == null) playerController = FindFirstObjectByType<FirstPersonController>();
        if (spots == null || spots.Length == 0)
            spots = FindObjectsByType<LookUnderSpot>(FindObjectsSortMode.None);

        if (rat == null || playerController == null || spots.Length == 0)
        {
            Debug.LogError("[RatHunt] Needs a rat, the player scripts and at least one LookUnderSpot.", this);
            enabled = false;
            return;
        }

        cam = playerController.GetComponentInChildren<Camera>().transform;
        if (hudText != null) hudText.text = "";
        if (messageText != null) messageText.text = "";
        UIStyle.ApplyUnlessOverridden(hudText, UIStyle.Preset.Hud);
        UIStyle.ApplyUnlessOverridden(messageText, UIStyle.Preset.Banner);

        rat.Init(playerController.transform, spots);
        rat.HideAt(RandomSpot());
    }

    // ---------- Looking under furniture ----------

    public void LookUnder(LookUnderSpot spot)
    {
        if (CanPeek) StartCoroutine(Peek(spot));
    }

    private IEnumerator Peek(LookUnderSpot spot)
    {
        IsPeeking = true;
        playerController.enabled = false;

        Vector3 up = cam.localPosition;
        Vector3 down = up + Vector3.down * peekDrop;

        yield return MoveCamera(up, down);
        Reveal(spot);
        yield return new WaitForSeconds(peekHoldTime);
        yield return MoveCamera(down, up);

        // If the task list was opened meanwhile, it gives movement back when it closes
        if (TaskListPopup.Instance == null || !TaskListPopup.Instance.IsOpen)
            playerController.enabled = true;
        IsPeeking = false;
    }

    private IEnumerator MoveCamera(Vector3 from, Vector3 to)
    {
        for (float t = 0f; t < peekMoveTime; t += Time.deltaTime)
        {
            cam.localPosition = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / peekMoveTime));
            yield return null;
        }
        cam.localPosition = to;
    }

    private void Reveal(LookUnderSpot spot)
    {
        if (!won && rat.CurrentState == RatAI.State.Hidden && rat.CurrentSpot == spot)
        {
            if (!huntStarted)
            {
                huntStarted = true;
                timeLeft = timeLimit;
            }
            rat.FlushOut();
            ShowMessage("A rat! Catch it!", 2f);
        }
        else
        {
            ShowMessage("Nothing under the " + spot.displayName + ".", 2f);
        }
    }

    // ---------- The chase ----------

    private void Update()
    {
        TickMessage();
        if (won || !huntStarted) return;

        // Pause while another screen is open (brushing minigame, task list)
        bool busy = (!playerController.enabled && !IsPeeking)
                 || (TaskListPopup.Instance != null && TaskListPopup.Instance.IsOpen);
        if (busy) return;

        if (timeLimit > 0f)
        {
            timeLeft -= Time.deltaTime;
            if (timeLeft <= 0f) { Escape(); return; }
        }

        if (grabTimer > 0f) grabTimer -= Time.deltaTime;

        bool canGrab = rat.IsExposed && !IsPeeking && RatInReach();
        if (rat.IsExposed && !IsPeeking && grabTimer <= 0f && Input.GetMouseButtonDown(0))
        {
            grabTimer = grabCooldown;
            if (canGrab) { Win(); return; }
            ShowMessage("Missed!", 0.6f);
        }

        UpdateHud(canGrab);
    }

    private bool RatInReach()
    {
        Vector3 toRat = rat.transform.position - cam.position;
        if (Vector3.Angle(cam.forward, toRat) > catchAngle) return false;

        toRat.y = 0f;
        return toRat.magnitude <= catchDistance;
    }

    private void Win()
    {
        won = true;
        rat.Catch();
        if (hudText != null) hudText.text = "";
        ShowMessage("Got it!", 3f);

        if (TaskManager.Instance != null)
        {
            TaskManager.Instance.Unlock(taskId);    // in case it was never shown on the list
            TaskManager.Instance.Complete(taskId);
        }
        AnalyticsManager.CompleteTask(taskId);
        onRatCaught.Invoke();
    }

    private void Escape()
    {
        huntStarted = false;
        rat.ResetStamina();
        rat.HideAt(RandomSpot());
        if (hudText != null) hudText.text = "";
        ShowMessage("It got away. It must be hiding somewhere...", 3f);
    }

    private LookUnderSpot RandomSpot() => spots[Random.Range(0, spots.Length)];

    // ---------- HUD ----------

    private void UpdateHud(bool canGrab)
    {
        if (hudText == null) return;

        string status = !rat.IsExposed ? "The rat is hiding. Look under things."
                      : canGrab ? "[Left Click] Grab!"
                      : rat.IsExhausted ? "It's getting tired!"
                      : "Catch the rat!";
        status = UIStyle.Keys(status);

        if (timeLimit > 0f)
        {
            // Fixed-width digits so the timer doesn't wobble; red when time is short
            int seconds = Mathf.CeilToInt(timeLeft);
            string clock = (seconds / 60) + ":" + (seconds % 60).ToString("00");
            string color = seconds <= LowTimeSeconds ? UIStyle.WarnColor : UIStyle.KeyColor;
            status += "    <color=" + color + "><mspace=0.6em>" + clock + "</mspace></color>";
        }
        hudText.text = status;
    }

    private void ShowMessage(string message, float duration)
    {
        if (messageText == null) { Debug.Log("[RatHunt] " + message); return; }
        messageText.text = message;
        messageText.alpha = 1f;
        messageTimer = duration;

        if (messagePop != null) StopCoroutine(messagePop);
        messagePop = StartCoroutine(UIStyle.Pop(messageText.transform));
    }

    private void TickMessage()
    {
        if (messageText == null || messageTimer <= 0f) return;
        messageTimer -= Time.deltaTime;
        messageText.alpha = Mathf.Clamp01(messageTimer / MessageFade);   // fade out at the end
        if (messageTimer <= 0f) messageText.text = "";
    }
}
