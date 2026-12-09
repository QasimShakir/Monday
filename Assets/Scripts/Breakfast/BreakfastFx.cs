using System.Collections.Generic;
using UnityEngine;

// Small helpers for the breakfast animations: copies of objects that are only for show,
// eggshell halves, flying bits of shell.
public static class BreakfastFx
{
    const int IgnoreRaycastLayer = 2;   // so shell bits never block the player's aim

    static Mesh shellHalf;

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

    // Half an eggshell: a cup with a jagged rim at y = 0, opening upwards, 1 unit wide and
    // 0.65 units deep. Scale it to the egg.
    public static Transform ShellHalf(Material shellMaterial, Vector3 position, Quaternion rotation, Vector3 scale)
    {
        var go = new GameObject("EggShell", typeof(MeshFilter), typeof(MeshRenderer));
        go.layer = IgnoreRaycastLayer;
        go.GetComponent<MeshFilter>().sharedMesh = ShellMesh();
        go.GetComponent<MeshRenderer>().sharedMaterial = shellMaterial;
        go.transform.SetPositionAndRotation(position, rotation);
        go.transform.localScale = scale;
        return go.transform;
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

    // A flat ring 1 unit across (outer edge), lying flat. 'inner' is the inner radius (outer is 0.5).
    public static Mesh RingMesh(float inner)
    {
        const int segments = 64;
        var verts = new Vector3[segments * 2];
        var tris = new int[segments * 6];
        for (int i = 0; i < segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            verts[i * 2] = dir * 0.5f;
            verts[i * 2 + 1] = dir * inner;
            int next = (i + 1) % segments, t = i * 6;
            tris[t] = i * 2; tris[t + 1] = i * 2 + 1; tris[t + 2] = next * 2;
            tris[t + 3] = next * 2; tris[t + 4] = i * 2 + 1; tris[t + 5] = next * 2 + 1;
        }
        var mesh = new Mesh { name = "Ring", vertices = verts, triangles = tris };
        mesh.RecalculateBounds();
        return mesh;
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

    static Mesh ShellMesh()
    {
        if (shellHalf != null) return shellHalf;

        // Side profile (radius, height): outside from the bottom up to the rim, then the inside back down
        const int steps = 10, segments = 28;
        const float radius = 0.5f, depth = 0.65f, wall = 0.04f;
        var profile = new List<Vector2>();
        for (int i = 0; i <= steps; i++)
        {
            float t = (float)i / steps * Mathf.PI * 0.5f;
            profile.Add(new Vector2(radius * Mathf.Sin(t), -depth * Mathf.Cos(t)));
        }
        for (int i = steps; i >= 0; i--)
        {
            float t = (float)i / steps * Mathf.PI * 0.5f;
            profile.Add(new Vector2((radius - wall) * Mathf.Sin(t), -(depth - wall) * Mathf.Cos(t)));
        }
        int rimA = steps, rimB = steps + 1;

        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (int i = 0; i < profile.Count; i++)
        {
            for (int j = 0; j <= segments; j++)
            {
                float a = j * Mathf.PI * 2f / segments;
                float y = profile[i].y;
                if (i == rimA || i == rimB) y += (j % 2 == 0 ? 0.09f : -0.06f);    // jagged crack
                verts.Add(new Vector3(profile[i].x * Mathf.Cos(a), y, profile[i].x * Mathf.Sin(a)));
            }
        }
        for (int i = 0; i < profile.Count - 1; i++)
        {
            for (int j = 0; j < segments; j++)
            {
                int a = i * (segments + 1) + j, b = a + segments + 1;
                tris.Add(a); tris.Add(b); tris.Add(b + 1);
                tris.Add(a); tris.Add(b + 1); tris.Add(a + 1);
            }
        }

        shellHalf = new Mesh { name = "EggShellHalf" };
        shellHalf.SetVertices(verts);
        shellHalf.SetTriangles(tris, 0);
        shellHalf.RecalculateNormals();
        shellHalf.RecalculateBounds();
        return shellHalf;
    }
}
