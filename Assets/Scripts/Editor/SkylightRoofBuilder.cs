using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Tools ▸ Monday ▸ Build Skylight Roof
/// Adds (or rebuilds) a SkylightRoof under the "Apartment" object in the open scene.
/// </summary>
public static class SkylightRoofBuilder
{
    const string MaterialFolder = "Assets/Art/Materials/Skylight";
    const string GlassPath = MaterialFolder + "/Skylight_Glass.mat";
    const string FramePath = MaterialFolder + "/Skylight_Frame.mat";

    [MenuItem("Tools/Monday/Build Skylight Roof")]
    public static void Build()
    {
        var apartment = GameObject.Find("Apartment");
        if (apartment == null)
        {
            EditorUtility.DisplayDialog("Skylight Roof", "No GameObject named \"Apartment\" in the open scene.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Build Skylight Roof");
        int group = Undo.GetCurrentGroup();

        var roof = apartment.GetComponentInChildren<SkylightRoof>(true);
        if (roof == null)
        {
            var go = new GameObject("SkylightRoof");
            Undo.RegisterCreatedObjectUndo(go, "Create Skylight Roof");
            go.transform.SetParent(apartment.transform, false);
            roof = Undo.AddComponent<SkylightRoof>(go);
        }
        Undo.RecordObject(roof, "Configure Skylight Roof");

        if (roof.roofMaterial == null) roof.roofMaterial = FindMaterialOn("Wall_North") ?? FindMaterialOn("Wall_East");
        if (roof.frameMaterial == null) roof.frameMaterial = GetOrCreateFrameMaterial();
        if (roof.glassMaterial == null) roof.glassMaterial = GetOrCreateGlassMaterial();
        if (roof.sun == null) roof.sun = FindSun();

        roof.Rebuild();

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(roof.gameObject.scene);
        Selection.activeGameObject = roof.gameObject;
        Debug.Log("[SkylightRoof] Built roof with skylight under Apartment. Tweak values on the SkylightRoof component and use its Rebuild context menu.", roof);
    }

    static Material FindMaterialOn(string objectName)
    {
        var go = GameObject.Find(objectName);
        var r = go != null ? go.GetComponent<Renderer>() : null;
        return r != null ? r.sharedMaterial : null;
    }

    static Light FindSun()
    {
        if (RenderSettings.sun != null) return RenderSettings.sun;
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (l.type == LightType.Directional) return l;
        return null;
    }

    static Shader LitShader()
    {
        var s = Shader.Find("Universal Render Pipeline/Lit");
        return s != null ? s : Shader.Find("Standard");
    }

    static void EnsureFolder()
    {
        if (AssetDatabase.IsValidFolder(MaterialFolder)) return;
        if (!AssetDatabase.IsValidFolder("Assets/Art/Materials")) AssetDatabase.CreateFolder("Assets/Art", "Materials");
        AssetDatabase.CreateFolder("Assets/Art/Materials", Path.GetFileName(MaterialFolder));
    }

    static Material GetOrCreateFrameMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(FramePath);
        if (m != null) return m;
        EnsureFolder();
        m = new Material(LitShader()) { name = "Skylight_Frame" };
        m.SetColor("_BaseColor", new Color(0.18f, 0.18f, 0.19f));
        m.SetFloat("_Metallic", 0.6f);
        m.SetFloat("_Smoothness", 0.45f);
        AssetDatabase.CreateAsset(m, FramePath);
        return m;
    }

    static Material GetOrCreateGlassMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(GlassPath);
        if (m != null) return m;
        EnsureFolder();
        m = new Material(LitShader()) { name = "Skylight_Glass" };
        m.SetColor("_BaseColor", new Color(0.8f, 0.92f, 1f, 0.12f));
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_Smoothness", 0.95f);

        // URP Lit → Transparent, alpha blend, double sided.
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_Cull", (float)CullMode.Off);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.DisableKeyword("_ALPHATEST_ON");
        m.SetShaderPassEnabled("ShadowCaster", false);
        m.renderQueue = (int)RenderQueue.Transparent;

        AssetDatabase.CreateAsset(m, GlassPath);
        return m;
    }
}
