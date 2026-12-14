using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// Tools ▸ Monday ▸ Build Main Menu
/// Creates the start menu in the open scene: blurred room, rounded panel, title and Play button.
/// The art is three ordinary sprites in Assets/Objects — replace those files (same names)
/// or assign other sprites to the Images afterwards.
/// </summary>
public static class MainMenuBuilder
{
    const string Folder = "Assets/UI/Menu";
    const string PanelPath = Folder + "/Menu Panel.png";
    const string TitlePath = Folder + "/Monday.png";
    const string ButtonPath = Folder + "/Play button.png";
    const string BlurProfilePath = "Assets/Settings/MenuBlur.asset";
    const int PanelBorder = 460;   // 9-slice border in pixels, keeps the corners round at any size

    [MenuItem("Tools/Monday/Build Main Menu")]
    public static void Build()
    {
        var existing = Object.FindFirstObjectByType<MainMenu>(FindObjectsInactive.Include);
        if (existing != null &&
            !EditorUtility.DisplayDialog("Main Menu", "A MainMenu already exists in this scene. Replace it?", "Replace", "Cancel"))
            return;

        Undo.SetCurrentGroupName("Build Main Menu");
        int group = Undo.GetCurrentGroup();
        if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);

        ImportAsSprite(PanelPath, PanelBorder);
        ImportAsSprite(TitlePath, 0);
        ImportAsSprite(ButtonPath, 0);

        // Root canvas, drawn above all other UI (eyelids, HUD)
        var root = new GameObject("MainMenu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(root, "Create Main Menu");
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        // Blur: a global Depth of Field volume that only exists while the menu is up
        var blurGo = new GameObject("MenuBlur");
        blurGo.transform.SetParent(root.transform, false);
        var volume = blurGo.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 100;
        volume.sharedProfile = GetOrCreateBlurProfile();

        // Everything visible sits under one object so it can be hidden in one go
        var content = Child("Content", root.transform);
        Stretch(content);

        var dim = Child("Dim", content).gameObject.AddComponent<Image>();
        Stretch(dim.rectTransform);
        dim.color = new Color(0f, 0f, 0f, 0.25f);    // also blocks clicks reaching the game

        var panel = Child("Panel", content).gameObject.AddComponent<Image>();
        panel.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(PanelPath);
        panel.type = Image.Type.Sliced;
        panel.rectTransform.sizeDelta = new Vector2(780, 600);

        var title = Child("Title", panel.transform).gameObject.AddComponent<Image>();
        title.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(TitlePath);
        title.preserveAspect = true;
        title.raycastTarget = false;
        Anchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(660, 230));

        var buttonImage = Child("PlayButton", panel.transform).gameObject.AddComponent<Image>();
        buttonImage.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ButtonPath);
        buttonImage.preserveAspect = true;
        Anchor(buttonImage.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 90f), new Vector2(380, 120));
        var button = buttonImage.gameObject.AddComponent<Button>();
        var colors = button.colors;
        colors.highlightedColor = new Color(1f, 0.95f, 0.85f);
        colors.pressedColor = new Color(0.85f, 0.8f, 0.7f);
        button.colors = colors;

        var menu = root.AddComponent<MainMenu>();
        var so = new SerializedObject(menu);
        so.FindProperty("menuRoot").objectReferenceValue = content.gameObject;
        so.FindProperty("blurVolume").objectReferenceValue = volume;
        so.FindProperty("playButton").objectReferenceValue = button;
        so.ApplyModifiedPropertiesWithoutUndo();

        if (Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            Debug.LogWarning("[MainMenu] No EventSystem in the scene; the Play button needs one (GameObject > UI > Event System).");

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log("[MainMenu] Built. Swap the art by replacing the PNGs in " + Folder + " or the Images' Source Image.", root);
    }

    static RectTransform Child(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    static void Anchor(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    static void ImportAsSprite(string path, int border)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) { Debug.LogWarning("[MainMenu] Missing " + path + "; that Image will be blank until you assign a sprite."); return; }

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        if (border > 0) importer.spriteBorder = new Vector4(border, border, border, border);
        importer.SaveAndReimport();
    }

    static VolumeProfile GetOrCreateBlurProfile()
    {
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(BlurProfilePath);
        if (profile != null) return profile;

        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, BlurProfilePath);

        // Focus right in front of the lens with a long lens and wide aperture: the whole room goes soft
        var dof = profile.Add<DepthOfField>(true);
        dof.mode.Override(DepthOfFieldMode.Bokeh);
        dof.focusDistance.Override(0.1f);
        dof.focalLength.Override(300f);
        dof.aperture.Override(1f);
        dof.name = "DepthOfField";
        dof.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
        AssetDatabase.AddObjectToAsset(dof, profile);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }
}
