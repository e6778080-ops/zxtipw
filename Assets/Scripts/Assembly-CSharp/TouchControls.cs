using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Builds the touch HUD used by the mobile builds:
//   * virtual joystick in the bottom-left corner,
//   * look/drag area on the right side,
//   * hand button (top-right) to pick up / interact,
//   * TAP TO DROP by latrik button at the bottom,
//   * small extra buttons for shooting, traps, hiding spots and crouching.
// The desktop build never creates it unless "-touchui" is passed on the command line.
public class TouchControls : MonoBehaviour
{
	private static TouchControls instance;
	private GameObject root;
	private GameObject gameplay;
	private Sprite circle;
	private Sprite rounded;
	private Sprite hand;
	private Font font;
	private bool built;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Boot()
	{
		if (!Application.isMobilePlatform && !HasTouchFlag()) return;
		if (instance != null) return;
		var go = new GameObject("MobileTouchControls");
		UnityEngine.Object.DontDestroyOnLoad(go);
		instance = go.AddComponent<TouchControls>();
		SceneManager.sceneLoaded += instance.OnSceneLoaded;
		instance.Refresh();
	}

	private static bool HasTouchFlag()
	{
		try
		{
			foreach (string arg in Environment.GetCommandLineArgs())
			{
				if (string.Equals(arg, "-touchui", StringComparison.OrdinalIgnoreCase)) return true;
			}
		}
		catch { }
		return PlayerPrefs.GetInt("TouchUI", 0) == 1;
	}

	private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
	{
		Refresh();
	}

	private void Refresh()
	{
		if (SceneManager.GetActiveScene().name != "Scene")
		{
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
		if (gameplay != null && gameplay.activeSelf == paused) gameplay.SetActive(!paused);
		TouchInput.Enabled = !paused;
		if (paused)
		{
			TouchInput.Move = Vector2.zero;
			TouchInput.PrimaryHeld = false;
			TouchInput.SecondaryHeld = false;
		}
	}

	private void LateUpdate()
	{
		TouchInput.ResetFrame();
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

	private void Build()
	{
		built = true;
		circle = MakeCircle(128);
		rounded = MakeRoundedRect(256, 128, 40);
		hand = MakeHandIcon(128);
		font = LoadFont();

		if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() == null)
		{
			new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
		}

		var canvasGo = new GameObject("TouchUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
		canvasGo.transform.SetParent(transform, false);
		var canvas = canvasGo.GetComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = 32000;
		var scaler = canvasGo.GetComponent<CanvasScaler>();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2(1920f, 1080f);
		scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
		scaler.matchWidthOrHeight = 0.5f;
		root = canvasGo;

		// Look area first, so the buttons added afterwards receive the touches on top of it.
		var look = NewRect("LookArea", root.transform);
		look.anchorMin = new Vector2(0.34f, 0f);
		look.anchorMax = Vector2.one;
		look.offsetMin = Vector2.zero;
		look.offsetMax = Vector2.zero;
		var lookImage = look.gameObject.AddComponent<Image>();
		lookImage.color = new Color(0f, 0f, 0f, 0f);
		lookImage.raycastTarget = true;
		look.gameObject.AddComponent<LookPad>();

		gameplay = NewRect("GameplayControls", root.transform).gameObject;
		Stretch((RectTransform)gameplay.transform);

		BuildJoystick((RectTransform)gameplay.transform);
		BuildHand((RectTransform)gameplay.transform);
		BuildDrop((RectTransform)gameplay.transform);
		BuildSmallButtons((RectTransform)gameplay.transform);
		BuildPause((RectTransform)gameplay.transform);

		Refresh();
	}

	private void BuildJoystick(RectTransform parent)
	{
		var area = NewRect("Joystick", parent);
		area.anchorMin = Vector2.zero;
		area.anchorMax = Vector2.zero;
		area.pivot = new Vector2(0.5f, 0.5f);
		area.anchoredPosition = new Vector2(175f, 165f);
		area.sizeDelta = new Vector2(300f, 300f);

		var bg = area.gameObject.AddComponent<Image>();
		bg.sprite = circle;
		bg.color = new Color(0.02f, 0.02f, 0.02f, 0.42f);
		bg.raycastTarget = true;

		var ring = NewRect("Ring", area);
		ring.anchorMin = Vector2.zero;
		ring.anchorMax = Vector2.one;
		ring.offsetMin = new Vector2(16f, 16f);
		ring.offsetMax = new Vector2(-16f, -16f);
		var ringImage = ring.gameObject.AddComponent<Image>();
		ringImage.sprite = circle;
		ringImage.color = new Color(1f, 1f, 1f, 0.16f);
		ringImage.raycastTarget = false;

		var knob = NewRect("Knob", area);
		knob.anchorMin = new Vector2(0.5f, 0.5f);
		knob.anchorMax = new Vector2(0.5f, 0.5f);
		knob.pivot = new Vector2(0.5f, 0.5f);
		knob.sizeDelta = new Vector2(130f, 130f);
		var knobImage = knob.gameObject.AddComponent<Image>();
		knobImage.sprite = circle;
		knobImage.color = new Color(1f, 1f, 1f, 0.72f);
		knobImage.raycastTarget = false;

		var joystick = area.gameObject.AddComponent<VirtualJoystick>();
		joystick.knob = knob;
		joystick.radius = 95f;
	}

	private void BuildHand(RectTransform parent)
	{
		var button = NewCircleButton("HandButton", parent, new Vector2(1f, 1f), new Vector2(-130f, -130f), 170f,
			new Color(1f, 0.62f, 0.15f, 0.92f));
		var icon = NewRect("Icon", button.transform);
		icon.anchorMin = Vector2.zero;
		icon.anchorMax = Vector2.one;
		icon.offsetMin = new Vector2(38f, 38f);
		icon.offsetMax = new Vector2(-38f, -38f);
		var image = icon.gameObject.AddComponent<Image>();
		image.sprite = hand;
		image.color = new Color(1f, 1f, 1f, 0.96f);
		image.raycastTarget = false;

		var hold = button.gameObject.AddComponent<HoldButton>();
		hold.onDown = () =>
		{
			TouchInput.PressPrimary();
			TouchInput.PrimaryHeld = true;
		};
		hold.onUp = () => { TouchInput.PrimaryHeld = false; };
	}

	private void BuildDrop(RectTransform parent)
	{
		var button = NewRect("DropButton", parent);
		button.anchorMin = new Vector2(0.5f, 0f);
		button.anchorMax = new Vector2(0.5f, 0f);
		button.pivot = new Vector2(0.5f, 0f);
		button.anchoredPosition = new Vector2(285f, 70f);
		button.sizeDelta = new Vector2(360f, 130f);
		var bg = button.gameObject.AddComponent<Image>();
		bg.sprite = rounded;
		bg.type = Image.Type.Sliced;
		bg.color = new Color(0.02f, 0.02f, 0.02f, 0.62f);
		bg.raycastTarget = true;

		var label = NewText("Label", button, "TAP TO DROP\nby latrik", 34f, new Color(1f, 0.66f, 0.2f, 1f));
		label.fontStyle = FontStyle.Bold;
		label.alignment = TextAnchor.MiddleCenter;
		Stretch(label.rectTransform);

		var tap = button.gameObject.AddComponent<TapButton>();
		tap.onTap = () => { TouchInput.PressDrop(); };
	}

	private void BuildSmallButtons(RectTransform parent)
	{
		AddSmall("ShootButton", parent, -70f, -290f, "TIR", () => { TouchInput.PressShoot(); });
		AddSmall("TrapButton", parent, -70f, -390f, "F",
			() => { TouchInput.PressSecondary(); TouchInput.SecondaryHeld = true; },
			() => { TouchInput.SecondaryHeld = false; });
		AddSmall("HideButton", parent, -70f, -490f, "R", () => { TouchInput.PressHide(); });
		AddSmall("CrouchButton", parent, -70f, -590f, "C", () => { TouchInput.PressCrouch(); });
	}

	private void AddSmall(string name, RectTransform parent, float x, float y, string caption, Action onTap, Action onRelease = null)
	{
		var button = NewCircleButton(name, parent, new Vector2(1f, 1f), new Vector2(x, y), 90f,
			new Color(0.02f, 0.02f, 0.02f, 0.5f));
		var label = NewText("Label", button, caption, 30f, new Color(1f, 1f, 1f, 0.85f));
		label.fontStyle = FontStyle.Bold;
		label.alignment = TextAnchor.MiddleCenter;
		Stretch(label.rectTransform);
		if (onRelease != null)
		{
			var hold = button.gameObject.AddComponent<HoldButton>();
			hold.onDown = onTap;
			hold.onUp = onRelease;
		}
		else
		{
			var tap = button.gameObject.AddComponent<TapButton>();
			tap.onTap = onTap;
		}
	}

	private void BuildPause(RectTransform parent)
	{
		var button = NewCircleButton("PauseButton", parent, new Vector2(0f, 1f), new Vector2(100f, -80f), 92f,
			new Color(0.02f, 0.02f, 0.02f, 0.5f));
		var label = NewText("Label", button, "II", 34f, new Color(1f, 1f, 1f, 0.85f));
		label.fontStyle = FontStyle.Bold;
		label.alignment = TextAnchor.MiddleCenter;
		Stretch(label.rectTransform);
		var tap = button.gameObject.AddComponent<TapButton>();
		tap.onTap = () => { TouchInput.PressPause(); };
	}

	private RectTransform NewCircleButton(string name, RectTransform parent, Vector2 anchor, Vector2 position, float size, Color color)
	{
		var rect = NewRect(name, parent);
		rect.anchorMin = anchor;
		rect.anchorMax = anchor;
		rect.pivot = new Vector2(0.5f, 0.5f);
		rect.anchoredPosition = position;
		rect.sizeDelta = new Vector2(size, size);
		var image = rect.gameObject.AddComponent<Image>();
		image.sprite = circle;
		image.color = color;
		image.raycastTarget = true;
		return rect;
	}

	private Text NewText(string name, RectTransform parent, string value, float size, Color color)
	{
		var rect = NewRect(name, parent);
		rect.anchorMin = Vector2.zero;
		rect.anchorMax = Vector2.one;
		rect.offsetMin = Vector2.zero;
		rect.offsetMax = Vector2.zero;
		var text = rect.gameObject.AddComponent<Text>();
		text.font = font;
		text.text = value;
		text.fontSize = Mathf.RoundToInt(size);
		text.color = color;
		text.alignment = TextAnchor.MiddleCenter;
		text.horizontalOverflow = HorizontalWrapMode.Overflow;
		text.verticalOverflow = VerticalWrapMode.Overflow;
		text.raycastTarget = false;
		return text;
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

	private static Font LoadFont()
	{
		try
		{
			var f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
			if (f != null) return f;
		}
		catch { }
		try { return Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Helvetica", "Helvetica Neue" }, 32); }
		catch { return null; }
	}

	private static Sprite MakeCircle(int size)
	{
		var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
		tex.wrapMode = TextureWrapMode.Clamp;
		tex.filterMode = FilterMode.Bilinear;
		var pixels = new Color32[size * size];
		float radius = size * 0.5f - 1f;
		float center = size * 0.5f;
		for (int y = 0; y < size; y++)
		{
			for (int x = 0; x < size; x++)
			{
				float dx = x + 0.5f - center;
				float dy = y + 0.5f - center;
				float alpha = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
				pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
			}
		}
		tex.SetPixels32(pixels);
		tex.Apply();
		return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
	}

	private static Sprite MakeRoundedRect(int width, int height, int radius)
	{
		var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
		tex.wrapMode = TextureWrapMode.Clamp;
		tex.filterMode = FilterMode.Bilinear;
		var pixels = new Color32[width * height];
		float halfW = width * 0.5f;
		float halfH = height * 0.5f;
		float r = radius;
		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < width; x++)
			{
				float px = Mathf.Abs(x + 0.5f - halfW) - (halfW - r);
				float py = Mathf.Abs(y + 0.5f - halfH) - (halfH - r);
				float outside = Mathf.Sqrt(Mathf.Max(px, 0f) * Mathf.Max(px, 0f) + Mathf.Max(py, 0f) * Mathf.Max(py, 0f));
				float inside = Mathf.Min(Mathf.Max(px, py), 0f);
				float dist = outside + inside - r;
				float alpha = Mathf.Clamp01(0.5f - dist);
				pixels[y * width + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
			}
		}
		tex.SetPixels32(pixels);
		tex.Apply();
		return Sprite.Create(tex, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f, 0,
			SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
	}

	// Simple procedural "hand" glyph so the button does not depend on an emoji font being present.
	private static Sprite MakeHandIcon(int size)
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
				Vector2 p = new Vector2(x / s, y / s);
				float d = RoundedBox(p, new Vector2(64f, 52f), new Vector2(30f, 27f), 12f);
				d = Mathf.Min(d, Capsule(p, new Vector2(43f, 76f), new Vector2(43f, 107f), 7f));
				d = Mathf.Min(d, Capsule(p, new Vector2(57f, 78f), new Vector2(57f, 114f), 7f));
				d = Mathf.Min(d, Capsule(p, new Vector2(71f, 78f), new Vector2(71f, 111f), 7f));
				d = Mathf.Min(d, Capsule(p, new Vector2(85f, 73f), new Vector2(85f, 102f), 6.5f));
				d = Mathf.Min(d, Capsule(p, new Vector2(38f, 57f), new Vector2(21f, 82f), 9f));
				float alpha = Mathf.Clamp01(0.6f - d);
				pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
			}
		}
		tex.SetPixels32(pixels);
		tex.Apply();
		return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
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

public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
	public RectTransform knob;
	public float radius = 95f;
	private bool captured;

	public void OnPointerDown(PointerEventData eventData)
	{
		captured = true;
		UpdateStick(eventData);
	}

	public void OnDrag(PointerEventData eventData)
	{
		if (captured) UpdateStick(eventData);
	}

	public void OnPointerUp(PointerEventData eventData)
	{
		captured = false;
		if (knob != null) knob.anchoredPosition = Vector2.zero;
		TouchInput.SetMove(Vector2.zero);
	}

	private void UpdateStick(PointerEventData eventData)
	{
		Vector2 local;
		if (!RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, eventData.position, null, out local))
			return;
		local = Vector2.ClampMagnitude(local, radius);
		if (knob != null) knob.anchoredPosition = local;
		TouchInput.SetMove(local / radius);
	}
}

public class LookPad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
	private int pointerId = int.MinValue;

	public void OnPointerDown(PointerEventData eventData)
	{
		if (pointerId != int.MinValue) return;
		pointerId = eventData.pointerId;
	}

	public void OnDrag(PointerEventData eventData)
	{
		if (eventData.pointerId != pointerId) return;
		float dpiScale = Screen.dpi > 1f ? 160f / Screen.dpi : 1f;
		TouchInput.AddLook(eventData.delta * (0.1f * dpiScale));
	}

	public void OnPointerUp(PointerEventData eventData)
	{
		if (eventData.pointerId == pointerId) pointerId = int.MinValue;
	}
}

public class TapButton : MonoBehaviour, IPointerDownHandler
{
	public Action onTap;
	public void OnPointerDown(PointerEventData eventData)
	{
		if (onTap != null) onTap();
	}
}

public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
	public Action onDown;
	public Action onUp;
	public void OnPointerDown(PointerEventData eventData)
	{
		if (onDown != null) onDown();
	}
	public void OnPointerUp(PointerEventData eventData)
	{
		if (onUp != null) onUp();
	}
}
