using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Mobile touch HUD (rewritten).
//  * Touches are read directly from Input.touches, one finger per role, so the left thumb
//    (floating joystick) and the right thumb (camera look) never block each other.
//  * Nothing here uses the EventSystem and nothing blocks raycasts, so the pause menu and
//    its sliders / toggles stay fully usable.
//  * Icons are drawn procedurally: pause, crouch, trap (wrench), hand, shoot, hide + "DROP".
//  * Everything sits inside Screen.safeArea (notch / home indicator).
// Runs before the gameplay scripts so the look delta is consumed in the same frame.
[DefaultExecutionOrder(-1000)]
public class TouchControls : MonoBehaviour
{
    private class Pad
    {
        public RectTransform rect;
        public Action down;
        public Action up;
        public float pad;
        public int finger = int.MinValue;
    }

    private const float RingUnits = 330f;
    private const float KnobUnits = 135f;

    private static TouchControls instance;
    private GameObject root;
    private Canvas canvas;
    private RectTransform gameplay;
    private RectTransform safe;
    private RectTransform joyRing;
    private RectTransform joyKnob;
    private readonly List<Pad> pads = new List<Pad>();
    private readonly Vector3[] corners = new Vector3[4];
    private int joyFinger = int.MinValue;
    private int lookFinger = int.MinValue;
    private Vector2 joyOrigin;
    private Vector2 joyPos;
    private Vector2 moveTarget;
    private Rect lastSafe;
    private bool built;
    private bool wasPaused;

    private Sprite circle, ringSprite, hand, silhouette, wrench, frame, crosshair, eye, pauseIcon;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (!MobileUtil.IsTouchBuild()) return;
        if (instance != null) return;
        var go = new GameObject("MobileTouchControls");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<TouchControls>();
        SceneManager.sceneLoaded += instance.OnSceneLoaded;
        instance.Refresh();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Refresh();
    }

    private void Refresh()
    {
        if (SceneManager.GetActiveScene().name != "Scene")
        {
            ReleaseAll();
            TouchInput.ResetAll();
            if (root != null) root.SetActive(false);
            return;
        }

        if (!built) Build();
        if (root != null) root.SetActive(true);
        TouchInput.Enabled = true;
    }

    private void Update()
    {
        if (root == null || !root.activeSelf) return;

        bool paused = Paused.IsPaused;
        if (paused != wasPaused)
        {
            ReleaseAll();
            wasPaused = paused;
        }

        if (gameplay != null && gameplay.gameObject.activeSelf == paused) gameplay.gameObject.SetActive(!paused);
        TouchInput.Enabled = !paused;
        if (paused)
        {
            TouchInput.Move = Vector2.zero;
            TouchInput.PrimaryHeld = false;
            TouchInput.SecondaryHeld = false;
            return;
        }

        if (Screen.safeArea != lastSafe) ApplySafeArea();

        ProcessTouches();
        UpdateJoystick();
    }

    private void LateUpdate()
    {
        TouchInput.ResetFrame();
    }

    private void OnApplicationPause(bool pause)
    {
        if (pause) ReleaseAll();
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            TouchInput.ResetAll();
            instance = null;
        }
    }

    // ------------------------------------------------------------------ input

    private void ProcessTouches()
    {
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch t = Input.GetTouch(i);
            switch (t.phase)
            {
                case TouchPhase.Began:
                    OnBegan(t);
                    break;
                case TouchPhase.Moved:
                case TouchPhase.Stationary:
                    OnHeld(t);
                    break;
                case TouchPhase.Ended:
                case TouchPhase.Canceled:
                    OnEnded(t);
                    break;
            }
        }

        // Safety net: a finger we track but that no longer exists (app switch, system gesture...).
        if (joyFinger != int.MinValue && !FingerAlive(joyFinger)) EndJoystick();
        if (lookFinger != int.MinValue && !FingerAlive(lookFinger)) lookFinger = int.MinValue;
        for (int i = 0; i < pads.Count; i++)
        {
            Pad pad = pads[i];
            if (pad.finger != int.MinValue && !FingerAlive(pad.finger)) ReleasePad(pad);
        }
    }

    private void OnBegan(Touch t)
    {
        Vector2 p = t.position;

        for (int i = 0; i < pads.Count; i++)
        {
            Pad pad = pads[i];
            if (pad.finger == int.MinValue && Hit(pad, p))
            {
                pad.finger = t.fingerId;
                if (pad.down != null) pad.down();
                return;
            }
        }

        if (joyFinger == int.MinValue && p.x < Screen.width * 0.45f)
        {
            joyFinger = t.fingerId;
            joyOrigin = ClampOrigin(p);
            joyPos = p;
            moveTarget = Vector2.zero;
            return;
        }

        if (lookFinger == int.MinValue) lookFinger = t.fingerId;
    }

    private void OnHeld(Touch t)
    {
        if (t.fingerId == joyFinger)
        {
            joyPos = t.position;
            float radius = JoystickRadius();
            Vector2 d = joyPos - joyOrigin;
            float mag = d.magnitude;
            if (mag > radius)
            {
                // The stick base follows the thumb when it is dragged past the edge.
                joyOrigin += d.normalized * (mag - radius);
                d = joyPos - joyOrigin;
                mag = d.magnitude;
            }
            Vector2 v = d / radius;
            float m = v.magnitude;
            if (m < 0.12f) v = Vector2.zero;
            else v = v.normalized * Mathf.Clamp01((m - 0.12f) / 0.88f);
            moveTarget = v;
        }
        else if (t.fingerId == lookFinger)
        {
            TouchInput.AddLook(t.deltaPosition * LookScale());
        }
    }

    private void OnEnded(Touch t)
    {
        if (t.fingerId == joyFinger) EndJoystick();
        if (t.fingerId == lookFinger) lookFinger = int.MinValue;
        for (int i = 0; i < pads.Count; i++)
        {
            if (pads[i].finger == t.fingerId) ReleasePad(pads[i]);
        }
    }

    private void EndJoystick()
    {
        joyFinger = int.MinValue;
        moveTarget = Vector2.zero;
        TouchInput.SetMove(Vector2.zero);
    }

    private void ReleasePad(Pad pad)
    {
        pad.finger = int.MinValue;
        if (pad.up != null) pad.up();
    }

    private void ReleaseAll()
    {
        joyFinger = int.MinValue;
        lookFinger = int.MinValue;
        moveTarget = Vector2.zero;
        TouchInput.SetMove(Vector2.zero);
        for (int i = 0; i < pads.Count; i++)
        {
            if (pads[i].finger != int.MinValue) ReleasePad(pads[i]);
        }
    }

    private static bool FingerAlive(int id)
    {
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch t = Input.GetTouch(i);
            if (t.fingerId == id) return t.phase != TouchPhase.Ended && t.phase != TouchPhase.Canceled;
        }
        return false;
    }

    private bool Hit(Pad pad, Vector2 p)
    {
        pad.rect.GetWorldCorners(corners);
        float pad2 = pad.pad;
        return p.x >= corners[0].x - pad2 && p.x <= corners[2].x + pad2 &&
               p.y >= corners[0].y - pad2 && p.y <= corners[2].y + pad2;
    }

    private static float LookScale()
    {
        float dpi = Screen.dpi;
        float dpiScale = dpi > 1f ? 160f / dpi : 1f;
        return 0.16f * Mathf.Clamp(dpiScale, 0.25f, 1.5f);
    }

    private float JoystickRadius()
    {
        float scale = canvas != null ? canvas.scaleFactor : 1f;
        return RingUnits * 0.5f * scale * 0.8f;
    }

    private Vector2 ClampOrigin(Vector2 p)
    {
        float scale = canvas != null ? canvas.scaleFactor : 1f;
        float r = RingUnits * 0.5f * scale * 0.5f;
        return new Vector2(Mathf.Clamp(p.x, r, Screen.width - r), Mathf.Clamp(p.y, r, Screen.height - r));
    }

    private Vector2 IdleJoystickScreen()
    {
        Rect sa = lastSafe;
        return new Vector2(sa.xMin + sa.width * 0.13f + 40f, sa.yMin + sa.height * 0.28f);
    }

    private Vector2 ScreenToHud(Vector2 screen)
    {
        Vector2 local;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(gameplay, screen, null, out local);
        return local;
    }

    private void UpdateJoystick()
    {
        Vector2 m = moveTarget.sqrMagnitude < 0.0001f
            ? Vector2.zero
            : Vector2.Lerp(TouchInput.Move, moveTarget, 1f - Mathf.Exp(-30f * Time.unscaledDeltaTime));
        TouchInput.SetMove(m);

        if (joyRing == null || joyKnob == null) return;
        bool active = joyFinger != int.MinValue;
        joyRing.anchoredPosition = ScreenToHud(active ? joyOrigin : IdleJoystickScreen());
        float unitsPerPixel = canvas != null && canvas.scaleFactor > 0f ? 1f / canvas.scaleFactor : 1f;
        Vector2 offsetPx = active ? Vector2.ClampMagnitude(joyPos - joyOrigin, JoystickRadius()) : Vector2.zero;
        joyKnob.anchoredPosition = offsetPx * unitsPerPixel;
    }

    // ------------------------------------------------------------------- build

    private void Build()
    {
        built = true;
        circle = MakeSprite(192, p => Circle(p, new Vector2(64f, 64f), 62f));
        ringSprite = MakeSprite(192, p => Mathf.Abs(Circle(p, new Vector2(64f, 64f), 58f)) - 1.6f);
        hand = MakeSprite(192, HandShape);
        silhouette = MakeSprite(192, SilhouetteShape);
        wrench = MakeSprite(192, WrenchShape);
        frame = MakeSprite(192, p => Mathf.Abs(RoundedBox(p, new Vector2(64f, 64f), new Vector2(60f, 60f), 18f) + 2.5f) - 2f);
        crosshair = MakeSprite(192, CrosshairShape);
        eye = MakeSprite(192, EyeShape);
        pauseIcon = MakeSprite(192, p => Mathf.Min(
            Capsule(p, new Vector2(50f, 40f), new Vector2(50f, 88f), 8f),
            Capsule(p, new Vector2(78f, 40f), new Vector2(78f, 88f), 8f)));

        if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() == null)
        {
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        var canvasGo = new GameObject("TouchUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);
        canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        root = canvasGo;

        gameplay = NewRect("GameplayControls", root.transform);
        Stretch(gameplay);
        safe = NewRect("SafeArea", gameplay);
        Stretch(safe);
        ApplySafeArea();

        BuildJoystick();
        BuildButtons();

        Refresh();
    }

    private void ApplySafeArea()
    {
        Rect sa = Screen.safeArea;
        lastSafe = sa;
        if (Screen.width <= 0 || Screen.height <= 0 || safe == null) return;
        safe.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
        safe.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
        safe.offsetMin = Vector2.zero;
        safe.offsetMax = Vector2.zero;
    }

    private void BuildJoystick()
    {
        joyRing = NewRect("JoystickRing", gameplay);
        joyRing.anchorMin = new Vector2(0.5f, 0.5f);
        joyRing.anchorMax = new Vector2(0.5f, 0.5f);
        joyRing.pivot = new Vector2(0.5f, 0.5f);
        joyRing.sizeDelta = new Vector2(RingUnits, RingUnits);
        var fill = joyRing.gameObject.AddComponent<Image>();
        fill.sprite = circle;
        fill.color = new Color(1f, 1f, 1f, 0.10f);
        fill.raycastTarget = false;

        var line = NewRect("Line", joyRing);
        Stretch(line);
        var lineImage = line.gameObject.AddComponent<Image>();
        lineImage.sprite = ringSprite;
        lineImage.color = new Color(1f, 1f, 1f, 0.55f);
        lineImage.raycastTarget = false;

        joyKnob = NewRect("Knob", joyRing);
        joyKnob.anchorMin = new Vector2(0.5f, 0.5f);
        joyKnob.anchorMax = new Vector2(0.5f, 0.5f);
        joyKnob.pivot = new Vector2(0.5f, 0.5f);
        joyKnob.sizeDelta = new Vector2(KnobUnits, KnobUnits);
        var knobImage = joyKnob.gameObject.AddComponent<Image>();
        knobImage.sprite = circle;
        knobImage.color = new Color(1f, 1f, 1f, 0.92f);
        knobImage.raycastTarget = false;
        AddShadow(joyKnob.gameObject);
    }

    private void BuildButtons()
    {
        Color white = new Color(1f, 1f, 1f, 0.92f);
        Vector2 topLeft = new Vector2(0f, 1f);
        Vector2 topRight = new Vector2(1f, 1f);

        // top-left: pause, crouch, trap removal (wrench)
        RectTransform pause = Icon("PauseButton", pauseIcon, topLeft, new Vector2(75f, -75f), 84f, white);
        AddPad(pause, 36f, () => TouchInput.PressPause(), null);

        RectTransform crouch = Icon("CrouchButton", silhouette, topLeft, new Vector2(75f, -205f), 120f, white);
        AddPad(crouch, 30f, () => TouchInput.PressCrouch(), null);

        RectTransform trap = Icon("TrapButton", frame, topLeft, new Vector2(240f, -82f), 108f, white);
        var wrenchRect = NewRect("Wrench", trap);
        wrenchRect.anchorMin = new Vector2(0.5f, 0.5f);
        wrenchRect.anchorMax = new Vector2(0.5f, 0.5f);
        wrenchRect.pivot = new Vector2(0.5f, 0.5f);
        wrenchRect.sizeDelta = new Vector2(70f, 70f);
        var wrenchImage = wrenchRect.gameObject.AddComponent<Image>();
        wrenchImage.sprite = wrench;
        wrenchImage.color = white;
        wrenchImage.raycastTarget = false;
        AddPad(trap, 24f,
            () => { TouchInput.PressSecondary(); TouchInput.SecondaryHeld = true; },
            () => { TouchInput.SecondaryHeld = false; });

        // top-right: hand (interact) + shoot + hide
        RectTransform handButton = Icon("HandButton", hand, topRight, new Vector2(-175f, -190f), 230f, white);
        AddPad(handButton, 40f,
            () => { TouchInput.PressPrimary(); TouchInput.PrimaryHeld = true; },
            () => { TouchInput.PrimaryHeld = false; });

        RectTransform shoot = Icon("ShootButton", crosshair, topRight, new Vector2(-95f, -420f), 104f, white);
        AddPad(shoot, 30f, () => TouchInput.PressShoot(), null);

        RectTransform hide = Icon("HideButton", eye, topRight, new Vector2(-95f, -560f), 104f, white);
        AddPad(hide, 30f, () => TouchInput.PressHide(), null);

        // bottom centre: DROP
        RectTransform drop = MakeDropLabel();
        AddPad(drop, 20f, () => TouchInput.PressDrop(), null);
    }

    private RectTransform Icon(string name, Sprite sprite, Vector2 anchor, Vector2 position, float size, Color color)
    {
        var rect = NewRect(name, safe);
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(size, size);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        AddShadow(rect.gameObject);
        return rect;
    }

    private static void AddShadow(GameObject go)
    {
        var shadow = go.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
        shadow.effectDistance = new Vector2(3f, -3f);
    }

    private void AddPad(RectTransform rect, float padding, Action down, Action up)
    {
        var pad = new Pad { rect = rect, pad = padding };
        pad.down = () =>
        {
            rect.localScale = Vector3.one * 0.9f;
            if (down != null) down();
        };
        pad.up = () =>
        {
            rect.localScale = Vector3.one;
            if (up != null) up();
        };
        pads.Add(pad);
    }

    private RectTransform MakeDropLabel()
    {
        var rect = NewRect("DropButton", safe);
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 40f);
        rect.sizeDelta = new Vector2(480f, 140f);

        TMP_FontAsset menuFont = FindMenuFont();
        if (menuFont != null)
        {
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = menuFont;
            label.text = "DROP";
            label.fontSize = 84f;
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color(1f, 1f, 1f, 0.95f);
            label.raycastTarget = false;
        }
        else
        {
            var label = rect.gameObject.AddComponent<Text>();
            label.font = LoadFont();
            label.text = "DROP";
            label.fontSize = 84;
            label.fontStyle = FontStyle.Italic;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(1f, 1f, 1f, 0.95f);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            AddShadow(rect.gameObject);
        }
        return rect;
    }

    // The cursive font of the game's own menus.
    private static TMP_FontAsset FindMenuFont()
    {
        TMP_FontAsset best = null;
        TMP_Text[] all = Resources.FindObjectsOfTypeAll<TMP_Text>();
        for (int i = 0; i < all.Length; i++)
        {
            TMP_Text t = all[i];
            if (t == null || t.font == null || !t.gameObject.scene.IsValid()) continue;
            best = t.font;
            if (t.text == "Options" || t.text == "Back" || t.text == "Resume") break;
        }
        return best;
    }

    private static Font LoadFont()
    {
        try
        {
            var f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f != null) return f;
        }
        catch { }
        try { return Font.CreateDynamicFontFromOSFont(new[] { "Snell Roundhand", "Georgia", "Helvetica" }, 64); }
        catch { return null; }
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    // ------------------------------------------------------------------ shapes
    // All shapes are signed distance functions in a 128 x 128 space (y goes up).

    private static Sprite MakeSprite(int size, Func<Vector2, float> sdf)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var pixels = new Color32[size * size];
        float s = size / 128f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2((x + 0.5f) / s, (y + 0.5f) / s);
                float alpha = Mathf.Clamp01(0.5f - sdf(p) * s);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static float Circle(Vector2 p, Vector2 c, float r)
    {
        return (p - c).magnitude - r;
    }

    private static float HandShape(Vector2 p)
    {
        float d = RoundedBox(p, new Vector2(64f, 52f), new Vector2(30f, 27f), 12f);
        d = Mathf.Min(d, Capsule(p, new Vector2(43f, 76f), new Vector2(43f, 107f), 7f));
        d = Mathf.Min(d, Capsule(p, new Vector2(57f, 78f), new Vector2(57f, 114f), 7f));
        d = Mathf.Min(d, Capsule(p, new Vector2(71f, 78f), new Vector2(71f, 111f), 7f));
        d = Mathf.Min(d, Capsule(p, new Vector2(85f, 73f), new Vector2(85f, 102f), 6.5f));
        d = Mathf.Min(d, Capsule(p, new Vector2(38f, 57f), new Vector2(21f, 82f), 9f));
        return d;
    }

    private static float SilhouetteShape(Vector2 p)
    {
        float d = Circle(p, new Vector2(64f, 112f), 11f);
        d = Mathf.Min(d, RoundedBox(p, new Vector2(64f, 80f), new Vector2(15f, 21f), 9f));
        d = Mathf.Min(d, Capsule(p, new Vector2(46f, 96f), new Vector2(43f, 56f), 6.5f));
        d = Mathf.Min(d, Capsule(p, new Vector2(82f, 96f), new Vector2(85f, 56f), 6.5f));
        d = Mathf.Min(d, Capsule(p, new Vector2(57f, 60f), new Vector2(57f, 14f), 7.5f));
        d = Mathf.Min(d, Capsule(p, new Vector2(71f, 60f), new Vector2(71f, 14f), 7.5f));
        return d;
    }

    private static float WrenchShape(Vector2 p)
    {
        float handle = Capsule(p, new Vector2(30f, 30f), new Vector2(82f, 82f), 9f);
        float head = Circle(p, new Vector2(92f, 92f), 24f);
        float notch = Circle(p, new Vector2(106f, 106f), 13f);
        return Mathf.Min(handle, Mathf.Max(head, -notch));
    }

    private static float CrosshairShape(Vector2 p)
    {
        Vector2 c = new Vector2(64f, 64f);
        float d = Mathf.Abs(Circle(p, c, 30f)) - 3.5f;
        d = Mathf.Min(d, Capsule(p, new Vector2(64f, 18f), new Vector2(64f, 40f), 3.5f));
        d = Mathf.Min(d, Capsule(p, new Vector2(64f, 88f), new Vector2(64f, 110f), 3.5f));
        d = Mathf.Min(d, Capsule(p, new Vector2(18f, 64f), new Vector2(40f, 64f), 3.5f));
        d = Mathf.Min(d, Capsule(p, new Vector2(88f, 64f), new Vector2(110f, 64f), 3.5f));
        d = Mathf.Min(d, Circle(p, c, 4.5f));
        return d;
    }

    private static float EyeShape(Vector2 p)
    {
        float lens = Mathf.Max(Circle(p, new Vector2(64f, 36f), 52f), Circle(p, new Vector2(64f, 92f), 52f));
        float outline = Mathf.Abs(lens + 3f) - 3f;
        float iris = Circle(p, new Vector2(64f, 64f), 15f);
        return Mathf.Min(outline, iris);
    }

    private static float RoundedBox(Vector2 p, Vector2 center, Vector2 half, float radius)
    {
        Vector2 d = new Vector2(Mathf.Abs(p.x - center.x), Mathf.Abs(p.y - center.y)) - half + new Vector2(radius, radius);
        return Mathf.Sqrt(Mathf.Max(d.x, 0f) * Mathf.Max(d.x, 0f) + Mathf.Max(d.y, 0f) * Mathf.Max(d.y, 0f))
            + Mathf.Min(Mathf.Max(d.x, d.y), 0f) - radius;
    }

    private static float Capsule(Vector2 p, Vector2 a, Vector2 b, float radius)
    {
        Vector2 pa = p - a;
        Vector2 ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
        return (pa - ba * h).magnitude - radius;
    }
}
