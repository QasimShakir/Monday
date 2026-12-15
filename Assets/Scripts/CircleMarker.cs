using UnityEngine;

// A thin flat circle outline drawn with Unity's LineRenderer: where a carried object will
// be put down, the fill line on the glass, where the omelette will land.
public static class CircleMarker
{
    const int Points = 64;

    public static LineRenderer Create(string name)
    {
        var go = new GameObject(name, typeof(LineRenderer));
        var line = go.GetComponent<LineRenderer>();
        line.useWorldSpace = false;      // follows the object's position and scale
        line.loop = true;
        line.positionCount = Points;
        for (int i = 0; i < Points; i++)
        {
            float a = i * Mathf.PI * 2f / Points;
            line.SetPosition(i, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.5f);   // 1 unit across
        }
        line.alignment = LineAlignment.View;
        line.numCornerVertices = 2;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.material = new Material(Shader.Find("Sprites/Default"));
        go.SetActive(false);
        return line;
    }

    // Put the circle flat at a point, 'diameter' across, with a line 'thickness' of the diameter
    public static void Show(LineRenderer line, Vector3 at, float diameter, float thickness, Color color)
    {
        line.gameObject.SetActive(true);
        line.transform.SetPositionAndRotation(at, Quaternion.identity);
        line.transform.localScale = new Vector3(diameter, 1f, diameter);
        line.widthMultiplier = diameter * thickness;    // the line width ignores the object's scale
        line.startColor = line.endColor = color;
    }
}
