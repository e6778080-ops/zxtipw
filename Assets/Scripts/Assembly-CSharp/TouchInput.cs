using System.Collections.Generic;
using UnityEngine;

// Shared virtual input state for the mobile (iOS/Android) touch controls.
// TouchControls fills it from the on-screen UI; the gameplay scripts read it next to
// the regular keyboard/mouse checks, so the desktop build keeps working unchanged.
public static class TouchInput
{
	public static bool Enabled;

	// Movement stick, -1..1 on both axes (x = strafe, y = forward).
	public static Vector2 Move;

	// Accumulated look drag for the current frame (already scaled like a mouse axis).
	public static Vector2 LookDelta;

	// One-frame presses. They stay set for one extra frame so a press is never lost
	// depending on whether the EventSystem or the gameplay scripts run first.
	public static bool PrimaryPressed;      // hand / interact (E)
	public static bool DropPressed;         // drop (Space)
	public static bool ShootPressed;        // shoot (Mouse0)
	public static bool SecondaryPressed;    // traps / car start (F)
	public static bool CrouchPressed;       // crouch (C)
	public static bool HidePressed;         // enter/leave hiding spot (R)
	public static bool PausePressed;        // pause (Escape)

	// Held state for interactions that need the key to stay down.
	public static bool PrimaryHeld;
	public static bool SecondaryHeld;

	private static int primaryFrame = -100;
	private static int dropFrame = -100;
	private static int shootFrame = -100;
	private static int secondaryFrame = -100;
	private static int crouchFrame = -100;
	private static int hideFrame = -100;
	private static int pauseFrame = -100;

	private static readonly Dictionary<string, int> Seen = new Dictionary<string, int>();

	public static void PressPrimary() { PrimaryPressed = true; primaryFrame = Time.frameCount; }
	public static void PressDrop() { DropPressed = true; dropFrame = Time.frameCount; }
	public static void PressShoot() { ShootPressed = true; shootFrame = Time.frameCount; }
	public static void PressSecondary() { SecondaryPressed = true; secondaryFrame = Time.frameCount; }
	public static void PressCrouch() { CrouchPressed = true; crouchFrame = Time.frameCount; }
	public static void PressHide() { HidePressed = true; hideFrame = Time.frameCount; }
	public static void PressPause() { PausePressed = true; pauseFrame = Time.frameCount; }

	// Each consumer only handles a given press once, even if its Update runs during the
	// press frame and again during the grace frame.
	public static bool PrimaryDown(string consumer) { return Down(PrimaryPressed, primaryFrame, consumer); }
	public static bool DropDown(string consumer) { return Down(DropPressed, dropFrame, consumer); }
	public static bool ShootDown(string consumer) { return Down(ShootPressed, shootFrame, consumer); }
	public static bool SecondaryDown(string consumer) { return Down(SecondaryPressed, secondaryFrame, consumer); }
	public static bool CrouchDown(string consumer) { return Down(CrouchPressed, crouchFrame, consumer); }
	public static bool HideDown(string consumer) { return Down(HidePressed, hideFrame, consumer); }
	public static bool PauseDown(string consumer) { return Down(PausePressed, pauseFrame, consumer); }

	private static bool Down(bool pressed, int frame, string consumer)
	{
		if (!pressed) return false;
		int last;
		Seen.TryGetValue(consumer, out last);
		if (last >= frame) return false;
		Seen[consumer] = frame;
		return true;
	}

	public static void SetMove(Vector2 value)
	{
		Move = Vector2.ClampMagnitude(value, 1f);
	}

	public static void AddLook(Vector2 delta)
	{
		LookDelta += delta;
	}

	public static void ResetFrame()
	{
		LookDelta = Vector2.zero;
		int now = Time.frameCount;
		if (now - primaryFrame > 1) PrimaryPressed = false;
		if (now - dropFrame > 1) DropPressed = false;
		if (now - shootFrame > 1) ShootPressed = false;
		if (now - secondaryFrame > 1) SecondaryPressed = false;
		if (now - crouchFrame > 1) CrouchPressed = false;
		if (now - hideFrame > 1) HidePressed = false;
		if (now - pauseFrame > 1) PausePressed = false;
	}

	public static void ResetAll()
	{
		PrimaryPressed = DropPressed = ShootPressed = SecondaryPressed = false;
		CrouchPressed = HidePressed = PausePressed = false;
		primaryFrame = dropFrame = shootFrame = secondaryFrame = -100;
		crouchFrame = hideFrame = pauseFrame = -100;
		Seen.Clear();
		Move = Vector2.zero;
		LookDelta = Vector2.zero;
		PrimaryHeld = false;
		SecondaryHeld = false;
		Enabled = false;
	}
}
