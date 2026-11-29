// MemoryCamera.cs
// A collectible: my DJI Osmo Pocket 3, the camera I vlogged Spain with. Each one hides a video memory.
// Press E (or tap) on it to pick it up: it disappears and its video plays (MemoryPlayer.cs).
// If it's inside a cupboard, it can only be picked up once that door is open.
// Added by Bilbao > Add Memory Cameras (BlockoutBuilder.cs).

using System.Collections.Generic;
using UnityEngine;

public class MemoryCamera : MonoBehaviour
{
    public static readonly List<MemoryCamera> All = new List<MemoryCamera>();
    public static int Found { get; private set; }

    [Tooltip("The video, inside Assets/StreamingAssets (e.g. Videos/memory_desk.mp4). The web build streams it from there.")]
    public string videoFile = "";
    [Tooltip("Shown above the video, e.g. \"10 May 2026, 23:41\".")]
    public string caption = "";
    [Tooltip("Optional: the cupboard door that must be open before you can reach it.")]
    public OpenableDoor insideOf;

    Interactable interactable;
    bool collected;

    void OnEnable()  { if (!All.Contains(this)) All.Add(this); }

    void Awake()
    {
        interactable = GetComponent<Interactable>();
        if (interactable == null) interactable = gameObject.AddComponent<Interactable>();
        interactable.label = "Pick up camera";
        interactable.promptOffset = new Vector3(0f, 0.2f, 0f);
        interactable.showRange = 3f;
        interactable.useRange = 1.9f;
        interactable.onInteract.AddListener(Collect);
    }

    void Update()
    {
        // In a closed cupboard: no prompt, can't be picked up.
        bool reachable = insideOf == null || insideOf.IsOpen;
        if (interactable.enabled != reachable) interactable.enabled = reachable;
    }

    void Collect()
    {
        if (collected) return;
        collected = true;
        Found++;
        MemoryPlayer.Play(videoFile, $"Memory {Found} of {All.Count}", caption);
        gameObject.SetActive(false);
    }
}
