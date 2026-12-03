using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// The rat's brain: a finite state machine that moves with a NavMeshAgent.
//
//   Hidden  --(player looks under its spot)-->  Fleeing
//   Fleeing --(player is far enough away)---->  Wandering
//   Wandering --(calm for a while)----------->  GoingToHide --(arrived)--> Hidden
//   Wandering / GoingToHide --(player gets close)--> Fleeing
//   any visible state --(player grabs it)---->  Caught
//
// Fleeing burns stamina. An exhausted rat is slow, which is the player's chance to grab it.
[RequireComponent(typeof(NavMeshAgent))]
public class RatAI : MonoBehaviour
{
    public enum State { Hidden, Fleeing, Wandering, GoingToHide, Caught }

    // Distances are world units. The apartment is scaled up: the room is about 47 x 37 units.
    [Header("Senses")]
    [Tooltip("Player closer than this: run.")]
    [SerializeField] private float fleeRadius = 10f;
    [Tooltip("Player farther than this: calm down. Keep it larger than Flee Radius.")]
    [SerializeField] private float safeRadius = 15f;

    [Header("Speeds (player walks at 5)")]
    [SerializeField] private float panicSpeed = 9f;
    [SerializeField] private float fleeSpeed = 6.5f;
    [SerializeField] private float hideSpeed = 5f;
    [SerializeField] private float wanderSpeed = 2f;
    [SerializeField] private float tiredSpeed = 2.5f;
    [Tooltip("Seconds of panic speed after being found.")]
    [SerializeField] private float panicTime = 1f;

    [Header("Choosing where to flee")]
    [SerializeField] private float fleeDistance = 12f;
    [SerializeField] private int fleeSamples = 12;
    [SerializeField] private float repathInterval = 0.25f;

    [Header("Stamina (seconds of fleeing)")]
    [SerializeField] private float maxStamina = 6f;
    [SerializeField] private float staminaRecovery = 0.5f;
    [Tooltip("Max stamina lost each time it is found, so the hunt always ends.")]
    [SerializeField] private float staminaLossPerFlush = 1f;
    [SerializeField] private float lowestMaxStamina = 2f;

    [Header("Hiding")]
    [SerializeField] private float calmTimeBeforeHiding = 2f;
    [Tooltip("This close to its hiding spot it dives in even if the player is near.")]
    [SerializeField] private float diveDistance = 3f;

    [Header("Optional")]
    [SerializeField] private Animator animator;
    [Tooltip("Float parameter set to the rat's speed. Without it, playback speed is scaled instead.")]
    [SerializeField] private string speedParameter = "Speed";
    [SerializeField] private AudioClip scratchLoop;
    [SerializeField] private AudioClip squeak;

    private NavMeshAgent agent;
    private NavMeshPath path;
    private NavMeshQueryFilter filter;
    private Renderer[] renderers;
    private AudioSource audioSource;
    private bool hasSpeedParameter;

    private Transform player;
    private IReadOnlyList<LookUnderSpot> spots;
    private LookUnderSpot targetSpot;

    private float currentMaxStamina;
    private float stamina;
    private float panicTimer;
    private float calmTimer;
    private float repathTimer;

    public State CurrentState { get; private set; } = State.Hidden;
    public LookUnderSpot CurrentSpot { get; private set; }   // only set while Hidden
    public bool IsExhausted { get; private set; }
    public bool IsExposed => CurrentState == State.Fleeing
                          || CurrentState == State.Wandering
                          || CurrentState == State.GoingToHide;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        path = new NavMeshPath();
        filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        renderers = GetComponentsInChildren<Renderer>();

        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null && animator.runtimeAnimatorController != null)
            foreach (AnimatorControllerParameter p in animator.parameters)
                if (p.name == speedParameter && p.type == AnimatorControllerParameterType.Float)
                    hasSpeedParameter = true;

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 1f;      // 3D, so the player can locate the scratching
        audioSource.minDistance = 2f;
        audioSource.maxDistance = 25f;
        audioSource.rolloffMode = AudioRolloffMode.Linear;
    }

    // ---------- Called by RatHuntMinigame ----------

    public void Init(Transform playerTransform, IReadOnlyList<LookUnderSpot> hidingSpots)
    {
        player = playerTransform;
        spots = hidingSpots;
        ResetStamina();
    }

    public void ResetStamina()
    {
        currentMaxStamina = maxStamina;
        stamina = maxStamina;
        IsExhausted = false;
    }

    public void HideAt(LookUnderSpot spot)
    {
        if (!spot.TryGetNavPoint(filter, out Vector3 point))
            Debug.LogWarning("[Rat] No Rat NavMesh within 3 units of the hide point of '" + spot.name +
                             "'. Move the hide point or rebake.", spot);
        else
            agent.Warp(point);

        CurrentState = State.Hidden;
        CurrentSpot = spot;
        targetSpot = null;
        StopMoving();
        SetVisible(false);
    }

    public void FlushOut()
    {
        if (CurrentState != State.Hidden) return;

        currentMaxStamina = Mathf.Max(lowestMaxStamina, currentMaxStamina - staminaLossPerFlush);
        stamina = currentMaxStamina;
        IsExhausted = false;
        panicTimer = panicTime;

        CurrentSpot = null;
        SetVisible(true);
        audioSource.Stop();
        PlaySqueak();
        StartFleeing();
    }

    public void Catch()
    {
        CurrentState = State.Caught;
        CurrentSpot = null;
        StopMoving();
        audioSource.Stop();
        PlaySqueak();
        SetVisible(false);
    }

    // ---------- State machine ----------

    private void Update()
    {
        if (CurrentState == State.Hidden) UpdateScratching();

        if (player == null || !IsExposed || !agent.isOnNavMesh) return;

        float playerDistance = FlatDistance(transform.position, player.position);

        UpdateStamina();

        switch (CurrentState)
        {
            case State.Fleeing:     UpdateFleeing(playerDistance);     break;
            case State.Wandering:   UpdateWandering(playerDistance);   break;
            case State.GoingToHide: UpdateGoingToHide(playerDistance); break;
        }

        UpdateSpeed();
        UpdateAnimation();
    }

    // Scratches while hidden, but stays quiet until the morning sequence is over
    private void UpdateScratching()
    {
        if (scratchLoop == null || audioSource.isPlaying) return;

        MorningSequenceManager morning = MorningSequenceManager.Instance;
        if (morning != null && !morning.IsFinished) return;

        audioSource.clip = scratchLoop;
        audioSource.loop = true;
        audioSource.Play();
    }

    private void StartFleeing()
    {
        CurrentState = State.Fleeing;
        targetSpot = null;
        repathTimer = 0f;
    }

    private void UpdateFleeing(float playerDistance)
    {
        if (playerDistance > safeRadius && panicTimer <= 0f)
        {
            CurrentState = State.Wandering;
            calmTimer = 0f;
            agent.ResetPath();
            return;
        }

        repathTimer -= Time.deltaTime;
        if (repathTimer > 0f) return;
        repathTimer = repathInterval;

        if (TryFindFleePoint(out Vector3 point)) agent.SetDestination(point);
    }

    private void UpdateWandering(float playerDistance)
    {
        if (playerDistance < fleeRadius) { StartFleeing(); return; }

        calmTimer += Time.deltaTime;
        if (calmTimer >= calmTimeBeforeHiding)
        {
            calmTimer = 0f; // if every spot is guarded, sniff around some more and try again
            targetSpot = ChooseHidingSpot(out Vector3 point);
            if (targetSpot != null)
            {
                agent.SetDestination(point);
                CurrentState = State.GoingToHide;
                return;
            }
        }

        if (HasArrived() && TrySamplePoint(RandomPointNearby(5f), out Vector3 wanderPoint))
            agent.SetDestination(wanderPoint);
    }

    private void UpdateGoingToHide(float playerDistance)
    {
        if (HasArrived()) { HideAt(targetSpot); return; }

        bool aboutToDive = !agent.pathPending && agent.remainingDistance < diveDistance;
        if (playerDistance < fleeRadius && !aboutToDive) StartFleeing();
    }

    // ---------- Decisions ----------

    // Tests points in a circle around the rat and scores each one: far from the player is good,
    // a direction that leads past the player is bad, unreachable or long detours are skipped.
    private bool TryFindFleePoint(out Vector3 best)
    {
        best = transform.position;
        float bestScore = float.MinValue;

        Vector3 away = transform.position - player.position;
        away.y = 0f;
        away.Normalize();

        for (int i = 0; i < fleeSamples; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, 360f * i / fleeSamples, 0f) * Vector3.forward;
            if (!TrySamplePoint(transform.position + dir * fleeDistance, out Vector3 point)) continue;
            if (!TryGetPathLength(point, out float length) || length > fleeDistance * 2.5f) continue;

            float score = FlatDistance(point, player.position) + 2f * Vector3.Dot(dir, away);
            if (score > bestScore) { bestScore = score; best = point; }
        }
        return bestScore > float.MinValue;
    }

    // Prefers spots that are far from the player and quick to reach.
    private LookUnderSpot ChooseHidingSpot(out Vector3 bestPoint)
    {
        LookUnderSpot best = null;
        bestPoint = transform.position;
        float bestScore = float.MinValue;

        foreach (LookUnderSpot spot in spots)
        {
            if (!spot.TryGetNavPoint(filter, out Vector3 point)) continue;

            float playerToSpot = FlatDistance(point, player.position);
            if (playerToSpot < fleeRadius) continue;
            if (!TryGetPathLength(point, out float length)) continue;

            float score = playerToSpot - 0.5f * length;
            if (score > bestScore) { bestScore = score; best = spot; bestPoint = point; }
        }
        return best;
    }

    // ---------- Movement helpers ----------

    private void UpdateStamina()
    {
        if (panicTimer > 0f) panicTimer -= Time.deltaTime;

        float change = CurrentState == State.Fleeing ? -1f : staminaRecovery;
        stamina = Mathf.Clamp(stamina + change * Time.deltaTime, 0f, currentMaxStamina);

        if (stamina <= 0f) IsExhausted = true;
        else if (stamina >= currentMaxStamina * 0.5f) IsExhausted = false;
    }

    private void UpdateSpeed()
    {
        float speed = CurrentState == State.Wandering ? wanderSpeed
                    : CurrentState == State.GoingToHide ? hideSpeed
                    : panicTimer > 0f ? panicSpeed
                    : fleeSpeed;
        agent.speed = IsExhausted ? Mathf.Min(speed, tiredSpeed) : speed;
    }

    private void UpdateAnimation()
    {
        if (animator == null) return;
        float speed = agent.velocity.magnitude;
        if (hasSpeedParameter) animator.SetFloat(speedParameter, speed);
        else animator.speed = Mathf.Clamp(speed / 5f, 0.2f, 2.5f);
    }

    private bool HasArrived() => !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.3f;

    private void StopMoving()
    {
        if (agent.isOnNavMesh) agent.ResetPath();
        agent.velocity = Vector3.zero;
    }

    private Vector3 RandomPointNearby(float radius)
    {
        Vector2 offset = Random.insideUnitCircle * radius;
        return transform.position + new Vector3(offset.x, 0f, offset.y);
    }

    private bool TrySamplePoint(Vector3 position, out Vector3 point)
    {
        bool found = NavMesh.SamplePosition(position, out NavMeshHit hit, 3f, filter);
        point = found ? hit.position : position;
        return found;
    }

    private bool TryGetPathLength(Vector3 destination, out float length)
    {
        length = 0f;
        if (!NavMesh.CalculatePath(transform.position, destination, filter, path)) return false;
        if (path.status != NavMeshPathStatus.PathComplete) return false;

        Vector3[] corners = path.corners;
        for (int i = 1; i < corners.Length; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
        return true;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = b.y = 0f;
        return Vector3.Distance(a, b);
    }

    private void SetVisible(bool visible)
    {
        foreach (Renderer r in renderers) r.enabled = visible;
    }

    private void PlaySqueak()
    {
        if (squeak != null) audioSource.PlayOneShot(squeak);
    }

    // Select the rat in Play mode to see its senses and current path.
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, fleeRadius);
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, safeRadius);

        if (agent == null || !agent.hasPath) return;
        Gizmos.color = Color.yellow;
        Vector3[] corners = agent.path.corners;
        for (int i = 1; i < corners.Length; i++) Gizmos.DrawLine(corners[i - 1], corners[i]);
    }
}
