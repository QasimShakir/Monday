using UnityEngine;
using UnityEngine.AI;

// Fakes a running animation for a rat model without a rig: it bobs, rocks and waddles
// faster as the rat speeds up. Put this on the MODEL (child of the Rat object).
public class RatScurry : MonoBehaviour
{
    [SerializeField] private float stepsPerUnit = 0.8f;   // strides per unit travelled
    [SerializeField] private float bobHeight = 0.08f;
    [SerializeField] private float pitchAngle = 6f;
    [SerializeField] private float waddleAngle = 8f;
    [Tooltip("Speed at which the movement reaches full strength.")]
    [SerializeField] private float fullSpeed = 5f;

    private NavMeshAgent agent;
    private Vector3 basePosition;
    private Quaternion baseRotation;
    private float phase;
    private float strength;

    private void Awake()
    {
        agent = GetComponentInParent<NavMeshAgent>();
        basePosition = transform.localPosition;
        baseRotation = transform.localRotation;
    }

    private void LateUpdate()
    {
        if (agent == null) return;

        float speed = agent.velocity.magnitude;
        phase += speed * stepsPerUnit * 2f * Mathf.PI * Time.deltaTime;
        strength = Mathf.MoveTowards(strength, Mathf.Clamp01(speed / fullSpeed), 5f * Time.deltaTime);

        float bob = Mathf.Abs(Mathf.Sin(phase)) * bobHeight * strength;
        float pitch = Mathf.Cos(phase * 2f) * pitchAngle * strength;
        float waddle = Mathf.Sin(phase) * waddleAngle * strength;

        transform.localPosition = basePosition + Vector3.up * bob;
        // Applied in the parent's space, so the model can have any base rotation
        transform.localRotation = Quaternion.Euler(pitch, waddle, 0f) * baseRotation;
    }
}
