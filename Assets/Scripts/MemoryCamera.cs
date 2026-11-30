// MemoryCamera.cs
// A collectible: my DJI Osmo Pocket 3, the camera I vlogged Spain with. Each one holds a video memory.
// Press E (or tap) on it to watch its video (MemoryPlayer.cs). It stays where it is, so you can watch again.
// Before the video starts, your view flies into the camera's lens and looks at the room the way the video's
// first frame does (the camera is turned to face that way; shotTilt tips the view down); your own body is
// hidden for the shot. When the video closes, the view flies back to where you were standing.
//
// Until it's been found it's easy to spot among all the cupboard prompts: a gold, pulsing prompt that shows
// from further away, a little sparkle, and if it's inside a closed cupboard, that cupboard's prompt turns
// gold too. Once found it goes quiet like everything else ("Watch again").
// Added by Bilbao > Add Memory Cameras (BlockoutBuilder.cs).

using System;
using System.Collections;
using System.Collections.Generic;
using Cinemachine;
using UnityEngine;

public class MemoryCamera : MonoBehaviour
{
    public static readonly List<MemoryCamera> All = new List<MemoryCamera>();
    public static int Found { get; private set; }
    public static event Action<MemoryCamera> FoundOne;   // the "Memories found" counter listens for this

    [Tooltip("Which memory this is (1, 2, ...), shown as \"Memory 1 of 2\".")]
    public int number = 1;
    [Tooltip("The video, inside Assets/StreamingAssets (e.g. Videos/memory_desk.mp4). The web build streams it from there.")]
    public string videoFile = "";
    [Tooltip("Shown above the video, e.g. \"10 May 2026, 23:41\".")]
    public string caption = "";
    [Tooltip("Optional: the cupboard door that must be open before you can reach it.")]
    public OpenableDoor insideOf;
    [Tooltip("The same door by name (e.g. CrockeryDoor). Found when the game starts, so the link survives\n" +
             "the doors being rebuilt by Bilbao > Make Doors Openable.")]
    public string insideOfDoor = "";
    [Tooltip("Show the video mirrored left-to-right (the DJI exports came out mirrored).")]
    public bool flipVideo = true;
    [Tooltip("Optional: the sparkle around it, which stops once it's been found.")]
    public ParticleSystem glint;

    [Header("Fly into the lens before the video")]
    [Tooltip("Where the view goes, in the camera's own space: just in front of the lens (the lens faces +X).")]
    public Vector3 lensPoint = new Vector3(0.03f, 0.143f, 0.004f);
    [Tooltip("How far the view tips down through the lens, in degrees (matches the video's first frame).")]
    public float shotTilt = 0f;
    [Tooltip("How wide the view is through the lens (the DJI films wider than your eyes in the game).")]
    public float shotFieldOfView = 78f;
    [Tooltip("Seconds to fly from your eyes into the lens.")]
    public float flyInTime = 1.4f;
    [Tooltip("Seconds to look through the lens before the video starts.")]
    public float holdTime = 1.5f;
    [Tooltip("Seconds to fly back to you after the video.")]
    public float flyBackTime = 0.9f;

    public bool IsFound { get; private set; }

    // True while the view is flying to or from a camera (MemoryPlayer hides prompts / the crosshair then).
    public static bool IsPanning => panning != null;
    static MemoryCamera panning;   // the camera whose shot is playing

    Interactable interactable;
    List<Renderer> hidden = new List<Renderer>();   // the player's parts switched off during the shot

    void Awake()
    {
        if (!All.Contains(this)) All.Add(this);
        interactable = GetComponent<Interactable>();
        if (interactable == null) interactable = gameObject.AddComponent<Interactable>();
        interactable.promptOffset = new Vector3(0f, 0.2f, 0f);
        interactable.useRange = 1.9f;
        interactable.onInteract.AddListener(Watch);
        UpdateLook();
    }

    void Start()
    {
        if (insideOf == null && !string.IsNullOrEmpty(insideOfDoor))
        {
            foreach (OpenableDoor door in FindObjectsOfType<OpenableDoor>(true))
                if (door.name == insideOfDoor) { insideOf = door; break; }
            if (insideOf == null) Debug.LogWarning($"{name}: couldn't find the door '{insideOfDoor}' it's meant to be inside.");
        }
        Update();   // right from the first frame: no prompt while the cupboard is shut
    }

    void OnDestroy() { All.Remove(this); }

    void Update()
    {
        // In a closed cupboard: no prompt of its own (can't reach it), but the cupboard's prompt is gold.
        bool reachable = insideOf == null || insideOf.IsOpen;
        if (interactable.enabled != reachable) interactable.enabled = reachable;
        if (insideOf != null && insideOf.Prompt != null)
        {
            bool hint = !IsFound && !reachable;
            insideOf.Prompt.highlight = hint;
            insideOf.Prompt.showRange = hint ? 6f : OpenableDoor.NormalShowRange;
        }
    }

    void Watch()
    {
        if (IsPanning || MemoryPlayer.IsOpen) return;
        if (!IsFound)
        {
            IsFound = true;
            Found++;
            if (glint != null) glint.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            UpdateLook();
            FoundOne?.Invoke(this);
        }
        StartCoroutine(FlyInAndPlay());
    }

    // The player's view normally follows Cinemachine. For the fly-in we switch that off for a moment, move the
    // real camera ourselves, and switch it back on at the end (the player hasn't moved, so nothing jumps).
    IEnumerator FlyInAndPlay()
    {
        Camera cam = Camera.main;
        if (cam == null) { PlayVideo(); yield break; }   // no camera to move: just play

        panning = this;
        CinemachineBrain brain = cam.GetComponent<CinemachineBrain>();
        bool brainWasOn = brain != null && brain.enabled;
        if (brainWasOn) brain.enabled = false;
        var controller = FindObjectOfType<StarterAssets.FirstPersonController>();
        bool controllerWasOn = controller != null && controller.enabled;
        if (controllerWasOn) controller.enabled = false;   // no walking / looking during the shot
        hidden = HidePlayer(controller);                   // so you don't see yourself from the camera

        Vector3 startPos = cam.transform.position;
        Quaternion startRot = cam.transform.rotation;
        Vector3 lensPos = transform.TransformPoint(lensPoint);
        // The lens faces the camera's +X; then tip the view down by shotTilt.
        Quaternion lensRot = Quaternion.LookRotation(transform.right, Vector3.up) * Quaternion.Euler(shotTilt, 0f, 0f);
        float startFov = cam.fieldOfView;

        // 1. Fly from your eyes into the lens.
        yield return Fly(cam, startPos, startRot, startFov, lensPos, lensRot, shotFieldOfView, flyInTime);
        // 2. A moment looking at the room through the lens...
        yield return new WaitForSecondsRealtime(holdTime);
        // 3. ...then the video, which dims this view behind it.
        bool closed = false;
        Action onClosed = () => closed = true;
        MemoryPlayer.Closed += onClosed;
        PlayVideo();
        while (!closed) yield return null;
        MemoryPlayer.Closed -= onClosed;
        // 4. Fly back to where you were, and hand the view back to you.
        yield return Fly(cam, lensPos, lensRot, shotFieldOfView, startPos, startRot, startFov, flyBackTime);

        ShowPlayer();
        if (brainWasOn && brain != null) brain.enabled = true;
        if (controllerWasOn && controller != null) controller.enabled = true;
        panning = null;
    }

    // Smoothly moves the camera from one pose (and field of view) to another, easing in and out.
    static IEnumerator Fly(Camera cam, Vector3 fromPos, Quaternion fromRot, float fromFov,
                           Vector3 toPos, Quaternion toRot, float toFov, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / seconds);
            cam.transform.SetPositionAndRotation(Vector3.Lerp(fromPos, toPos, k), Quaternion.Slerp(fromRot, toRot, k));
            cam.fieldOfView = Mathf.Lerp(fromFov, toFov, k);
            yield return null;
        }
        cam.transform.SetPositionAndRotation(toPos, toRot);
        cam.fieldOfView = toFov;
    }

    void ShowPlayer()
    {
        foreach (Renderer r in hidden) if (r != null) r.enabled = true;
        hidden.Clear();
    }

    // Switches off everything visible on the player (body, capsule, held things) and returns what it hid.
    static List<Renderer> HidePlayer(Component player)
    {
        var hidden = new List<Renderer>();
        if (player == null) return hidden;
        foreach (Renderer r in player.GetComponentsInChildren<Renderer>())
            if (r.enabled) { r.enabled = false; hidden.Add(r); }
        return hidden;
    }

    void PlayVideo() { MemoryPlayer.Play(videoFile, $"Memory {number} of {All.Count}", caption, flipVideo); }

    void OnDisable()
    {
        // Safety net: if this camera is switched off mid-shot, don't leave the player stuck.
        if (panning != this) return;
        panning = null;
        Camera cam = Camera.main;
        CinemachineBrain brain = cam != null ? cam.GetComponent<CinemachineBrain>() : null;
        if (brain != null) brain.enabled = true;
        var controller = FindObjectOfType<StarterAssets.FirstPersonController>(true);
        if (controller != null) controller.enabled = true;
        ShowPlayer();
    }

    void UpdateLook()
    {
        interactable.highlight = !IsFound;
        interactable.showRange = IsFound ? 3f : 6f;
        interactable.label = IsFound ? "Watch again" : "Watch memory";
    }
}
