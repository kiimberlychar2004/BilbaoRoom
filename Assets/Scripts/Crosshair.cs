// Crosshair.cs
// A small hollow circle in the middle of the screen, so you can see where you're aiming.
// It grows a little and turns solid white when you're aiming at something you can use (an Interactable).
//
// Nothing needs adding to the scene: it starts itself when the game loads (like InteractPrompts).
// The picture is Assets/Resources/Prompts/Ring.png.

using UnityEngine;
using UnityEngine.UI;

public class Crosshair : MonoBehaviour
{
    const float Size = 14f;          // pixels at 1600x900
    const float FocusScale = 1.6f;   // how much bigger it gets over something usable

    Image ring;
    float focus;                     // 0-1, eased

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        GameObject go = new GameObject("Crosshair");
        DontDestroyOnLoad(go);
        go.AddComponent<Crosshair>();
    }

    void Awake()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 80;    // under the E prompts (90)
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.matchWidthOrHeight = 1f;

        GameObject go = new GameObject("Ring", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        ring = go.AddComponent<Image>();
        Texture2D tex = Resources.Load<Texture2D>("Prompts/Ring");
        if (tex != null) ring.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        ring.raycastTarget = false;
        ring.rectTransform.sizeDelta = new Vector2(Size, Size);   // anchored in the middle by default
    }

    void Update()
    {
        ring.enabled = !MemoryPlayer.AnyOverlayOpen;   // hidden while the intro or a video memory is up
        bool aiming = InteractPrompts.Focused != null;
        focus = Mathf.MoveTowards(focus, aiming ? 1f : 0f, Time.unscaledDeltaTime * 8f);
        float f = focus * focus * (3f - 2f * focus);
        ring.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, FocusScale, f);
        ring.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.65f, 1f, f));
    }
}
