using UnityEngine;

// Small helpers for the breakfast animations: copies of objects that are only for show,
// eggshell halves, flying bits of shell.
public static class BreakfastFx
{
    const int IgnoreRaycastLayer = 2;   // so shell bits never block the player's aim

    // A copy of an object's looks only (no physics, no scripts), at the same place
    public static Transform VisualCopy(GameObject source)
    {
        var root = new GameObject(source.name + " (fx)").transform;
        root.SetPositionAndRotation(source.transform.position, source.transform.rotation);

        foreach (MeshRenderer mr in source.GetComponentsInChildren<MeshRenderer>())
        {
            var mf = mr.GetComponent<MeshFilter>();
            if (mf == null || !mr.gameObject.activeInHierarchy) continue;

            var part = new GameObject(mr.name, typeof(MeshFilter), typeof(MeshRenderer));
            part.layer = IgnoreRaycastLayer;
            part.transform.SetParent(root, false);
            part.transform.SetPositionAndRotation(mr.transform.position, mr.transform.rotation);
            part.transform.localScale = mr.transform.lossyScale;
            part.GetComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            part.GetComponent<MeshRenderer>().sharedMaterials = mr.sharedMaterials;
        }
        return root;
    }

    // Half an eggshell: the bottom half of Unity's built-in sphere, top at y = 0, 1 unit wide
    // and 0.65 units deep. Scale it to the egg.
    public static Transform ShellHalf(Material shellMaterial, Vector3 position, Quaternion rotation, Vector3 scale)
    {
        var root = new GameObject("EggShell").transform;
        root.gameObject.layer = IgnoreRaycastLayer;

        GameObject cup = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.Destroy(cup.GetComponent<Collider>());
        cup.layer = IgnoreRaycastLayer;
        cup.transform.SetParent(root, false);
        cup.transform.localPosition = new Vector3(0f, -0.325f, 0f);
        cup.transform.localScale = new Vector3(1f, 0.65f, 1f);
        if (shellMaterial != null) cup.GetComponent<Renderer>().sharedMaterial = shellMaterial;

        root.SetPositionAndRotation(position, rotation);
        root.localScale = scale;
        return root;
    }

    // A blob of yolk (only for show)
    public static Transform Yolk(Material baseMaterial, Color color, Vector3 position, Vector3 scale)
    {
        GameObject yolk = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        yolk.name = "Yolk";
        Object.Destroy(yolk.GetComponent<Collider>());
        yolk.layer = IgnoreRaycastLayer;
        var r = yolk.GetComponent<Renderer>();
        if (baseMaterial != null) r.sharedMaterial = baseMaterial;
        r.material.color = color;
        yolk.transform.position = position;
        yolk.transform.localScale = scale;
        return yolk.transform;
    }

    // Bits of shell (and some yolk) flying off when an egg is smashed
    public static void Shatter(Material shellMaterial, Color yolkColor, Vector3 at, float eggWidth)
    {
        for (int i = 0; i < 9; i++)
        {
            Vector3 size = Vector3.one * eggWidth * Random.Range(0.18f, 0.32f);
            Transform bit = ShellHalf(shellMaterial, at + Random.insideUnitSphere * eggWidth * 0.2f, Random.rotation, size);
            Fly(bit.gameObject, eggWidth);
        }

        Transform yolk = Yolk(shellMaterial, yolkColor, at, Vector3.one * eggWidth * 0.5f);
        Fly(yolk.gameObject, eggWidth * 0.5f);
    }

    static void Fly(GameObject go, float speed)
    {
        var col = go.AddComponent<SphereCollider>();
        col.radius = 0.3f;
        var body = go.AddComponent<Rigidbody>();
        body.mass = 0.01f;
        Vector3 v = Random.insideUnitSphere;
        v.y = Mathf.Abs(v.y) + 0.6f;
        body.linearVelocity = v * speed * 6f;
        body.angularVelocity = Random.insideUnitSphere * 15f;
        Object.Destroy(go, 3f);
    }
}
