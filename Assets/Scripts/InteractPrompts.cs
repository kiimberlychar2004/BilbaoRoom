// InteractPrompts.cs
// The Last of Us-style prompts over things you can use (anything with an Interactable):
//   * within a few steps, a small white circle fades in over the object
//   * up close and looking at it, the circle turns into an "E" key (or "TAP" on phones) with a label
//   * press E (or tap the screen on a phone) to use it
// Hidden behind walls, and only one object is "focused" at a time (the one nearest the middle of the view).
// If the thing you'd use is just off screen (say, a low cupboard below your view), its prompt sticks
// to the edge of the screen with a little arrow pointing at it, and E still works. Only that one.
//
// Nothing needs adding to the scene: it starts itself when the game loads (like FpsCounter).
// The pictures live in Assets/Resources/Prompts (KeyE.png, Tap.png, Dot.png, Arrow.png).

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class InteractPrompts : MonoBehaviour
{
    const float MaxLookAngle  = 28f;  // how close to the middle of the view something must be to use it...
    const float NearLookAngle = 45f;  // ...widening to this when you're right up against it
    const float KeepBonus     = 8f;   // the focused one stays focused unless another is clearly better
    const float HighlightBonus = 10f; // a highlighted thing (memory camera) wins over a door handle next to it
    static readonly Color Gold = new Color(1f, 0.8f, 0.35f);

    class Marker
    {
        public RectTransform root;
        public Image dot, key, arrow;
        public Text label;
        public CanvasGroup group;
        public float shown, focus, pulse;   // 0-1, eased
    }

    readonly Dictionary<Interactable, Marker> markers = new Dictionary<Interactable, Marker>();
    Interactable focused;
    static InteractPrompts instance;

    // What the player is aiming at right now, if anything (the crosshair grows over it).
    public static Interactable Focused => instance != null ? instance.focused : null;
    Canvas canvas;
    Sprite dotSprite, keySprite, tapSprite, arrowSprite;
    Font font;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        GameObject go = new GameObject("Interact Prompts");
        DontDestroyOnLoad(go);
        go.AddComponent<InteractPrompts>();
    }

    void Awake()
    {
        instance = this;
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.matchWidthOrHeight = 1f;

        dotSprite = Load("Prompts/Dot");
        keySprite = Load("Prompts/KeyE");
        tapSprite = Load("Prompts/Tap");
        arrowSprite = Load("Prompts/Arrow");
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        MobileControls.Tapped += OnTap;
    }

    void OnDestroy() { MobileControls.Tapped -= OnTap; }

    static Sprite Load(string path)
    {
        Texture2D t = Resources.Load<Texture2D>(path);
        return t ? Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f)) : null;
    }

    void OnTap(Vector2 screenPos)
    {
        if (MemoryPlayer.AnyOverlayOpen || MemoryPlayer.OverlayJustClosed) return;
        if (focused != null) Use(focused);
    }

    void Update()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        float dt = Time.unscaledDeltaTime;

        // Hidden (and E does nothing here) while the intro or a video memory is up, or on the frame it closed.
        canvas.enabled = !MemoryPlayer.AnyOverlayOpen;
        if (MemoryPlayer.AnyOverlayOpen || MemoryPlayer.OverlayJustClosed) { focused = null; return; }

        // Which one is in focus? The usable one nearest the middle of the view. Up close the allowed
        // angle widens (a low cupboard handle can be below the screen when you stand at it), and
        // the one already focused gets a small bonus so the prompt doesn't flick between neighbours.
        Interactable previous = focused;
        focused = null;
        float bestScore = float.MaxValue;
        foreach (Interactable it in Interactable.All)
        {
            Vector3 to = it.PromptPosition - cam.transform.position;
            float dist = to.magnitude;
            if (dist > it.useRange) continue;
            float angle = Vector3.Angle(cam.transform.forward, to);
            float allowed = Mathf.Lerp(NearLookAngle, MaxLookAngle, Mathf.InverseLerp(0.6f, it.useRange, dist));
            if (it == previous) allowed += KeepBonus;
            if (angle > allowed || !Visible(cam, it)) continue;
            float score = angle - (it == previous ? KeepBonus : 0f) - (it.highlight ? HighlightBonus : 0f);
            if (score < bestScore) { bestScore = score; focused = it; }
        }

#if ENABLE_INPUT_SYSTEM
        if (focused != null && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) Use(focused);
#endif

        // Markers whose object was switched off or picked up (no longer in the list): hide them.
        foreach (var pair in markers)
            if (!Interactable.All.Contains(pair.Key) && pair.Value.root.gameObject.activeSelf)
            {
                pair.Value.shown = 0f; pair.Value.focus = 0f;
                pair.Value.root.gameObject.SetActive(false);
            }

        // Update every marker.
        foreach (Interactable it in Interactable.All)
        {
            if (!markers.TryGetValue(it, out Marker m)) markers[it] = m = MakeMarker();

            Vector3 screen = cam.WorldToScreenPoint(it.PromptPosition);
            float dist = Vector3.Distance(cam.transform.position, it.PromptPosition);
            bool onScreen = screen.z > 0f && screen.x > 0 && screen.x < Screen.width && screen.y > 0 && screen.y < Screen.height;
            // Off screen (e.g. just below you when you're standing right at it): only the one you'd use
            // with E stays, pinned to the edge of the screen with an arrow. Everything else off screen hides.
            bool pinned = !onScreen && it == focused;
            bool show = (onScreen || pinned) && dist <= it.showRange && Visible(cam, it);
            Vector2 pos = screen;
            Vector2 edgeDir = Vector2.zero;
            if (!onScreen) pos = PinToEdge(screen, out edgeDir);

            m.shown = Mathf.MoveTowards(m.shown, show ? 1f : 0f, dt * 4f);
            m.focus = Mathf.MoveTowards(m.focus, it == focused ? 1f : 0f, dt * 6f);
            m.pulse = Mathf.MoveTowards(m.pulse, 0f, dt * 3f);

            m.root.gameObject.SetActive(m.shown > 0.001f);
            if (m.shown <= 0.001f) continue;

            m.root.position = new Vector3(pos.x, pos.y, 0f);
            m.arrow.color = new Color(1, 1, 1, onScreen ? 0f : 1f);
            if (!onScreen)
            {
                float a = Mathf.Atan2(edgeDir.y, edgeDir.x) * Mathf.Rad2Deg;
                m.arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, a - 90f);   // the arrow picture points up
                m.arrow.rectTransform.anchoredPosition = edgeDir * 46f;
            }
            // fades out with distance, fully visible up close
            float near = 1f - Mathf.InverseLerp(it.useRange, it.showRange, dist) * 0.5f;
            m.group.alpha = m.shown * near;
            float f = Smooth(m.focus);
            // Highlighted (memory cameras): gold, bigger, gently pulsing. Everything else: a quiet white dot.
            Color tint = it.highlight ? Gold : Color.white;
            float pulse = it.highlight ? 1.35f + 0.2f * Mathf.Sin(Time.unscaledTime * 4f) : 0.85f;
            m.dot.color = new Color(tint.r, tint.g, tint.b, (it.highlight ? 1f : 0.7f) * (1f - f));
            m.dot.rectTransform.localScale = Vector3.one * pulse * (1f - 0.5f * f);
            m.key.sprite = MobileControls.IsTouchActive ? tapSprite : keySprite;
            Color keyTint = it.highlight ? Color.Lerp(Color.white, Gold, 0.55f) : Color.white;
            m.key.color = new Color(keyTint.r, keyTint.g, keyTint.b, f);
            m.key.rectTransform.localScale = Vector3.one * (0.55f + 0.45f * f + 0.18f * Mathf.Sin(m.pulse * Mathf.PI));
            m.label.text = it.label;
            m.label.color = new Color(tint.r, tint.g, tint.b, f);
        }
    }

    // Moves an off-screen point onto the edge of the screen (inset a little), in the direction it lies.
    static Vector2 PinToEdge(Vector3 screen, out Vector2 dir)
    {
        Vector2 centre = new Vector2(Screen.width, Screen.height) * 0.5f;
        Vector2 d = (Vector2)screen - centre;
        if (screen.z < 0f) d = -d;                          // behind the camera: the projection is mirrored
        if (d.sqrMagnitude < 1f) d = Vector2.down;
        float margin = Screen.height * 0.1f;
        float k = Mathf.Min((centre.x - margin) / Mathf.Max(Mathf.Abs(d.x), 0.001f),
                            (centre.y - margin) / Mathf.Max(Mathf.Abs(d.y), 0.001f));
        dir = d.normalized;
        return centre + d * k;   // always all the way out to the edge (behind-you points can project inside)
    }

    // Not behind a wall? (The player's own capsule is ignored: the line starts inside it.)
    // The line stops 5 cm short, so a surface the prompt sits right against doesn't hide it.
    static bool Visible(Camera cam, Interactable it)
    {
        Vector3 from = cam.transform.position, to = it.PromptPosition;
        Vector3 end = to - (to - from).normalized * 0.05f;
        // (Layer "Ignore Raycast" is skipped: the cupboard bodies' invisible colliders are on it, so a
        // camera inside an open cupboard still shows its prompt.)
        if (!Physics.Linecast(from, end, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return true;
        return hit.transform == it.transform || hit.transform.IsChildOf(it.transform);
    }

    void Use(Interactable it)
    {
        it.Interact();
        if (markers.TryGetValue(it, out Marker m)) m.pulse = 1f;   // a little press "bump"
    }

    static float Smooth(float x) { return x * x * (3f - 2f * x); }

    Marker MakeMarker()
    {
        var m = new Marker();
        var root = new GameObject("Prompt", typeof(RectTransform), typeof(CanvasGroup));
        root.transform.SetParent(canvas.transform, false);
        m.root = (RectTransform)root.transform;
        m.root.sizeDelta = new Vector2(80, 80);
        m.group = root.GetComponent<CanvasGroup>();
        m.group.blocksRaycasts = false;
        m.group.interactable = false;

        m.dot = MakeImage("Dot", m.root, dotSprite, 34);
        m.key = MakeImage("Key", m.root, keySprite, 64);
        m.arrow = MakeImage("Arrow", m.root, arrowSprite, 24);

        var labelGo = new GameObject("Label", typeof(RectTransform));
        labelGo.transform.SetParent(m.root, false);
        m.label = labelGo.AddComponent<Text>();
        m.label.font = font;
        m.label.fontSize = 20;
        m.label.fontStyle = FontStyle.Bold;
        m.label.alignment = TextAnchor.UpperCenter;
        m.label.raycastTarget = false;
        m.label.horizontalOverflow = HorizontalWrapMode.Overflow;
        var rt = m.label.rectTransform;
        rt.sizeDelta = new Vector2(240, 30);
        rt.anchoredPosition = new Vector2(0, -50);
        var shadow = labelGo.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, 0.6f);
        shadow.effectDistance = new Vector2(1.5f, -1.5f);
        return m;
    }

    static Image MakeImage(string name, Transform parent, Sprite sprite, float size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        img.preserveAspect = true;
        img.rectTransform.sizeDelta = new Vector2(size, size);
        return img;
    }
}
