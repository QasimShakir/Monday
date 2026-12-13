using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Builds a flat roof over the apartment with a framed, glazed skylight opening,
/// and (optionally) aims the scene's directional light so a strong sun patch falls
/// through the opening onto the floor.
///
/// All dimensions are in the LOCAL space of this transform. Put this object as a
/// child of the Apartment at local position 0 / rotation 0 / scale 1 so the numbers
/// match the wall/floor layout (walls span x 0..15, z 0..12, height 0..3).
///
/// Change values in the inspector, then right-click the component → "Rebuild".
/// </summary>
[DisallowMultipleComponent]
public class SkylightRoof : MonoBehaviour
{
    [Header("Roof footprint (local units)")]
    public Vector2 footprintMin = new Vector2(0f, 0f);
    public Vector2 footprintMax = new Vector2(15f, 12f);
    [Tooltip("Height of the top of the walls; the roof slab sits on this.")]
    public float wallTopY = 3f;
    public float roofThickness = 0.2f;
    [Tooltip("How far the roof extends past the walls. Stops light leaking at the edges.")]
    public float overhang = 0.3f;

    [Header("Skylight opening (local units)")]
    public Vector2 skylightCenter = new Vector2(5f, 6.5f);
    public Vector2 skylightSize = new Vector2(3.6f, 3f);
    [Tooltip("How far the frame/curb rises above the roof surface.")]
    public float curbHeight = 0.25f;
    public float frameWidth = 0.08f;
    [Tooltip("Glazing bars across the opening (they cast window-pane shadows).")]
    public int mullionsAlongX = 2;
    public int mullionsAlongZ = 1;
    public float glassThickness = 0.03f;

    [Header("Custom skylight model (replaces the generated frame + glass)")]
    [Tooltip("Drag a skylight prefab or imported model (.fbx/.glb) here. Leave empty to use the generated one.")]
    public GameObject skylightModel;
    [Tooltip("Rotation applied to the model before fitting, e.g. (-90,0,0) for models exported Z-up.")]
    public Vector3 modelRotation = Vector3.zero;
    [Tooltip("Stretch the model so its footprint matches Skylight Size exactly. Off = uniform scale to fit inside.")]
    public bool stretchToOpening = true;
    [Tooltip("Extra offset after fitting (local units). Negative Y sinks the model into the roof.")]
    public Vector3 modelOffset = Vector3.zero;
    [Tooltip("Turn off shadow casting on the model's glass so the sun passes through. Glass = transparent material or a name containing 'glass'.")]
    public bool glassCastsNoShadows = true;

    [Header("Materials")]
    public Material roofMaterial;
    public Material frameMaterial;
    public Material glassMaterial;

    [Header("Sun (scene directional light)")]
    public Light sun;
    [Tooltip("Rotate the sun so it shines down through the skylight.")]
    public bool aimSun = true;
    [Range(5f, 90f)] public float sunElevation = 60f;
    public float sunAzimuth = 100f;
    public float sunIntensity = 3f;

    [Header("Skylight fill (soft sky light through the opening)")]
    public bool addFillLight = true;
    public Color fillColor = new Color(0.86f, 0.93f, 1f);
    public float fillIntensity = 60f;
    [Range(30f, 170f)] public float fillSpotAngle = 120f;

    const string GeneratedRootName = "_Generated";

    [ContextMenu("Rebuild")]
    public void Rebuild()
    {
        ClearGenerated();

        var root = new GameObject(GeneratedRootName).transform;
        root.SetParent(transform, false);
        RegisterCreated(root.gameObject);

        BuildRoofSlabs(root);
        if (skylightModel != null) PlaceSkylightModel(root);
        else BuildSkylight(root);
        if (addFillLight) BuildFillLight(root);
        if (aimSun) AimSun();
    }

    [ContextMenu("Clear")]
    public void ClearGenerated()
    {
        var old = transform.Find(GeneratedRootName);
        if (old == null) return;
#if UNITY_EDITOR
        if (!Application.isPlaying) { Undo.DestroyObjectImmediate(old.gameObject); return; }
#endif
        Destroy(old.gameObject);
    }

    // ---------------------------------------------------------------- roof

    void BuildRoofSlabs(Transform root)
    {
        float x0 = footprintMin.x - overhang, x1 = footprintMax.x + overhang;
        float z0 = footprintMin.y - overhang, z1 = footprintMax.y + overhang;

        Vector2 half = skylightSize * 0.5f;
        float ox0 = Mathf.Clamp(skylightCenter.x - half.x, x0, x1);
        float ox1 = Mathf.Clamp(skylightCenter.x + half.x, x0, x1);
        float oz0 = Mathf.Clamp(skylightCenter.y - half.y, z0, z1);
        float oz1 = Mathf.Clamp(skylightCenter.y + half.y, z0, z1);

        float yMid = wallTopY + roofThickness * 0.5f;

        // Four slabs around the opening: two full-width strips and two side pieces.
        Slab(root, "Roof_North", x0, x1, z0, oz0, yMid);
        Slab(root, "Roof_South", x0, x1, oz1, z1, yMid);
        Slab(root, "Roof_West", x0, ox0, oz0, oz1, yMid);
        Slab(root, "Roof_East", ox1, x1, oz0, oz1, yMid);
    }

    void Slab(Transform root, string name, float xa, float xb, float za, float zb, float yMid)
    {
        if (xb - xa < 0.001f || zb - za < 0.001f) return;
        var center = new Vector3((xa + xb) * 0.5f, yMid, (za + zb) * 0.5f);
        var size = new Vector3(xb - xa, roofThickness, zb - za);
        Box(root, name, center, size, roofMaterial, ShadowCastingMode.TwoSided);
    }

    // ------------------------------------------------------------ skylight

    void BuildSkylight(Transform root)
    {
        var sky = new GameObject("Skylight").transform;
        sky.SetParent(root, false);

        Vector2 half = skylightSize * 0.5f;
        float cx = skylightCenter.x, cz = skylightCenter.y;
        float yBottom = wallTopY;
        float yTop = wallTopY + roofThickness + curbHeight;
        float h = yTop - yBottom;
        float yMid = (yTop + yBottom) * 0.5f;
        float fw = frameWidth;

        // Curb: lines the opening and rises above the roof, like a real skylight well.
        Box(sky, "Curb_N", new Vector3(cx, yMid, cz - half.y + fw * 0.5f), new Vector3(skylightSize.x, h, fw), frameMaterial);
        Box(sky, "Curb_S", new Vector3(cx, yMid, cz + half.y - fw * 0.5f), new Vector3(skylightSize.x, h, fw), frameMaterial);
        Box(sky, "Curb_W", new Vector3(cx - half.x + fw * 0.5f, yMid, cz), new Vector3(fw, h, skylightSize.y - fw * 2f), frameMaterial);
        Box(sky, "Curb_E", new Vector3(cx + half.x - fw * 0.5f, yMid, cz), new Vector3(fw, h, skylightSize.y - fw * 2f), frameMaterial);

        // Glazing bars at the top of the curb.
        float barY = yTop - fw * 0.5f;
        float innerX = skylightSize.x - fw * 2f, innerZ = skylightSize.y - fw * 2f;
        for (int i = 1; i <= mullionsAlongX; i++)
        {
            float x = cx - half.x + fw + innerX * i / (mullionsAlongX + 1f);
            Box(sky, "Mullion_X" + i, new Vector3(x, barY, cz), new Vector3(fw, fw, innerZ), frameMaterial);
        }
        for (int i = 1; i <= mullionsAlongZ; i++)
        {
            float z = cz - half.y + fw + innerZ * i / (mullionsAlongZ + 1f);
            Box(sky, "Mullion_Z" + i, new Vector3(cx, barY, z), new Vector3(innerX, fw, fw), frameMaterial);
        }

        // Glass: visible from inside, but casts no shadow so the sun passes straight through.
        var glass = Box(sky, "Glass", new Vector3(cx, yTop + glassThickness * 0.5f, cz),
            new Vector3(skylightSize.x, glassThickness, skylightSize.y), glassMaterial, ShadowCastingMode.Off);
        glass.GetComponent<MeshRenderer>().receiveShadows = false;
    }

    void PlaceSkylightModel(Transform root)
    {
        var holder = new GameObject("Skylight").transform;
        holder.SetParent(root, false);

        GameObject inst = null;
#if UNITY_EDITOR
        // Keep the prefab link in edit mode so changes to the model asset flow through.
        if (!Application.isPlaying && PrefabUtility.IsPartOfPrefabAsset(skylightModel))
            inst = (GameObject)PrefabUtility.InstantiatePrefab(skylightModel, holder);
#endif
        if (inst == null) inst = Instantiate(skylightModel, holder);
        inst.name = skylightModel.name;

        var t = inst.transform;
        t.localPosition = Vector3.zero;
        t.localRotation = Quaternion.Euler(modelRotation);
        t.localScale = Vector3.one;

        var renderers = inst.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return;

        // Measure the model in the holder's space, then scale it to the opening.
        Bounds b = LocalBounds(holder, renderers);
        Vector3 s = Vector3.one;
        if (b.size.x > 1e-4f && b.size.z > 1e-4f)
        {
            float sx = skylightSize.x / b.size.x, sz = skylightSize.y / b.size.z;
            if (stretchToOpening) s = new Vector3(sx, Mathf.Min(sx, sz), sz);
            else s = Vector3.one * Mathf.Min(sx, sz);
        }
        // Scale is applied on a wrapper so the model's own rotation stays unskewed.
        var fit = new GameObject("Fit").transform;
        fit.SetParent(holder, false);
        t.SetParent(fit, false);
        fit.localScale = s;

        // Centre it on the opening with its base on the roof surface.
        b = LocalBounds(holder, renderers);
        float roofTop = wallTopY + roofThickness;
        fit.localPosition = new Vector3(skylightCenter.x - b.center.x, roofTop - b.min.y, skylightCenter.y - b.center.z) + modelOffset;

        if (glassCastsNoShadows)
            foreach (var r in renderers)
                if (IsGlass(r)) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
    }

    static Bounds LocalBounds(Transform space, Renderer[] renderers)
    {
        bool any = false;
        var result = new Bounds();
        foreach (var r in renderers)
        {
            Bounds wb = r.bounds;
            for (int i = 0; i < 8; i++)
            {
                var c = wb.center + Vector3.Scale(wb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var p = space.InverseTransformPoint(c);
                if (!any) { result = new Bounds(p, Vector3.zero); any = true; }
                else result.Encapsulate(p);
            }
        }
        return result;
    }

    static bool IsGlass(Renderer r)
    {
        if (r.name.ToLowerInvariant().Contains("glass")) return true;
        foreach (var m in r.sharedMaterials)
        {
            if (m == null) continue;
            if (m.name.ToLowerInvariant().Contains("glass")) return true;
            if (m.renderQueue >= (int)RenderQueue.Transparent) return true;
            if (m.HasProperty("_BaseColor") && m.GetColor("_BaseColor").a < 0.99f && m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f) return true;
        }
        return false;
    }

    // -------------------------------------------------------------- lights

    void BuildFillLight(Transform root)
    {
        var go = new GameObject("Skylight_Fill");
        go.transform.SetParent(root, false);
        go.transform.localPosition = new Vector3(skylightCenter.x, wallTopY - 0.05f, skylightCenter.y);
        go.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);

        var l = go.AddComponent<Light>();
        l.type = LightType.Spot;
        l.color = fillColor;
        l.intensity = fillIntensity;
        l.spotAngle = fillSpotAngle;
        l.innerSpotAngle = fillSpotAngle * 0.4f;
        // Range is world-space, so scale it by the apartment's scale.
        l.range = wallTopY * Mathf.Abs(transform.lossyScale.y) * 1.8f;
        l.shadows = LightShadows.None;
    }

    void AimSun()
    {
        if (sun == null || sun.type != LightType.Directional) return;
#if UNITY_EDITOR
        if (!Application.isPlaying) Undo.RecordObjects(new Object[] { sun, sun.transform }, "Aim Sun Through Skylight");
#endif
        sun.transform.rotation = Quaternion.Euler(sunElevation, sunAzimuth, 0f);
        sun.intensity = sunIntensity;
        sun.shadows = LightShadows.Soft;
    }

    // ------------------------------------------------------------- helpers

    GameObject Box(Transform parent, string name, Vector3 localCenter, Vector3 localSize, Material mat,
        ShadowCastingMode shadows = ShadowCastingMode.On)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localCenter;
        go.transform.localScale = localSize;
        var r = go.GetComponent<MeshRenderer>();
        if (mat != null) r.sharedMaterial = mat;
        r.shadowCastingMode = shadows;
        return go;
    }

    void RegisterCreated(GameObject go)
    {
#if UNITY_EDITOR
        if (!Application.isPlaying) Undo.RegisterCreatedObjectUndo(go, "Rebuild Skylight Roof");
#endif
    }

    void OnDrawGizmosSelected()
    {
        // Show where the sun patch will land on the floor.
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(1f, 0.85f, 0.3f, 0.9f);
        var top = new Vector3(skylightCenter.x, wallTopY, skylightCenter.y);
        Gizmos.DrawWireCube(top, new Vector3(skylightSize.x, 0.01f, skylightSize.y));

        if (!aimSun) return;
        Vector3 dirWorld = Quaternion.Euler(sunElevation, sunAzimuth, 0f) * Vector3.forward;
        Vector3 dir = transform.InverseTransformDirection(dirWorld);
        if (dir.y >= -0.01f) return;
        Vector3 offset = dir * (wallTopY / -dir.y);
        Gizmos.DrawLine(top, top + offset);
        Gizmos.DrawWireCube(top + offset, new Vector3(skylightSize.x, 0.01f, skylightSize.y));
    }
}
