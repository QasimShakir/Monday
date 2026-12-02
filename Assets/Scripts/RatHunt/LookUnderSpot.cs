using UnityEngine;
using UnityEngine.AI;

// Put this on furniture the player can look under (bed, sofa, washing machine, clothes pile).
// The object (or one of its children) needs a collider so the player's crosshair can hit it.
// PlayerInteractor shows "[F] Look under" and calls LookUnder() when F is pressed.
public class LookUnderSpot : MonoBehaviour
{
    [Tooltip("Shown in messages, e.g. \"Nothing under the bed.\"")]
    public string displayName = "bed";

    [Tooltip("Where the rat hides. Place an empty child under/next to the furniture, on the floor. " +
             "Leave empty to use this object's position.")]
    public Transform hidePoint;

    public Vector3 HidePosition => hidePoint != null ? hidePoint.position : transform.position;

    // False while already peeking, and while the player can't move (e.g. still in bed).
    public bool CanLookUnder => RatHuntMinigame.Instance != null && RatHuntMinigame.Instance.CanPeek;

    public void LookUnder()
    {
        if (CanLookUnder) RatHuntMinigame.Instance.LookUnder(this);
    }

    // Closest point on the rat's NavMesh to the hide point.
    public bool TryGetNavPoint(NavMeshQueryFilter filter, out Vector3 point)
    {
        if (NavMesh.SamplePosition(HidePosition, out NavMeshHit hit, 3f, filter))
        {
            point = hit.position;
            return true;
        }
        point = HidePosition;
        return false;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(HidePosition, 0.4f);
    }
}
