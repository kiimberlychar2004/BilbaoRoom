// MobileControls.cs
// Touch controls for phones and tablets (and touchscreen laptops).
//
//   Left half of the screen  : put a thumb down anywhere and drag = walk (a joystick appears under your thumb)
//   Right half of the screen : drag = look around
//   Quick tap (right half)   : MobileControls.Tapped fires with the screen position -
//                              the memory-object script can listen to this as its "press E" on phones.
//   Round button, bottom right: crouch / stand up (PlayerCrouch.cs)
//
// Nothing needs to be added to the scene: Unity starts this automatically when the game loads
// (same trick as FpsCounter). It stays asleep until the first touch, so keyboard + mouse
// players never see it. Works in the web build, Android/iOS builds, and the editor's Device Simulator.
//
// It feeds the Starter Assets player the same way the keyboard and mouse do (StarterAssetsInputs),
// so the FirstPersonController script itself is unchanged.

using System;
using Cinemachine;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using EnhancedTouchSupport = UnityEngine.InputSystem.EnhancedTouch.EnhancedTouchSupport;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

public class MobileControls : MonoBehaviour
{
    // ---------- Feel (change these numbers to taste) ----------
    const float LookDegreesPerScreenWidth = 140f; // dragging across the whole screen turns you this many degrees
    const float JoystickRadiusFraction = 0.11f;   // joystick size, as a fraction of the screen's shorter side
    const float TapMaxSeconds = 0.25f;            // a touch shorter than this...
    const float TapMaxMoveFraction = 0.02f;       // ...that moved less than this (fraction of screen) is a tap
    const float PhoneHorizontalFov = 95f;         // how wide you see side to side on a phone, in degrees
    const float PhoneMinFov = 45f, PhoneMaxFov = 70f; // limits for the camera's (vertical) field of view
    const float CrouchButtonSize = 0.55f;         // crouch button radius, as a fraction of the joystick's

    /// <summary>True once the player has touched the screen (use it to show "tap" instead of "press E").</summary>
    public static bool IsTouchActive { get; private set; }

    /// <summary>Fires on a quick tap on the right half of the screen, with the tap's screen position.</summary>
    public static event Action<Vector2> Tapped;

    StarterAssetsInputs input;
    FirstPersonController controller;
    PlayerInput playerInput;
    CinemachineVirtualCamera playerCamera;

    int moveFinger = -1, lookFinger = -1;    // which finger is doing what (-1 = none)
    int buttonFinger = -1;                   // the finger pressing the crouch button
    Vector2 moveOrigin;                      // where the walking thumb first touched
    Vector2 lookStart; double lookStartTime; // for telling taps apart from drags

    RectTransform joystickBase, joystickKnob, crouchButton;
    Canvas canvas;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        GameObject go = new GameObject("Mobile Controls");
        DontDestroyOnLoad(go);
        go.AddComponent<MobileControls>();
    }

    void OnEnable()  { EnhancedTouchSupport.Enable(); }
    void OnDisable() { EnhancedTouchSupport.Disable(); }

    void Update()
    {
        if (!IsTouchActive)
        {
            // Phones/tablets switch on straight away (so the resting joystick shows); anything else waits for a touch.
            if (Touch.activeTouches.Count == 0 && !Application.isMobilePlatform) return;
            if (!Activate()) return;
        }

        Vector2 move = Vector2.zero;
        Vector2 lookPixels = Vector2.zero;
        float joystickRadius = Mathf.Min(Screen.width, Screen.height) * JoystickRadiusFraction;

        foreach (Touch touch in Touch.activeTouches)
        {
            int id = touch.touchId;
            Vector2 pos = touch.screenPosition;

            if (touch.phase == TouchPhase.Began)
            {
                // The crouch button first; then left half starts walking, right half starts looking (one finger each).
                if (buttonFinger == -1 && OnCrouchButton(pos, joystickRadius))
                {
                    buttonFinger = id;
                    PlayerCrouch.Toggle();
                }
                else if (pos.x < Screen.width * 0.5f && moveFinger == -1)
                {
                    moveFinger = id;
                    moveOrigin = pos;
                }
                else if (pos.x >= Screen.width * 0.5f && lookFinger == -1)
                {
                    lookFinger = id;
                    lookStart = pos;
                    lookStartTime = touch.startTime;
                }
            }

            bool ended = touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled;

            if (id == buttonFinger)
            {
                if (ended) buttonFinger = -1;
            }
            else if (id == moveFinger)
            {
                if (ended) moveFinger = -1;
                else move = Vector2.ClampMagnitude((pos - moveOrigin) / joystickRadius, 1f);
            }
            else if (id == lookFinger)
            {
                if (ended)
                {
                    lookFinger = -1;
                    bool quick = touch.time - lookStartTime < TapMaxSeconds;
                    bool still = (pos - lookStart).magnitude < Screen.width * TapMaxMoveFraction;
                    if (quick && still && touch.phase == TouchPhase.Ended) Tapped?.Invoke(pos);
                }
                else lookPixels += touch.delta;
            }
        }

        input.MoveInput(move);
        input.LookInput(PixelsToLook(lookPixels));
        UpdateJoystickGraphic(move, joystickRadius);
        UpdateCrouchButton(joystickRadius);
        UpdatePhoneFov();
    }

    // Phones are much wider than laptops when held sideways, so the laptop's 70 degrees looks fish-eyed.
    // Pick the camera angle that shows PhoneHorizontalFov degrees side to side for the current screen shape
    // (so it adjusts when the phone is rotated). Unity's field of view is the up-and-down angle.
    void UpdatePhoneFov()
    {
        if (playerCamera == null) return;
        float aspect = (float)Screen.width / Mathf.Max(Screen.height, 1);
        float halfWidth = Mathf.Tan(PhoneHorizontalFov * 0.5f * Mathf.Deg2Rad);
        float vertical = 2f * Mathf.Atan(halfWidth / aspect) * Mathf.Rad2Deg;
        playerCamera.m_Lens.FieldOfView = Mathf.Clamp(vertical, PhoneMinFov, PhoneMaxFov);
    }

    // Turns a finger drag (in pixels) into the "look" value the FirstPersonController expects.
    Vector2 PixelsToLook(Vector2 pixels)
    {
        if (pixels == Vector2.zero) return Vector2.zero;

        // Degrees to turn this frame. Drag right = turn right, drag up = look up (same as the mouse).
        Vector2 degrees = pixels / Screen.width * LookDegreesPerScreenWidth;
        degrees.y = -degrees.y;

        // FirstPersonController turns by  look * RotationSpeed, and also multiplies by Time.deltaTime
        // unless the current control scheme is keyboard+mouse. Undo both so the turn is exactly 'degrees'.
        float multiplier = controller != null ? controller.RotationSpeed : 1f;
        bool mouseScheme = playerInput == null || playerInput.currentControlScheme == "KeyboardMouse";
        if (!mouseScheme) multiplier *= Mathf.Max(Time.deltaTime, 0.0001f);
        return degrees / Mathf.Max(multiplier, 0.0001f);
    }

    // First touch seen: find the player and switch it into touch mode. Returns false if there's no player yet.
    bool Activate()
    {
        input = FindObjectOfType<StarterAssetsInputs>();
        if (input == null) return false;
        controller = input.GetComponent<FirstPersonController>();
        playerInput = input.GetComponent<PlayerInput>();
        playerCamera = FindObjectOfType<CinemachineVirtualCamera>();

        input.cursorInputForLook = false; // only this script drives looking now (no double input from the touch-as-mouse)
        input.cursorLocked = false;       // phones can't lock the cursor; don't try
        input.analogMovement = true;      // pushing the joystick halfway walks at half speed
        Cursor.lockState = CursorLockMode.None;

        CreateJoystickGraphic();
        IsTouchActive = true;
        return true;
    }

    // ---------- The joystick you see under your thumb ----------

    void CreateJoystickGraphic()
    {
        GameObject canvasGo = new GameObject("Mobile Controls UI");
        canvasGo.transform.SetParent(transform, false);
        canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        Sprite circle = MakeCircleSprite(128);
        joystickBase = MakeImage("Joystick Base", canvasGo.transform, circle, new Color(1f, 1f, 1f, 0.18f));
        joystickKnob = MakeImage("Joystick Knob", joystickBase, circle, new Color(1f, 0.95f, 0.88f, 0.55f));
        joystickBase.gameObject.SetActive(false);

        // Crouch button: a soft circle with a word on it, bottom right.
        crouchButton = MakeImage("Crouch Button", canvasGo.transform, circle, new Color(1f, 1f, 1f, 0.18f));
        GameObject labelGo = new GameObject("Label");
        labelGo.transform.SetParent(crouchButton, false);
        Text label = labelGo.AddComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.text = "Crouch";
        label.alignment = TextAnchor.MiddleCenter;
        label.color = new Color(1f, 1f, 1f, 0.85f);
        label.raycastTarget = false;
        label.resizeTextForBestFit = true;
        label.resizeTextMaxSize = 40;
        RectTransform lr = label.rectTransform;
        lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one;
        lr.offsetMin = lr.offsetMax = Vector2.zero;
    }

    // Where the crouch button sits (pixels), and how big it is.
    Vector2 CrouchButtonCentre(float joystickRadius)
    {
        Rect safe = Screen.safeArea;
        float r = joystickRadius * CrouchButtonSize;
        return new Vector2(safe.xMax - r * 1.8f, safe.yMin + r * 1.8f);
    }

    bool OnCrouchButton(Vector2 pos, float joystickRadius)
    {
        return crouchButton != null &&
               Vector2.Distance(pos, CrouchButtonCentre(joystickRadius)) < joystickRadius * CrouchButtonSize * 1.2f;
    }

    void UpdateCrouchButton(float joystickRadius)
    {
        if (crouchButton == null) return;
        crouchButton.sizeDelta = Vector2.one * joystickRadius * CrouchButtonSize * 2f;
        crouchButton.position = CrouchButtonCentre(joystickRadius);
        // Warm and brighter while crouched, faint while standing.
        crouchButton.GetComponent<Image>().color = PlayerCrouch.IsCrouching
            ? new Color(1f, 0.85f, 0.55f, 0.45f)
            : new Color(1f, 1f, 1f, 0.15f);
    }

    void UpdateJoystickGraphic(Vector2 move, float radius)
    {
        if (joystickBase == null) return;
        bool moving = moveFinger != -1;

        // While walking: the joystick sits under your thumb. Otherwise: a faint one waits in the
        // bottom-left corner so people can see where to put their thumb.
        Rect safe = Screen.safeArea;
        Vector2 restingSpot = new Vector2(safe.xMin + radius * 1.6f, safe.yMin + radius * 1.6f);
        joystickBase.gameObject.SetActive(true);
        joystickBase.sizeDelta = Vector2.one * radius * 2f;
        joystickKnob.sizeDelta = Vector2.one * radius * 0.9f;
        joystickBase.position = moving ? moveOrigin : restingSpot; // screen-space overlay: position is in pixels
        joystickKnob.anchoredPosition = moving ? move * radius : Vector2.zero;
        joystickBase.GetComponent<Image>().color = new Color(1f, 1f, 1f, moving ? 0.18f : 0.09f);
        joystickKnob.GetComponent<Image>().color = new Color(1f, 0.95f, 0.88f, moving ? 0.55f : 0.25f);
    }

    static RectTransform MakeImage(string name, Transform parent, Sprite sprite, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Image image = go.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false; // purely visual: never blocks taps
        RectTransform rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        return rect;
    }

    // A soft-edged white circle drawn in code, so no image file is needed.
    static Sprite MakeCircleSprite(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float r = size / 2f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d)));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }
}
