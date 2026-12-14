using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// "The main door seems locked": retrace your steps to find the keys.
// Put this on an empty object in the scene.
//
//  - The main door stays locked until the keys are found.
//  - Finding them only confirms "unlocked": the player still can't leave until
//    AllowLeaving() is called (by the noticeboard, once the player has read it).
//  - Trying the door (once the task is unlocked) starts the hunt and gives the first memory.
//  - Each memory points to a KeySearchSpot. Searching it (hold E) gives the next memory,
//    and the last spot in the trail has the keys. Wrong spots: "Not here."
//  - The trail is picked at random from the spots each playthrough.
//  - Memories so far are listed on a note in the corner; trying the door repeats the current one.
public class KeyHuntMinigame : MonoBehaviour
{
    public static KeyHuntMinigame Instance { get; private set; }

    [Header("Scene")]
    [Tooltip("The main door's DoorController (on its hinge). Stays shut until AllowLeaving() is called.")]
    [SerializeField] private DoorController mainDoor;
    [Tooltip("Leave empty to use every KeySearchSpot in the scene.")]
    [SerializeField] private KeySearchSpot[] spots;
    [Tooltip("Optional key model, switched off in the scene. Shown at the spot when the keys are found.")]
    [SerializeField] private GameObject keysObject;

    [Header("Task")]
    [Tooltip("Id of the task in TaskManager, also used for analytics.")]
    [SerializeField] private string taskId = AnalyticsManager.KeysTask;
    [Tooltip("How the task reads on the task list.")]
    [SerializeField] private string taskTitle = "The main door seems locked.";

    [Header("Rules")]
    [Tooltip("Spots in the trail, the last one has the keys. Capped at the number of spots.")]
    [SerializeField] private int trailLength = 4;
    [Tooltip("Seconds of holding E to search a spot.")]
    [SerializeField] private float searchTime = 1.5f;
    [Tooltip("How much a spot shakes while it's searched (world units). 0 = no shaking.")]
    [SerializeField] private float shakeAmount = 0.04f;

    [Header("Sounds (optional)")]
    [SerializeField] private AudioClip rummageLoop;
    [SerializeField] private AudioClip keysJingle;
    [SerializeField] private AudioClip doorRattle;

    [Header("Lines")]
    [SerializeField] private string lockedEarlyLine = "It's locked. I'll deal with that later.";
    [SerializeField] private string startLine = "Locked... where did I put my keys? Think. Last night...";
    [SerializeField] private string[] wrongLines = { "Not here.", "Nothing here.", "No keys here." };
    [SerializeField] private string foundLine = "There they are!";
    [Tooltip("Subtitle right after the keys are found.")]
    [SerializeField] private string unlockedLine = "Got them. The door's unlocked.";
    [Tooltip("Trying the door after the keys are found, before the player is allowed to leave.")]
    [SerializeField] private string notYetLine = "Wait... what's that on the noticeboard?";

    [Header("On Keys Found")]
    [SerializeField] private UnityEvent onKeysFound;

    private readonly List<KeySearchSpot> trail = new List<KeySearchSpot>();
    private readonly HashSet<KeySearchSpot> searched = new HashSet<KeySearchSpot>();
    private int trailIndex;          // the spot the current memory points to
    private bool started, found, canLeave;

    private KeySearchSpot searchingSpot;
    private float progress;
    private int lastSearchFrame = -10;
    private Vector3 shakeBase;

    private BreakfastHud hud;
    private AudioSource audioSource;

    public bool IsHunting => started && !found;
    public bool KeysFound => found;
    public bool CanLeave => canLeave;

    private void Awake()
    {
        Instance = this;
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
    }

    private void Start()
    {
        if (spots == null || spots.Length == 0)
            spots = FindObjectsByType<KeySearchSpot>(FindObjectsSortMode.None);

        if (mainDoor == null || spots.Length < 2)
        {
            Debug.LogError("[KeyHunt] Needs the main door and at least 2 KeySearchSpots.", this);
            enabled = false;
            return;
        }

        if (TaskManager.Instance != null) TaskManager.Instance.Register(taskId, taskTitle);
        if (keysObject != null) keysObject.SetActive(false);

        mainDoor.locked = true;
        mainDoor.TriedWhileLocked += OnDoorTried;
    }

    private void OnDestroy()
    {
        if (mainDoor != null) mainDoor.TriedWhileLocked -= OnDoorTried;
        if (Instance == this) Instance = null;
    }

    // ---------- The door ----------

    private void OnDoorTried()
    {
        // Keys found, but the player hasn't read the noticeboard yet
        if (found) { SubtitleManager.Show(notYetLine, 3f); return; }

        PlayOneShot(doorRattle);

        bool taskLocked = TaskManager.Instance != null && TaskManager.Instance.IsLocked(taskId);
        if (taskLocked) { SubtitleManager.Show(lockedEarlyLine, 2.5f); return; }

        if (!started) StartHunt();
        else SubtitleManager.Show(trail[trailIndex].clue, 4f);   // remind the player
    }

    private void StartHunt()
    {
        started = true;

        // Random trail through the spots
        var pool = new List<KeySearchSpot>(spots);
        int length = Mathf.Clamp(trailLength, 1, pool.Count);
        for (int i = 0; i < length; i++)
        {
            int pick = Random.Range(0, pool.Count);
            trail.Add(pool[pick]);
            pool.RemoveAt(pick);
        }

        if (hud == null) hud = BreakfastHud.Create();
        hud.SetTitle("Where are my keys?");
        hud.SetCardVisible(true);
        RefreshCard();

        StartCoroutine(SayThenClue(startLine, trail[0].clue));
    }

    private IEnumerator SayThenClue(string first, string clue)
    {
        SubtitleManager.Show(first, 2.5f);
        yield return new WaitForSeconds(2.6f);
        SubtitleManager.Show(clue, 4f);
    }

    // ---------- Searching (called by PlayerInteractor every frame E is held) ----------

    public bool CanSearch(KeySearchSpot spot) => enabled && IsHunting && spot != null;

    public void Search(KeySearchSpot spot)
    {
        if (!CanSearch(spot)) return;

        if (spot != searchingSpot)
        {
            StopSearching();
            searchingSpot = spot;
            shakeBase = spot.transform.position;
            progress = 0f;
        }
        lastSearchFrame = Time.frameCount;

        progress += Time.deltaTime / Mathf.Max(searchTime, 0.05f);
        hud.ShowProgress("Searching the " + spot.displayName + "...", Mathf.Clamp01(progress));

        if (rummageLoop != null && !audioSource.isPlaying)
        {
            audioSource.clip = rummageLoop;
            audioSource.loop = true;
            audioSource.Play();
        }
        if (shakeAmount > 0f)
        {
            Vector2 jitter = Random.insideUnitCircle * shakeAmount;
            spot.transform.position = shakeBase + new Vector3(jitter.x, 0f, jitter.y);
        }

        if (progress >= 1f)
        {
            StopSearching();
            Resolve(spot);
        }
    }

    // Letting go of E (or looking away) cancels the search
    private void LateUpdate()
    {
        if (searchingSpot != null && Time.frameCount > lastSearchFrame) StopSearching();
    }

    private void StopSearching()
    {
        if (searchingSpot != null && shakeAmount > 0f) searchingSpot.transform.position = shakeBase;
        searchingSpot = null;
        progress = 0f;
        if (audioSource.clip == rummageLoop) audioSource.Stop();
    }

    private void Resolve(KeySearchSpot spot)
    {
        bool onTrail = spot == trail[trailIndex];
        searched.Add(spot);

        if (!onTrail)
        {
            hud.Say(wrongLines.Length > 0 ? wrongLines[Random.Range(0, wrongLines.Length)] : "Not here.", 1.5f);
            return;
        }

        trailIndex++;
        if (trailIndex >= trail.Count)
        {
            FindKeys(spot);
            return;
        }

        hud.Say("Not in the " + spot.displayName + "...", 2f);
        SubtitleManager.Show(trail[trailIndex].clue, 4.5f);
        RefreshCard();
    }

    private void FindKeys(KeySearchSpot spot)
    {
        found = true;

        PlayOneShot(keysJingle);
        hud.Say(foundLine, 3f);
        StartCoroutine(SayLater(unlockedLine, 1.5f));
        RefreshCard();
        if (keysObject != null) StartCoroutine(ShowKeys(spot.KeysPosition));

        if (TaskManager.Instance != null) TaskManager.Instance.Complete(taskId);
        AnalyticsManager.CompleteTask(taskId);
        onKeysFound.Invoke();

        StartCoroutine(HideCardLater());
    }

    // The keys pop up at the spot for a moment, then go "into the pocket"
    private IEnumerator ShowKeys(Vector3 at)
    {
        Transform keys = keysObject.transform;
        Vector3 size = keys.localScale;
        keys.position = at;
        keysObject.SetActive(true);

        for (float t = 0f; t < 0.25f; t += Time.deltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / 0.25f, 3f);   // ease out
            keys.localScale = size * k;
            keys.position = at + Vector3.up * (0.3f * k);
            yield return null;
        }
        keys.localScale = size;

        yield return new WaitForSeconds(1.5f);
        keysObject.SetActive(false);
    }

    private IEnumerator SayLater(string line, float delay)
    {
        yield return new WaitForSeconds(delay);
        SubtitleManager.Show(line, 3f);
    }

    // The ending: lets the main door open. Called by the noticeboard once the player has read it
    // (or hook it to a button/event while testing).
    [ContextMenu("Allow leaving (test)")]
    public void AllowLeaving()
    {
        canLeave = true;
        if (mainDoor != null) mainDoor.locked = false;
    }

    private IEnumerator HideCardLater()
    {
        yield return new WaitForSeconds(4f);
        hud.SetCardVisible(false);
    }

    // The note: every memory so far, the current one highlighted, the followed ones crossed out
    private void RefreshCard()
    {
        var sb = new System.Text.StringBuilder();
        int shown = found ? trail.Count - 1 : trailIndex;
        for (int i = 0; i <= shown && i < trail.Count; i++)
        {
            string line = "· " + trail[i].clue;
            bool current = !found && i == trailIndex;
            sb.AppendLine(current ? "<b>" + line + "</b>" : "<color=#2A2A4488><s>" + line + "</s></color>");
        }
        if (found) sb.AppendLine("<b>· Found them!</b>");
        hud.SetSteps(sb.ToString());
    }

    private void PlayOneShot(AudioClip clip)
    {
        if (clip != null) audioSource.PlayOneShot(clip);
    }
}
