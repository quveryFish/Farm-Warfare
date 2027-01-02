using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.Scripting;

// Порядок такий самий, як біти в TouchPadState. Pause - не дія, а лише кнопка на екрані
public enum TouchButton
{
    Attack, Aim, Jump, Crouch, Reload, Interact, Voice, Disguise, Ability, Weapon1, Weapon2, Weapon3, Emote, Graffiti, Sprint, Pause
}

[Preserve, StructLayout(LayoutKind.Explicit, Size = 12)]
public struct TouchPadState : IInputStateTypeInfo
{
    public FourCC format => new FourCC('T', 'P', 'A', 'D');

    [InputControl(name = "move", layout = "Vector2")]
    [FieldOffset(0)] public Vector2 move;

    [InputControl(name = "attack", layout = "Button", bit = 0)]
    [InputControl(name = "aim", layout = "Button", bit = 1)]
    [InputControl(name = "jump", layout = "Button", bit = 2)]
    [InputControl(name = "crouch", layout = "Button", bit = 3)]
    [InputControl(name = "reload", layout = "Button", bit = 4)]
    [InputControl(name = "interact", layout = "Button", bit = 5)]
    [InputControl(name = "voice", layout = "Button", bit = 6)]
    [InputControl(name = "disguise", layout = "Button", bit = 7)]
    [InputControl(name = "ability", layout = "Button", bit = 8)]
    [InputControl(name = "weapon1", layout = "Button", bit = 9)]
    [InputControl(name = "weapon2", layout = "Button", bit = 10)]
    [InputControl(name = "weapon3", layout = "Button", bit = 11)]
    [InputControl(name = "emote", layout = "Button", bit = 12)]
    [InputControl(name = "graffiti", layout = "Button", bit = 13)]
    [InputControl(name = "sprint", layout = "Button", bit = 14)]
    [FieldOffset(8)] public uint buttons;
}

// Віртуальний пристрій для кнопок на екрані: гра читає його тими самими діями, що й клавіатуру чи геймпад
#if UNITY_EDITOR
[UnityEditor.InitializeOnLoad]
#endif
[Preserve, InputControlLayout(stateType = typeof(TouchPadState), displayName = "Touch controls")]
public class TouchPad : InputDevice
{
    static TouchPad()
    {
        InputSystem.RegisterLayout<TouchPad>();
    }

    // Сам виклик запускає статичний конструктор ще до першої сцени
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register() { }
}
