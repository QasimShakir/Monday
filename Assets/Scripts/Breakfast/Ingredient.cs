using UnityEngine;

// Marks a pickup as a breakfast ingredient (egg, orange or milk). Made by
// Tools > Breakfast > Create Fridge Items.
// Eggs smash if they hit something too hard (dropped from the hand instead of put down).
public class Ingredient : MonoBehaviour
{
    public enum Kind { Egg, Orange, Milk }

    public Kind kind;
    [Tooltip("Eggs only: hitting something faster than this smashes the egg.")]
    public float breakSpeed = 3f;

    bool smashed;

    void OnCollisionEnter(Collision collision)
    {
        if (kind != Kind.Egg || smashed) return;
        if (collision.relativeVelocity.magnitude < breakSpeed) return;

        smashed = true;
        Splat(collision.GetContact(0).point);
        if (BreakfastGame.Instance != null)
            BreakfastGame.Instance.Say("The egg smashed! Get another one.", 2.5f);
        Destroy(gameObject);
    }

    // A flat yellow puddle where the egg landed
    void Splat(Vector3 point)
    {
        Renderer egg = GetComponentInChildren<Renderer>();
        float size = egg != null ? egg.bounds.size.x : 0.2f;

        GameObject splat = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        splat.name = "EggSplat";
        Destroy(splat.GetComponent<Collider>());
        splat.transform.position = point + Vector3.up * size * 0.03f;
        splat.transform.localScale = new Vector3(size * 2.2f, size * 0.03f, size * 2.2f);

        Renderer r = splat.GetComponent<Renderer>();
        if (egg != null) r.sharedMaterial = egg.sharedMaterial;
        r.material.color = new Color(1f, 0.8f, 0.2f);
        Destroy(splat, 30f);
    }
}
