using UnityEngine;

// Marks one of the breakfast tools (bowl, pan, juicer...). Made by Tools > Breakfast >
// Create Counter Items, so normally there's nothing to set here.
//
// Contents: optional child that shows what's inside (eggs in the bowl, juice in the glass).
// For a fill level it must be a Unity cylinder; it grows up from its bottom.
public class BreakfastItem : MonoBehaviour
{
    public enum Role { Bowl, Whisk, Pan, Spatula, Plate, Juicer, Glass, StoveKnob, Burner }

    public Role role;
    [Tooltip("Child that shows what's inside (or the glowing ring, for the burner).")]
    public Renderer contents;
    [Tooltip("Stove knob only: the part that turns when the stove is switched on.")]
    public Transform turnPart;
    [Tooltip("Burner only: how close (sideways) the pan has to be to count as on the stove.")]
    public float radius = 0.7f;
    [Tooltip("Burner only: particle flame, played while the stove is on.")]
    public ParticleSystem flame;
    [Tooltip("Burner only: optional orange light that flickers while the stove is on.")]
    public Light flameLight;

    float lightIntensity;
    bool lit;

    Vector3 fullScale, fullPos;
    bool measured;

    void Awake()
    {
        Measure();
        if (contents != null && role != Role.Burner) contents.gameObject.SetActive(false);

        if (flame != null) flame.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (flameLight != null)
        {
            lightIntensity = flameLight.intensity;
            flameLight.enabled = false;
        }
    }

    void Update()
    {
        // Flicker the burner light while lit
        if (!lit || flameLight == null) return;
        float n = Mathf.PerlinNoise(Time.time * 8f, 0.37f);
        flameLight.intensity = lightIntensity * Mathf.Lerp(0.75f, 1.15f, n);
    }

    void Measure()
    {
        if (measured || contents == null) return;
        fullScale = contents.transform.localScale;
        fullPos = contents.transform.localPosition;
        measured = true;
    }

    // Show or hide the contents. They keep the material set on them in the editor;
    // 'color' is ignored and only kept so the callers don't change.
    public void Show(bool visible, Color color)
    {
        if (contents == null) return;
        Measure();
        contents.gameObject.SetActive(visible);
        contents.transform.localScale = fullScale;
        contents.transform.localPosition = fullPos;
    }

    // Shown with its middle at worldPoint (seen from above), e.g. where the omelette landed
    public void ShowAt(Color color, Vector3 worldPoint)
    {
        Show(true, color);
        if (contents == null) return;
        Vector3 p = contents.transform.position;
        contents.transform.position = new Vector3(worldPoint.x, p.y, worldPoint.z);
    }

    // Fill 0..1, growing up from the bottom of the contents cylinder
    public void SetFill(float fill, Color color)
    {
        if (contents == null) return;
        Measure();
        fill = Mathf.Clamp01(fill);
        contents.gameObject.SetActive(fill > 0.01f);
        if (fill <= 0.01f) return;

        float bottom = fullPos.y - fullScale.y;    // a cylinder is 2 units tall
        Vector3 s = fullScale; s.y = fullScale.y * fill;
        Vector3 p = fullPos; p.y = bottom + s.y;
        contents.transform.localScale = s;
        contents.transform.localPosition = p;
    }

    // Contents keep their editor material now; nothing to change
    public void SetColor(Color color) { }

    // Burner: plays the particle flame and light when strength > 0, stops them at 0
    public void SetGlow(Color color, float strength)
    {
        bool on = strength > 0f;
        if (flame != null && on != lit)
        {
            if (on) flame.Play(true);
            else flame.Stop(true, ParticleSystemStopBehavior.StopEmitting);   // let the last flames die out
        }
        if (flameLight != null) flameLight.enabled = on;
        lit = on;
    }
}
