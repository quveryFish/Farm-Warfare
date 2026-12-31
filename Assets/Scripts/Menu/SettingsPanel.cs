using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

// Зв'язує розмітку Settings.uxml з GameSettings. Та сама панель є в головному меню і в паузі.
public class SettingsPanel
{
    private const string KeyHint = "Click a key to change it";

    private readonly VisualElement root;
    private readonly Button[,] keys = new Button[KeyBindings.RowCount, KeyBindings.SlotCount];
    private Label hint;

    public SettingsPanel(VisualElement root)
    {
        this.root = root;
        Slider("mouse", GameSettings.MouseSensitivity, "0.00", value => GameSettings.MouseSensitivity = value);
        Slider("gamepad", GameSettings.GamepadSensitivity, "0.00", value => GameSettings.GamepadSensitivity = value);
        Slider("touch", GameSettings.TouchSensitivity, "0.00", value => GameSettings.TouchSensitivity = value);
        Slider("fov", GameSettings.FieldOfView, "0", value => GameSettings.FieldOfView = value);
        Slider("volume", GameSettings.Volume * 100f, "0", value => GameSettings.Volume = value / 100f);
        Toggle("vsync", GameSettings.VSync, value => GameSettings.VSync = value);
        Toggle("fullscreen", GameSettings.Fullscreen, value => GameSettings.Fullscreen = value);
        Toggle("sprintToggle", GameSettings.SprintToggle, value => GameSettings.SprintToggle = value);
        CreateKeys();
        // Показуємо лише те, що на цьому пристрої щось змінює
        foreach (VisualElement line in root.Query(className: "desktop-only").ToList())
            line.EnableInClassList("hidden", TouchInput.Enabled);
        root.Q("touch").parent.EnableInClassList("hidden", !TouchInput.Enabled);

        // Порядок такий самий, як значення GameSettings.Quality
        var quality = root.Q<DropdownField>("quality");
        quality.choices = new List<string> { "Low", "High" };
        quality.SetValueWithoutNotify(quality.choices[GameSettings.Quality]);
        quality.RegisterValueChangedCallback(change => GameSettings.Quality = quality.choices.IndexOf(change.newValue));
    }

    private void CreateKeys()
    {
        hint = root.Q<Label>("keyHint");
        VisualElement list = root.Q("keys");
        list.Clear();
        for (int i = 0; i < KeyBindings.RowCount; i++)
        {
            var row = (KeyBindings.Row)i;
            var line = new VisualElement();
            line.AddToClassList("setting");
            line.AddToClassList("key-row");
            var title = new Label(KeyBindings.Title(row));
            title.AddToClassList("setting-name");
            line.Add(title);

            for (int k = 0; k < KeyBindings.SlotCount; k++)
            {
                int slot = k;
                var key = new Button(() => ChangeKey(row, slot));
                key.AddToClassList("choice");
                key.AddToClassList("key");
                line.Add(key);
                keys[i, k] = key;
            }
            list.Add(line);
        }

        root.Q<Button>("resetKeys").clicked += () =>
        {
            KeyBindings.ResetAll();
            ShowKeys(KeyHint);
        };
        // Меню закрили або сцена змінилася, поки чекали на клавішу
        root.RegisterCallback<DetachFromPanelEvent>(detached => KeyBindings.StopListening());
        ShowKeys(KeyHint);
    }

    private void ChangeKey(KeyBindings.Row row, int slot)
    {
        ShowKeys("Esc - cancel, Backspace - remove the key");
        Button key = keys[(int)row, slot];
        key.text = "Press a key...";
        key.AddToClassList("chosen");
        // Інакше пробіл чи Enter знову натиснули б цю кнопку
        key.Blur();
        KeyBindings.Listen(path => ShowKeys(path == null ? KeyHint : KeyBindings.Assign(row, slot, path) ?? KeyHint));
    }

    private void ShowKeys(string message)
    {
        hint.text = message;
        for (int i = 0; i < KeyBindings.RowCount; i++)
        for (int k = 0; k < KeyBindings.SlotCount; k++)
        {
            string name = KeyBindings.KeyName((KeyBindings.Row)i, k);
            keys[i, k].text = name == "" ? "-" : name;
            keys[i, k].RemoveFromClassList("chosen");
        }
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
