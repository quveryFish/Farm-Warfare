using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Налаштування гравця. Зберігаються між запусками та застосовуються одразу.
public static class GameSettings
{
    private const string Prefix = "FarmWarfare.";

    // Значення з ассета рендеру, до яких повертає висока якість
    private static float highRenderScale, highShadowDistance = -1f;
    private static int highShadowCascades;

    // Спрацьовує після кожної зміни, на це підписана камера гравця
    public static event Action Changed;

    public static float MouseSensitivity
    {
        get => PlayerPrefs.GetFloat(Prefix + "Mouse", 1f);
        set => Set("Mouse", value);
    }

    public static float GamepadSensitivity
    {
        get => PlayerPrefs.GetFloat(Prefix + "Gamepad", 1f);
        set => Set("Gamepad", value);
    }

    public static float TouchSensitivity
    {
        get => PlayerPrefs.GetFloat(Prefix + "Touch", 1f);
        set => Set("Touch", value);
    }

    public static float FieldOfView
    {
        get => PlayerPrefs.GetFloat(Prefix + "Fov", 90f);
        set => Set("Fov", value);
    }

    public static float Volume
    {
        get => PlayerPrefs.GetFloat(Prefix + "Volume", 1f);
        set => Set("Volume", value);
    }

    // 0 - низька, 1 - висока
    public static int Quality
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "Quality", 1), 0, 1);
        set => Set("Quality", value);
    }

    public static bool VSync
    {
        get => PlayerPrefs.GetInt(Prefix + "VSync", 1) == 1;
        set => Set("VSync", value ? 1 : 0);
    }

    public static bool Fullscreen
    {
        get => PlayerPrefs.GetInt(Prefix + "Fullscreen", 1) == 1;
        set => Set("Fullscreen", value ? 1 : 0);
    }

    // true - натиснув раз і біжиш, false - біжиш, поки тримаєш клавішу
    public static bool SprintToggle
    {
        get => PlayerPrefs.GetInt(Prefix + "SprintToggle", 1) == 1;
        set => Set("SprintToggle", value ? 1 : 0);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Apply()
    {
        AudioListener.volume = Volume;
        // У редакторі ці зміни переписали б налаштування самого проєкту, тому діють лише в зібраній грі
        if (Application.isEditor) return;
        ApplyQuality(GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset, Quality == 0);
        // Телефон і браузер самі синхронізують кадри та розмір гри
        if (Application.isMobilePlatform || Application.platform == RuntimePlatform.WebGLPlayer) return;
        QualitySettings.vSyncCount = VSync ? 1 : 0;
        FullScreenMode mode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        if (Screen.fullScreenMode != mode) Screen.fullScreenMode = mode;
    }

    // Для ПК і для телефона в проєкті є по одному рівню якості, тому низька якість - це той самий рівень із дешевшим рендером
    public static void ApplyQuality(UniversalRenderPipelineAsset pipeline, bool low)
    {
        if (pipeline == null) return;
        if (highShadowDistance < 0f)
        {
            highRenderScale = pipeline.renderScale;
            highShadowDistance = pipeline.shadowDistance;
            highShadowCascades = pipeline.shadowCascadeCount;
        }
        pipeline.renderScale = low ? highRenderScale * 0.75f : highRenderScale;
        pipeline.shadowDistance = low ? highShadowDistance * 0.5f : highShadowDistance;
        pipeline.shadowCascadeCount = low ? 1 : highShadowCascades;
    }

    private static void Set(string key, float value)
    {
        PlayerPrefs.SetFloat(Prefix + key, value);
        Commit();
    }

    private static void Set(string key, int value)
    {
        PlayerPrefs.SetInt(Prefix + key, value);
        Commit();
    }

    private static void Commit()
    {
        Apply();
        Changed?.Invoke();
    }
}
