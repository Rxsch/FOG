using UnityEngine;

/// <summary>
/// Plays a sound ONLY while the clown is moving, and stops when it stops.
/// The player hears it only inside "Hearing Range" around the clown.
/// The range shows as a red circle in the Scene view when the object is selected.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class ClownMoveSound : MonoBehaviour
{
    [Header("Sound")]
    [Tooltip("Drag your audio file here.")]
    public AudioClip moveClip;

    [Range(0f, 1f)] public float volume = 1f;

    [Tooltip("How fast the sound fades out when the clown stops (seconds). 0 = cuts off instantly.")]
    public float fadeOutTime = 0.2f;

    [Header("Range")]
    [Tooltip("Outside this distance (meters) the player can't hear the clown at all. Red circle in Scene view.")]
    public float hearingRange = 15f;

    [Tooltip("Inside this distance the sound is at full volume. Yellow circle in Scene view.")]
    public float fullVolumeRange = 3f;

    [Header("Detection")]
    [Tooltip("How fast (meters per second) the clown must move to count as moving. Raise this if the sound plays while the clown is standing still.")]
    public float minSpeed = 0.3f;

    [Tooltip("How long (seconds) the clown must be still before the sound stops. Stops it flickering on and off.")]
    public float stopDelay = 0.15f;

    [Header("Debug")]
    [Tooltip("Shows the clown's speed and whether it counts as moving, right here in the Inspector during Play.")]
    public bool showDebugMessages = false;
    [SerializeField] private float currentSpeed;   // read-only display
    [SerializeField] private bool isMoving;        // read-only display

    private AudioSource source;
    private Vector3 lastPosition;
    private float stillTimer;
    private float fadeTimer;

    void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.mute = false;
        ApplyAudioSettings();
    }

    void Start()
    {
        source.Stop();                       // in case Play On Awake was left ticked
        source.clip = moveClip;
        source.volume = 0f;
        lastPosition = transform.position;

        if (moveClip == null)
            Debug.LogWarning($"[ClownMoveSound] {name} has no Move Clip assigned!", this);
    }

    void ApplyAudioSettings()
    {
        if (source == null) return;
        source.spatialBlend = 1f;            // 3D: only heard near the clown
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = Mathf.Max(0.1f, Mathf.Min(fullVolumeRange, hearingRange));
        source.maxDistance = Mathf.Max(source.minDistance + 0.1f, hearingRange);
    }

    void OnValidate()
    {
        if (source == null) source = GetComponent<AudioSource>();
        ApplyAudioSettings();
    }

    void LateUpdate()
    {
        if (moveClip == null) return;

        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        Vector3 current = transform.position;
        currentSpeed = (current - lastPosition).magnitude / dt;
        lastPosition = current;

        if (currentSpeed > minSpeed)
        {
            stillTimer = 0f;
            if (!isMoving)
            {
                isMoving = true;
                if (showDebugMessages) Debug.Log($"[ClownMoveSound] {name} started moving", this);
            }
        }
        else if (isMoving)
        {
            stillTimer += dt;
            if (stillTimer >= stopDelay)
            {
                isMoving = false;
                fadeTimer = 0f;
                if (showDebugMessages) Debug.Log($"[ClownMoveSound] {name} stopped", this);
            }
        }

        if (isMoving)
        {
            if (source.clip != moveClip) source.clip = moveClip;
            source.volume = volume;
            if (!source.isPlaying) source.Play();
        }
        else if (source.isPlaying)
        {
            if (fadeOutTime <= 0f)
            {
                source.Stop();
            }
            else
            {
                fadeTimer += dt;
                source.volume = Mathf.Lerp(volume, 0f, fadeTimer / fadeOutTime);
                if (fadeTimer >= fadeOutTime) source.Stop();
            }
        }
    }

    // Draws the hearing range in the Scene view when this object is selected.
    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, hearingRange);
        Gizmos.color = new Color(1f, 0.9f, 0.2f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, fullVolumeRange);
    }
}