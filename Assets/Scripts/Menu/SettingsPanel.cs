using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

// Зв'язує розмітку Settings.uxml з GameSettings. Та сама панель є в головному меню і в паузі.
public class SettingsPanel
{
    private readonly VisualElement root;

    public SettingsPanel(VisualElement root)
    {
        this.root = root;
        Slider("mouse", GameSettings.MouseSensitivity, "0.00", value => GameSettings.MouseSensitivity = value);
        Slider("gamepad", GameSettings.GamepadSensitivity, "0.00", value => GameSettings.GamepadSensitivity = value);
        Slider("fov", GameSettings.FieldOfView, "0", value => GameSettings.FieldOfView = value);
        Slider("volume", GameSettings.Volume * 100f, "0", value => GameSettings.Volume = value / 100f);
        Toggle("vsync", GameSettings.VSync, value => GameSettings.VSync = value);
        Toggle("fullscreen", GameSettings.Fullscreen, value => GameSettings.Fullscreen = value);

        // Порядок такий самий, як значення GameSettings.Quality
        var quality = root.Q<DropdownField>("quality");
        quality.choices = new List<string> { "Низька", "Висока" };
        quality.SetValueWithoutNotify(quality.choices[GameSettings.Quality]);
        quality.RegisterValueChangedCallback(change => GameSettings.Quality = quality.choices.IndexOf(change.newValue));
    }

    private void Slider(string name, float value, string format, Action<float> changed)
    {
        var slider = root.Q<Slider>(name);
        var number = root.Q<Label>(name + "Value");
        slider.SetValueWithoutNotify(value);
        number.text = value.ToString(format);
        slider.RegisterValueChangedCallback(change =>
        {
            number.text = change.newValue.ToString(format);
            changed(change.newValue);
        });
    }

    private void Toggle(string name, bool value, Action<bool> changed)
    {
        var toggle = root.Q<Toggle>(name);
        toggle.SetValueWithoutNotify(value);
        toggle.RegisterValueChangedCallback(change => changed(change.newValue));
    }
}
