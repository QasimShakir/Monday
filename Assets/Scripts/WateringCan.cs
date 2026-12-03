using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// Put on CanPivot. When Water() is called the can rises off the floor, flies to
// Pour Pose, tilts, pours from the spout, then flies back to where it started.
// Call Water() from an Interactable's On Interact (on the plant and/or the can).
public class WateringCan : MonoBehaviour
{
    [Header("Water")]
    [Tooltip("Particle system at the spout (child of SpoutTip). Turn off Play On Awake.")]
    [SerializeField] private ParticleSystem water;
    [Tooltip("Optional pouring sound.")]
    [SerializeField] private AudioSource pourSound;

    [Header("Movement")]
    [Tooltip("Empty object placed where the can should be while pouring (position AND tilt).")]
    [SerializeField] private Transform pourPose;
    [Tooltip("How far the can rises straight up before flying over (metres).")]
    [SerializeField] private float riseHeight = 0.6f;
    [SerializeField] private float riseTime = 0.6f;
    [SerializeField] private float flyTime = 0.8f;
    [SerializeField] private float tiltTime = 0.5f;
    [SerializeField] private float pourTime = 2.5f;

    [Header("On Watered")]
    [Tooltip("Id of the task in TaskManager, also used for analytics.")]
    [SerializeField] private string taskId = "water_plant";
    [SerializeField] private UnityEvent onWatered;

    private Vector3 restPosition;
    private Quaternion restRotation;
    private Collider[] colliders;
    private bool pouring;

    public bool IsPouring => pouring;

    private void Awake()
    {
        restPosition = transform.position;
        restRotation = transform.rotation;
        colliders = GetComponentsInChildren<Collider>();
        if (water != null) water.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    // Hook this up in the Interactable's On Interact
    public void Water()
    {
        if (pouring) return;
        if (pourPose == null) { Debug.LogError("[WateringCan] Pour Pose is not set.", this); return; }
        StartCoroutine(Pour());
    }

    private IEnumerator Pour()
    {
        pouring = true;
        SetColliders(false); // can't bump the player or block its own water while flying

        Vector3 raised = restPosition + Vector3.up * riseHeight;
        Vector3 pourPos = pourPose.position;
        Quaternion pourRot = pourPose.rotation;

        // Up off the floor, over to the plant (still upright), then tilt
        yield return Move(restPosition, restRotation, raised, restRotation, riseTime);
        yield return Move(raised, restRotation, pourPos, restRotation, flyTime);
        yield return Move(pourPos, restRotation, pourPos, pourRot, tiltTime);

        if (water != null) water.Play();
        if (pourSound != null) pourSound.Play();
        yield return new WaitForSeconds(pourTime);
        if (water != null) water.Stop(true, ParticleSystemStopBehavior.StopEmitting); // falling drops finish
        if (pourSound != null) pourSound.Stop();

        if (TaskManager.Instance != null)
        {
            TaskManager.Instance.Unlock(taskId);    // in case it was never shown on the list
            TaskManager.Instance.Complete(taskId);
        }
        AnalyticsManager.CompleteTask(taskId);
        onWatered.Invoke();

        // Same path back
        yield return Move(pourPos, pourRot, pourPos, restRotation, tiltTime);
        yield return Move(pourPos, restRotation, raised, restRotation, flyTime);
        yield return Move(raised, restRotation, restPosition, restRotation, riseTime);

        SetColliders(true);
        pouring = false;
    }

    private IEnumerator Move(Vector3 fromPos, Quaternion fromRot, Vector3 toPos, Quaternion toRot, float time)
    {
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / time);
            transform.SetPositionAndRotation(Vector3.Lerp(fromPos, toPos, k), Quaternion.Slerp(fromRot, toRot, k));
            yield return null;
        }
        transform.SetPositionAndRotation(toPos, toRot);
    }

    private void SetColliders(bool on)
    {
        foreach (Collider c in colliders) if (c != null) c.enabled = on;
    }
}