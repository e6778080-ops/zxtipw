using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Generates the Xcode project for the iPhone build. This must run on macOS:
// Unity can only produce the iOS player with Xcode installed.
//   Unity -batchmode -quit -projectPath <project> -executeMethod BuildiOS.Build -logFile <log>
public static class BuildiOS
{
	public const string OutputDir = "build/iOS";
	private static readonly string[] Scenes =
	{
		"Assets/1_Scenes/Menu.unity",
		"Assets/1_Scenes/Scene.unity",
		"Assets/1_Scenes/EndScene.unity"
	};

	[MenuItem("Granny/Build iOS Xcode Project")]
	public static void Build()
	{
		ApplySettings();
		string projectRoot = Directory.GetParent(Application.dataPath).FullName;
		string output = Path.Combine(projectRoot, OutputDir);
		Directory.CreateDirectory(output);

		var options = new BuildPlayerOptions
		{
			scenes = Scenes,
			locationPathName = output,
			target = BuildTarget.iOS,
			options = BuildOptions.None,
		};
		BuildReport report = BuildPipeline.BuildPlayer(options);
		Debug.Log($"[BuildiOS] result={report.summary.result} errors={report.summary.totalErrors} size={report.summary.totalSize} time={report.summary.totalTime}");
		if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
	}

	public static void ApplySettings()
	{
		PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.latrik.grannylegacy");
		PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
		PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.iOS, ManagedStrippingLevel.Minimal);
		PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.iOS, Il2CppCompilerConfiguration.Release);
		PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.iOS, true);

		PlayerSettings.iOS.targetOSVersionString = "15.0";
		PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
		PlayerSettings.iOS.appleEnableAutomaticSigning = false;
		PlayerSettings.iOS.appleDeveloperTeamID = "";
		PlayerSettings.iOS.requiresFullScreen = true;
		PlayerSettings.iOS.hideHomeButton = true;

		PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
		PlayerSettings.allowedAutorotateToPortrait = false;
		PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
		PlayerSettings.allowedAutorotateToLandscapeLeft = true;
		PlayerSettings.allowedAutorotateToLandscapeRight = true;

		PlayerSettings.statusBarHidden = true;
		PlayerSettings.runInBackground = true;
		PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;

		Debug.Log("[BuildiOS] settings applied: com.latrik.grannylegacy, iOS 15+, landscape, IL2CPP");
	}
}
