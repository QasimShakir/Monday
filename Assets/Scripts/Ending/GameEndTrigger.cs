using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The ending: put this on a Box Collider (Is Trigger ticked) in the main doorway.
// Once the player is allowed to leave (the noticeboard has been read), walking into it
// fades the screen to black, shows the ending text and then plays the credits.
[RequireComponent(typeof(Collider))]
public class GameEndTrigger : MonoBehaviour
{
    [SerializeField] private string endTitle = "You made it out.";
    [SerializeField] private string endSubtitle = "Late, but you made it. Happy Monday.";
    [Tooltip("Seconds the ending text stays up before the credits.")]
    [SerializeField] private float endSeconds = 6f;
    [SerializeField] private AudioClip endSound;
    [Tooltip("Loaded after the ending. It has to be in the build's scene list (File > Build Profiles).")]
    [SerializeField] private string creditsScene = "Credits";

    private bool ended;

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (ended) return;
        if (other.GetComponentInParent<FirstPersonController>() == null) return;   // only the player
        if (KeyHuntMinigame.Instance == null || !KeyHuntMinigame.Instance.CanLeave) return;

        ended = true;
        StartCoroutine(End(other.GetComponentInParent<FirstPersonController>()));
    }

    private IEnumerator End(FirstPersonController player)
    {
        // Stop the player moving and looking around
        player.enabled = false;
        foreach (var look in FindObjectsByType<PlayerLook>(FindObjectsSortMode.None)) look.enabled = false;
        foreach (var interactor in FindObjectsByType<PlayerInteractor>(FindObjectsSortMode.None)) interactor.enabled = false;
        SubtitleManager.Hide();

        if (endSound != null)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.spatialBlend = 0f;
            source.PlayOneShot(endSound);
        }

        // Black screen with the ending text
        var root = new GameObject("EndingUI", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 2000;     // above everything, subtitles included
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        var group = root.GetComponent<CanvasGroup>();
        group.alpha = 0f;

        var black = new GameObject("Black", typeof(RectTransform), typeof(Image));
        black.transform.SetParent(root.transform, false);
        Stretch(black.GetComponent<RectTransform>());
        black.GetComponent<Image>().color = Color.black;

        var title = MakeText(root.transform, endTitle, 90f, new Vector2(0f, 50f));
        UIStyle.Apply(title, UIStyle.Preset.Banner);
        title.fontSize = 90f;
        var sub = MakeText(root.transform, endSubtitle, 40f, new Vector2(0f, -60f));
        UIStyle.Apply(sub, UIStyle.Preset.Hud);
        sub.fontSize = 40f;

        for (float t = 0f; t < 1.5f; t += Time.deltaTime)
        {
            group.alpha = t / 1.5f;
            yield return null;
        }
        group.alpha = 1f;

        yield return new WaitForSeconds(endSeconds);

        // Fade the text too, so the credits start from plain black
        for (float t = 0f; t < 1f; t += Time.deltaTime)
        {
            title.alpha = sub.alpha = 1f - t;
            yield return null;
        }
        title.alpha = sub.alpha = 0f;

        if (Application.CanStreamedLevelBeLoaded(creditsScene)) SceneManager.LoadScene(creditsScene);
        else
        {
            Debug.LogError("[GameEnd] The scene \"" + creditsScene + "\" isn't in the build's scene list.", this);
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }

    private static TextMeshProUGUI MakeText(Transform parent, string message, float size, Vector2 offset)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<TextMeshProUGUI>();
        text.text = message;
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        var rt = text.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(1600f, 140f);
        rt.anchoredPosition = offset;
        return text;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
