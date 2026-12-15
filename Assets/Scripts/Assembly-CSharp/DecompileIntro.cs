using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Start-up splash: just the text "by latrik" on black (replaces the old "Decompile made by Claude" screen).
public class DecompileIntro : MonoBehaviour
{
    public static bool Done;

    private static bool shown;
    private bool runner;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (!shown) Spawn();
    }

    // If an old instance is still attached to a scene object, it just starts the splash once.
    private void Awake()
    {
        if (!shown && !runner) Spawn();
    }

    private static void Spawn()
    {
        shown = true;
        var go = new GameObject("LatrikSplash");
        DontDestroyOnLoad(go);
        var splash = go.AddComponent<DecompileIntro>();
        splash.runner = true;
        splash.StartCoroutine(splash.Run());
    }

    private IEnumerator Run()
    {
        var canvasGo = new GameObject("SplashCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32767;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        var group = canvasGo.GetComponent<CanvasGroup>();
        group.alpha = 0f;

        var bgGo = new GameObject("Black", typeof(RectTransform), typeof(Image));
        bgGo.transform.SetParent(canvasGo.transform, false);
        var bgRect = (RectTransform)bgGo.transform;
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;
        var bg = bgGo.GetComponent<Image>();
        bg.color = Color.black;
        bg.raycastTarget = true;

        var textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
        textGo.transform.SetParent(canvasGo.transform, false);
        var textRect = (RectTransform)textGo.transform;
        textRect.anchorMin = new Vector2(0.5f, 0.5f);
        textRect.anchorMax = new Vector2(0.5f, 0.5f);
        textRect.pivot = new Vector2(0.5f, 0.5f);
        textRect.sizeDelta = new Vector2(1200f, 240f);
        var text = textGo.GetComponent<Text>();
        text.font = LoadFont();
        text.text = "by latrik";
        text.fontSize = 110;
        text.fontStyle = FontStyle.Italic;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;

        yield return Fade(group, 0f, 1f, 0.6f);
        yield return new WaitForSecondsRealtime(1.6f);
        yield return Fade(group, 1f, 0f, 0.6f);

        Done = true;
        Destroy(gameObject);
    }

    private static IEnumerator Fade(CanvasGroup group, float from, float to, float seconds)
    {
        float t = 0f;
        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / seconds));
            yield return null;
        }
        group.alpha = to;
    }

    private static Font LoadFont()
    {
        try
        {
            var script = Font.CreateDynamicFontFromOSFont(new[] { "Snell Roundhand", "Zapfino", "Apple Chancery", "Georgia" }, 110);
            if (script != null) return script;
        }
        catch { }
        try
        {
            var f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f != null) return f;
        }
        catch { }
        return null;
    }
}
