// Interactable.cs
// Put this on anything the player can use (the laptop, and later the memory objects).
// InteractPrompts.cs then shows a small circle over it when you're nearby, which turns into an
// "E" key (or "TAP" on phones) when you're close and looking at it. Pressing E / tapping calls onInteract.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class Interactable : MonoBehaviour
{
    public static readonly List<Interactable> All = new List<Interactable>();

    [Tooltip("Short text under the E key, e.g. \"Play music\". Can be changed while playing.")]
    public string label = "";
    [Tooltip("Optional: the prompt follows this instead (e.g. a door handle, so it swings with the door).")]
    public Transform promptAnchor;
    [Tooltip("Where the prompt floats, relative to this object (or to the anchor).")]
    public Vector3 promptOffset = new Vector3(0f, 0.2f, 0f);
    [Tooltip("The small circle appears within this distance (metres).")]
    public float showRange = 4f;
    [Tooltip("It becomes the E key within this distance, when you're looking at it.")]
    public float useRange = 1.8f;
    [Tooltip("Gold, pulsing prompt that shows from further away: for the things worth finding (the memory cameras).")]
    public bool highlight = false;

    public UnityEvent onInteract = new UnityEvent();

    public Vector3 PromptPosition => (promptAnchor != null ? promptAnchor.position : transform.position) + promptOffset;

    void OnEnable()  { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    public void Interact() { onInteract.Invoke(); }
}
