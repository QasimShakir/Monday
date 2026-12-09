using UnityEngine;
using UnityEngine.Events;

public class Interactable : MonoBehaviour
{
    // This creates a customizable event list in your Unity Inspector
    public UnityEvent onInteract;

    [Tooltip("What the on-screen prompt says, after [E].")]
    public string prompt = "Inspect";

    public void TriggerInteraction()
    {
        onInteract.Invoke();
    }
}