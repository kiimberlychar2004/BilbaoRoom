// MemoriesHud.cs
// A small "MEMORIES FOUND 0 / 2" counter at the top of the screen, so the objective stays in mind.
// It pops when you find one, and says so when you've found them all. Hidden while the intro or a video is up.
// Starts itself when the game loads, if the room has memory cameras (like the other UI scripts).

using UnityEngine;
using UnityEngine.UI;

public class MemoriesHud : MonoBehaviour
{
    static readonly Color Gold = new Color(1f, 0.8f, 0.35f);

    Text text;
    CanvasGroup group;
    RectTransform pill;
    float pop;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (MemoryCamera.All.Count == 0) return;
        GameObject go = new GameObject("Memories HUD");
        go.AddComponent<MemoriesHud>();
    }

    void Awake()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 85;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.matchWidthOrHeight = 1f;
        group = gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.alpha = 0f;

        GameObject bg = new GameObject("Pill", typeof(RectTransform));
        bg.transform.SetParent(transform, false);
        Image img = bg.AddComponent<Image>();
        img.color = new Color(0.08f, 0.07f, 0.09f, 0.6f);
        img.raycastTarget = false;
        pill = img.rectTransform;
        pill.anchorMin = pill.anchorMax = new Vector2(0.5f, 1f);
        pill.pivot = new Vector2(0.5f, 1f);
        pill.anchoredPosition = new Vector2(0f, -18f);
        pill.sizeDelta = new Vector2(300f, 40f);

        GameObject tg = new GameObject("Text", typeof(RectTransform));
        tg.transform.SetParent(bg.transform, false);
        text = tg.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 18;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.supportRichText = true;
        text.raycastTarget = false;
        text.color = Color.white;
        RectTransform rt = text.rectTransform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;

        MemoryCamera.FoundOne += OnFound;
        Refresh();
    }

    void OnDestroy() { MemoryCamera.FoundOne -= OnFound; }

    void OnFound(MemoryCamera _) { pop = 1f; Refresh(); }

    void Refresh()
    {
        int found = MemoryCamera.Found, total = MemoryCamera.All.Count;
        text.text = found >= total
            ? "<color=#FFCC59>ALL MEMORIES FOUND!</color>"
            : $"MEMORIES FOUND  <color=#FFCC59>{found} / {total}</color>";
    }

    void Update()
    {
        group.alpha = Mathf.MoveTowards(group.alpha, MemoryPlayer.AnyOverlayOpen ? 0f : 1f, Time.unscaledDeltaTime * 3f);
        pop = Mathf.MoveTowards(pop, 0f, Time.unscaledDeltaTime * 1.5f);
        pill.localScale = Vector3.one * (1f + 0.25f * Mathf.Sin(pop * Mathf.PI));
    }
}
