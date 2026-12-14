using UnityEngine;

// A place the keys might be (backpack, nightstand, laundry basket...).
// The object (or a child) needs a collider so the crosshair can hit it.
// While the key hunt is on, PlayerInteractor shows "[Hold E] Search the <name>".
public class KeySearchSpot : MonoBehaviour
{
    [Tooltip("Used in prompts and messages: \"Search the backpack\", \"Not in the backpack.\"")]
    public string displayName = "backpack";

    [Tooltip("What the player remembers that points HERE. Shown when the trail leads to this spot, " +
             "so hint at it without naming it. e.g. \"I dumped everything in my bag when I got home.\"")]
    [TextArea(2, 4)]
    public string clue = "";

    [Tooltip("Optional. Where the keys show up if they're found here. Empty = on top of this object.")]
    public Transform keysPoint;

    public bool CanSearch => KeyHuntMinigame.Instance != null && KeyHuntMinigame.Instance.CanSearch(this);

    // Where to show the keys when they're found here
    public Vector3 KeysPosition
    {
        get
        {
            if (keysPoint != null) return keysPoint.position;
            Renderer[] renderers = GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return transform.position;
            Bounds b = renderers[0].bounds;
            foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
            return new Vector3(b.center.x, b.max.y, b.center.z);
        }
    }
}
