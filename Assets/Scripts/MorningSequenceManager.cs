using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class MorningSequenceManager : MonoBehaviour
{
    [Header("Scene References")]
    public AudioSource alarmClockAudio;
    public RectTransform topLid;
    public RectTransform bottomLid;
    public Volume globalVolume;
    public PlayerLook playerLookScript;

    [Header("Movement References")]
    public Transform playerBody;
    public Transform bedPosition;
    public Transform standingPosition;
    [Tooltip("Left empty, it is found automatically on playerBody.")]
    public FirstPersonController playerController;

    [Header("Blinking Settings")]
    public float blinkSpeed = 0.5f;
    public float blinkOpenScale = 0.95f;
    public float initialBlackoutTime = 2f;

    [Header("Wake Up Settings")]
    public float fadeDuration = 3f;

    [Header("Voice Lines")]
    [Tooltip("Left empty, a 2D AudioSource is added to this object.")]
    public AudioSource voiceAudio;

    public AudioClip wheresAlarmClip;
    [Tooltip("Seconds after the sequence starts (and the alarm goes off).")]
    public float wheresAlarmDelay = 2f;
    public string wheresAlarmSubtitle = "Ugh... where's that alarm?";

    public AudioClip yawnClip;
    [Tooltip("Seconds after the player starts standing up.")]
    public float yawnDelay = 0.3f;
    public string yawnSubtitle = "[Yawns]";

    [Header("Title Track")]
    [Tooltip("Music that starts once the yawn has finished. Leave empty for no music.")]
    public AudioClip titleTrack;
    [Range(0f, 1f)] public float titleTrackVolume = 0.5f;
    [Tooltip("Seconds of silence between the end of the yawn and the music starting.")]
    public float titleTrackDelay = 0.5f;
    public bool loopTitleTrack = true;
    [Tooltip("Left empty, a 2D AudioSource is added to this object.")]
    public AudioSource musicAudio;

    [Header("Voice Loudness")]
    [Tooltip("Volume multiplier for the 'where's that alarm' clip. Above 1 boosts it past the normal maximum.")]
    [Range(0f, 6f)] public float wheresAlarmGain = 2.5f;
    [Tooltip("Volume multiplier for the yawn clip.")]
    [Range(0f, 6f)] public float yawnGain = 2.5f;
    [Tooltip("Alarm volume (fraction of its own) while a voice line plays, so the line cuts through.")]
    [Range(0f, 1f)] public float alarmDuckVolume = 0.35f;
    public float duckFadeTime = 0.25f;

    public static MorningSequenceManager Instance { get; private set; }

    // True once the player is standing and free to move. Until then PlayerInteractor
    // only allows the alarm clock.
    public bool IsFinished { get; private set; }

    private bool isWakingUp = false;
    private bool canBlink = false;

    // Cached Depth of Field override (the Volume itself is never touched)
    private DepthOfField dof;

    void Awake()
    {
        Instance = this;
    }

    IEnumerator Start()
    {
        // Cache the DoF override once
        if (globalVolume == null)
        {
            Debug.LogError("[Morning] globalVolume is not assigned!");
        }
        else if (!globalVolume.profile.TryGet(out dof))
        {
            Debug.LogWarning("[Morning] No DepthOfField override found on the Volume profile.");
        }

        // Snap player to bed and lock movement until the alarm is turned off
        if (playerController == null) playerController = playerBody.GetComponentInChildren<FirstPersonController>();
        if (playerController == null) Debug.LogError("[Morning] No FirstPersonController found on playerBody!");
        else playerController.enabled = false;

        playerBody.position = bedPosition.position;

        // Hold here while the start menu is up: eyes open so the (blurred) room shows behind it,
        // alarm paused until the player presses Play
        if (MainMenu.IsOpen)
        {
            bool alarmRinging = alarmClockAudio != null && alarmClockAudio.isPlaying;
            if (alarmRinging) alarmClockAudio.Pause();
            topLid.localScale = new Vector3(1f, 0f, 1f);
            bottomLid.localScale = new Vector3(1f, 0f, 1f);

            while (MainMenu.IsOpen) yield return null;

            if (alarmRinging) alarmClockAudio.UnPause();
        }

        AnalyticsManager.BeginPlaythrough();

        // Force eyelids completely shut (100% black screen)
        topLid.localScale = Vector3.one;
        bottomLid.localScale = Vector3.one;

        StartCoroutine(InitialBlackoutRoutine());

        if (voiceAudio == null)
        {
            voiceAudio = gameObject.AddComponent<AudioSource>();
            voiceAudio.playOnAwake = false;
            voiceAudio.spatialBlend = 0f;   // heard in the player's head, not from a spot
        }

        voiceAudio.volume = 1f;

        // Louder copies of the clips, made once up front
        wheresAlarmClip = Boosted(wheresAlarmClip, wheresAlarmGain);
        yawnClip = Boosted(yawnClip, yawnGain);

        // "Where's that alarm?" only if the alarm is still ringing by then
        StartCoroutine(PlayVoiceLine(wheresAlarmClip, wheresAlarmSubtitle, wheresAlarmDelay, () => !isWakingUp));
    }

    // Returns a copy of the clip with its samples multiplied by 'gain'. Soft clipping keeps
    // loud peaks from crackling. Needs the clip's Load Type set to "Decompress On Load".
    private static AudioClip Boosted(AudioClip clip, float gain)
    {
        if (clip == null || Mathf.Approximately(gain, 1f)) return clip;

        if (clip.loadType != AudioClipLoadType.DecompressOnLoad)
        {
            Debug.LogWarning("[Morning] Can't boost '" + clip.name + "': set its Load Type to Decompress On Load in the import settings.", clip);
            return clip;
        }
        if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();

        float[] data = new float[clip.samples * clip.channels];
        if (!clip.GetData(data, 0)) return clip;

        // tanh curve: quiet parts get the full gain, peaks bend smoothly towards 1 instead of clipping
        for (int i = 0; i < data.Length; i++)
            data[i] = gain <= 1f ? data[i] * gain : 0.98f * (float)System.Math.Tanh(data[i] * gain);

        AudioClip louder = AudioClip.Create(clip.name + " (boosted)", clip.samples, clip.channels, clip.frequency, false);
        louder.SetData(data, 0);
        return louder;
    }

    // Plays a clip with its subtitle after a delay. Waits for any line still playing,
    // so two lines never overlap. 'stillWanted' can cancel the line before it starts.
    private IEnumerator PlayVoiceLine(AudioClip clip, string subtitle, float delay, System.Func<bool> stillWanted = null)
    {
        if (clip == null) yield break;

        yield return new WaitForSeconds(delay);
        while (voiceAudio.isPlaying) yield return null;
        if (stillWanted != null && !stillWanted()) yield break;

        voiceAudio.clip = clip;
        voiceAudio.Play();
        SubtitleManager.Show(subtitle, Mathf.Max(clip.length + 0.4f, 1.5f));

        // Turn the alarm down while the line plays, then back up if it's still ringing
        if (alarmClockAudio != null && alarmClockAudio.isPlaying)
        {
            float alarmVolume = alarmClockAudio.volume;
            yield return FadeVolume(alarmClockAudio, alarmVolume * alarmDuckVolume);
            while (voiceAudio.isPlaying) yield return null;
            yield return FadeVolume(alarmClockAudio, alarmVolume);
        }
    }

    // Yawn first, then the title track once the yawn has finished playing
    private IEnumerator YawnThenTitleTrack()
    {
        yield return PlayVoiceLine(yawnClip, yawnSubtitle, yawnDelay);
        while (voiceAudio.isPlaying) yield return null;

        if (titleTrack == null) yield break;
        yield return new WaitForSeconds(titleTrackDelay);

        if (musicAudio == null)
        {
            musicAudio = gameObject.AddComponent<AudioSource>();
            musicAudio.playOnAwake = false;
            musicAudio.spatialBlend = 0f;   // plain stereo music, not from a spot in the room
        }
        musicAudio.clip = titleTrack;
        musicAudio.volume = titleTrackVolume;
        musicAudio.loop = loopTitleTrack;
        musicAudio.Play();
    }

    private IEnumerator FadeVolume(AudioSource source, float target)
    {
        float start = source.volume;
        for (float t = 0f; t < duckFadeTime; t += Time.deltaTime)
        {
            source.volume = Mathf.Lerp(start, target, t / duckFadeTime);
            yield return null;
        }
        source.volume = target;
    }

    private IEnumerator InitialBlackoutRoutine()
    {
        yield return new WaitForSeconds(initialBlackoutTime);
        canBlink = true;
    }

    void Update()
    {
        if (canBlink && !isWakingUp)
        {
            float pingPong = Mathf.PingPong(Time.time * blinkSpeed, 1f);
            float currentScaleY = Mathf.Lerp(1f, blinkOpenScale, pingPong);

            Vector3 currentScale = new Vector3(1f, currentScaleY, 1f);
            topLid.localScale = currentScale;
            bottomLid.localScale = currentScale;
        }
    }

    // True if this Interactable's On Interact event turns off the alarm, and it's still ringing.
    public bool IsActiveAlarm(Interactable interactable)
    {
        if (isWakingUp || interactable == null) return false;

        for (int i = 0; i < interactable.onInteract.GetPersistentEventCount(); i++)
            if (interactable.onInteract.GetPersistentTarget(i) == this &&
                interactable.onInteract.GetPersistentMethodName(i) == nameof(StopAlarmAndWakeUp))
                return true;
        return false;
    }

    public void StopAlarmAndWakeUp()
    {
        if (isWakingUp) return;

        isWakingUp = true;
        canBlink = false;
        alarmClockAudio.Stop();
        AnalyticsManager.CompleteTask(AnalyticsManager.AlarmTask);

        StartCoroutine(WakeUpSequenceRoutine());
    }

    private IEnumerator WakeUpSequenceRoutine()
    {
        // 1. Post-alarm blinks before standing up
        int wakeUpBlinks = 2;
        for (int i = 0; i < wakeUpBlinks; i++)
        {
            yield return StartCoroutine(LerpEyelids(topLid.localScale.y, 1f, 0.15f));
            yield return new WaitForSeconds(0.1f);

            yield return StartCoroutine(LerpEyelids(1f, 0.7f, 0.25f));
            yield return new WaitForSeconds(0.15f);
        }

        yield return StartCoroutine(LerpEyelids(topLid.localScale.y, 1f, 0.15f));
        yield return new WaitForSeconds(0.2f);

        // 2. Awake: blur goes off instantly (eyelids are fully shut here,
        //    so there's no visible pop when they start opening)
        KillBlur();

        // 3. Stand up and open eyes (with a yawn)
        StartCoroutine(YawnThenTitleTrack());

        float elapsedTime = 0f;
        Vector3 closed = Vector3.one;
        Vector3 open = new Vector3(1f, 0f, 1f);

        Vector3 startPos = bedPosition.position;
        Vector3 endPos = standingPosition.position;

        float startSluggishness = playerLookScript.drowsySluggishness;
        float startYRotation = playerLookScript.yRotation;

        while (elapsedTime < fadeDuration)
        {
            elapsedTime += Time.deltaTime;
            float t = Mathf.Clamp01(elapsedTime / fadeDuration);

            // Eyelids open fully
            topLid.localScale = Vector3.Lerp(closed, open, t);
            bottomLid.localScale = Vector3.Lerp(closed, open, t);

            // Move player capsule to standing position & restore camera response
            playerLookScript.drowsySluggishness = Mathf.Lerp(startSluggishness, 0f, t);
            playerBody.position = Vector3.Lerp(startPos, endPos, t);
            playerLookScript.yRotation = Mathf.Lerp(startYRotation, 0f, t);

            yield return null;
        }

        // Final snap
        playerLookScript.isDrowsy = false;
        playerLookScript.drowsySluggishness = 0f;
        playerBody.position = endPos;

        topLid.gameObject.SetActive(false);
        bottomLid.gameObject.SetActive(false);

        if (playerController != null) playerController.enabled = true;
        IsFinished = true;

        // Player is free to move now: start the task list tutorial
        if (TutorialManager.Instance != null) TutorialManager.Instance.BeginAfterMorningRoutine();

        // Safety net: re-apply in case another script re-enabled DoF this frame
        KillBlur();
        yield return new WaitForEndOfFrame();
        KillBlur();
    }

    // Only turns off the Depth of Field override. The Volume stays ticked at
    // weight 1, so Bloom, Vignette, etc. keep working.
    private void KillBlur()
    {
        if (dof == null) return;

        dof.active = false;
    }

    private IEnumerator LerpEyelids(float startY, float endY, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float currentY = Mathf.Lerp(startY, endY, t);
            Vector3 scale = new Vector3(1f, currentY, 1f);
            topLid.localScale = scale;
            bottomLid.localScale = scale;
            yield return null;
        }
        Vector3 finalScale = new Vector3(1f, endY, 1f);
        topLid.localScale = finalScale;
        bottomLid.localScale = finalScale;
    }
}