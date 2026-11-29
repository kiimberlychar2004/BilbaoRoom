// MemoryCamera.cs
// A collectible: my DJI Osmo Pocket 3, the camera I vlogged Spain with. Each one holds a video memory.
// Press E (or tap) on it to watch its video (MemoryPlayer.cs). It stays where it is, so you can watch again.
//
// Until it's been found it's easy to spot among all the cupboard prompts: a gold, pulsing prompt that shows
// from further away, a little sparkle, and if it's inside a closed cupboard, that cupboard's prompt turns
// gold too. Once found it goes quiet like everything else ("Watch again").
// Added by Bilbao > Add Memory Cameras (BlockoutBuilder.cs).

using System;
using System.Collections.Generic;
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
    [Tooltip("Optional: the sparkle around it, which stops once it's been found.")]
    public ParticleSystem glint;

    public bool IsFound { get; private set; }

    Interactable interactable;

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
        if (!IsFound)
        {
            IsFound = true;
            Found++;
            if (glint != null) glint.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            UpdateLook();
            FoundOne?.Invoke(this);
        }
        MemoryPlayer.Play(videoFile, $"Memory {number} of {All.Count}", caption);
    }

    void UpdateLook()
    {
        interactable.highlight = !IsFound;
        interactable.showRange = IsFound ? 3f : 6f;
        interactable.label = IsFound ? "Watch again" : "Watch memory";
    }
}
