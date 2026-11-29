// SoundVolume.cs
// One volume setting for everything you hear (the laptop music, the video memories), saved between visits.
//   * the intro card has a slider
//   * while playing:  - / +  to turn it down / up,  M  to mute / unmute  (a small "Volume 60%" shows briefly)
// Starts itself when the game loads.

using System;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class SoundVolume : MonoBehaviour
{
    const string SaveKey = "volume";
    public static float Level { get; private set; } = 0.8f;
    public static bool Muted { get; private set; }
    public static float Effective => Muted ? 0f : Level;   // what you actually hear
    public static event Action Changed;

    Text toast;
    CanvasGroup group;
    float showFor;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        Level = PlayerPrefs.GetFloat(SaveKey, 0.8f);
        Apply();
        GameObject go = new GameObject("Sound Volume");
        DontDestroyOnLoad(go);
        go.AddComponent<SoundVolume>();
    }

    public static void Set(float level)
    {
        Level = Mathf.Clamp01(level);
        Muted = false;
        PlayerPrefs.SetFloat(SaveKey, Level);
        Apply();
    }

    public static void ToggleMute() { Muted = !Muted; Apply(); }

    static void Apply()
    {
        AudioListener.volume = Effective;
        Changed?.Invoke();
    }

    void Awake()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 140;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.matchWidthOrHeight = 1f;
        group = gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.alpha = 0f;

        GameObject go = new GameObject("Toast", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        toast = go.AddComponent<Text>();
        toast.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        toast.fontSize = 20;
        toast.fontStyle = FontStyle.Bold;
        toast.alignment = TextAnchor.MiddleCenter;
        toast.raycastTarget = false;
        toast.color = Color.white;
        RectTransform rt = toast.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.16f);
        rt.sizeDelta = new Vector2(400, 40);
        Shadow s = go.AddComponent<Shadow>();
        s.effectColor = new Color(0, 0, 0, 0.7f);
    }

    void Update()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k != null && !IntroScreen.IsOpen)   // the intro has its own slider
        {
            if (k.minusKey.wasPressedThisFrame || k.numpadMinusKey.wasPressedThisFrame) { Set(Level - 0.1f); Show(); }
            if (k.equalsKey.wasPressedThisFrame || k.numpadPlusKey.wasPressedThisFrame) { Set(Level + 0.1f); Show(); }
            if (k.mKey.wasPressedThisFrame) { ToggleMute(); Show(); }
        }
#endif
        showFor -= Time.unscaledDeltaTime;
        group.alpha = Mathf.MoveTowards(group.alpha, showFor > 0f ? 1f : 0f, Time.unscaledDeltaTime * 4f);
    }

    void Show()
    {
        toast.text = Muted ? "Muted  (M to unmute)" : $"Volume {Mathf.RoundToInt(Level * 100f)}%";
        showFor = 1.4f;
    }
}
