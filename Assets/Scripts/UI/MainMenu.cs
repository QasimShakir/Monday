using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

// Start menu shown over the blurred room before the morning sequence begins.
//
// Everything you see is a plain UI Image, so the art is swappable:
//   - Panel  : Image on "Panel"       (sprite Assets/Objects/Menu Panel.png, 9-sliced)
//   - Title  : Image on "Title"       (sprite Assets/Objects/Monday.png)
//   - Play   : Image on "PlayButton"  (sprite Assets/Objects/Play button.png)
// Either overwrite those PNGs with files of the same name, or drag a new sprite
// into the Image's Source Image slot. Build it with Tools > Monday > Build Main Menu.
public class MainMenu : MonoBehaviour
{
    // True while the menu is up. MorningSequenceManager waits on this.
    public static bool IsOpen { get; private set; }
    public static event Action Started;

    [SerializeField] bool showOnStart = true;
    [SerializeField] GameObject menuRoot;           // the panel and everything on it
    [SerializeField] Volume blurVolume;             // Depth of Field that blurs the room behind the menu
    [SerializeField] Button playButton;
    [Tooltip("Player scripts switched off while the menu is up (mouse look, interaction). Found automatically if empty.")]
    [SerializeField] Behaviour[] disableWhileOpen;
    [Tooltip("HUD hidden while the menu is up (crosshair, interact prompt). Taken from PlayerInteractor if empty.")]
    [SerializeField] GameObject[] hideWhileOpen;

    bool[] wasEnabled;
    bool[] wasActive;

    void Awake()
    {
        if (disableWhileOpen == null || disableWhileOpen.Length == 0)
            disableWhileOpen = new Behaviour[]
            {
                FindFirstObjectByType<PlayerLook>(),
                FindFirstObjectByType<PlayerInteractor>(),
            };

        if (hideWhileOpen == null || hideWhileOpen.Length == 0)
        {
            var interactor = FindFirstObjectByType<PlayerInteractor>();
            if (interactor != null)
                hideWhileOpen = new GameObject[]
                {
                    interactor.crosshair ? interactor.crosshair.gameObject : null,
                    interactor.promptText ? interactor.promptText.gameObject : null,
                };
            else hideWhileOpen = new GameObject[0];
        }

        if (playButton != null) playButton.onClick.AddListener(Play);

        if (showOnStart) Open();
        else Hide();
    }

    void OnDestroy()
    {
        if (playButton != null) playButton.onClick.RemoveListener(Play);
        if (IsOpen) IsOpen = false;
    }

    void Update()
    {
        if (!IsOpen) return;
        // PlayerLook locks the cursor in its Start; keep it free while the menu is up
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Open()
    {
        IsOpen = true;
        if (menuRoot) menuRoot.SetActive(true);
        if (blurVolume) blurVolume.enabled = true;

        wasEnabled = new bool[disableWhileOpen.Length];
        for (int i = 0; i < disableWhileOpen.Length; i++)
        {
            var b = disableWhileOpen[i];
            if (b == null) continue;
            wasEnabled[i] = b.enabled;
            b.enabled = false;
        }

        wasActive = new bool[hideWhileOpen.Length];
        for (int i = 0; i < hideWhileOpen.Length; i++)
        {
            var go = hideWhileOpen[i];
            if (go == null) continue;
            wasActive[i] = go.activeSelf;
            go.SetActive(false);
        }
    }

    public void Play()
    {
        if (!IsOpen) return;
        Hide();

        for (int i = 0; i < disableWhileOpen.Length; i++)
            if (disableWhileOpen[i] != null && wasEnabled != null && wasEnabled[i])
                disableWhileOpen[i].enabled = true;

        // The interact prompt is left hidden: PlayerInteractor shows it when there's something to use
        var interactor = FindFirstObjectByType<PlayerInteractor>();
        GameObject prompt = interactor != null && interactor.promptText ? interactor.promptText.gameObject : null;
        for (int i = 0; i < hideWhileOpen.Length; i++)
            if (hideWhileOpen[i] != null && hideWhileOpen[i] != prompt && wasActive != null && wasActive[i])
                hideWhileOpen[i].SetActive(true);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        Started?.Invoke();
    }

    void Hide()
    {
        IsOpen = false;
        if (menuRoot) menuRoot.SetActive(false);
        if (blurVolume) blurVolume.enabled = false;
    }
}
