using UnityEngine;
using UnityEngine.InputSystem;

// Емоції: поки клавіша затиснута, відкрите колесо, а відпустив - персонаж танцює.
// Озброєного видно від третьої особи, камеру можна крутити довкола. Будь-яка дія перериває.
[RequireComponent(typeof(Pl_disguise), typeof(Pl_weapons), typeof(Pl_move))]
public class Pl_emote : MonoBehaviour
{
    private const float CameraHeight = 1.15f;
    private const float CameraDistance = 3.6f;
    private const float CameraInTime = 0.25f;
    private const float CameraOutTime = 0.12f;
    // Скільки мишею до краю колеса, пікселі
    private const float WheelReach = 90f;
    private const float WheelRadius = 250f;
    public const float ItemRadius = 82f;

    // Кожна з цих дій перериває емоцію
    private static readonly string[] Breakers =
    {
        "Jump", "Attack", "Aim", "Crouch", "Reload", "Interact", "Voice", "Disguise", "Ability", "Weapon1", "Weapon2", "Weapon3"
    };

    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private Pl_cameraMove look;

    private readonly InputAction[] breakers = new InputAction[Breakers.Length];
    private InputAction wheelAction;
    private InputAction moveAction;
    private InputAction lookAction;
    private Pl_disguise disguise;
    private Pl_weapons weapons;
    private Pl_move move;
    private Pl_vault vault;
    private Pl_ability ability;
    private Health health;
    private EmoteSound sound;
    private Vector2 pointer;
    private float elapsed;
    private float cameraWeight;
    private bool lockedWeapon;

    public Emote Current { get; private set; }
    public bool WheelOpen { get; private set; }
    // Вибрана в колесі емоція або -1
    public int Selected { get; private set; } = -1;
    public GameCatalog Catalog => weapons.Catalog;
    public bool MenuOpen => look.MenuOpen;
    // Камера ще не повернулася в очі
    public bool IsActive => Current != Emote.None || cameraWeight > 0f;
    public bool IsThirdPerson => cameraWeight > 0.5f;

    private void Awake()
    {
        disguise = GetComponent<Pl_disguise>();
        weapons = GetComponent<Pl_weapons>();
        move = GetComponent<Pl_move>();
        vault = GetComponent<Pl_vault>();
        ability = GetComponent<Pl_ability>();
        health = GetComponent<Health>();
        sound = EmoteSound.On(transform, true);
        wheelAction = inputActions.FindAction("Player/Emote", true);
        moveAction = inputActions.FindAction("Player/Move", true);
        lookAction = inputActions.FindAction("Player/Look", true);
        for (int i = 0; i < breakers.Length; i++) breakers[i] = inputActions.FindAction("Player/" + Breakers[i], true);
    }

    private void OnEnable()
    {
        wheelAction.Enable();
    }

    private void OnDisable()
    {
        wheelAction.Disable();
        CloseWheel();
    }

    private void Update()
    {
        if (health.IsDead) return;
        UpdateWheel();
        if (Current != Emote.None) UpdatePlaying();
        UpdateCamera();
    }

    // ---- Колесо ----

    private void UpdateWheel()
    {
        if (!WheelOpen)
        {
            if (wheelAction.WasPressedThisFrame() && look.HasControl && CanPlay) OpenWheel();
            return;
        }
        if (look.MenuOpen || move.Stunned)
        {
            CloseWheel();
            return;
        }
        // На екрані емоцію вибирають дотиком
        if (TouchInput.Enabled)
        {
            if (wheelAction.WasPressedThisFrame()) CloseWheel();
            return;
        }

        Vector2 input = lookAction.ReadValue<Vector2>();
        if (lookAction.activeControl?.device is Gamepad) pointer = input;
        else pointer = Vector2.ClampMagnitude(pointer + input / WheelReach, 1f);
        Selected = pointer.magnitude > 0.35f ? Nearest(new Vector2(pointer.x, -pointer.y)) : -1;

        if (wheelAction.IsPressed()) return;
        int chosen = Selected;
        CloseWheel();
        if (chosen >= 0) Play((Emote)(chosen + 1));
    }

    private void OpenWheel()
    {
        WheelOpen = look.WheelOpen = true;
        pointer = Vector2.zero;
        Selected = -1;
    }

    private void CloseWheel()
    {
        WheelOpen = look.WheelOpen = false;
        Selected = -1;
    }

    // point - у координатах GUI, де y росте вниз
    public void Tap(Vector2 point)
    {
        int count = Catalog.emotes.Length;
        int chosen = -1;
        for (int i = 0; i < count; i++)
            if (Vector2.Distance(point, ItemPlace(i, count)) < ItemRadius * Hud.Scale) chosen = i;
        CloseWheel();
        if (chosen >= 0) Play((Emote)(chosen + 1));
    }

    public static Vector2 ItemPlace(int index, int count)
    {
        return new Vector2(Screen.width, Screen.height) / 2f + Direction(index, count) * (WheelRadius * Hud.Scale);
    }

    private int Nearest(Vector2 direction)
    {
        int count = Catalog.emotes.Length;
        int best = 0;
        for (int i = 1; i < count; i++)
            if (Vector2.Dot(direction, Direction(i, count)) > Vector2.Dot(direction, Direction(best, count))) best = i;
        return best;
    }

    // Перша емоція вгорі, далі за годинниковою стрілкою
    private static Vector2 Direction(int index, int count)
    {
        float angle = index * 2f * Mathf.PI / count;
        return new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
    }

    // ---- Сама емоція ----

    private bool CanPlay => move.IsGrounded && !move.IsSliding && !move.Stunned && !vault.IsVaulting && !ability.IsActive
        && (disguise.IsAnimal || (disguise.IsArmed && (lockedWeapon || !weapons.Locked)));

    public void Play(Emote emote)
    {
        if (!CanPlay) return;
        Current = emote;
        elapsed = 0f;
        if (disguise.IsArmed)
        {
            lockedWeapon = weapons.Locked = true;
            look.HoldBody(true);
        }
        disguise.ShowEmote(emote);
        sound.Show(emote, Catalog, disguise.Animal);
    }

    private void UpdatePlaying()
    {
        elapsed += Time.deltaTime;
        float duration = Catalog.Find(Current).duration;
        bool finished = duration > 0f && elapsed >= duration;
        if (finished || Interrupted()) Stop();
    }

    private bool Interrupted()
    {
        if (!move.IsGrounded || move.Stunned) return true;
        // Клавіші, натиснуті в меню, стосуються меню
        if (look.MenuOpen) return false;
        if (moveAction.ReadValue<Vector2>().sqrMagnitude > 0.05f) return true;
        if (WheelOpen) return false;
        foreach (InputAction action in breakers)
            if (action.WasPressedThisFrame()) return true;
        return false;
    }

    private void Stop()
    {
        Current = Emote.None;
        look.HoldBody(false);
        disguise.ShowEmote(Emote.None);
        sound.Show(Emote.None, Catalog, null);
    }

    // Одразу, без повернення камери: гравця вбито
    public void Cancel()
    {
        CloseWheel();
        Stop();
        cameraWeight = 0f;
        ReleaseWeapon();
    }

    private void UpdateCamera()
    {
        if (!lockedWeapon) return;
        bool playing = Current != Emote.None;
        cameraWeight = Mathf.MoveTowards(cameraWeight, playing ? 1f : 0f, Time.deltaTime / (playing ? CameraInTime : CameraOutTime));
        disguise.ShowFromSide(cameraWeight, CameraHeight, CameraDistance);
        // Зброя з'являється, коли камера вже в очах
        if (!playing && cameraWeight <= 0f) ReleaseWeapon();
    }

    private void ReleaseWeapon()
    {
        if (!lockedWeapon) return;
        lockedWeapon = false;
        weapons.Locked = false;
    }
}
