using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// Scrolls the credits up a black screen, then goes back to the main menu.
// Lives in the Credits scene, which GameEndTrigger loads after the ending.
//
// The words come from Assets/Scenes/Credits.txt, so adding a credit needs no code:
//   # Heading
//   Name | Author | Licence | link      (a credited asset; the link can be left out)
//   Any other line                      (shown as it is, e.g. a person's name)
//   // A note to yourselves             (not shown)
public class CreditsScreen : MonoBehaviour
{
    [SerializeField] private TextAsset credits;
    [SerializeField] private TextMeshProUGUI text;
    [SerializeField] private TextMeshProUGUI skipHint;
    [Tooltip("How fast the credits move, in pixels per second on a 1920x1080 screen.")]
    [SerializeField] private float speed = 110f;
    [Tooltip("The scene to go to afterwards.")]
    [SerializeField] private string nextScene = "SampleScene";

    private const string Muted = "#B8AFA0";
    private const string Faint = "#8A8378";

    private bool leaving;

    private void Start()
    {
        UIStyle.Apply(text, UIStyle.Preset.Subtitle);
        text.color = UIStyle.Cream;
        text.text = Format(credits != null ? credits.text : "");

        UIStyle.Apply(skipHint, UIStyle.Preset.Prompt);
        skipHint.text = UIStyle.Keys("[Esc] Skip");

        StartCoroutine(Scroll());
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) Leave();
    }

    // From just below the screen until the last line has gone off the top
    private IEnumerator Scroll()
    {
        yield return null;      // let the canvas work out its size
        text.ForceMeshUpdate();

        RectTransform rect = text.rectTransform;
        float screen = ((RectTransform)text.canvas.transform).rect.height;
        float height = text.preferredHeight;
        rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);

        for (float y = -screen; y < height; y += speed * Time.deltaTime)
        {
            rect.anchoredPosition = new Vector2(0f, y);
            yield return null;
        }
        Leave();
    }

    private void Leave()
    {
        if (leaving) return;
        leaving = true;
        SceneManager.LoadScene(nextScene);
    }

    private static string Format(string source)
    {
        var sb = new StringBuilder();
        foreach (string raw in source.Replace("\r", "").Split('\n'))
        {
            string line = raw.Trim();
            if (line.StartsWith("//")) continue;

            if (line.StartsWith("# "))
            {
                sb.Append("\n<size=60><color=").Append(UIStyle.KeyColor).Append('>')
                  .Append(line.Substring(2)).Append("</color></size>\n");
                continue;
            }

            string[] parts = line.Split('|');
            if (parts.Length < 3) { sb.Append(line).Append('\n'); continue; }

            sb.Append(parts[0].Trim())
              .Append("\n<size=28><color=").Append(Muted).Append('>')
              .Append(parts[1].Trim()).Append("  -  ").Append(parts[2].Trim()).Append("</color></size>\n");
            if (parts.Length > 3 && parts[3].Trim() != "")
                sb.Append("<size=20><color=").Append(Faint).Append('>').Append(parts[3].Trim()).Append("</color></size>\n");
            sb.Append("<size=18> </size>\n");
        }
        return sb.ToString();
    }
}
