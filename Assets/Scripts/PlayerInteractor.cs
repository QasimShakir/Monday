using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class PlayerInteractor : MonoBehaviour
{
    public float interactionDistance = 3f;
    public float holdDistance = 1.5f;

    [Header("UI Elements")]
    public Image crosshair;
    public TextMeshProUGUI promptText;

    private Pickupable held;
    private Transform holdPoint;

    void Start()
    {
        if (promptText != null) promptText.gameObject.SetActive(false);
        UIStyle.ApplyUnlessOverridden(promptText, UIStyle.Preset.Prompt);

        // Empty child of the camera where carried objects sit
        holdPoint = new GameObject("HoldPoint").transform;
        holdPoint.SetParent(transform);
        holdPoint.localPosition = Vector3.forward * holdDistance;
        holdPoint.localRotation = Quaternion.identity;
    }

    void Update()
    {
        bool blocked = TaskListPopup.Instance != null && TaskListPopup.Instance.IsOpen;
        blocked |= RatHuntMinigame.Instance != null && RatHuntMinigame.Instance.IsPeeking;

        // Reset UI every frame
        if (crosshair != null)
        {
            crosshair.enabled = !blocked;   // hide crosshair while the note is open
            crosshair.color = Color.white;
        }
        if (promptText != null) promptText.gameObject.SetActive(false);

        if (blocked) return;

        // Carrying something: click to drop
        if (held != null)
        {
            ShowPrompt("[Left Click] Drop");
            if (Input.GetMouseButtonDown(0)) Drop();
            return;
        }

        // Look for something to interact with (trigger volumes are ignored so they can't block the ray)
        Ray ray = new Ray(transform.position, transform.forward);

        // Still in the morning sequence: only the alarm clock works
        MorningSequenceManager morning = MorningSequenceManager.Instance;
        if (morning != null && !morning.IsFinished)
        {
            LookForAlarm(ray, morning);
            return;
        }

        if (!Physics.Raycast(ray, out RaycastHit hit, interactionDistance,
                             Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return;

        Interactable interactable = hit.collider.GetComponentInParent<Interactable>();
        Pickupable pickupable = hit.collider.GetComponentInParent<Pickupable>();
        LookUnderSpot lookUnder = hit.collider.GetComponentInParent<LookUnderSpot>();
        if (lookUnder != null && !lookUnder.CanLookUnder) lookUnder = null;

        // One prompt listing every action available on this object
        string prompt = "";
        if (interactable != null) prompt += "[E] Inspect   ";
        if (lookUnder != null) prompt += "[F] Look under   ";
        if (pickupable != null) prompt += "[Left Click] Pick up";
        if (prompt != "") ShowPrompt(prompt.TrimEnd());

        if (interactable != null && Input.GetKeyDown(KeyCode.E)) interactable.TriggerInteraction();
        if (lookUnder != null && Input.GetKeyDown(KeyCode.F)) lookUnder.LookUnder();

        if (pickupable != null && Input.GetMouseButtonDown(0))
        {
            held = pickupable;
            held.PickUp(holdPoint);
        }
    }

    // Checks everything along the ray, so the bed's collider can't hide the clock from the player
    void LookForAlarm(Ray ray, MorningSequenceManager morning)
    {
        foreach (RaycastHit hit in Physics.RaycastAll(ray, interactionDistance,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            Interactable interactable = hit.collider.GetComponentInParent<Interactable>();
            if (!morning.IsActiveAlarm(interactable)) continue;

            ShowPrompt("[E] Inspect");
            if (Input.GetKeyDown(KeyCode.E)) interactable.TriggerInteraction();
            return;
        }
    }

    void Drop()
    {
        held.Drop();
        held = null;
    }

    void ShowPrompt(string message)
    {
        if (crosshair != null) crosshair.color = Color.red;
        if (promptText != null)
        {
            promptText.text = UIStyle.Keys(message);
            promptText.gameObject.SetActive(true);
        }
    }
}