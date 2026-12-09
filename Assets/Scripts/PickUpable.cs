using UnityEngine;


//on any object the player can pick up (books, cans, clothes...).
//Needs a Collider. Unity adds the Rigidbody automatically.
//while carried: physics and colliders are switched off, so the object can't fling away, push the player, or block the interaction ray.

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class Pickupable : MonoBehaviour
{
    [Tooltip("Stays exactly where it is (no gravity) until picked up, and again whenever it's put down on a surface. Dropping it still lets it fall.")]
    public bool stayPut;

    private Rigidbody body;
    private static readonly Collider[] nearby = new Collider[32];
    private Transform originalParent;
    private Quaternion pickupRotation;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        if (stayPut) body.isKinematic = true;
    }

    public void PickUp(Transform holdPoint)
    {
        originalParent = transform.parent;
        pickupRotation = transform.rotation;

        // Center the visible mesh on the hold point (imported models often have off-center pivots)
        Vector3 offset = GetBounds().center - transform.position;

        body.isKinematic = true;
        SetColliders(false);
        transform.SetParent(holdPoint, true);
        transform.position = holdPoint.position - offset;
    }

    public void Drop()
    {
        transform.SetParent(originalParent, true);
        SetColliders(true);
        body.isKinematic = false;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
    }

    // Sets the object down gently with its bottom resting on 'point' (a spot on a table,
    // counter, shelf or floor), turned the way it was before it was picked up.
    public void PlaceAt(Vector3 point)
    {
        transform.SetParent(originalParent, true);
        transform.rotation = pickupRotation;

        Bounds b = GetBounds();
        transform.position += new Vector3(point.x - b.center.x, point.y - b.min.y + 0.01f, point.z - b.center.z);

        SetColliders(true);
        PushOutOfOverlaps();
        body.isKinematic = stayPut;
        if (!stayPut)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
    }

    // Moves the object sideways (or up, never down) until it no longer sits inside a wall,
    // the fridge or another object, so it can't end up half inside something
    private void PushOutOfOverlaps()
    {
        Physics.SyncTransforms();
        Collider[] mine = GetComponentsInChildren<Collider>();

        for (int pass = 0; pass < 5; pass++)
        {
            bool moved = false;
            foreach (Collider c in mine)
            {
                if (!c.enabled || c.isTrigger) continue;
                Bounds b = c.bounds;
                int n = Physics.OverlapBoxNonAlloc(b.center, b.extents, nearby, Quaternion.identity,
                                                   Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    Collider other = nearby[i];
                    if (other.transform.IsChildOf(transform)) continue;
                    if (!Physics.ComputePenetration(c, c.transform.position, c.transform.rotation,
                                                    other, other.transform.position, other.transform.rotation,
                                                    out Vector3 dir, out float dist)) continue;

                    dir.y = Mathf.Max(dir.y, 0f);
                    transform.position += dir * (dist + 0.005f);
                    Physics.SyncTransforms();
                    moved = true;
                }
            }
            if (!moved) break;
        }
    }

    private void SetColliders(bool enabled)
    {
        foreach (Collider c in GetComponentsInChildren<Collider>())
            c.enabled = enabled;
    }

    // The visible size and position of the object (all its meshes)
    public Bounds GetBounds()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(transform.position, Vector3.zero);

        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        return b;
    }
}