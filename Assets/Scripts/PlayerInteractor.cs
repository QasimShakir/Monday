using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class PlayerInteractor : MonoBehaviour
{
    public float interactionDistance = 3f;
    [Tooltip("Debugging: logs to the Console whatever the crosshair is pointing at, each time it changes.")]
    public bool logLookTarget = false;
    Collider lastLogged;
    [Tooltip("Closest a carried object is held to the camera. Bigger objects are held further away so they fit.")]
    public float holdDistance = 1.5f;

    [Header("Carrying")]
    [Tooltip("Where a carried object sits on screen: x = right, y = up (as a share of how far away it's held).")]
    public Vector2 holdScreenOffset = new Vector2(0.55f, -0.38f);
    [Tooltip("How far away to hold an object compared with its size. Lower = bigger on screen.")]
    public float holdSizeFactor = 2.4f;

    [Header("Putting Things Down")]
    [Tooltip("When the crosshair is on the front edge of a counter, how far behind the edge to look for its top.")]
    public float edgeDepth = 0.5f;
    [Tooltip("How far above the crosshair point to look down from when searching for the top (about the counter top's thickness and then some).")]
    public float edgeHeight = 2.5f;

    [Tooltip("A stove knob this far behind whatever the crosshair hits (like the stove's own collider) can still be used.")]
    public float knobReach = 1f;

    [Header("UI Elements")]
    public Image crosshair;
    public TextMeshProUGUI promptText;

    private Pickupable held;
    private Transform holdPoint;
    private Transform placeMarker;
    private float placeMarkerSize;

    void Start()
    {
        if (promptText != null) promptText.gameObject.SetActive(false);
        UIStyle.ApplyUnlessOverridden(promptText, UIStyle.Preset.Prompt);

        // Empty child of the camera where carried objects sit
        holdPoint = new GameObject("HoldPoint").transform;
        holdPoint.SetParent(transform);
        holdPoint.localPosition = Vector3.forward * holdDistance;
        holdPoint.localRotation = Quaternion.identity;

        placeMarker = CreatePlaceMarker();
    }

    // A thin outline ring showing where the carried object will be put down
    static Transform CreatePlaceMarker()
    {
        const int segments = 64;
        const float outer = 0.5f, inner = 0.46f;
        var verts = new Vector3[segments * 2];
        var tris = new int[segments * 6];
        for (int i = 0; i < segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            verts[i * 2] = dir * outer;
            verts[i * 2 + 1] = dir * inner;

            int next = (i + 1) % segments;
            int t = i * 6;
            tris[t] = i * 2; tris[t + 1] = i * 2 + 1; tris[t + 2] = next * 2;
            tris[t + 3] = next * 2; tris[t + 4] = i * 2 + 1; tris[t + 5] = next * 2 + 1;
        }
        var mesh = new Mesh { name = "PlaceRing", vertices = verts, triangles = tris };
        mesh.RecalculateBounds();

        var marker = new GameObject("PlaceMarker", typeof(MeshFilter), typeof(MeshRenderer));
        marker.GetComponent<MeshFilter>().sharedMesh = mesh;
        var r = marker.GetComponent<MeshRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.material = new Material(Shader.Find("Sprites/Default")) { color = new Color(1f, 1f, 1f, 0.7f) };   // draws both sides
        marker.SetActive(false);
        return marker.transform;
    }

    // Puts the hold point in the lower right of the view, far enough away for this object to fit
    void PlaceHoldPoint(Pickupable item)
    {
        float radius = item.GetBounds().extents.magnitude;
        float distance = Mathf.Max(holdDistance, radius * holdSizeFactor);
        holdPoint.localPosition = new Vector3(holdScreenOffset.x, holdScreenOffset.y, 1f) * distance;

        Vector3 size = item.GetBounds().size;
        placeMarkerSize = Mathf.Max(size.x, size.z) * 1.1f;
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

        if (placeMarker != null) placeMarker.gameObject.SetActive(false);
        if (blocked) return;

        // Look for something to interact with (trigger volumes are ignored so they can't block the ray)
        Ray ray = new Ray(transform.position, transform.forward);

        // Carrying something: click to put it down where the crosshair points
        // (or let go of it if the crosshair isn't on a surface)
        if (held != null)
        {
            // Breakfast: using the carried thing on something (crack an egg into the bowl...)
            BreakfastGame game = BreakfastGame.Instance;
            BreakfastItem target = null;
            string use = null;
            if (game != null && Physics.Raycast(ray, out RaycastHit useHit, interactionDistance,
                                                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                target = FindBreakfastItem(ray, useHit);
                if (target != null) use = game.UsePrompt(held.gameObject, target);
            }

            bool canPlace = FindPlaceSpot(ray, out Vector3 spot);
            if (canPlace && placeMarker != null)
            {
                placeMarker.gameObject.SetActive(true);
                placeMarker.position = spot + Vector3.up * 0.01f;
                placeMarker.rotation = Quaternion.identity;
                placeMarker.localScale = new Vector3(placeMarkerSize, 1f, placeMarkerSize);
            }
            string carryPrompt = canPlace ? "[Left Click] Put down" : "[Left Click] Drop";
            ShowPrompt(use != null ? "[E] " + use + "   " + carryPrompt : carryPrompt);

            if (use != null)
            {
                game.Use(held.gameObject, target, Input.GetKeyDown(KeyCode.E), Input.GetKey(KeyCode.E));
                if (held == null) return;   // used up (an egg cracked, an orange squeezed)
            }

            if (Input.GetMouseButtonDown(0))
            {
                if (canPlace) held.PlaceAt(spot);
                else held.Drop();
                held = null;
            }
            return;
        }

        // Still in the morning sequence: only the alarm clock works
        MorningSequenceManager morning = MorningSequenceManager.Instance;
        if (morning != null && !morning.IsFinished)
        {
            LookForAlarm(ray, morning);
            return;
        }

        bool hitSomething = Physics.Raycast(ray, out RaycastHit hit, interactionDistance,
                                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (logLookTarget) LogLookTarget(ray, hitSomething ? hit.collider : null);
        if (!hitSomething) return;

        Interactable interactable = hit.collider.GetComponentInParent<Interactable>();
        Pickupable pickupable = hit.collider.GetComponentInParent<Pickupable>();
        LookUnderSpot lookUnder = hit.collider.GetComponentInParent<LookUnderSpot>();
        if (lookUnder != null && !lookUnder.CanLookUnder) lookUnder = null;
        KeySearchSpot searchSpot = hit.collider.GetComponentInParent<KeySearchSpot>();
        if (searchSpot != null && !searchSpot.CanSearch) searchSpot = null;

        // Breakfast things that work with empty hands (stove knob, eating, scraping the pan)
        BreakfastItem breakfastItem = FindBreakfastItem(ray, hit);
        string breakfastUse = breakfastItem != null && BreakfastGame.Instance != null
            ? BreakfastGame.Instance.UsePrompt(null, breakfastItem) : null;

        // One prompt listing every action available on this object
        string prompt = "";
        if (breakfastUse != null) prompt += "[E] " + breakfastUse + "   ";
        else if (searchSpot != null) prompt += "[Hold E] Search the " + searchSpot.displayName + "   ";
        else if (interactable != null) prompt += "[E] " + (string.IsNullOrEmpty(interactable.prompt) ? "Inspect" : interactable.prompt) + "   ";
        if (lookUnder != null) prompt += "[F] Look under   ";
        if (pickupable != null) prompt += "[Left Click] Pick up";
        if (prompt != "") ShowPrompt(prompt.TrimEnd());

        if (breakfastUse != null)
            BreakfastGame.Instance.Use(null, breakfastItem, Input.GetKeyDown(KeyCode.E), Input.GetKey(KeyCode.E));
        else if (searchSpot != null)
        {
            if (Input.GetKey(KeyCode.E)) KeyHuntMinigame.Instance.Search(searchSpot);
        }
        else if (interactable != null && Input.GetKeyDown(KeyCode.E)) interactable.TriggerInteraction();
        if (lookUnder != null && Input.GetKeyDown(KeyCode.F)) lookUnder.LookUnder();

        if (pickupable != null && Input.GetMouseButtonDown(0))
        {
            held = pickupable;
            PlaceHoldPoint(held);
            held.PickUp(holdPoint);
        }
    }

    // The breakfast item under the crosshair. A stove knob just behind whatever the ray hit
    // first (usually the stove's own collider, which the knob sits in) still counts.
    BreakfastItem FindBreakfastItem(Ray ray, RaycastHit first)
    {
        BreakfastItem item = first.collider.GetComponentInParent<BreakfastItem>();
        if (item != null) return item;

        BreakfastItem best = null;
        float bestDistance = float.MaxValue;
        foreach (RaycastHit h in Physics.RaycastAll(ray, interactionDistance,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (h.distance > first.distance + knobReach || h.distance >= bestDistance) continue;
            BreakfastItem b = h.collider.GetComponentInParent<BreakfastItem>();
            if (b == null || b.role != BreakfastItem.Role.StoveKnob) continue;
            best = b;
            bestDistance = h.distance;
        }
        return best;
    }

    // Debugging: names what the crosshair hits first, plus anything else along the ray
    void LogLookTarget(Ray ray, Collider first)
    {
        if (first == lastLogged) return;
        lastLogged = first;
        if (first == null) { Debug.Log("[Look] nothing within " + interactionDistance); return; }

        var all = Physics.RaycastAll(ray, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        System.Array.Sort(all, (a, b) => a.distance.CompareTo(b.distance));
        var sb = new System.Text.StringBuilder("[Look] hits " + Path(first.transform) + "   | further along the ray:");
        foreach (var h in all)
            if (h.collider != first) sb.Append("  " + Path(h.collider.transform) + " (" + h.distance.ToString("0.0") + ")");
        Debug.Log(sb.ToString(), first);
    }

    static string Path(Transform t)
    {
        string p = t.name;
        for (int i = 0; i < 2 && t.parent != null; i++) { t = t.parent; p = t.name + "/" + p; }
        return p;
    }

    // Checks everything along the ray, so the bed's collider can't hide the clock from the player
    void LookForAlarm(Ray ray, MorningSequenceManager morning)
    {
        foreach (RaycastHit hit in Physics.RaycastAll(ray, interactionDistance,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            Interactable interactable = hit.collider.GetComponentInParent<Interactable>();
            if (!morning.IsActiveAlarm(interactable)) continue;

            ShowPrompt("[E] " + (string.IsNullOrEmpty(interactable.prompt) ? "Inspect" : interactable.prompt));
            if (Input.GetKeyDown(KeyCode.E)) interactable.TriggerInteraction();
            return;
        }
    }

    // A spot to put the held object: the top surface under the crosshair. Aiming at the front
    // edge of a counter or table finds the top just behind it. Needs colliders on the furniture.
    bool FindPlaceSpot(Ray ray, out Vector3 spot)
    {
        spot = Vector3.zero;
        if (!Physics.Raycast(ray, out RaycastHit hit, interactionDistance,
                             Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return false;

        if (hit.normal.y > 0.6f)
        {
            spot = hit.point;
            return true;
        }

        // Hit a side face: look down from just above and behind it for the top
        Vector3 ahead = ray.direction;
        ahead.y = 0f;
        if (ahead.sqrMagnitude < 0.0001f) return false;

        Vector3 from = hit.point + ahead.normalized * edgeDepth + Vector3.up * edgeHeight;
        if (Physics.Raycast(from, Vector3.down, out RaycastHit top, edgeHeight * 1.25f,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
            top.normal.y > 0.6f)
        {
            spot = top.point;
            return true;
        }
        return false;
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