using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;
using UnityEngine.SceneManagement;

// Helpers for the mobile build.
public static class MobileUtil
{
    // True on iOS / Android, or on desktop when started with -touchui (or the "TouchUI" pref is 1).
    public static bool IsTouchBuild()
    {
        if (Application.isMobilePlatform) return true;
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
}

// "Mobile Graphics" option (PlayerPrefs key "MobileGraphics", toggle in the main menu next to "Dark option").
// Cuts the things that make the game stutter or crash on phones: post-processing, real-time shadows,
// extra pixel lights, anti-aliasing, HDR, anisotropic filtering and full-size textures.
public class MobileGraphics : MonoBehaviour
{
    private static MobileGraphics instance;
    private readonly List<PostProcessLayer> disabledLayers = new List<PostProcessLayer>();
    private bool lastOn;
    private int lastScene = -1;
    private int lastQuality = -1;
    private float timer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (instance != null) return;
        var go = new GameObject("MobileGraphics");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<MobileGraphics>();
    }

    private void Update()
    {
        timer += Time.unscaledDeltaTime;
        if (timer < 0.5f) return;
        timer = 0f;

        bool on = PlayerPrefs.GetInt("MobileGraphics", 0) == 1;
        int scene = SceneManager.GetActiveScene().buildIndex;
        int quality = QualitySettings.GetQualityLevel();

        if (on)
        {
            if (!lastOn || scene != lastScene || quality != lastQuality)
            {
                Apply();
                lastScene = scene;
                lastQuality = QualitySettings.GetQualityLevel();
            }
        }
        else if (lastOn)
        {
            Restore();
            lastScene = scene;
            lastQuality = QualitySettings.GetQualityLevel();
        }
        lastOn = on;
    }

    private void Apply()
    {
        QualitySettings.shadows = ShadowQuality.Disable;
        QualitySettings.pixelLightCount = 1;
        QualitySettings.antiAliasing = 0;
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
        QualitySettings.realtimeReflectionProbes = false;
        QualitySettings.softParticles = false;
        QualitySettings.skinWeights = SkinWeights.OneBone;
        QualitySettings.lodBias = Mathf.Min(QualitySettings.lodBias, 0.7f);
        QualitySettings.globalTextureMipmapLimit = 1;

        foreach (Camera cam in Camera.allCameras)
        {
            cam.allowHDR = false;
            cam.allowMSAA = false;
        }

        foreach (Light l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            l.shadows = LightShadows.None;
        }

        foreach (PostProcessLayer layer in UnityEngine.Object.FindObjectsByType<PostProcessLayer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (layer != null && layer.enabled)
            {
                layer.enabled = false;
                disabledLayers.Add(layer);
            }
        }
    }

    private void Restore()
    {
        QualitySettings.SetQualityLevel(Mathf.Clamp(PlayerPrefs.GetInt("Quality", 3), 0, QualitySettings.names.Length - 1), true);
        foreach (PostProcessLayer layer in disabledLayers)
        {
            if (layer != null) layer.enabled = true;
        }
        disabledLayers.Clear();
    }
}
