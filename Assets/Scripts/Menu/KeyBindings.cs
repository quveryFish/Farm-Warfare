using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Utilities;

// Клавіші, які гравець може змінити в налаштуваннях. У кожної дії їх дві: основна й додаткова.
// Стандартні лежать в InputSystem_Actions, а зміни зберігаються поверх них у PlayerPrefs.
public static class KeyBindings
{
    public const int SlotCount = 2;

    public enum Row { Forward, Back, Left, Right, Sprint, Crouch, Ability, Emote, Graffiti }

    private const string PrefsKey = "FarmWarfare.Keys";
    private const string KeyboardGroup = "Keyboard&Mouse";

    // Дія, частина (для руху) і назва. Порядок такий самий, як у Row
    private static readonly (string action, string part, string title)[] Rows =
    {
        ("Move", "up", "Move forward"),
        ("Move", "down", "Move back"),
        ("Move", "left", "Move left"),
        ("Move", "right", "Move right"),
        ("Sprint", "", "Sprint"),
        ("Crouch", "", "Crouch"),
        ("Ability", "", "Ability"),
        ("Emote", "", "Emote wheel"),
        ("Graffiti", "", "Graffiti")
    };

    // Решту дій змінити не можна, їхні клавіші вважаються зайнятими
    private static readonly Dictionary<string, string> FixedActions = new Dictionary<string, string>
    {
        { "Jump", "jump" }, { "Attack", "shoot" }, { "Aim", "aim" }, { "Reload", "reload" },
        { "Interact", "eat" }, { "Voice", "animal sound" }, { "Disguise", "disguise" },
        { "Next", "switch weapon" }, { "Previous", "switch weapon" },
        { "Weapon1", "weapon 1" }, { "Weapon2", "weapon 2" }, { "Weapon3", "weapon 3" }
    };

    private static readonly Dictionary<string, string> KeyNames = new Dictionary<string, string>
    {
        { "leftShift", "Left Shift" }, { "rightShift", "Right Shift" },
        { "leftCtrl", "Left Ctrl" }, { "rightCtrl", "Right Ctrl" },
        { "leftAlt", "Left Alt" }, { "rightAlt", "Right Alt" },
        { "upArrow", "Up Arrow" }, { "downArrow", "Down Arrow" },
        { "leftArrow", "Left Arrow" }, { "rightArrow", "Right Arrow" },
        { "space", "Space" }, { "capsLock", "Caps Lock" }, { "tab", "Tab" },
        { "middleButton", "Middle Mouse" }, { "backButton", "Mouse Back" }, { "forwardButton", "Mouse Forward" }
    };

    private static IDisposable listener;
    private static int lastListenFrame = -1;

    public static event Action Changed;

    // Поки чекаємо на клавішу, Esc скасовує лише це, а не закриває паузу
    public static bool Listening => listener != null || Time.frameCount == lastListenFrame;

    public static int RowCount => Rows.Length;
    public static string Title(Row row) => Rows[(int)row].title;

    private static InputActionMap Map => InputSystem.actions.FindActionMap("Player", true);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Load()
    {
        StopListening();
        string saved = PlayerPrefs.GetString(PrefsKey, "");
        InputSystem.actions.RemoveAllBindingOverrides();
        if (saved != "") InputSystem.actions.LoadBindingOverridesFromJson(saved);
    }

    public static void ResetAll()
    {
        InputSystem.actions.RemoveAllBindingOverrides();
        PlayerPrefs.DeleteKey(PrefsKey);
        Changed?.Invoke();
    }

    public static string KeyName(Row row, int slot)
    {
        Find(row, slot, out InputAction action, out int index);
        return Name(action.bindings[index].effectivePath);
    }

    // Перша призначена клавіша, для підказок на екрані
    public static string MainKeyName(Row row)
    {
        string main = KeyName(row, 0);
        return main != "" ? main : KeyName(row, 1);
    }

    // Чекає на натискання. done отримує шлях клавіші, "" - прибрати клавішу, null - скасовано
    public static void Listen(Action<string> done)
    {
        StopListening();
        listener = InputSystem.onAnyButtonPress.Call(control =>
        {
            string path = null;
            if (control.device is Keyboard && control is KeyControl key)
            {
                if (key.keyCode == Key.Backspace || key.keyCode == Key.Delete) path = "";
                else if (key.keyCode != Key.Escape) path = "<Keyboard>/" + control.name;
            }
            else if (control.device is Mouse)
            {
                // Ліва й права кнопки потрібні для стрільби, вони лише скасовують
                if (control.name is "middleButton" or "backButton" or "forwardButton") path = "<Mouse>/" + control.name;
            }
            else return;

            StopListening();
            done(path);
        });
    }

    public static void StopListening()
    {
        if (listener == null) return;
        listener.Dispose();
        listener = null;
        lastListenFrame = Time.frameCount;
    }

    // Повертає пояснення для гравця або null, якщо пояснювати нічого
    public static string Assign(Row row, int slot, string path)
    {
        Find(row, slot, out InputAction action, out int index);
        string old = action.bindings[index].effectivePath ?? "";
        if (path == old) return null;

        if (path == "")
        {
            if (KeyName(row, 1 - slot) == "") return "An action needs at least one key";
            action.ApplyBindingOverride(index, "");
            Save();
            return null;
        }

        string message = null;
        foreach (InputAction other in Map.actions)
        {
            if (!FixedActions.TryGetValue(other.name, out string busy)) continue;
            foreach (InputBinding binding in other.bindings)
                if (Same(binding.effectivePath, path)) return "\"" + Name(path) + "\" is already used: " + busy;
        }

        // Клавішу іншої дії зі списку міняємо місцями
        for (int i = 0; i < Rows.Length; i++)
        for (int k = 0; k < SlotCount; k++)
        {
            Find((Row)i, k, out InputAction other, out int otherIndex);
            if (!Same(other.bindings[otherIndex].effectivePath, path)) continue;
            if (old == "" && (Row)i != row && KeyName((Row)i, 1 - k) == "")
                return "\"" + Name(path) + "\" is the only key for \"" + Rows[i].title + "\"";
            other.ApplyBindingOverride(otherIndex, old);
            if ((Row)i != row) message = "\"" + Rows[i].title + "\" is now: " + (old == "" ? KeyName((Row)i, 1 - k) : Name(old));
        }

        action.ApplyBindingOverride(index, path);
        Save();
        return message;
    }

    private static void Save()
    {
        PlayerPrefs.SetString(PrefsKey, InputSystem.actions.SaveBindingOverridesAsJson());
        Changed?.Invoke();
    }

    private static bool Same(string a, string b)
    {
        return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }

    private static string Name(string path)
    {
        if (string.IsNullOrEmpty(path)) return "";
        string key = path.Substring(path.IndexOf('/') + 1);
        if (KeyNames.TryGetValue(key, out string known)) return known;
        return InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
    }

    // slot-та клавіша дії серед призначених для клавіатури та миші
    private static void Find(Row row, int slot, out InputAction action, out int index)
    {
        (string name, string part, string title) = Rows[(int)row];
        action = Map.FindAction(name, true);
        for (index = 0; index < action.bindings.Count; index++)
        {
            InputBinding binding = action.bindings[index];
            if (binding.isComposite || (binding.name ?? "") != part) continue;
            if (binding.groups == null || !binding.groups.Contains(KeyboardGroup)) continue;
            if (slot-- == 0) return;
        }
        throw new InvalidOperationException(title + " must have " + SlotCount + " keys in InputSystem_Actions");
    }
}
