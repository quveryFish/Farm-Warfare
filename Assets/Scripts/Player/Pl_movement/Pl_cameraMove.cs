using UnityEngine;
using UnityEngine.InputSystem;

// Погляд гравця: поворот, висота очей і FOV. Зі зброєю - від першої особи, у вигляді тварини - від третьої.
// Rigidbody гравця не обертається: якщо крутити його через transform,
// ламається інтерполяція і картинка смикається. Крутяться лише камера та модель.
public class Pl_cameraMove : MonoBehaviour
{
    // Скільки градусів дає один піксель миші при чутливості 1 (як у старого "Mouse X")
    private const float DegreesPerPixel = 0.05f;

    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private Pl_move playerMove;
    [SerializeField] private Transform model;

    [Header("Чутливість (множиться на налаштування гравця)")]
    [SerializeField] private float mouseSensitivity = 1f;
    [SerializeField] private float gamepadSensitivity = 180f;
    [SerializeField] private float maxPitch = 89f;

    [Header("FOV")]
    [SerializeField] private float sprintFovBonus = 8f;
    [SerializeField] private float slideFovBonus = 14f;
    [Tooltip("Під час пришвидшення здібністю")]
    [SerializeField] private float boostFovBonus = 14f;
    [SerializeField] private float fovSmoothTime = 0.12f;

    [Header("Висота очей")]
    [SerializeField] private float crouchSmoothTime = 0.07f;

    [Header("Перелізання")]
    [SerializeField] private float vaultTilt = 5f;

    [Header("Віддача")]
    [SerializeField] private float recoilSharpness = 30f;
    [Tooltip("Через скільки секунд після пострілу приціл починає повертатися")]
    [SerializeField] private float recoilRecoveryDelay = 0.12f;
    [SerializeField] private float recoilRecoverySpeed = 25f;

    // Віддача зберігається окремо від погляду: x - вбік, y - вгору
    private Vector2 recoil;
    private Vector2 recoilTarget;
    private float recoilTimer;
    private float aimProgress;
    private float aimFov;
    private float baseFov;

    private Pl_vault vault;
    private Camera cam;
    private InputAction lookAction;
    private float pitch;
    private float normalFov;
    private float userMouse;
    private float userGamepad;
    private float fovVelocity;
    private float standEyeHeight;
    private float eyeHeight;

    // Третя особа: 0 - камера в очах, 1 - позаду тварини
    private const float OrbitRadius = 0.2f;
    private readonly RaycastHit[] orbitHits = new RaycastHit[16];
    private float thirdPerson;
    private float orbitHeight;
    private float orbitDistance;
    private float shownDistance;
    private float eyeVelocity;
    private bool bodyHeld;
    private float heldYaw;

    // Горизонтальний напрямок погляду, відносно нього рухається гравець
    public float Yaw { get; private set; }
    // Нахил погляду разом із віддачею, додатний - униз
    public float Pitch { get; private set; }
    // Камера крутиться навколо цього місця, а не навколо гравця (його тіло після смерті)
    public Rigidbody Follow { get; set; }
    // Відкрите меню: курсор вільний, а кліки не захоплюють його назад
    public bool MenuOpen { get; private set; }
    // Після смерті курсор вибирає персонажа та зброю
    public bool CursorFree { get; private set; }
    // Миша вибирає емоцію, а погляд стоїть
    public bool WheelOpen { get; set; }
    // Куди повернуте тіло. Під час емоції камера крутиться довкола, а тіло стоїть
    public float BodyYaw => bodyHeld ? heldYaw : Yaw;
    // Чи керує гравець персонажем. На телефоні курсора немає, там вистачає закритого меню
    public bool HasControl => !MenuOpen && !CursorFree && !WheelOpen && (TouchInput.Enabled || Cursor.lockState == CursorLockMode.Locked);

    private void Awake()
    {
        cam = GetComponent<Camera>();
        vault = playerMove.GetComponent<Pl_vault>();
        ApplySettings();
        baseFov = normalFov;
        standEyeHeight = eyeHeight = transform.localPosition.y;
        Yaw = transform.eulerAngles.y;
        lookAction = inputActions.FindAction("Player/Look", true);
    }

    private void OnEnable()
    {
        lookAction.Enable();
        GameSettings.Changed += ApplySettings;
        SetCursorLocked(true);
    }

    private void OnDisable()
    {
        lookAction.Disable();
        GameSettings.Changed -= ApplySettings;
        SetCursorLocked(false);
    }

    private void ApplySettings()
    {
        normalFov = GameSettings.FieldOfView;
        userMouse = GameSettings.MouseSensitivity;
        userGamepad = GameSettings.GamepadSensitivity;
    }

    private void Update()
    {
        UpdateCursor();
        if (HasControl) UpdateLook();
        UpdateRecoil();
        ApplyRotation();
        UpdatePosition();
        UpdateFov();
    }

    public void AddRecoil(float up, float side)
    {
        recoilTarget += new Vector2(side, up);
        recoilTimer = recoilRecoveryDelay;
    }

    public void SetAim(float progress, float fov)
    {
        aimProgress = progress;
        aimFov = fov;
    }

    // height - на якій висоті над землею центр обертання камери
    public void SetThirdPerson(float weight, float height, float distance)
    {
        thirdPerson = weight;
        orbitHeight = height;
        orbitDistance = distance;
    }

    public void SetMenuOpen(bool open)
    {
        MenuOpen = open;
        SetCursorLocked(!open && !CursorFree);
    }

    public void SetCursorFree(bool free)
    {
        if (CursorFree == free) return;
        CursorFree = free;
        SetCursorLocked(!free && !MenuOpen);
    }

    public void HoldBody(bool hold)
    {
        if (hold && !bodyHeld) heldYaw = Yaw;
        bodyHeld = hold;
    }

    private void UpdateLook()
    {
        Vector2 look = lookAction.ReadValue<Vector2>();

        // Миша дає зсув за кадр, а стік - швидкість, тому лише стік множимо на час
        bool isGamepad = lookAction.activeControl?.device is Gamepad;
        look *= isGamepad
            ? gamepadSensitivity * userGamepad * Time.deltaTime
            : mouseSensitivity * userMouse * DegreesPerPixel;
        Turn(look);
    }

    // degrees: x - праворуч, y - вниз
    public void TurnByTouch(Vector2 degrees)
    {
        Turn(new Vector2(degrees.x, -degrees.y) * GameSettings.TouchSensitivity);
    }

    private void Turn(Vector2 look)
    {
        // У прицілі чутливість падає разом із FOV, щоб рух на екрані був такий самий
        float zoom = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad)
            / Mathf.Tan(normalFov * 0.5f * Mathf.Deg2Rad);
        look *= Mathf.Lerp(1f, zoom, aimProgress);

        // Коли гравець тягне мишу вниз, він гасить віддачу, а не опускає погляд
        if (look.y < 0f && recoilTarget.y > 0f)
        {
            float used = Mathf.Min(-look.y, recoilTarget.y);
            recoilTarget.y -= used;
            recoil.y -= used;
            look.y += used;
        }

        Yaw = Mathf.Repeat(Yaw + look.x, 360f);
        pitch = Mathf.Clamp(pitch - look.y, -maxPitch, maxPitch);
    }

    private void UpdateRecoil()
    {
        float dt = Time.deltaTime;
        recoilTimer -= dt;
        if (recoilTimer <= 0f)
            recoilTarget = Vector2.MoveTowards(recoilTarget, Vector2.zero, recoilRecoverySpeed * dt);
        recoil = Vector2.Lerp(recoil, recoilTarget, 1f - Mathf.Exp(-recoilSharpness * dt));
    }

    private void ApplyRotation()
    {
        // Легкий нахил голови під час перелізання
        float roll = vault.IsVaulting ? Mathf.Sin(vault.Progress * Mathf.PI) * vaultTilt : 0f;
        Pitch = Mathf.Clamp(pitch - recoil.y, -maxPitch, maxPitch);
        transform.localRotation = Quaternion.Euler(Pitch, Yaw + recoil.x, roll);
        model.localRotation = Quaternion.Euler(0f, BodyYaw, 0f);
    }

    private void UpdatePosition()
    {
        float target = standEyeHeight - playerMove.CrouchOffset;
        eyeHeight = Mathf.SmoothDamp(eyeHeight, target, ref eyeVelocity, crouchSmoothTime);
        Vector3 position = Vector3.up * eyeHeight;

        if (thirdPerson > 0f)
        {
            Vector3 pivot = Vector3.up * (playerMove.FeetHeight + orbitHeight * playerMove.Size);
            if (Follow != null)
            {
                Vector3 middle = Follow.transform.TransformPoint(Follow.centerOfMass);
                pivot = transform.parent.InverseTransformPoint(middle) + Vector3.up * orbitHeight;
            }
            Vector3 back = transform.localRotation * Vector3.back;
            float free = FreeDistance(transform.parent.TransformPoint(pivot), back);
            // До стіни камера під'їжджає одразу, а назад відходить плавно
            shownDistance = Mathf.Min(free, Mathf.MoveTowards(shownDistance, orbitDistance, 6f * Time.deltaTime));
            position = Vector3.Lerp(position, pivot + back * shownDistance, thirdPerson);
        }
        transform.localPosition = position;
    }

    private float FreeDistance(Vector3 pivot, Vector3 direction)
    {
        float free = orbitDistance;
        int count = Physics.SphereCastNonAlloc(pivot, OrbitRadius, direction, orbitHits, orbitDistance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            // Тварини, що пробігають повз, камеру не смикають
            if (orbitHits[i].rigidbody == null && orbitHits[i].distance > 0f) free = Mathf.Min(free, orbitHits[i].distance);
        }
        return free;
    }

    private void UpdateFov()
    {
        float bonus = 0f;
        if (playerMove.IsSliding) bonus = slideFovBonus;
        else if (playerMove.IsSprinting) bonus = sprintFovBonus;
        if (playerMove.Boost > 1f) bonus += boostFovBonus;

        baseFov = Mathf.SmoothDamp(baseFov, normalFov + bonus, ref fovVelocity, fovSmoothTime);
        cam.fieldOfView = Mathf.Lerp(baseFov, aimFov, aimProgress);
    }

    // Клік у вікно гри захоплює курсор. Esc відкриває PauseMenu, а воно курсор відпускає
    private void UpdateCursor()
    {
        if (MenuOpen || CursorFree || TouchInput.Enabled) return;
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            SetCursorLocked(true);
    }

    private static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
