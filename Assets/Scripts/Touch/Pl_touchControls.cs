using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

// Керування пальцями: ліворуч стік, праворуч погляд і кнопки. Малює їх Pl_touchHud.
[RequireComponent(typeof(Pl_disguise), typeof(Pl_weapons), typeof(Pl_life))]
public class Pl_touchControls : MonoBehaviour
{
    private enum Corner { Right, Bottom, Left }

    private class Finger
    {
        public int Id;
        // Номер кнопки або Stick чи Look
        public int Role;
        public Vector2 Last;
    }

    private const int Stick = -1;
    private const int Look = -2;
    public const int ButtonCount = (int)TouchButton.Pause + 1;

    // Відхилили стік далі за його край - гравець біжить
    private const float SprintReach = 1.2f;
    // Попасти пальцем важче, ніж мишею, тож кнопка ловить трохи ширше, ніж намальована
    private const float HitScale = 1.2f;
    // Стільки тримається присідання, натиснуте на бігу, щоб підкат устиг закінчитися
    private const float SlideHold = 0.9f;
    private const float StickRadius = 130f;

    [SerializeField] private Pl_cameraMove look;
    [SerializeField] private PauseMenu pause;
    [Tooltip("На скільки градусів повертає погляд рух пальця на всю висоту екрана")]
    [SerializeField] private float degreesPerScreen = 150f;

    private readonly List<Finger> fingers = new List<Finger>();
    private readonly bool[] down = new bool[ButtonCount];
    private Pl_move move;
    private Pl_disguise disguise;
    private Pl_weapons weapons;
    private Pl_life life;
    private Pl_emote emote;
    private TouchPad pad;
    private TouchPadState sent;
    private Vector2 stickOrigin;
    private Vector2 stickPosition;
    private bool aiming;
    private bool crouching;
    private float slideTimer;

    public bool Active => !look.MenuOpen && !look.CursorFree;
    public bool Sprinting { get; private set; }
    public bool StickHeld { get; private set; }
    public float StickSize => StickRadius * Hud.Scale;
    public Vector2 StickCenter => StickHeld
        ? stickOrigin
        : new Vector2(Hud.Area.x + 270f * Hud.Scale, Hud.Area.yMax - 270f * Hud.Scale);
    public Vector2 StickKnob => StickHeld
        ? StickCenter + Vector2.ClampMagnitude(stickPosition - stickOrigin, StickSize)
        : StickCenter;

    private void Awake()
    {
        move = GetComponent<Pl_move>();
        disguise = GetComponent<Pl_disguise>();
        weapons = GetComponent<Pl_weapons>();
        life = GetComponent<Pl_life>();
        emote = GetComponent<Pl_emote>();
        if (!TouchInput.Enabled) enabled = false;
    }

    private void OnEnable()
    {
        if (!TouchInput.Enabled) return;
        EnhancedTouchSupport.Enable();
        pad = InputSystem.AddDevice<TouchPad>();
        sent = default;
    }

    private void OnDisable()
    {
        if (pad == null) return;
        InputSystem.RemoveDevice(pad);
        pad = null;
        EnhancedTouchSupport.Disable();
        fingers.Clear();
    }

    // Мобільна система сама ховає гру, тоді гравець має побачити паузу
    private void OnApplicationPause(bool paused)
    {
        if (paused && pad != null) pause.Open();
    }

    public bool IsDown(TouchButton button) => down[(int)button];

    // Присідання та приціл на екрані перемикаються, щоб не тримати їх пальцем
    public bool IsOn(TouchButton button)
    {
        return (button == TouchButton.Aim && aiming) || (button == TouchButton.Crouch && crouching);
    }

    public bool IsVisible(TouchButton button)
    {
        if (button == TouchButton.Pause) return true;
        if (life.IsDead || button == TouchButton.Sprint) return false;
        switch (button)
        {
            case TouchButton.Aim:
            case TouchButton.Reload:
                return disguise.IsArmed && !weapons.Weapon.IsMelee;
            case TouchButton.Interact:
            case TouchButton.Voice:
                return disguise.IsAnimal;
            case TouchButton.Disguise:
                return disguise.IsArmed;
            default:
                return true;
        }
    }

    // Де кнопка на екрані (y росте вниз, як у GUI) та її радіус
    public Vector2 Place(TouchButton button, out float radius)
    {
        switch (button)
        {
            case TouchButton.Attack: return At(Corner.Right, 215f, 255f, 92f, out radius);
            case TouchButton.Jump: return At(Corner.Right, 82f, 100f, 64f, out radius);
            case TouchButton.Crouch: return At(Corner.Right, 262f, 82f, 58f, out radius);
            case TouchButton.Reload:
            case TouchButton.Interact: return At(Corner.Right, 398f, 150f, 56f, out radius);
            case TouchButton.Ability: return At(Corner.Right, 405f, 325f, 72f, out radius);
            case TouchButton.Aim:
            case TouchButton.Voice: return At(Corner.Right, 252f, 440f, 62f, out radius);
            case TouchButton.Disguise: return At(Corner.Right, 80f, 415f, 54f, out radius);
            case TouchButton.Weapon1: return At(Corner.Bottom, -115f, 108f, 46f, out radius);
            case TouchButton.Weapon2: return At(Corner.Bottom, 0f, 108f, 46f, out radius);
            case TouchButton.Weapon3: return At(Corner.Bottom, 115f, 108f, 46f, out radius);
            case TouchButton.Emote: return At(Corner.Left, 175f, 70f, 44f, out radius);
            case TouchButton.Graffiti: return At(Corner.Left, 280f, 70f, 44f, out radius);
            default: return At(Corner.Left, 70f, 70f, 44f, out radius);
        }
    }

    private static Vector2 At(Corner corner, float x, float y, float size, out float radius)
    {
        float scale = Hud.Scale;
        Rect area = Hud.Area;
        radius = size * scale;
        switch (corner)
        {
            case Corner.Right: return new Vector2(area.xMax - x * scale, area.yMax - y * scale);
            case Corner.Bottom: return new Vector2(area.center.x + x * scale, area.yMax - y * scale);
            default: return new Vector2(area.x + x * scale, area.y + y * scale);
        }
    }

    private void Update()
    {
        if (Active) ReadTouches();
        else fingers.Clear();
        if (!disguise.IsArmed || life.IsDead)
        {
            aiming = crouching = false;
            slideTimer = 0f;
        }
        slideTimer -= Time.deltaTime;
        Send();
    }

    private void ReadTouches()
    {
        fingers.RemoveAll(finger => !IsTouching(finger.Id));
        foreach (Touch touch in Touch.activeTouches)
        {
            var position = new Vector2(touch.screenPosition.x, Screen.height - touch.screenPosition.y);
            Finger finger = fingers.Find(known => known.Id == touch.touchId);
            if (finger == null)
            {
                // Пальці, що лежали на екрані ще з меню, пропускаємо
                if (touch.phase != TouchPhase.Began) continue;
                if (emote.WheelOpen)
                {
                    emote.Tap(position);
                    continue;
                }
                finger = new Finger { Id = touch.touchId, Role = FindRole(position), Last = position };
                fingers.Add(finger);
                if (finger.Role == Stick) stickOrigin = position;
                else if (finger.Role >= 0) Press((TouchButton)finger.Role);
            }

            if (finger.Role == Stick) stickPosition = position;
            // Кнопка пострілу теж крутить погляд: можна стріляти й вести ціль одним пальцем
            else if (finger.Role == Look || finger.Role == (int)TouchButton.Attack)
                look.TurnByTouch((position - finger.Last) * (degreesPerScreen / Screen.height));
            finger.Last = position;
        }
    }

    private static bool IsTouching(int id)
    {
        foreach (Touch touch in Touch.activeTouches)
            if (touch.touchId == id) return touch.inProgress;
        return false;
    }

    private int FindRole(Vector2 position)
    {
        for (int i = 0; i < ButtonCount; i++)
        {
            var button = (TouchButton)i;
            if (IsVisible(button) && Vector2.Distance(position, Place(button, out float radius)) < radius * HitScale)
                return i;
        }
        bool left = position.x < Hud.Area.x + Hud.Area.width * 0.42f;
        return left && !fingers.Exists(finger => finger.Role == Stick) ? Stick : Look;
    }

    private void Press(TouchButton button)
    {
        switch (button)
        {
            case TouchButton.Pause:
                pause.Open();
                break;
            case TouchButton.Aim:
                aiming = !aiming;
                break;
            case TouchButton.Weapon1:
            case TouchButton.Weapon2:
            case TouchButton.Weapon3:
                aiming = false;
                break;
            case TouchButton.Jump:
                crouching = false;
                break;
            case TouchButton.Crouch when disguise.IsArmed && !move.IsFlying:
                if (move.IsSprinting) slideTimer = SlideHold;
                else crouching = !crouching;
                break;
        }
    }

    private void Send()
    {
        var state = new TouchPadState();
        System.Array.Clear(down, 0, down.Length);
        bool wasSprinting = Sprinting;
        StickHeld = Sprinting = false;
        foreach (Finger finger in fingers)
        {
            if (finger.Role >= 0) down[finger.Role] = true;
            if (finger.Role != Stick) continue;
            StickHeld = true;
            Vector2 offset = (stickPosition - stickOrigin) / StickSize;
            state.move = Vector2.ClampMagnitude(new Vector2(offset.x, -offset.y), 1f);
            Sprinting = offset.magnitude > SprintReach;
        }
        if (Sprinting && !wasSprinting) crouching = false;

        for (int i = 0; i < (int)TouchButton.Sprint; i++)
            if (down[i]) state.buttons |= 1u << i;
        // Палець на кнопці лише перемикає приціл, а не тримає його
        Set(ref state, TouchButton.Aim, aiming);
        bool holdsCrouch = IsDown(TouchButton.Crouch) && (!disguise.IsArmed || move.IsFlying);
        Set(ref state, TouchButton.Crouch, holdsCrouch || crouching || slideTimer > 0f);
        Set(ref state, TouchButton.Sprint, Sprinting);

        if (state.buttons == sent.buttons && state.move == sent.move) return;
        sent = state;
        InputSystem.QueueStateEvent(pad, state);
    }

    private static void Set(ref TouchPadState state, TouchButton button, bool on)
    {
        uint bit = 1u << (int)button;
        if (on) state.buttons |= bit;
        else state.buttons &= ~bit;
    }
}
