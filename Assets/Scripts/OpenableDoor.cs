// OpenableDoor.cs
// A cupboard / wardrobe / fridge door that swings open and shut when you press E (or tap) on it.
// Sits on the door's hinge pivot, so rotating this object swings the door around its hinge.
// Or, with "Slide By" set, a sliding door (the bathroom door) that moves along its rail instead.
// Added by Bilbao > Make Doors Openable (BlockoutBuilder.cs).

using UnityEngine;

public class OpenableDoor : MonoBehaviour
{
    [Tooltip("What the prompt calls it: \"Open <thing>\" / \"Close <thing>\".")]
    public string thing = "cupboard";
    [Tooltip("How far it swings open, in degrees around Y. The sign picks the direction.")]
    public float openAngle = 100f;
    [Tooltip("If not zero, the door slides this far (local space) to open, instead of swinging.")]
    public Vector3 slideBy = Vector3.zero;
    [Tooltip("Starts open. Its position in the scene is then the OPEN position.")]
    public bool startsOpen = false;
    [Tooltip("Seconds to swing fully open or shut.")]
    public float swingTime = 0.45f;
    [Tooltip("Where the E prompt floats (usually the handle). Leave empty for doors moved by another door.")]
    public Transform promptAnchor;
    public Vector3 promptOffset = new Vector3(0.08f, 0f, 0f);
    [Tooltip("Other doors that open and close together with this one (e.g. the second wardrobe door).")]
    public OpenableDoor[] alsoMove;
    [Tooltip("Optional light that switches on while it's open (the fridge light).")]
    public Light interiorLight;

    public const float NormalShowRange = 2.4f;   // ordinary doors stay quiet until you're close

    // The door's E prompt (null for a door moved by its partner). MemoryCamera highlights it.
    public Interactable Prompt => interactable;

    bool open;
    float t;                 // 0 = shut, 1 = open
    Quaternion closedRotation;
    Vector3 closedPosition;
    bool Slides => slideBy != Vector3.zero;

    // Open far enough to reach inside (used by MemoryCamera for things in cupboards).
    public bool IsOpen => open && t > 0.6f;
    Interactable interactable;

    void Awake()
    {
        closedRotation = transform.localRotation;
        closedPosition = transform.localPosition - (startsOpen && Slides ? slideBy : Vector3.zero);
        if (startsOpen) { open = true; t = 1f; }
        if (interiorLight != null) interiorLight.enabled = open;
        if (promptAnchor == null) return;   // moved by a partner door, no prompt of its own

        interactable = GetComponent<Interactable>();
        if (interactable == null) interactable = gameObject.AddComponent<Interactable>();
        interactable.promptAnchor = promptAnchor;
        interactable.promptOffset = promptOffset;
        interactable.showRange = NormalShowRange;
        interactable.useRange = 1.9f;
        interactable.onInteract.AddListener(Toggle);
        UpdateLabel();
    }

    public void Toggle()
    {
        SetOpen(!open);
        if (alsoMove != null)
            foreach (var d in alsoMove) if (d != null) d.SetOpen(open);
    }

    public void SetOpen(bool value)
    {
        open = value;
        UpdateLabel();
    }

    void UpdateLabel()
    {
        if (interactable != null) interactable.label = (open ? "Close " : "Open ") + thing;
    }

    void Update()
    {
        float target = open ? 1f : 0f;
        if (Mathf.Approximately(t, target)) return;
        t = Mathf.MoveTowards(t, target, Time.deltaTime / Mathf.Max(0.05f, swingTime));
        float eased = t * t * (3f - 2f * t);   // smoothstep: starts and stops gently
        if (Slides) transform.localPosition = closedPosition + slideBy * eased;
        else        transform.localRotation = closedRotation * Quaternion.Euler(0f, openAngle * eased, 0f);
        if (interiorLight != null) interiorLight.enabled = t > 0.02f;
    }
}
