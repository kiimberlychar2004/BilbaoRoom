// PlayerCrouch.cs
// Lets you crouch down (to look under the desk, into the low cupboards, ...).
//
//   Keyboard : hold Left Shift to crouch, let go to stand up
//              (Shift used to be "run" in Starter Assets; while crouched you move at crouch speed instead)
//   Phone    : the crouch button above the right thumb (MobileControls.cs calls Toggle())
//
// Crouching smoothly shrinks the player's body (the CharacterController + the visible capsule)
// from the feet up and lowers the eyes, and you walk at half speed (no running).
// You can't stand up while something is above your head.
//
// Nothing needs to be added to the scene: Unity puts this on the Starter Assets player when the game loads
// (same trick as MobileControls). The FirstPersonController script itself is unchanged.

using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerCrouch : MonoBehaviour
{
    // ---------- Feel (change these numbers to taste) ----------
    const float CrouchHeight = 1.1f;   // body height while crouched, metres (standing height comes from Fit Player To Me)
    const float SpeedFactor  = 0.5f;   // crouch-walking speed, as a fraction of walking speed
    const float TransitionTime = 0.2f; // seconds to go down / come up

    /// <summary>True while crouched (or on the way down).</summary>
    public static bool IsCrouching { get; private set; }

    static PlayerCrouch instance;

    CharacterController body;
    FirstPersonController controller;
    StarterAssetsInputs input;
    Transform eyes, visibleBody;

    float standHeight, feetY, standEyesY, walkSpeed, runSpeed;
    float amount;        // 0 = standing, 1 = fully crouched
    bool toggled;        // crouch switched on with the phone button

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AddToPlayer()
    {
        var player = FindObjectOfType<FirstPersonController>();
        if (player != null && player.GetComponent<PlayerCrouch>() == null)
            player.gameObject.AddComponent<PlayerCrouch>();
    }

    /// <summary>Crouch if standing, stand if crouching (used by the phone button).</summary>
    public static void Toggle()
    {
        if (instance != null) instance.toggled = !instance.toggled;
    }

    void Awake()
    {
        instance = this;
        body = GetComponent<CharacterController>();
        controller = GetComponent<FirstPersonController>();
        input = GetComponent<StarterAssetsInputs>();
        eyes = controller.CinemachineCameraTarget != null ? controller.CinemachineCameraTarget.transform : null;
        visibleBody = transform.Find("Capsule");

        // Remember the standing set-up, so crouching can go back to it exactly.
        standHeight = body.height;
        feetY = body.center.y - standHeight / 2f;      // bottom of the body (stays put while crouching)
        standEyesY = eyes != null ? eyes.localPosition.y : 0f;
        walkSpeed = controller.MoveSpeed;
        runSpeed = controller.SprintSpeed;
    }

    void Update()
    {
        // ---- Do we want to be down? ----
        Keyboard kb = Keyboard.current;
        bool holding = kb != null && kb.leftShiftKey.isPressed;
        bool wantDown = toggled || holding;

        // Coming up: only if there's room above your head. Otherwise stay down until there is.
        if (!wantDown && amount > 0f && !RoomToStand()) wantDown = true;

        // ---- Move smoothly toward it ----
        amount = Mathf.MoveTowards(amount, wantDown ? 1f : 0f, Time.deltaTime / TransitionTime);
        IsCrouching = amount > 0f;
        float t = Mathf.SmoothStep(0f, 1f, amount);

        // Body: shorter, with the feet in the same place.
        float height = Mathf.Lerp(standHeight, CrouchHeight, t);
        body.height = height;
        body.center = new Vector3(body.center.x, feetY + height / 2f, body.center.z);
        if (visibleBody != null)
        {
            visibleBody.localScale = new Vector3(visibleBody.localScale.x, height / 2f, visibleBody.localScale.z);
            visibleBody.localPosition = body.center;
        }

        // Eyes: down by the same amount the top of the head went down.
        if (eyes != null)
        {
            Vector3 p = eyes.localPosition;
            p.y = standEyesY - (standHeight - height);
            eyes.localPosition = p;
        }

        // Slower while crouched, no running, no jumping.
        controller.MoveSpeed = Mathf.Lerp(walkSpeed, walkSpeed * SpeedFactor, t);
        controller.SprintSpeed = Mathf.Lerp(runSpeed, walkSpeed * SpeedFactor, t);
        if (IsCrouching && input != null) input.jump = false;
    }

    // True if a standing-height body would fit here (ignoring the player's own colliders and triggers).
    bool RoomToStand()
    {
        float r = body.radius * 0.95f;
        Vector3 bottom = transform.TransformPoint(new Vector3(body.center.x, feetY + body.radius, body.center.z));
        Vector3 top = transform.TransformPoint(new Vector3(body.center.x, feetY + standHeight - body.radius, body.center.z));
        foreach (Collider c in Physics.OverlapCapsule(bottom, top, r, ~0, QueryTriggerInteraction.Ignore))
            if (!c.transform.IsChildOf(transform)) return false;
        return true;
    }

    void OnDestroy()
    {
        if (instance == this) { instance = null; IsCrouching = false; }
    }
}
