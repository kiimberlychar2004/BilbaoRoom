// MemoryPlayer.cs
// Plays a video memory over the screen when you pick up a DJI camera (MemoryCamera.cs).
// The room dims, the video fades in with its title ("Memory 1 of 2") and date, the laptop music pauses
// and you can't walk or look around. Press E / Esc / click / tap to close it; it also closes at the end.
//
// The videos live in Assets/StreamingAssets/Videos as .mp4 (H.264 + AAC): in the web build they're
// streamed from the website like normal files, which is the only way Unity can play video in a browser.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class MemoryPlayer : MonoBehaviour
{
    public static bool IsOpen => instance != null && instance.open;
    public static int ClosedOnFrame { get; private set; } = -1;   // so the closing E press doesn't also open a door
    public static event System.Action Closed;   // MemoryCamera listens, to fly the view back to the player

    // The intro card or a video is covering the room (or the view is flying to/from a memory camera):
    // no prompts, no crosshair, no walking.
    public static bool AnyOverlayOpen => IsOpen || IntroScreen.IsOpen || MemoryCamera.IsPanning;
    public static bool OverlayJustClosed => ClosedOnFrame == Time.frameCount || IntroScreen.ClosedOnFrame == Time.frameCount;

    static MemoryPlayer instance;

    VideoPlayer video;
    RenderTexture target;
    CanvasGroup group;
    RawImage screen;
    AspectRatioFitter fitter;
    Text title, caption, hint;
    bool open;
    float openedAt;
    readonly List<AudioSource> paused = new List<AudioSource>();
    readonly List<Behaviour> frozen = new List<Behaviour>();

    // flip = show the video mirrored left-to-right (the DJI exports came out mirrored).
    public static void Play(string file, string heading, string date, bool flip = false)
    {
        if (instance == null)
        {
            GameObject go = new GameObject("Memory Player");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<MemoryPlayer>();
        }
        instance.Open(file, heading, date, flip);
    }

    void Awake()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 120;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.matchWidthOrHeight = 0.5f;
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        // dark backdrop over the room
        Image backdrop = NewUI<Image>("Backdrop", transform);
        Stretch(backdrop.rectTransform, Vector2.zero, Vector2.one);
        backdrop.color = new Color(0.02f, 0.02f, 0.03f, 0.88f);

        // the video, as big as fits in the middle 80% of the screen
        RectTransform area = NewUI<RectTransform>("VideoArea", transform);
        Stretch(area, new Vector2(0.1f, 0.13f), new Vector2(0.9f, 0.85f));
        screen = NewUI<RawImage>("Video", area);
        screen.color = Color.black;
        fitter = screen.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = 848f / 464f;

        title   = Label("Title",   font, 30, FontStyle.Bold,   new Vector2(0.5f, 0.93f));
        caption = Label("Caption", font, 20, FontStyle.Normal, new Vector2(0.5f, 0.885f));
        hint    = Label("Hint",    font, 18, FontStyle.Normal, new Vector2(0.5f, 0.07f));
        caption.color = new Color(1f, 1f, 1f, 0.75f);
        hint.color = new Color(1f, 1f, 1f, 0.6f);

        video = gameObject.AddComponent<VideoPlayer>();
        video.playOnAwake = false;
        video.isLooping = false;
        video.skipOnDrop = true;
        video.source = VideoSource.Url;
        video.renderMode = VideoRenderMode.RenderTexture;
        video.audioOutputMode = VideoAudioOutputMode.Direct;
        video.prepareCompleted += OnPrepared;
        video.loopPointReached += _ => Close();
        video.errorReceived += (_, message) => { Debug.LogWarning("Memory video: " + message); caption.text = "(couldn't load this video)"; };

        MobileControls.Tapped += OnTap;
        SoundVolume.Changed += MatchVolume;
    }

    void OnDestroy() { MobileControls.Tapped -= OnTap; SoundVolume.Changed -= MatchVolume; }

    // Video sound goes straight to the speakers, so it follows the volume setting separately.
    void MatchVolume()
    {
        for (ushort i = 0; i < video.audioTrackCount; i++) video.SetDirectAudioVolume(i, SoundVolume.Effective);
    }

    void Open(string file, string heading, string date, bool flip)
    {
        open = true;
        openedAt = Time.unscaledTime;
        title.text = heading;
        caption.text = date;
        hint.text = MobileControls.IsTouchActive ? "Tap to close" : "E / Esc to close";
        screen.texture = null;
        screen.color = Color.black;
        screen.uvRect = flip ? new Rect(1f, 0f, -1f, 1f) : new Rect(0f, 0f, 1f, 1f);   // a negative width mirrors it

        Freeze(true);
        video.url = System.IO.Path.Combine(Application.streamingAssetsPath, file).Replace('\\', '/');
        video.Prepare();
    }

    void OnPrepared(VideoPlayer vp)
    {
        int w = (int)Mathf.Max(16, vp.width), h = (int)Mathf.Max(16, vp.height);
        if (target == null || target.width != w || target.height != h)
        {
            if (target != null) target.Release();
            target = new RenderTexture(w, h, 0);
        }
        vp.targetTexture = target;
        screen.texture = target;
        screen.color = Color.white;
        fitter.aspectRatio = (float)w / h;
        MatchVolume();
        if (open) vp.Play();
    }

    void OnTap(Vector2 _) { if (open && Time.unscaledTime - openedAt > 0.4f) Close(); }

    void Close()
    {
        if (!open) return;
        open = false;
        ClosedOnFrame = Time.frameCount;
        video.Stop();
        Freeze(false);
        Closed?.Invoke();
    }

    // Pause the laptop music and stop the player moving / looking while a memory plays.
    void Freeze(bool on)
    {
        if (on)
        {
            paused.Clear(); frozen.Clear();
            foreach (AudioSource a in FindObjectsOfType<AudioSource>())
                if (a.isPlaying) { a.Pause(); paused.Add(a); }
            var controller = FindObjectOfType<StarterAssets.FirstPersonController>();
            if (controller != null && controller.enabled) { controller.enabled = false; frozen.Add(controller); }
        }
        else
        {
            foreach (AudioSource a in paused) if (a != null) a.UnPause();
            foreach (Behaviour b in frozen) if (b != null) b.enabled = true;
            paused.Clear(); frozen.Clear();
        }
    }

    void Update()
    {
        group.alpha = Mathf.MoveTowards(group.alpha, open ? 1f : 0f, Time.unscaledDeltaTime * 3f);
        if (!open || Time.unscaledTime - openedAt < 0.4f) return;   // ignore the E press that opened it
#if ENABLE_INPUT_SYSTEM
        bool close = false;
        if (Keyboard.current != null && (Keyboard.current.eKey.wasPressedThisFrame || Keyboard.current.escapeKey.wasPressedThisFrame)) close = true;
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) close = true;
        if (close) Close();
#endif
    }

    // ---- small UI helpers ----
    static T NewUI<T>(string name, Transform parent) where T : Component
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        if (typeof(T) == typeof(RectTransform)) return go.GetComponent<T>();
        var c = go.AddComponent<T>();
        if (c is Graphic g) g.raycastTarget = false;
        return c;
    }

    static void Stretch(RectTransform rt, Vector2 min, Vector2 max)
    {
        rt.anchorMin = min; rt.anchorMax = max;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }

    Text Label(string name, Font font, int size, FontStyle style, Vector2 anchor)
    {
        Text t = NewUI<Text>(name, transform);
        t.font = font; t.fontSize = size; t.fontStyle = style;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.color = Color.white;
        t.rectTransform.anchorMin = t.rectTransform.anchorMax = anchor;
        t.rectTransform.sizeDelta = new Vector2(900, 40);
        var shadow = t.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, 0.6f);
        return t;
    }
}
