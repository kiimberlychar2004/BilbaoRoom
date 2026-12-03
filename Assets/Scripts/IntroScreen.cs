// IntroScreen.cs
// The card you see when the room first loads: what the room is, the objective (find the DJI cameras
// hidden around the room to watch my video memories), a slowly spinning 3D view of the camera so you
// know what to look for, the controls, and a volume slider. Press E / Enter / Space, or click or tap
// anywhere except the slider, to start.
//
// Nothing needs adding to the scene: it starts itself when the game loads, if the room has memory cameras.
// The spinning camera is a copy of the real one in the room, filmed by a small extra camera far below
// the room, so it always matches the model.

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class IntroScreen : MonoBehaviour
{
    public static bool IsOpen { get; private set; }
    public static int ClosedOnFrame { get; private set; } = -1;

    static readonly Color Gold = new Color(1f, 0.8f, 0.35f);
    static readonly Vector3 StudioSpot = new Vector3(0f, -60f, 0f);   // where the spinning copy lives

    CanvasGroup group;
    Transform spinner;
    Camera studioCamera;
    RenderTexture studioTexture;
    readonly System.Collections.Generic.List<GameObject> studio = new System.Collections.Generic.List<GameObject>();
    Behaviour frozenController;
    float openedAt;
    bool closing;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (MemoryCamera.All.Count == 0) return;   // nothing to find: no intro
        GameObject go = new GameObject("Intro Screen");
        go.AddComponent<IntroScreen>();
    }

    void Awake()
    {
        IsOpen = true;
        openedAt = Time.unscaledTime;

        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 130;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.matchWidthOrHeight = 0.5f;
        group = gameObject.AddComponent<CanvasGroup>();
        gameObject.AddComponent<GraphicRaycaster>();   // so the volume slider can be dragged

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        bool touch = MobileControls.IsTouchActive || Application.isMobilePlatform;
        int count = MemoryCamera.All.Count;

        Image backdrop = UI<Image>("Backdrop", transform);
        Stretch(backdrop.rectTransform, Vector2.zero, Vector2.one);
        backdrop.color = new Color(0.03f, 0.03f, 0.045f, 0.82f);

        // The card: spinning camera on the left, words on the right.
        Image card = UI<Image>("Card", transform);
        card.color = new Color(0.1f, 0.09f, 0.11f, 0.96f);
        card.rectTransform.sizeDelta = new Vector2(980, 470);
        Outline outline = card.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0.35f);
        outline.effectDistance = new Vector2(2, -2);

        RawImage preview = UI<RawImage>("CameraPreview", card.transform);
        preview.rectTransform.sizeDelta = new Vector2(340, 340);
        preview.rectTransform.anchoredPosition = new Vector2(-290, 10);
        Text previewLabel = Words("PreviewLabel", card.transform, font, 17, FontStyle.Italic, new Vector2(-290, -185), new Vector2(340, 30));
        previewLabel.text = "my DJI Osmo Pocket 3";
        previewLabel.color = new Color(1f, 1f, 1f, 0.6f);
        previewLabel.alignment = TextAnchor.MiddleCenter;

        Text title = Words("Title", card.transform, font, 44, FontStyle.Bold, new Vector2(170, 165), new Vector2(560, 60));
        title.text = "Bilbao Room";
        Text sub = Words("Subtitle", card.transform, font, 18, FontStyle.Normal, new Vector2(170, 125), new Vector2(560, 30));
        sub.text = "my exchange-student room at micampus Bilbao, Spain";
        sub.color = new Color(1f, 1f, 1f, 0.6f);

        Text body = Words("Body", card.transform, font, 22, FontStyle.Normal, new Vector2(170, 30), new Vector2(560, 150));
        body.text = "I vlogged my semester in Spain on this little camera.\n\n" +
                    $"<color=#FFCC59><b>Find the {count} cameras hidden around my room</b></color> " +
                    "to watch the memories. Look for the gold prompts, and don't forget to peek inside the cupboards.";
        body.supportRichText = true;
        body.horizontalOverflow = HorizontalWrapMode.Wrap;
        body.verticalOverflow = VerticalWrapMode.Overflow;
        body.lineSpacing = 1.1f;

        Text controls = Words("Controls", card.transform, font, 17, FontStyle.Normal, new Vector2(170, -85), new Vector2(560, 50));
        controls.text = touch
            ? "Left side: walk     Right side: look around     Tap: use     Button: crouch"
            : "WASD: walk     Mouse: look     E: use     Shift: crouch     - / + : volume     M: mute";
        controls.horizontalOverflow = HorizontalWrapMode.Wrap;

        VolumeSlider(card.transform, font, new Vector2(170, -135));
        controls.color = new Color(1f, 1f, 1f, 0.75f);

        Text start = Words("Start", card.transform, font, 24, FontStyle.Bold, new Vector2(170, -180), new Vector2(560, 40));
        start.text = touch ? "Tap to start" : "Press E or click to start";
        start.color = Gold;
        start.gameObject.AddComponent<Pulse>();

        // The spinning copy of the camera, and the little studio camera filming it.
        BuildStudio();
        preview.texture = studioTexture;

        // No walking or looking around while the card is up.
        var controller = FindObjectOfType<StarterAssets.FirstPersonController>();
        if (controller != null && controller.enabled) { controller.enabled = false; frozenController = controller; }

        // The mouse is free while the card is up (to use the slider).
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (EventSystem.current == null)
        {
            GameObject es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }

        MobileControls.Tapped += OnTap;
    }

    // "Volume" label + a slider (0-100%) tied to SoundVolume.cs.
    void VolumeSlider(Transform parent, Font font, Vector2 pos)
    {
        Text label = Words("VolumeLabel", parent, font, 17, FontStyle.Normal, pos + new Vector2(-215, 0), new Vector2(130, 30));
        label.text = "Volume";
        label.color = new Color(1f, 1f, 1f, 0.75f);

        GameObject go = new GameObject("VolumeSlider", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform root = (RectTransform)go.transform;
        root.sizeDelta = new Vector2(330, 22);
        root.anchoredPosition = pos + new Vector2(45, 0);

        Image track = UI<Image>("Track", root);
        Stretch(track.rectTransform, new Vector2(0f, 0.35f), new Vector2(1f, 0.65f));
        track.color = new Color(1f, 1f, 1f, 0.18f);
        track.raycastTarget = true;

        RectTransform fillArea = new GameObject("FillArea", typeof(RectTransform)).GetComponent<RectTransform>();
        fillArea.SetParent(root, false);
        Stretch(fillArea, new Vector2(0f, 0.35f), new Vector2(1f, 0.65f));
        Image fill = UI<Image>("Fill", fillArea);
        Stretch(fill.rectTransform, Vector2.zero, Vector2.one);
        fill.color = Gold;

        RectTransform handleArea = new GameObject("HandleArea", typeof(RectTransform)).GetComponent<RectTransform>();
        handleArea.SetParent(root, false);
        Stretch(handleArea, Vector2.zero, Vector2.one);
        Image handle = UI<Image>("Handle", handleArea);
        handle.rectTransform.sizeDelta = new Vector2(18, 0);
        handle.color = Color.white;
        handle.raycastTarget = true;

        Slider slider = go.AddComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f; slider.maxValue = 1f;
        slider.value = SoundVolume.Level;
        slider.onValueChanged.AddListener(SoundVolume.Set);
    }

    void BuildStudio()
    {
        MemoryCamera source = MemoryCamera.All[0];
        GameObject original = source.gameObject;
        // Copy it while the original is switched off, so the copy's scripts don't start up,
        // then strip the scripts and the sparkle from the copy.
        bool wasActive = original.activeSelf;
        original.SetActive(false);
        GameObject copy = Instantiate(original, StudioSpot, Quaternion.identity);
        original.SetActive(wasActive);
        foreach (MonoBehaviour b in copy.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(b);
        foreach (ParticleSystem p in copy.GetComponentsInChildren<ParticleSystem>(true)) DestroyImmediate(p.gameObject);
        copy.name = "Intro_CameraCopy";
        copy.transform.localScale = Vector3.one;
        copy.SetActive(true);
        spinner = copy.transform;

        studioTexture = new RenderTexture(512, 512, 16);
        GameObject camGo = new GameObject("Intro_StudioCamera");
        camGo.transform.position = StudioSpot + new Vector3(0.42f, 0.13f, 0f);
        camGo.transform.LookAt(StudioSpot + new Vector3(0f, 0.08f, 0f));
        studioCamera = camGo.AddComponent<Camera>();
        studioCamera.clearFlags = CameraClearFlags.SolidColor;
        studioCamera.backgroundColor = new Color(0.1f, 0.09f, 0.11f, 1f);
        studioCamera.fieldOfView = 28f;
        studioCamera.nearClipPlane = 0.05f;
        studioCamera.farClipPlane = 3f;
        studioCamera.targetTexture = studioTexture;

        // A warm key light and a cool rim light, only reaching the studio.
        Light key = new GameObject("Intro_Key").AddComponent<Light>();
        key.type = LightType.Point; key.range = 1.5f; key.intensity = 2.2f; key.color = new Color(1f, 0.85f, 0.7f);
        key.transform.position = StudioSpot + new Vector3(0.35f, 0.3f, 0.3f);
        Light rim = new GameObject("Intro_Rim").AddComponent<Light>();
        rim.type = LightType.Point; rim.range = 1.5f; rim.intensity = 1.6f; rim.color = new Color(0.7f, 0.8f, 1f);
        rim.transform.position = StudioSpot + new Vector3(-0.3f, 0.25f, -0.3f);
        studio.Add(camGo); studio.Add(key.gameObject); studio.Add(rim.gameObject);
    }

    void OnTap(Vector2 pos)
    {
        if (!IsOpen || Time.unscaledTime - openedAt < 0.5f || OverUI(pos)) return;   // a tap on the slider isn't "start"
        Close();
    }

    static bool OverUI(Vector2 screenPos)
    {
        if (EventSystem.current == null) return false;
        var hits = new System.Collections.Generic.List<RaycastResult>();
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = screenPos }, hits);
        return hits.Count > 0;
    }

    void Update()
    {
        if (spinner != null) spinner.Rotate(0f, 35f * Time.unscaledDeltaTime, 0f, Space.World);

        if (closing)
        {
            group.alpha = Mathf.MoveTowards(group.alpha, 0f, Time.unscaledDeltaTime * 3f);
            if (group.alpha <= 0f) Destroy(gameObject);
            return;
        }
        if (Time.unscaledTime - openedAt < 0.5f) return;
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        bool go = k != null && (k.eKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame);
        bool onSlider = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && !onSlider) go = true;
        if (go) Close();
#endif
    }

    void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        closing = true;
        ClosedOnFrame = Time.frameCount;
        group.blocksRaycasts = false;
        if (frozenController != null) frozenController.enabled = true;
        // Back to mouse-look (touch screens never lock the cursor).
        if (!MobileControls.IsTouchActive) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        foreach (GameObject g in studio) if (g != null) Destroy(g);
    }

    void OnDestroy()
    {
        MobileControls.Tapped -= OnTap;
        if (spinner != null) Destroy(spinner.gameObject);
        if (studioTexture != null) studioTexture.Release();
        if (IsOpen) IsOpen = false;
    }

    // ---- small UI helpers ----
    static T UI<T>(string name, Transform parent) where T : Graphic
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        T g = go.AddComponent<T>();
        g.raycastTarget = false;
        return g;
    }

    static void Stretch(RectTransform rt, Vector2 min, Vector2 max)
    {
        rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }

    static Text Words(string name, Transform parent, Font font, int size, FontStyle style, Vector2 pos, Vector2 box)
    {
        Text t = UI<Text>(name, parent);
        t.font = font; t.fontSize = size; t.fontStyle = style; t.color = Color.white;
        t.alignment = TextAnchor.MiddleLeft;
        t.rectTransform.sizeDelta = box;
        t.rectTransform.anchoredPosition = pos;
        return t;
    }

    // Gently breathes the "start" line.
    class Pulse : MonoBehaviour
    {
        Text text;
        void Awake() { text = GetComponent<Text>(); }
        void Update()
        {
            Color c = text.color; c.a = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 3f); text.color = c;
        }
    }
}
