using UnityEngine;
using UnityEngine.InputSystem;

// Маскування: гравець починає звичайною твариною, а зі зброєю стає на дві лапи.
// Постріл або клавіша зброї - дістати зброю. Назад у тварину можна,
// лише якщо якийсь час не стріляти.
[RequireComponent(typeof(Pl_move), typeof(Pl_vault), typeof(Pl_weapons))]
public class Pl_disguise : MonoBehaviour
{
    private enum Form { Animal, Rising, Armed, Hiding }

    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private Pl_cameraMove look;
    [Tooltip("Сюди стає модель зі зброєю. Повертається разом із поглядом")]
    [SerializeField] private Transform armedPlace;

    [SerializeField] private float riseTime = 0.5f;
    [SerializeField] private float hideTime = 0.6f;
    [Tooltip("Скільки секунд після останньої атаки не можна знову стати твариною")]
    [SerializeField] private float hideDelay = 5f;

    private Pl_move move;
    private Pl_vault vault;
    private Pl_weapons weapons;
    private Rigidbody rb;
    private AnimalModel animal;
    private CharacterModel standing;
    // Увімкнений, коли камера в очах: власник не бачить своєї моделі, а інші бачать
    private ViewerFilter standingFilter;
    private int heldSlot;

    private InputAction moveAction;
    private InputAction jumpAction;
    private InputAction attackAction;
    private InputAction eatAction;
    private InputAction lieAction;
    private InputAction voiceAction;
    private InputAction hideAction;
    private readonly InputAction[] slotActions = new InputAction[PlayerChoice.WeaponSlots];

    private Form form;
    private float progress;
    private int nextSlot;
    private bool lying;
    private Quaternion heading;
    private Vector3 slope = Vector3.up;
    private bool wasActive;
    // Наскільки зменшилась модель. Плавно наздоганяє Pl_move.Size
    private float size = 1f;

    public bool IsAnimal => form == Form.Animal;
    public bool IsArmed => form == Form.Armed;
    public AnimalModel Animal => animal;
    public int HeldSlot => heldSlot;
    // 0 - тварина, 1 - озброєний, між ними перетворення
    public float Rise => form == Form.Animal ? 0f : form == Form.Armed ? 1f : Mathf.Clamp01(form == Form.Rising ? progress : 1f - progress);
    // На якій висоті морда тварини, звідти вилітають її здібності
    public float MouthHeight => animal.cameraHeight * 0.75f;
    // Скільки ще чекати, перш ніж знову стати твариною
    public float HideCooldown => Mathf.Max(0f, hideDelay - (Time.time - weapons.LastAttackTime));

    private void Awake()
    {
        move = GetComponent<Pl_move>();
        vault = GetComponent<Pl_vault>();
        weapons = GetComponent<Pl_weapons>();
        rb = GetComponent<Rigidbody>();

        moveAction = inputActions.FindAction("Player/Move", true);
        jumpAction = inputActions.FindAction("Player/Jump", true);
        attackAction = inputActions.FindAction("Player/Attack", true);
        eatAction = inputActions.FindAction("Player/Interact", true);
        lieAction = inputActions.FindAction("Player/Crouch", true);
        voiceAction = inputActions.FindAction("Player/Voice", true);
        hideAction = inputActions.FindAction("Player/Disguise", true);
        for (int i = 0; i < slotActions.Length; i++)
            slotActions[i] = inputActions.FindAction("Player/Weapon" + (i + 1), true);
    }

    private void OnEnable()
    {
        eatAction.Enable();
        voiceAction.Enable();
        hideAction.Enable();
    }

    private void OnDisable()
    {
        eatAction.Disable();
        voiceAction.Disable();
        hideAction.Disable();
    }

    private void Start()
    {
        CreateModels();
        weapons.Holster();
        BecomeAnimal();
    }

    // Нове життя може бути іншою твариною
    public void LoadChoice()
    {
        Destroy(animal.gameObject);
        Destroy(standing.gameObject);
        size = 1f;
        heldSlot = 0;
        CreateModels();
    }

    private void CreateModels()
    {
        CharacterData character = weapons.Character;
        animal = Instantiate(character.animal, transform);
        animal.SetSolid(false);
        standing = Instantiate(character.model, armedPlace);
        standingFilter = ViewerFilter.Add(standing.gameObject, look.GetComponent<Camera>(), false);
        Vector3 feet = Vector3.up * move.FeetHeight;
        animal.transform.localPosition = standing.transform.localPosition = feet;
    }

    private void Update()
    {
        // Клік, який лише захопив курсор, не має видати гравця
        bool active = look.HasControl && !move.Stunned;
        bool ready = active && wasActive;
        wasActive = active;
        MoveStanding();

        switch (form)
        {
            case Form.Animal:
                UpdateAnimal(ready);
                break;
            case Form.Rising:
                progress += Time.deltaTime / riseTime;
                ShowTransition(progress);
                if (progress >= 1f) BecomeArmed();
                break;
            case Form.Armed:
                if (weapons.CurrentSlot != heldSlot) Hold(weapons.CurrentSlot);
                if (ready && !weapons.Locked && hideAction.WasPressedThisFrame() && CanHide()) StartHiding();
                break;
            case Form.Hiding:
                progress += Time.deltaTime / hideTime;
                ShowTransition(1f - progress);
                if (progress >= 1f) BecomeAnimal();
                break;
        }
        ApplySize();
    }

    private void ApplySize()
    {
        size = Mathf.MoveTowards(size, move.Size, Time.deltaTime * 3f);
        animal.transform.localScale = Vector3.one * size;
        // Під час перетворення розмір дає PoseTransition
        if (form == Form.Animal || form == Form.Armed) standing.transform.localScale = Vector3.one * size;
    }

    // Їжак у клубку: моделі ховаємо, а дивимось на клубок збоку
    public void SetCurled(bool curled)
    {
        foreach (Renderer part in animal.GetComponentsInChildren<Renderer>(true)) part.forceRenderingOff = curled;
        foreach (Renderer part in standing.GetComponentsInChildren<Renderer>(true)) part.forceRenderingOff = curled;
        if (curled) look.SetThirdPerson(1f, 0.75f, 3f);
        else if (IsArmed) look.SetThirdPerson(0f, animal.cameraHeight, animal.cameraDistance);
        else look.SetThirdPerson(1f, animal.cameraHeight, animal.cameraDistance);
    }

    public void ShowEmote(Emote emote)
    {
        animal.Emote = IsAnimal ? emote : Emote.None;
        standing.Emote = IsArmed ? emote : Emote.None;
    }

    // Озброєний дивиться на себе збоку: weight - наскільки камера вже відлетіла від очей
    public void ShowFromSide(float weight, float height, float distance)
    {
        standingFilter.enabled = weight < 0.4f;
        look.SetThirdPerson(Mathf.SmoothStep(0f, 1f, weight), height, distance);
    }

    private void UpdateAnimal(bool ready)
    {
        for (int i = 0; ready && !weapons.Locked && i < slotActions.Length; i++)
        {
            if (!slotActions[i].WasPressedThisFrame()) continue;
            StartRising(i);
            return;
        }
        if (ready && !weapons.Locked && attackAction.WasPressedThisFrame())
        {
            StartRising(weapons.CurrentSlot);
            return;
        }

        if (ready && voiceAction.WasPressedThisFrame()) animal.Say();
        if (ready && lieAction.WasPressedThisFrame()) lying = !lying;
        // Рух чи стрибок піднімає тварину
        bool wantsMove = ready && (moveAction.ReadValue<Vector2>().sqrMagnitude > 0.05f || jumpAction.WasPressedThisFrame());
        if (wantsMove || !move.IsGrounded) lying = false;

        animal.Lying = lying;
        animal.Eating = ready && !lying && move.IsGrounded && eatAction.IsPressed();
        animal.Airborne = !move.IsGrounded;
        move.Rooted = animal.Eating || lying;

        Vector3 velocity = rb.linearVelocity;
        velocity.y = 0f;
        animal.Speed = velocity.magnitude;
        if (animal.Speed > 0.15f) heading = animal.Turn(heading, velocity, Time.deltaTime);
        // На схилі тварина стоїть усіма лапами на землі
        slope = Vector3.Slerp(slope, move.GroundNormal, 1f - Mathf.Exp(-12f * Time.deltaTime));
        animal.transform.localRotation = Quaternion.FromToRotation(Vector3.up, slope) * heading;
    }

    // Передає моделі зі зброєю, як рухається гравець
    private void MoveStanding()
    {
        Quaternion toLook = Quaternion.Euler(0f, -look.BodyYaw, 0f);
        standing.Velocity = toLook * rb.linearVelocity;
        standing.GroundNormal = toLook * move.GroundNormal;
        standing.Airborne = !move.IsGrounded && !vault.IsVaulting;
        standing.Sliding = move.IsSliding;
        standing.Crouching = form == Form.Armed && !vault.IsVaulting && move.IsCrouching;
        standing.Sprinting = form == Form.Armed && move.IsSprinting;
        standing.Aim = weapons.AimProgress;
        standing.Pitch = form == Form.Armed && standing.Emote == Emote.None ? look.Pitch : 0f;
        standing.Vault = vault.IsVaulting ? vault.Progress : -1f;
        standing.VaultHand = vault.HandPoint;
    }

    // Гравця вбито: замість моделі лишається тіло, яким керує фізика
    public Ragdoll Die()
    {
        Ragdoll body = standing.gameObject.activeSelf ? standing.MakeRagdoll() : animal.MakeRagdoll();
        weapons.Holster();
        standing.gameObject.SetActive(false);
        animal.gameObject.SetActive(false);
        enabled = false;
        return body;
    }

    public void Revive()
    {
        enabled = true;
        lying = false;
        BecomeAnimal();
    }

    private bool CanHide()
    {
        return HideCooldown <= 0f && move.IsGrounded && !move.IsSliding && !vault.IsVaulting;
    }

    private void StartRising(int slot)
    {
        form = Form.Rising;
        progress = 0f;
        nextSlot = slot = weapons.Allowed(slot);
        lying = false;
        animal.Lying = animal.Eating = animal.Airborne = false;
        animal.Speed = 0f;
        move.Rooted = false;
        move.AnimalForm = false;
        standing.gameObject.SetActive(true);
        Hold(slot);
        ShowTransition(0f);
    }

    private void Hold(int slot)
    {
        heldSlot = slot;
        standing.Hold(weapons.SlotWeapon(slot), weapons.SlotMods(slot));
        standingFilter.Refresh();
    }

    private void StartHiding()
    {
        form = Form.Hiding;
        progress = 0f;
        weapons.Holster();
        animal.transform.localRotation = Quaternion.Euler(0f, look.Yaw, 0f);
        ShowTransition(1f);
    }

    private void BecomeAnimal()
    {
        form = Form.Animal;
        animal.gameObject.SetActive(true);
        heading = Quaternion.Euler(0f, look.Yaw, 0f);
        slope = Vector3.up;
        animal.transform.localRotation = heading;
        animal.Rear = 0f;
        standing.gameObject.SetActive(false);
        move.AnimalForm = true;
        move.SetAnimalSpeed(animal.walkSpeed, animal.runSpeed);
        look.SetThirdPerson(1f, animal.cameraHeight, animal.cameraDistance);
    }

    private void BecomeArmed()
    {
        form = Form.Armed;
        ShowTransition(1f);
        weapons.Draw(weapons.Allowed(nextSlot));
    }

    // 0 - тварина, 1 - озброєний. Посередині тварина на задніх лапах змінюється на модель зі зброєю,
    // а камера залітає їй в очі
    private void ShowTransition(float t)
    {
        t = Mathf.Clamp01(t);
        PoseTransition(animal, standing, t, size);
        float zoom = Mathf.SmoothStep(0f, 1f, (t - 0.55f) / 0.45f);
        // Поблизу очей модель лише заважала б
        standingFilter.enabled = zoom >= 0.6f;
        look.SetThirdPerson(1f - zoom, animal.cameraHeight, animal.cameraDistance);
    }

    // Самі моделі без камери: так само перетворюються й інші гравці в мережевій грі
    public static void PoseTransition(AnimalModel animal, CharacterModel standing, float t, float size)
    {
        const float swap = 0.45f;
        animal.gameObject.SetActive(t < swap);
        animal.Rear = Mathf.SmoothStep(0f, 1f, t / swap);
        standing.gameObject.SetActive(t >= swap);
        standing.transform.localScale = Vector3.one * (size * Mathf.Lerp(0.65f, 1f, Mathf.SmoothStep(0f, 1f, (t - swap) / (0.75f - swap))));
    }
}
