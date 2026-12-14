using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Tools > Breakfast > ...
//   Create Fridge Items / Create Counter Items: one group of objects in the middle of the
//     Scene view. Nothing is placed in the kitchen: move them where they belong yourself.
//   Rebuild Looks Of Placed Items: redoes the shapes and materials of breakfast items already
//     in the scene, keeping where you put them.
// Nothing else in the scene is touched. Ctrl+Z undoes each one.
//
// The shapes are made in code (turned like on a lathe) and saved in Assets/Breakfast/Meshes,
// the materials in Assets/Breakfast/Materials.
public static class BreakfastItemsMenu
{
    // Scene size compared with real life (the apartment is built about 4.7x real size).
    // Sizes below are real-world metres; if items look too big or small, scale the group.
    const float K = 4.7f;

    const string Folder = "Assets/Art/Breakfast";

    // ---------- Menu ----------

    [MenuItem("Tools/Breakfast/Create Fridge Items")]
    static void CreateFridgeItems()
    {
        Begin("Create fridge items");
        Transform group = Group("Breakfast - Fridge Items");

        for (int i = 0; i < 5; i++) NewIngredient("Egg", Ingredient.Kind.Egg, group, new Vector3(i * 0.07f, 0f, 0f), 0.06f);
        for (int i = 0; i < 4; i++) NewIngredient("Orange", Ingredient.Kind.Orange, group, new Vector3(i * 0.1f, 0f, 0.12f), 0.2f);
        NewIngredient("Milk", Ingredient.Kind.Milk, group, new Vector3(0.45f, 0f, 0.05f), 1f);

        Finish(group);
    }

    [MenuItem("Tools/Breakfast/Create Counter Items")]
    static void CreateCounterItems()
    {
        Begin("Create counter items");
        Transform group = Group("Breakfast - Counter Items");

        NewTool("Bowl", BreakfastItem.Role.Bowl, group, new Vector3(0f, 0f, 0f), 0.4f);
        NewTool("Whisk", BreakfastItem.Role.Whisk, group, new Vector3(0f, 0f, 0.2f), 0.1f);
        NewTool("Pan", BreakfastItem.Role.Pan, group, new Vector3(0.3f, 0f, 0f), 1f);
        NewTool("Spatula", BreakfastItem.Role.Spatula, group, new Vector3(0.35f, 0f, 0.22f), 0.1f);
        NewTool("Plate", BreakfastItem.Role.Plate, group, new Vector3(0.75f, 0f, 0f), 0.4f);
        NewTool("Juicer", BreakfastItem.Role.Juicer, group, new Vector3(1.0f, 0f, 0f), 0.3f);
        NewTool("Glass", BreakfastItem.Role.Glass, group, new Vector3(1.0f, 0f, 0.16f), 0.2f);
        NewTool("Burner", BreakfastItem.Role.Burner, group, new Vector3(0.3f, 0f, -0.35f), 0f);
        NewTool("StoveKnob", BreakfastItem.Role.StoveKnob, group, new Vector3(0.3f, 0.03f, -0.55f), 0f);

        Finish(group);
    }

    [MenuItem("Tools/Breakfast/Rebuild Looks Of Placed Items")]
    static void RebuildLooks()
    {
        Begin("Rebuild breakfast looks");
        int count = 0;

        foreach (Ingredient ing in Object.FindObjectsByType<Ingredient>(FindObjectsSortMode.None))
        {
            Collider[] old = Clear(ing.gameObject);
            BuildIngredient(ing.gameObject, ing.kind);
            RemoveOld(old);
            StayPut(ing.gameObject);
            count++;
        }
        foreach (BreakfastItem item in Object.FindObjectsByType<BreakfastItem>(FindObjectsSortMode.None))
        {
            Collider[] old = Clear(item.gameObject);
            BuildTool(item.gameObject, item);
            RemoveOld(old);
            StayPut(item.gameObject);
            count++;
        }

        Undo.CollapseUndoOperations(undoGroup);
        Debug.Log("[Breakfast] Rebuilt " + count + " items.");
    }

    // ---------- Making and rebuilding ----------

    static int undoGroup;

    static void Begin(string name)
    {
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName(name);
        undoGroup = Undo.GetCurrentGroup();
    }

    static Transform Group(string name)
    {
        var group = new GameObject(name).transform;
        Undo.RegisterCreatedObjectUndo(group.gameObject, name);
        SceneView view = SceneView.lastActiveSceneView;
        group.position = view != null ? view.pivot : Vector3.zero;
        return group;
    }

    static void Finish(Transform group)
    {
        Undo.CollapseUndoOperations(undoGroup);
        Selection.activeGameObject = group.gameObject;
        if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
    }

    static GameObject NewItem(string name, Transform group, Vector3 at)
    {
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, name);
        go.transform.SetParent(group, false);
        go.transform.localPosition = at * K;
        return go;
    }

    static void NewIngredient(string name, Ingredient.Kind kind, Transform group, Vector3 at, float mass)
    {
        GameObject go = NewItem(name, group, at);
        go.AddComponent<Ingredient>().kind = kind;
        BuildIngredient(go, kind);
        Pickup(go, mass, kind != Ingredient.Kind.Milk);
    }

    static void NewTool(string name, BreakfastItem.Role role, Transform group, Vector3 at, float mass)
    {
        GameObject go = NewItem(name, group, at);
        var item = go.AddComponent<BreakfastItem>();
        item.role = role;
        BuildTool(go, item);
        if (mass > 0f) Pickup(go, mass, false);
    }

    // Removes the old look (children). Returns the old colliders: they're removed only after
    // the new one is added, because Pickupable won't allow being left without one.
    static Collider[] Clear(GameObject go)
    {
        for (int i = go.transform.childCount - 1; i >= 0; i--)
            Undo.DestroyObjectImmediate(go.transform.GetChild(i).gameObject);
        return go.GetComponents<Collider>();
    }

    // Breakfast items stay where they're put instead of falling
    static void StayPut(GameObject go)
    {
        var pickup = go.GetComponent<Pickupable>();
        if (pickup == null) return;
        Undo.RecordObject(pickup, "Stay put");
        pickup.stayPut = true;
    }

    static void RemoveOld(Collider[] old)
    {
        foreach (Collider c in old) if (c != null) Undo.DestroyObjectImmediate(c);
    }

    static void Pickup(GameObject go, float mass, bool noRolling)
    {
        var body = go.AddComponent<Rigidbody>();
        body.mass = mass;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        if (noRolling) body.constraints = RigidbodyConstraints.FreezeRotation;
        go.AddComponent<Pickupable>().stayPut = true;
    }

    // ---------- Ingredients ----------

    static void BuildIngredient(GameObject go, Ingredient.Kind kind)
    {
        switch (kind)
        {
            case Ingredient.Kind.Egg:
                Part(go, "Shell", EggMesh(), Vector3.zero, Mat("Egg", new Color(0.96f, 0.9f, 0.78f), 0.35f));
                Sphere(go, new Vector3(0f, 0.028f, 0f), 0.026f);
                break;

            case Ingredient.Kind.Orange:
                Part(go, "Peel", OrangeMesh(), Vector3.zero, Mat("Orange", new Color(1f, 0.5f, 0.04f), 0.45f));
                Part(go, "Stem", Prim(PrimitiveType.Cylinder), new Vector3(0f, 0.075f, 0f), Mat("Stem", new Color(0.3f, 0.22f, 0.1f), 0.2f), default, new Vector3(0.006f, 0.004f, 0.006f));
                Part(go, "Leaf", Prim(PrimitiveType.Sphere), new Vector3(0.012f, 0.077f, 0f), Mat("Leaf", new Color(0.2f, 0.5f, 0.15f), 0.5f), new Vector3(0f, 0f, -15f), new Vector3(0.025f, 0.003f, 0.012f));
                Sphere(go, new Vector3(0f, 0.037f, 0f), 0.039f);
                break;

            case Ingredient.Kind.Milk:
                Material carton = Mat("Carton", new Color(0.97f, 0.97f, 0.95f), 0.25f);
                Material blue = Mat("CartonBlue", new Color(0.15f, 0.4f, 0.85f), 0.3f);
                Part(go, "Carton", Prim(PrimitiveType.Cube), new Vector3(0f, 0.08f, 0f), carton, default, new Vector3(0.07f, 0.16f, 0.07f));
                Part(go, "Roof", Prim(PrimitiveType.Cube), new Vector3(0f, 0.16f, 0f), carton, new Vector3(45f, 0f, 0f), new Vector3(0.07f, 0.0495f, 0.0495f));
                Part(go, "Fin", Prim(PrimitiveType.Cube), new Vector3(0f, 0.198f, 0f), carton, default, new Vector3(0.07f, 0.012f, 0.004f));
                Part(go, "Band", Prim(PrimitiveType.Cube), new Vector3(0f, 0.065f, 0f), blue, default, new Vector3(0.0715f, 0.06f, 0.0715f));
                Part(go, "Cap", Prim(PrimitiveType.Cylinder), new Vector3(0.018f, 0.18f, 0.013f), blue, new Vector3(45f, 0f, 0f), new Vector3(0.018f, 0.004f, 0.018f));
                Box(go, new Vector3(0f, 0.1f, 0f), new Vector3(0.07f, 0.2f, 0.07f));
                break;
        }
    }

    // ---------- Tools ----------

    static void BuildTool(GameObject go, BreakfastItem item)
    {
        Undo.RecordObject(item, "Rebuild");
        item.contents = null;
        item.turnPart = null;

        Material steel = Mat("Steel", new Color(0.78f, 0.78f, 0.8f), 0.8f, 1f, cullOff: true);
        Material black = Mat("BlackPlastic", new Color(0.06f, 0.06f, 0.065f), 0.35f);
        Material contents = Mat("Contents", new Color(1f, 0.85f, 0.3f), 0.75f);

        switch (item.role)
        {
            case BreakfastItem.Role.Bowl:
                Part(go, "Body", Lathe("Bowl", new[] {
                    V(0f, 0f), V(0.045f, 0f), V(0.047f, 0.007f), V(0.07f, 0.02f), V(0.09f, 0.045f),
                    V(0.1f, 0.078f), V(0.1f, 0.085f), V(0.094f, 0.085f), V(0.094f, 0.078f), V(0.084f, 0.047f),
                    V(0.064f, 0.024f), V(0.035f, 0.014f), V(0f, 0.013f) }),
                    Vector3.zero, Mat("Ceramic", new Color(0.35f, 0.55f, 0.78f), 0.85f));
                item.contents = Contents(go, Puddle("BowlFill", 0.068f, 0.008f), new Vector3(0f, 0.028f, 0f), contents);
                Box(go, new Vector3(0f, 0.043f, 0f), new Vector3(0.2f, 0.086f, 0.2f));
                break;

            case BreakfastItem.Role.Whisk:
                Part(go, "Handle", Lathe("WhiskHandle", new[] {
                    V(0f, 0f), V(0.006f, 0f), V(0.008f, 0.015f), V(0.012f, 0.1f), V(0.013f, 0.115f), V(0f, 0.12f) }),
                    new Vector3(-0.02f, 0.042f, 0f), Mat("Wood", new Color(0.6f, 0.4f, 0.22f), 0.3f), new Vector3(0f, 0f, 90f));
                Part(go, "Wires", WhiskWires(), new Vector3(-0.02f, 0.042f, 0f), steel);
                Box(go, new Vector3(-0.01f, 0.042f, 0f), new Vector3(0.26f, 0.084f, 0.084f));
                break;

            case BreakfastItem.Role.Pan:
                Part(go, "Body", Lathe("Pan", new[] {
                    V(0f, 0f), V(0.108f, 0f), V(0.113f, 0.004f), V(0.13f, 0.045f), V(0.126f, 0.046f),
                    V(0.11f, 0.009f), V(0.105f, 0.006f), V(0f, 0.006f) }),
                    Vector3.zero, Mat("NonStick", new Color(0.1f, 0.1f, 0.11f), 0.6f, 0.3f));
                Part(go, "Handle", Lathe("PanHandle", new[] {
                    V(0f, 0f), V(0.011f, 0f), V(0.012f, 0.02f), V(0.013f, 0.17f), V(0.016f, 0.185f), V(0.016f, 0.195f), V(0f, 0.2f) }),
                    new Vector3(0.12f, 0.036f, 0f), black, new Vector3(0f, 0f, -80f));
                item.contents = Contents(go, Puddle("PanFill", 0.1f, 0.006f), new Vector3(0f, 0.006f, 0f), contents);
                Box(go, new Vector3(0.09f, 0.03f, 0f), new Vector3(0.44f, 0.06f, 0.26f));
                break;

            case BreakfastItem.Role.Spatula:
                Part(go, "Handle", Lathe("SpatulaHandle", new[] {
                    V(0f, 0f), V(0.006f, 0f), V(0.008f, 0.02f), V(0.011f, 0.12f), V(0.011f, 0.13f), V(0f, 0.132f) }),
                    new Vector3(-0.025f, 0.014f, 0f), Mat("Wood", new Color(0.6f, 0.4f, 0.22f), 0.3f), new Vector3(0f, 0f, 90f));
                Part(go, "Neck", Prim(PrimitiveType.Cube), new Vector3(-0.012f, 0.009f, 0f), black, new Vector3(0f, 0f, -24f), new Vector3(0.028f, 0.004f, 0.014f));
                Part(go, "BladeBack", Prim(PrimitiveType.Cube), new Vector3(0.005f, 0.0025f, 0f), black, default, new Vector3(0.01f, 0.003f, 0.075f));
                Part(go, "BladeFront", Prim(PrimitiveType.Cube), new Vector3(0.097f, 0.0025f, 0f), black, default, new Vector3(0.006f, 0.003f, 0.075f));
                for (int i = 0; i < 4; i++)
                    Part(go, "Slat", Prim(PrimitiveType.Cube), new Vector3(0.052f, 0.0025f, -0.031f + i * 0.0207f), black, default, new Vector3(0.088f, 0.003f, 0.013f));
                Box(go, new Vector3(-0.03f, 0.012f, 0f), new Vector3(0.26f, 0.025f, 0.075f));
                break;

            case BreakfastItem.Role.Plate:
                Part(go, "Body", Lathe("Plate", new[] {
                    V(0f, 0f), V(0.06f, 0f), V(0.062f, 0.005f), V(0.08f, 0.008f), V(0.12f, 0.018f), V(0.125f, 0.021f),
                    V(0.121f, 0.022f), V(0.114f, 0.017f), V(0.076f, 0.01f), V(0f, 0.009f) }),
                    Vector3.zero, Mat("PlateWhite", new Color(0.96f, 0.96f, 0.94f), 0.85f));
                item.contents = Contents(go, Puddle("Omelette", 0.07f, 0.012f), new Vector3(0f, 0.009f, 0f), contents, new Vector3(1f, 1f, 0.6f));
                Box(go, new Vector3(0f, 0.011f, 0f), new Vector3(0.25f, 0.022f, 0.25f));
                break;

            case BreakfastItem.Role.Juicer:
                Material plastic = Mat("JuicerPlastic", new Color(0.72f, 0.9f, 0.62f), 0.65f);
                Part(go, "Dish", Lathe("JuicerDish", new[] {
                    V(0f, 0f), V(0.06f, 0f), V(0.065f, 0.004f), V(0.075f, 0.026f), V(0.078f, 0.03f), V(0.073f, 0.031f),
                    V(0.068f, 0.008f), V(0.03f, 0.006f), V(0f, 0.006f) }),
                    Vector3.zero, plastic);
                Part(go, "Cone", Lathe("JuicerCone", new[] {
                    V(0f, 0f), V(0.03f, 0f), V(0.028f, 0.006f), V(0.023f, 0.035f), V(0.013f, 0.062f), V(0f, 0.078f) },
                    48, a => 1f + 0.12f * Mathf.Cos(a * 12f)),
                    Vector3.zero, plastic);
                item.contents = Contents(go, Prim(PrimitiveType.Cylinder), new Vector3(0f, 0.016f, 0f), contents, new Vector3(0.132f, 0.01f, 0.132f));
                Box(go, new Vector3(0f, 0.04f, 0f), new Vector3(0.156f, 0.08f, 0.156f));
                break;

            case BreakfastItem.Role.Glass:
                Part(go, "Body", Lathe("Glass", new[] {
                    V(0f, 0f), V(0.031f, 0f), V(0.032f, 0.003f), V(0.036f, 0.12f), V(0.033f, 0.12f), V(0.0295f, 0.011f), V(0f, 0.011f) }),
                    Vector3.zero, Mat("Glass", new Color(0.85f, 0.95f, 1f, 0.22f), 0.95f, transparent: true));
                item.contents = Contents(go, Prim(PrimitiveType.Cylinder), new Vector3(0f, 0.0625f, 0f), contents, new Vector3(0.058f, 0.0515f, 0.058f));
                Box(go, new Vector3(0f, 0.06f, 0f), new Vector3(0.072f, 0.12f, 0.072f));
                break;

            case BreakfastItem.Role.Burner:
                Material burnerMetal = Mat("BurnerMetal", new Color(0.13f, 0.13f, 0.14f), 0.5f, 0.6f);
                Part(go, "Base", Lathe("BurnerBase", new[] { V(0f, 0f), V(0.055f, 0f), V(0.055f, 0.004f), V(0.05f, 0.005f), V(0f, 0.005f) }), Vector3.zero, burnerMetal);
                Part(go, "Cap", Lathe("BurnerCap", new[] { V(0f, 0.004f), V(0.035f, 0.004f), V(0.04f, 0.011f), V(0.036f, 0.016f), V(0f, 0.018f) }), Vector3.zero, burnerMetal);
                item.contents = Part(go, "Flame", Ring("BurnerFlame", 0.045f, 0.009f, 0.0035f), Vector3.zero,
                                     Mat("Flame", new Color(0.12f, 0.12f, 0.13f), 0.5f, emission: true));
                item.radius = 0.15f * K;
                break;

            case BreakfastItem.Role.StoveKnob:
                var dial = new GameObject("Dial");
                Undo.RegisterCreatedObjectUndo(dial, "Dial");
                dial.transform.SetParent(go.transform, false);
                Part(dial, "Cap", Lathe("Knob", new[] {
                    V(0f, 0f), V(0.022f, 0f), V(0.022f, 0.004f), V(0.02f, 0.016f), V(0.017f, 0.02f), V(0f, 0.021f) }),
                    Vector3.zero, black, new Vector3(90f, 0f, 0f));
                Part(dial, "Grip", Prim(PrimitiveType.Cube), new Vector3(0f, 0f, 0.024f), black, default, new Vector3(0.008f, 0.032f, 0.008f));
                Part(dial, "Mark", Prim(PrimitiveType.Cube), new Vector3(0f, 0.011f, 0.0285f), Mat("White", Color.white, 0.4f), default, new Vector3(0.0035f, 0.009f, 0.002f));
                item.turnPart = dial.transform;
                Box(go, new Vector3(0f, 0f, 0.014f), new Vector3(0.048f, 0.048f, 0.03f));
                break;
        }
    }

    // ---------- Parts and colliders ----------

    static Vector2 V(float r, float y) => new Vector2(r, y);

    static readonly Dictionary<PrimitiveType, Mesh> prims = new Dictionary<PrimitiveType, Mesh>();

    static Mesh Prim(PrimitiveType type)
    {
        if (prims.TryGetValue(type, out Mesh m) && m != null) return m;
        GameObject tmp = GameObject.CreatePrimitive(type);
        m = tmp.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(tmp);
        prims[type] = m;
        return m;
    }

    // A visible piece with no collider. Custom meshes are in real metres (scale 1 = real size);
    // for Unity's primitives 'size' is the size in metres.
    static Renderer Part(GameObject parent, string name, Mesh mesh, Vector3 pos, Material mat,
                         Vector3 euler = default, Vector3? size = null)
    {
        var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        Undo.RegisterCreatedObjectUndo(part, name);
        part.transform.SetParent(parent.transform, false);
        part.transform.localPosition = pos * K;
        part.transform.localEulerAngles = euler;
        part.transform.localScale = (size ?? Vector3.one) * K;
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        var r = part.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        return r;
    }

    // Starts hidden: the game shows it when there's something in it
    static Renderer Contents(GameObject parent, Mesh mesh, Vector3 pos, Material mat, Vector3? size = null)
    {
        Renderer r = Part(parent, "Contents", mesh, pos, mat, default, size);
        r.gameObject.SetActive(false);
        return r;
    }

    static void Box(GameObject go, Vector3 center, Vector3 size)
    {
        var box = Undo.AddComponent<BoxCollider>(go);
        box.center = center * K;
        box.size = size * K;
    }

    static void Sphere(GameObject go, Vector3 center, float radius)
    {
        var s = Undo.AddComponent<SphereCollider>(go);
        s.center = center * K;
        s.radius = radius * K;
    }

    // ---------- Meshes ----------

    static Mesh EggMesh()
    {
        const int n = 18;
        var p = new Vector2[n + 1];
        for (int i = 0; i <= n; i++)
        {
            float t = (float)i / n;
            float r = 0.0225f * 2f * Mathf.Sqrt(t * (1f - t)) * (1f + 0.2f * (0.45f - t));
            p[i] = V(r, t * 0.058f);
        }
        return Lathe("Egg", p);
    }

    static Mesh OrangeMesh()
    {
        const int n = 18;
        var p = new Vector2[n + 1];
        for (int i = 0; i <= n; i++)
        {
            float b = Mathf.Lerp(-90f, 90f, (float)i / n) * Mathf.Deg2Rad;
            p[i] = V(0.04f * Mathf.Cos(b), 0.037f * (1f + Mathf.Sin(b)));
        }
        return Lathe("Orange", p);
    }

    // A flat round blob of liquid, bottom at 0
    static Mesh Puddle(string name, float radius, float thickness)
    {
        return Lathe(name, new[] {
            V(0f, 0f), V(radius * 0.96f, 0f), V(radius, thickness * 0.5f), V(radius * 0.94f, thickness), V(0f, thickness * 1.2f) });
    }

    // A thin ring (the gas flame)
    static Mesh Ring(string name, float radius, float height, float thickness)
    {
        const int n = 12;
        var p = new Vector2[n + 1];
        for (int i = 0; i <= n; i++)
        {
            float a = -Mathf.PI * 0.5f + i * Mathf.PI * 2f / n;
            p[i] = V(radius + thickness * Mathf.Cos(a), height + thickness * Mathf.Sin(a));
        }
        return Lathe(name, p);
    }

    // Spins a side profile (radius, height) around the vertical axis. The profile goes from the
    // bottom centre outwards, up the outside, over the rim and down the inside.
    static Mesh Lathe(string name, Vector2[] p, int segments = 40, System.Func<float, float> ridges = null)
    {
        int n = p.Length;
        var normals2D = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            Vector2 a = i > 0 ? SideNormal(p[i - 1], p[i]) : Vector2.zero;
            Vector2 b = i < n - 1 ? SideNormal(p[i], p[i + 1]) : Vector2.zero;
            Vector2 s = a + b;
            normals2D[i] = s.sqrMagnitude > 1e-12f ? s.normalized : Vector2.up;
        }

        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j <= segments; j++)
            {
                float ang = j * Mathf.PI * 2f / segments;
                float c = Mathf.Cos(ang), s = Mathf.Sin(ang);
                float r = p[i].x * (ridges != null ? ridges(ang) : 1f);
                verts.Add(new Vector3(r * c, p[i].y, r * s));
                norms.Add(new Vector3(normals2D[i].x * c, normals2D[i].y, normals2D[i].x * s));
                uvs.Add(new Vector2((float)j / segments, (float)i / (n - 1)));
            }
        }
        for (int i = 0; i < n - 1; i++)
        {
            for (int j = 0; j < segments; j++)
            {
                int a = i * (segments + 1) + j, b = a + segments + 1;
                tris.Add(a); tris.Add(b); tris.Add(b + 1);
                tris.Add(a); tris.Add(b + 1); tris.Add(a + 1);
            }
        }

        var mesh = new Mesh { name = name };
        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        if (ridges != null) mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return SaveMesh(mesh);
    }

    static Vector2 SideNormal(Vector2 a, Vector2 b)
    {
        Vector2 d = b - a;
        return d.sqrMagnitude < 1e-12f ? Vector2.zero : new Vector2(d.y, -d.x).normalized;
    }

    // Four wire loops, starting at the handle and pointing along +X
    static Mesh WhiskWires()
    {
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var tris = new List<int>();
        const float length = 0.14f, width = 0.065f, wire = 0.0016f;
        const int points = 48, sides = 6;

        for (int loop = 0; loop < 4; loop++)
        {
            float phi = loop * Mathf.PI / 4f;
            var path = new Vector3[points];
            for (int i = 0; i < points; i++)
            {
                float th = i * Mathf.PI * 2f / points;
                float x = length * (1f - Mathf.Cos(th)) * 0.5f;
                float w = width * Mathf.Sin(th) * (1f - Mathf.Cos(th)) * 0.5f;
                path[i] = new Vector3(x, w * Mathf.Cos(phi), w * Mathf.Sin(phi));
            }

            int start = verts.Count;
            for (int i = 0; i < points; i++)
            {
                Vector3 tan = (path[(i + 1) % points] - path[(i - 1 + points) % points]).normalized;
                Vector3 planeNormal = new Vector3(0f, -Mathf.Sin(phi), Mathf.Cos(phi));
                Vector3 side = Vector3.Cross(tan, planeNormal).normalized;
                Vector3 up = Vector3.Cross(tan, side);
                for (int k = 0; k < sides; k++)
                {
                    float a = k * Mathf.PI * 2f / sides;
                    Vector3 d = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    verts.Add(path[i] + d * wire);
                    norms.Add(d);
                }
            }
            for (int i = 0; i < points; i++)
            {
                for (int k = 0; k < sides; k++)
                {
                    int a = start + i * sides + k, b = start + ((i + 1) % points) * sides + k;
                    int a1 = start + i * sides + (k + 1) % sides, b1 = start + ((i + 1) % points) * sides + (k + 1) % sides;
                    tris.Add(a); tris.Add(b); tris.Add(b1);
                    tris.Add(a); tris.Add(b1); tris.Add(a1);
                }
            }
        }

        var mesh = new Mesh { name = "WhiskWires" };
        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return SaveMesh(mesh);
    }

    // Saved as an asset so the scene keeps it; reused (and updated) if it already exists
    static Mesh SaveMesh(Mesh mesh)
    {
        EnsureFolder("Meshes");
        string path = Folder + "/Meshes/BF_" + mesh.name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
        EditorUtility.CopySerialized(mesh, existing);
        Object.DestroyImmediate(mesh);
        return existing;
    }

    // ---------- Materials ----------

    static Material Mat(string name, Color color, float smoothness, float metallic = 0f,
                        bool transparent = false, bool emission = false, bool cullOff = false)
    {
        EnsureFolder("Materials");
        string path = Folder + "/Materials/BF_" + name + ".mat";
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = mat == null;
        if (isNew) mat = new Material(shader);
        else mat.shader = shader;

        mat.color = color;
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Glossiness", smoothness);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Cull", cullOff ? 0f : 2f);
        mat.doubleSidedGI = cullOff;

        if (transparent)
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }
        if (emission)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        if (isNew) AssetDatabase.CreateAsset(mat, path);
        else EditorUtility.SetDirty(mat);
        return mat;
    }

    static void EnsureFolder(string sub)
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Art", "Breakfast");
        if (!AssetDatabase.IsValidFolder(Folder + "/" + sub)) AssetDatabase.CreateFolder(Folder, sub);
    }
}
