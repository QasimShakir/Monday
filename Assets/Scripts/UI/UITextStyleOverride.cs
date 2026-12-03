using UnityEngine;

// Add to a TextMeshPro UI text to choose its look by hand.
// Preset "None" leaves the text exactly as it is in the scene.
[DisallowMultipleComponent]
public class UITextStyleOverride : MonoBehaviour
{
    public UIStyle.Preset preset = UIStyle.Preset.Default;

    // Lets the preset be changed in the inspector during play mode
    void OnValidate()
    {
        if (Application.isPlaying) UIStyle.Apply(GetComponent<TMPro.TMP_Text>(), preset);
    }
}
