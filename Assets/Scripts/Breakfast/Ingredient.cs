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

    // A puddle of egg white with the yolk in it, where the egg landed (Unity's built-in shapes)
    void Splat(Vector3 point)
    {
        Renderer egg = GetComponentInChildren<Renderer>();
        float size = egg != null ? egg.bounds.size.x : 0.2f;
        Material look = egg != null ? egg.sharedMaterial : null;

        var splat = new GameObject("EggSplat").transform;
        splat.position = point;
        splat.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        // Egg white: a few overlapping flat discs so the edge isn't a perfect circle
        Color white = new Color(0.97f, 0.95f, 0.88f);
        SplatPart(PrimitiveType.Cylinder, splat, look, white, Vector3.up * size * 0.01f,
                  new Vector3(size * 1.9f, size * 0.01f, size * 1.6f));
        for (int i = 0; i < 3; i++)
        {
            Vector2 off = Random.insideUnitCircle * size * 0.55f;
            float d = size * Random.Range(0.7f, 1.1f);
            SplatPart(PrimitiveType.Cylinder, splat, look, white, new Vector3(off.x, size * 0.012f, off.y),
                      new Vector3(d, size * 0.01f, d));
        }

        // Yolk: a squashed sphere
        SplatPart(PrimitiveType.Sphere, splat, look, new Color(1f, 0.72f, 0.1f), Vector3.up * size * 0.05f,
                  new Vector3(size * 0.65f, size * 0.18f, size * 0.65f));

        Destroy(splat.gameObject, 30f);
    }

    static void SplatPart(PrimitiveType shape, Transform parent, Material look, Color color, Vector3 localPos, Vector3 scale)
    {
        GameObject part = GameObject.CreatePrimitive(shape);
        Destroy(part.GetComponent<Collider>());
        part.layer = 2;     // Ignore Raycast: never blocks the player's aim
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPos;
        part.transform.localScale = scale;
        Renderer r = part.GetComponent<Renderer>();
        if (look != null) r.sharedMaterial = look;
        r.material.color = color;
    }
}
