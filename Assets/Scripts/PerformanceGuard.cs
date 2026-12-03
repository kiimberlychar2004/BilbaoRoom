// PerformanceGuard.cs
// Keeps the room smooth on slower devices (laptops with built-in graphics, phones).
//
// Fast gaming PCs run everything at full quality. On a slower device the game notices it's struggling
// (it measures the frame rate for a couple of seconds at a time) and steps the quality down, one level at
// a time, until it runs smoothly. It never steps back up, so the picture doesn't keep flickering between levels.
//
//   Level 0  full quality
//   Level 1  85% resolution, no glow (bloom), mirrors redraw every 2nd frame at lower sharpness
//   Level 2  70% resolution, no edge smoothing, no film grain, no sun beam in the air,
//            mirrors every 3rd frame                                           <- phones start here
//   Level 3  55% resolution, mirrors every 4th frame
//
// The lighting is baked, so the room looks the same at every level: just a little softer.
// Only runs in builds (the editor is left alone, so it never changes your settings files).
// To test a level in the web build, add ?quality=0 (up to 3) to the address. Add ?fps to see the frame rate.
//
// Nothing needs to be added to the scene: Unity starts it automatically when the game loads.

using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class PerformanceGuard : MonoBehaviour
{
    const float TooSlowFps   = 45f;  // below this on average, step down a level
    const float MeasureTime  = 2f;   // seconds per measurement
    const float SettleTime   = 3f;   // wait this long after loading / after a change before measuring
    const int   LowestLevel  = 3;

    static readonly float[] RenderScale = { 1f, 0.85f, 0.7f, 0.55f };
    static readonly int[]   MirrorEvery = { 1, 2, 3, 4 };
    static readonly float[] MirrorRes   = { 0.5f, 0.4f, 0.3f, 0.25f };

    public static int Level { get; private set; }

    bool locked;          // true when ?quality= picked the level by hand
    float waitUntil;      // don't measure before this time
    float timer;
    int frames;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin()
    {
        if (Application.isEditor) return;
        GameObject go = new GameObject("Performance Guard");
        DontDestroyOnLoad(go);
        go.AddComponent<PerformanceGuard>();
    }

    void Start()
    {
        int level = Application.isMobilePlatform ? 2 : 0;
        string url = Application.absoluteURL;
        int at = url.IndexOf("quality=");
        if (at >= 0 && at + 8 < url.Length && char.IsDigit(url[at + 8]))
        {
            level = Mathf.Clamp(url[at + 8] - '0', 0, LowestLevel);
            locked = true;
        }
        Apply(level);
    }

    void Update()
    {
        if (locked || Level >= LowestLevel) return;

        // A memory video is full screen: its frame rate says nothing about the room.
        if (Time.unscaledTime < waitUntil || MemoryPlayer.AnyOverlayOpen) { timer = 0f; frames = 0; return; }

        timer += Time.unscaledDeltaTime;
        frames++;
        if (timer < MeasureTime) return;

        float fps = frames / timer;
        timer = 0f; frames = 0;
        if (fps < TooSlowFps)
        {
            Debug.Log($"PerformanceGuard: {fps:0} fps, lowering quality to level {Level + 1}.");
            Apply(Level + 1);
        }
    }

    void Apply(int level)
    {
        Level = level;
        waitUntil = Time.unscaledTime + SettleTime;

        // Resolution: draw fewer pixels and stretch them to fill the screen.
        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            urp.renderScale = RenderScale[level];

        // Glow around bright things (bloom) is a costly full-screen effect. The colour grade stays on,
        // so the room keeps the same brightness and colours.
        foreach (Volume volume in FindObjectsOfType<Volume>())
        {
            if (volume.profile.TryGet(out Bloom bloom)) bloom.active = level == 0;   // .profile = this game's own copy
            if (volume.profile.TryGet(out FilmGrain grain)) grain.active = level < 2;
        }

        // The glowing beam of sunlight in the air (SunShafts.cs) is many see-through layers: off from level 2.
        // The floating dust stays, it's cheap.
        GameObject beam = GameObject.Find("SunShaft_Light");
        if (beam != null) beam.GetComponent<Renderer>().enabled = level < 2;

        // Edge smoothing (FXAA) off from level 2.
        Camera cam = Camera.main;
        if (cam != null)
            cam.GetUniversalAdditionalCameraData().antialiasing =
                level >= 2 ? AntialiasingMode.None : AntialiasingMode.FastApproximateAntialiasing;

        // Mirrors draw the whole room a second time: do it less often and less sharply.
        foreach (PlanarMirror mirror in FindObjectsOfType<PlanarMirror>(true))
        {
            mirror.updateEvery = MirrorEvery[level];
            mirror.resolution = MirrorRes[level];
        }
    }
}
