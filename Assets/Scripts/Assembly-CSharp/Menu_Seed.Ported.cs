using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Ported from Annotated-Pseudocode/Menu_Seed.c (Granny Legacy, IL2CPP x64).
// Mobile fix: on touch devices the seed field is tappable (it used to stay non-interactable until a
// hidden "type seed" button was pressed with a mouse) and uses a keyboard that has a Done / return key.
public partial class Menu_Seed
{
	public Menu_Seed() { SeedPrefKey = "GameSeed"; }
	private float typingSince;
	private void Start()
	{
		if (string.IsNullOrEmpty(SeedPrefKey)) SeedPrefKey = "GameSeed";
		if (SeedInput != null)
		{
			SeedInput.contentType = TMP_InputField.ContentType.IntegerNumber;
			SeedInput.characterLimit = 9;
			SeedInput.text = PlayerPrefs.GetInt(SeedPrefKey, 0).ToString();
			if (MobileUtil.IsTouchBuild())
			{
				SeedInput.interactable = true;
				SeedInput.keyboardType = TouchScreenKeyboardType.NumbersAndPunctuation;
				SeedInput.onSelect.AddListener(OnSeedSelected);
				SeedInput.onEndEdit.AddListener(OnSeedEndEdit);
			}
			else
			{
				SeedInput.interactable = false;
			}
		}
		if (RandomToggle != null) RandomToggle.SetIsOnWithoutNotify(PlayerPrefs.GetInt("RandomSeed", 0) == 1);
	}
	private void Update()
	{
		int random = RandomToggle != null && RandomToggle.isOn ? 1 : 0;
		if (PlayerPrefs.GetInt("RandomSeed", 0) != random) { PlayerPrefs.SetInt("RandomSeed", random); PlayerPrefs.Save(); }
		if (IsTypingSeed && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Escape))) ExitTypingModeAndSave();
		if (IsTypingSeed && MobileUtil.IsTouchBuild() && SeedInput != null && Time.unscaledTime - typingSince > 0.75f
			&& !SeedInput.isFocused && !TouchScreenKeyboard.visible) ExitTypingModeAndSave();
		if (SavingOrNo != null) SavingOrNo.SetActive(IsTypingSeed);
	}
	// Touch: tapping the field turns "Random" off and starts typing.
	private void OnSeedSelected(string _)
	{
		if (RandomToggle != null && RandomToggle.isOn) RandomToggle.SetIsOnWithoutNotify(false);
		IsTypingSeed = true;
		typingSince = Time.unscaledTime;
	}
	private void OnSeedEndEdit(string _)
	{
		if (IsTypingSeed) ExitTypingModeAndSave();
	}
	public void BeginTypingSeed()
	{
		if (RandomToggle != null && RandomToggle.isOn) return;
		IsTypingSeed = true; Cursor.visible = false; typingSince = Time.unscaledTime;
		if (SeedInput != null) { SeedInput.interactable = true; SeedInput.ActivateInputField(); SeedInput.Select(); }
	}
	public void ExitTypingModeAndSave()
	{
		IsTypingSeed = false; Cursor.visible = true; Cursor.lockState = CursorLockMode.Confined;
		int seed = 0;
		if (SeedInput != null)
		{
			int.TryParse((SeedInput.text ?? "").Trim(), out seed);
			if (!MobileUtil.IsTouchBuild()) SeedInput.interactable = false;
		}
		PlayerPrefs.SetInt(SeedPrefKey, seed); PlayerPrefs.Save();
	}
}
