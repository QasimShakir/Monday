using UnityEngine;

public class DoorController : MonoBehaviour
{
    // Every door opens this far, whatever Open Angle says
    public const float SwingAngle = 70f;

    public bool isOpen = false;
    [Tooltip("A locked door won't open. The key hunt keeps the main door locked until the player may leave.")]
    public bool locked = false;
    [Tooltip("Only the sign is used: positive or negative picks which way the door swings. It always opens 70 degrees.")]
    public float openAngle = 70f;
    public float swingSpeed = 5f;

    // Pressing E on the door while it's locked
    public event System.Action TriedWhileLocked;

    private Quaternion closedRotation;
    private Quaternion openRotation;

    void Start()
    {
        closedRotation = transform.localRotation;
        float angle = openAngle < 0f ? -SwingAngle : SwingAngle;
        openRotation = Quaternion.Euler(transform.localEulerAngles + Vector3.up * angle);
    }

    void Update()
    {
        // Smoothly rotates towards the open or closed position every frame
        Quaternion targetRotation = isOpen ? openRotation : closedRotation;
        transform.localRotation = Quaternion.Slerp(transform.localRotation, targetRotation, Time.deltaTime * swingSpeed);
    }

    // We will trigger this function using your Interactable script
    public void ToggleDoor()
    {
        if (locked && !isOpen)
        {
            TriedWhileLocked?.Invoke();
            return;
        }
        isOpen = !isOpen;
    }
}