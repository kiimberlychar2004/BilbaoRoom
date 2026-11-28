// FpsCounter.cs
// A hidden frames-per-second display for testing the web build.
// Visitors never see it. To show it, add ?fps to the end of the game's web address, e.g.
//   https://kiimberlychar2004.github.io/bilbao-room/?fps
// It also shows which graphics chip the browser is using - if it says "SwiftShader" or
// "Basic Render", the browser isn't using the graphics card, which makes everything choppy.
//
// Nothing needs to be added to the scene: Unity starts it automatically when the game loads.

using UnityEngine;

public class FpsCounter : MonoBehaviour
{
    float smoothedFrameTime; // seconds per frame, averaged so the number doesn't flicker
    GUIStyle style;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void StartIfAsked()
    {
        // Only in the web build, and only when the address contains "fps".
        if (Application.platform != RuntimePlatform.WebGLPlayer) return;
        if (!Application.absoluteURL.Contains("fps")) return;

        GameObject go = new GameObject("FPS Counter");
        DontDestroyOnLoad(go);
        go.AddComponent<FpsCounter>();
    }

    void Update()
    {
        float frameTime = Time.unscaledDeltaTime;
        smoothedFrameTime = smoothedFrameTime == 0f ? frameTime : Mathf.Lerp(smoothedFrameTime, frameTime, 0.05f);
    }

    void OnGUI()
    {
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.box) { fontSize = 18, alignment = TextAnchor.UpperLeft };
            style.normal.textColor = Color.white;
        }

        string text = $"{1f / smoothedFrameTime:0} FPS  ({smoothedFrameTime * 1000f:0.0} ms per frame)\n"
                    + $"GPU: {SystemInfo.graphicsDeviceName}\n"
                    + $"Screen: {Screen.width} x {Screen.height}";
        GUI.Box(new Rect(10, 10, 520, 80), text, style);
    }
}
