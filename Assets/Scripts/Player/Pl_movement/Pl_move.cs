using UnityEngine;
using UnityEngine.InputSystem;

// Рух гравця: ходьба, біг, стрибок, присідання, ковзання.
// Кнопки читаються в Update, а вся фізика рахується у FixedUpdate.
[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider), typeof(Pl_vault))]
public class Pl_move : MonoBehaviour
{
    // Після стрибка земля ще поруч, тож якийсь час її не шукаємо
    private const float JumpGroundIgnoreTime = 0.12f;
    private const float GroundProbeDistance = 0.15f;

    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private Pl_cameraMove look;

    [Header("Швидкість")]
    [SerializeField] private float moveSpeed = 6f;
    [SerializeField] private float sprintMultiplier = 1.5f;
    [SerializeField] private float crouchSpeed = 2.5f;

    [Header("Розгін")]
    [SerializeField] private float groundAcceleration = 70f;
    [SerializeField] private float groundDeceleration = 60f;
    [SerializeField] private float airAcceleration = 22f;
    [Tooltip("Як швидко в повітрі губиться швидкість, вища за звичайну (після ковзання)")]
    [SerializeField] private float airDrag = 3f;

    [Header("Стрибок")]
    [SerializeField] private float jumpHeight = 1.6f;
    [SerializeField] private float riseGravity = 20f;
    [SerializeField] private float fallGravity = 28f;
    [SerializeField] private float maxFallSpeed = 40f;
    [Tooltip("Скільки часу ще можна стрибнути, коли вже зійшов з краю")]
    [SerializeField] private float coyoteTime = 0.1f;
    [Tooltip("Стрибок, натиснутий трохи до приземлення, все одно спрацює")]
    [SerializeField] private float jumpBufferTime = 0.12f;

    [Header("Присідання і ковзання")]
    [SerializeField] private float crouchHeight = 1f;
    [SerializeField] private float slideSpeed = 12f;
    [SerializeField] private float slideDuration = 0.8f;
    [SerializeField] private float slideCooldown = 0.4f;
    [Tooltip("Наскільки спуск розганяє ковзання")]
    [SerializeField] private float slideSlopeAcceleration = 45f;
    [SerializeField] private float maxSlideSpeed = 18f;

    [Header("У вигляді тварини")]
    [SerializeField] private float animalAcceleration = 10f;
    [SerializeField] private float animalJumpHeight = 0.6f;

    [Header("Політ")]
    [SerializeField] private float flyAcceleration = 22f;
    [SerializeField] private float flyClimbSpeed = 5f;

    [Header("Поверхня")]
    [SerializeField] private float maxSlopeAngle = 50f;
    [SerializeField] private LayerMask groundMask = Physics.DefaultRaycastLayers;
    [Tooltip("Нижче цієї висоти гравець повертається на старт")]
    [SerializeField] private float respawnBelowY = -20f;

    private Rigidbody rb;
    private CapsuleCollider capsule;
    private Pl_vault vault;
    private InputAction moveAction;
    private InputAction jumpAction;
    private InputAction sprintAction;
    private InputAction crouchAction;

    private Vector2 moveInput;
    private bool sprintToggled;
    private bool sprintByToggle;
    private bool crouchHeld;
    private bool jumpHeld;
    private float flySpeed;
    private float jumpBufferTimer;
    private float slideBufferTimer;

    private Vector3 groundNormal = Vector3.up;
    private float groundGap;
    private float coyoteTimer;
    private float ignoreGroundTimer;

    private Vector3 slideDirection;
    private float currentSlideSpeed;
    private float slideCooldownTimer;

    private bool animalForm;
    private float animalWalkSpeed;
    private float animalRunSpeed;

    private Vector3 dash;

    private float standHeight;
    private float standRadius;
    private Vector3 standCenter;
    private Vector3 spawnPosition;
    private float size = 1f;

    public bool IsGrounded { get; private set; }
    public Vector3 GroundNormal => groundNormal;
    public bool IsCrouching { get; private set; }
    public bool IsSliding { get; private set; }
    // Керує зброя: важка сповільнює, а прицілювання не дає бігти
    public bool SprintBlocked { get; set; }
    public float SpeedMultiplier { get; set; } = 1f;
    // Пришвидшення від здібності, окремо від SpeedMultiplier зброї
    public float Boost { get; set; } = 1f;
    public bool Stunned { get; set; }
    public bool IsFlying { get; private set; }
    public bool IsDashing => dash != Vector3.zero;

    // У скільки разів гравець менший за звичайного
    public float Size
    {
        get => size;
        set
        {
            size = value;
            // Над головою може не бути місця, тож виростає пригнувшись, а далі UpdateCrouch сам підніме
            SetCrouch(true);
        }
    }
    // Кит надто важкий, щоб бігати
    public bool CanSprint { get; set; } = true;
    public bool IsSprinting => sprintToggled && !SprintBlocked && !IsCrouching && !IsSliding && moveInput.y > 0.1f;

    // Вигляд тварини: капсула низька, ходимо повільно, без перелізання та ковзання. Керує Pl_disguise
    public bool AnimalForm
    {
        get => animalForm;
        set
        {
            animalForm = value;
            sprintToggled = false;
        }
    }
    // Тварина їсть або лежить, тому стоїть на місці
    public bool Rooted { get; set; }
    // Висота підошов відносно центру гравця
    public float FeetHeight => standCenter.y - standHeight / 2f;

    // Наскільки капсула зараз нижча за повний зріст
    public float CrouchOffset => standHeight - capsule.height;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        capsule = GetComponent<CapsuleCollider>();
        vault = GetComponent<Pl_vault>();

        // Гравітацію рахуємо самі: вона різна на підйомі та падінні
        rb.useGravity = false;
        rb.freezeRotation = true;

        // Без тертя гравець не липне до стін у стрибку
        capsule.material = new PhysicsMaterial("Player")
        {
            dynamicFriction = 0f,
            staticFriction = 0f,
            bounciness = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum,
            bounceCombine = PhysicsMaterialCombine.Minimum
        };

        standHeight = capsule.height;
        standRadius = capsule.radius;
        standCenter = capsule.center;
        spawnPosition = rb.position;

        moveAction = inputActions.FindAction("Player/Move", true);
        jumpAction = inputActions.FindAction("Player/Jump", true);
        sprintAction = inputActions.FindAction("Player/Sprint", true);
        crouchAction = inputActions.FindAction("Player/Crouch", true);
    }

    public void StartFlight(float speed, float lift)
    {
        StopSlide();
        IsFlying = true;
        flySpeed = speed;
        IsGrounded = false;
        Rooted = false;
        ignoreGroundTimer = JumpGroundIgnoreTime;
        Vector3 velocity = rb.linearVelocity;
        velocity.y = lift;
        rb.linearVelocity = velocity;
    }

    public void StopFlight()
    {
        IsFlying = false;
    }

    // Ривок, яким не можна керувати
    public void StartDash(Vector3 velocity)
    {
        StopSlide();
        Rooted = false;
        dash = velocity;
    }

    public void StopDash()
    {
        if (!IsDashing) return;
        dash = Vector3.zero;
        Vector3 velocity = rb.linearVelocity;
        Vector3 flat = Vector3.ClampMagnitude(new Vector3(velocity.x, 0f, velocity.z), moveSpeed);
        rb.linearVelocity = new Vector3(flat.x, Mathf.Min(velocity.y, 0f), flat.z);
    }

    public void Push(Vector3 velocity)
    {
        // Інакше земля одразу притягне назад
        if (velocity.y > 0f)
        {
            IsGrounded = false;
            coyoteTimer = 0f;
            ignoreGroundTimer = JumpGroundIgnoreTime;
        }
        rb.linearVelocity += velocity;
    }

    public void Teleport(Vector3 feet)
    {
        StopSlide();
        IsGrounded = false;
        transform.position = rb.position = feet + Vector3.down * FeetHeight;
        rb.linearVelocity = Vector3.zero;
    }

    public void SetAnimalSpeed(float walk, float run)
    {
        animalWalkSpeed = walk;
        animalRunSpeed = run;
    }

    private void ApplySettings()
    {
        // На екрані біг вмикає сам стік
        bool toggle = GameSettings.SprintToggle && !TouchInput.Enabled;
        if (sprintByToggle != toggle) sprintToggled = false;
        sprintByToggle = toggle;
    }

    private void OnEnable()
    {
        ApplySettings();
        GameSettings.Changed += ApplySettings;
        moveAction.Enable();
        jumpAction.Enable();
        sprintAction.Enable();
        crouchAction.Enable();
    }

    private void OnDisable()
    {
        GameSettings.Changed -= ApplySettings;
        moveAction.Disable();
        jumpAction.Disable();
        sprintAction.Disable();
        crouchAction.Disable();
    }

    private void Update()
    {
        jumpBufferTimer -= Time.deltaTime;
        slideBufferTimer -= Time.deltaTime;
        if (look.MenuOpen || Stunned)
        {
            moveInput = Vector2.zero;
            crouchHeld = jumpHeld = false;
            return;
        }

        moveInput = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
        crouchHeld = crouchAction.IsPressed();
        jumpHeld = jumpAction.IsPressed();

        if (!sprintByToggle) sprintToggled = sprintAction.IsPressed();
        else if (sprintAction.WasPressedThisFrame()) sprintToggled = !sprintToggled;

        if (!CanSprint) sprintToggled = false;

        // Натискання запам'ятовуємо, щоб FixedUpdate його не пропустив
        if (jumpAction.WasPressedThisFrame()) jumpBufferTimer = jumpBufferTime;
        if (crouchAction.WasPressedThisFrame()) slideBufferTimer = 0.2f;
        if (Rooted) moveInput = Vector2.zero;
    }

    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        coyoteTimer -= dt;
        ignoreGroundTimer -= dt;
        slideCooldownTimer -= dt;

        if (vault.IsVaulting)
        {
            vault.Tick(dt);
            return;
        }

        if (rb.position.y < respawnBelowY)
        {
            Respawn(spawnPosition);
            return;
        }

        if (IsFlying)
        {
            UpdateCrouch();
            Fly(dt);
            return;
        }

        if (IsDashing)
        {
            UpdateCrouch();
            Dash(dt);
            return;
        }

        bool wasGrounded = IsGrounded;
        IsGrounded = ignoreGroundTimer <= 0f && CheckGround();
        if (IsGrounded) coyoteTimer = coyoteTime;

        Vector3 wishDirection = Quaternion.Euler(0f, look.Yaw, 0f)
            * new Vector3(moveInput.x, 0f, moveInput.y);
        Vector3 velocity = rb.linearVelocity;

        // Приземлення: гасимо падіння, щоб схил не перетворив його на ривок
        if (IsGrounded && !wasGrounded) velocity.y = 0f;

        UpdateSlideState(velocity, wishDirection);
        UpdateCrouch();

        if (TryVault()) return;

        if (IsSliding) velocity = SlideVelocity(dt);
        else if (IsGrounded) velocity = GroundVelocity(velocity, wishDirection, dt);
        else velocity = AirVelocity(velocity, wishDirection, dt);

        if (jumpBufferTimer > 0f && coyoteTimer > 0f && (AnimalForm || CanStand()))
        {
            velocity.y = Mathf.Sqrt(2f * riseGravity * (AnimalForm ? animalJumpHeight : jumpHeight));
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
            ignoreGroundTimer = JumpGroundIgnoreTime;
            IsGrounded = false;
            StopSlide();
        }

        // Притискаємо до землі, щоб не підлітати на спусках і стиках
        if (IsGrounded && groundGap > 0.01f)
            velocity += Vector3.down * Mathf.Min(groundGap / dt, 6f);

        rb.linearVelocity = velocity;
    }

    // Летимо туди, куди дивимось. Пробіл підіймає, присідання опускає, без клавіш висимо на місці
    private void Fly(float dt)
    {
        IsGrounded = false;
        groundNormal = Vector3.up;
        vault.PromptVisible = false;
        Vector3 target = Quaternion.Euler(look.Pitch, look.Yaw, 0f) * new Vector3(moveInput.x, 0f, moveInput.y) * flySpeed;
        if (jumpHeld) target.y += flyClimbSpeed;
        if (crouchHeld) target.y -= flyClimbSpeed;
        rb.linearVelocity = Vector3.MoveTowards(rb.linearVelocity, target, flyAcceleration * dt);
        jumpBufferTimer = 0f;
    }

    private void Dash(float dt)
    {
        IsGrounded = CheckGround();
        vault.PromptVisible = false;
        float fall = Mathf.Min(rb.linearVelocity.y, 0f) - fallGravity * dt;
        rb.linearVelocity = IsGrounded ? AlongGround(dash) * dash.magnitude : dash + Vector3.up * fall;
        jumpBufferTimer = 0f;
    }

    // Біля перешкоди пробіл перелазить через неї, а не стрибає
    private bool TryVault()
    {
        Vector3 lookDirection = Quaternion.Euler(0f, look.Yaw, 0f) * Vector3.forward;
        bool allowed = !AnimalForm && IsGrounded && !IsSliding && moveInput.y > -0.1f;
        Vector3 end = default;
        float crest = 0f;
        bool found = allowed && vault.FindVault(lookDirection, crouchHeight * Size, out end, out crest);
        vault.PromptVisible = found;
        if (!found || jumpBufferTimer <= 0f) return false;

        jumpBufferTimer = 0f;
        coyoteTimer = 0f;
        IsGrounded = false;
        // Перелазимо пригнувшись, тому проходимо й у вікна. Потім UpdateCrouch сам підніме
        SetCrouch(true);
        vault.Begin(end, crest);
        return true;
    }

    private Vector3 GroundVelocity(Vector3 velocity, Vector3 wishDirection, float dt)
    {
        float speed = moveSpeed;
        if (AnimalForm) speed = AnimalSpeed;
        else if (IsCrouching) speed = crouchSpeed;
        else if (IsSprinting) speed = moveSpeed * sprintMultiplier;
        speed *= SpeedMultiplier * Boost;

        // Рухаємось уздовж поверхні, тому на схилі швидкість та сама
        Vector3 current = Vector3.ProjectOnPlane(velocity, groundNormal);
        Vector3 target = AlongGround(wishDirection) * (speed * wishDirection.magnitude);
        float rate = moveInput.sqrMagnitude > 0.01f ? groundAcceleration : groundDeceleration;
        // Пришвидшена тварина має встигнути розігнатися
        if (AnimalForm) rate = animalAcceleration * Boost * Boost;
        return Vector3.MoveTowards(current, target, rate * dt);
    }

    private float AnimalSpeed => sprintToggled ? animalRunSpeed : animalWalkSpeed;

    private Vector3 AirVelocity(Vector3 velocity, Vector3 wishDirection, float dt)
    {
        Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);

        // Без натиснутих клавіш інерція зберігається
        if (moveInput.sqrMagnitude > 0.01f)
        {
            float speed = IsSprinting ? moveSpeed * sprintMultiplier : moveSpeed;
            if (AnimalForm) speed = AnimalSpeed;
            speed = Mathf.Max(speed * SpeedMultiplier * Boost, horizontal.magnitude - airDrag * dt);
            horizontal = Vector3.MoveTowards(horizontal, wishDirection * speed, airAcceleration * dt);
        }

        float gravity = velocity.y > 0f ? riseGravity : fallGravity;
        float vertical = Mathf.Max(velocity.y - gravity * dt, -maxFallSpeed);
        return new Vector3(horizontal.x, vertical, horizontal.z);
    }

    private void UpdateSlideState(Vector3 velocity, Vector3 wishDirection)
    {
        if (IsSliding)
        {
            // Майже нульова реальна швидкість означає, що врізались у стіну
            bool hitWall = new Vector2(velocity.x, velocity.z).magnitude < 1f;
            if (!crouchHeld || !IsGrounded || hitWall || currentSlideSpeed <= crouchSpeed) StopSlide();
            return;
        }

        bool canSlide = slideBufferTimer > 0f && crouchHeld && IsGrounded
            && IsSprinting && slideCooldownTimer <= 0f;
        if (!canSlide) return;

        IsSliding = true;
        slideBufferTimer = 0f;
        slideDirection = wishDirection.normalized;
        float speed = new Vector2(velocity.x, velocity.z).magnitude;
        currentSlideSpeed = Mathf.Clamp(speed, slideSpeed, maxSlideSpeed);
    }

    private Vector3 SlideVelocity(float dt)
    {
        Vector3 direction = AlongGround(slideDirection);

        // Вниз по схилу розганяємось, вгору швидше гальмуємо
        float deceleration = (slideSpeed - crouchSpeed) / slideDuration;
        currentSlideSpeed -= (deceleration + direction.y * slideSlopeAcceleration) * dt;
        currentSlideSpeed = Mathf.Min(currentSlideSpeed, maxSlideSpeed);

        return direction * Mathf.Max(currentSlideSpeed, 0f);
    }

    private void StopSlide()
    {
        if (!IsSliding) return;
        IsSliding = false;
        slideCooldownTimer = slideCooldown;
    }

    private void UpdateCrouch()
    {
        // Капсула тварини така сама, як у того, хто присів, тож потім завжди є місце хоча б присісти
        if (AnimalForm || crouchHeld) SetCrouch(true);
        else if (IsCrouching && CanStand()) SetCrouch(false);
    }

    private void SetCrouch(bool crouch)
    {
        IsCrouching = crouch;
        float height = (crouch ? crouchHeight : standHeight) * Size;
        capsule.height = height;
        capsule.radius = standRadius * Size;
        // Зсуваємо центр вниз, щоб ноги лишалися на землі
        capsule.center = standCenter + Vector3.down * ((standHeight - height) / 2f);
    }

    private bool CheckGround()
    {
        groundNormal = Vector3.up;
        groundGap = 0f;

        float radius = capsule.radius * 0.9f;
        Vector3 origin = rb.position + capsule.center;
        float toFeet = capsule.height / 2f - radius;

        // Сфера, а не промінь: стоїмо надійно навіть на краю блока.
        // Початок трохи піднімаємо, бо сфера не бачить того, чого вже торкається
        const float lift = 0.1f;
        if (!Physics.SphereCast(origin + Vector3.up * lift, radius, Vector3.down, out RaycastHit hit,
                toFeet + lift + GroundProbeDistance, groundMask, QueryTriggerInteraction.Ignore))
            return false;

        Vector3 normal = hit.normal;
        // На ребрі сфера повертає похилу нормаль, тому уточнюємо її променем
        if (Physics.Raycast(hit.point + Vector3.up * 0.1f, Vector3.down, out RaycastHit surface,
                0.2f, groundMask, QueryTriggerInteraction.Ignore) && surface.normal.y > normal.y)
            normal = surface.normal;

        if (Vector3.Angle(normal, Vector3.up) > maxSlopeAngle) return false;

        groundNormal = normal;
        // Менша сфера на схилі має більший зазор до поверхні, віднімаємо його
        float slopeGap = (capsule.radius - radius) * (1f / normal.y - 1f);
        groundGap = Mathf.Max(hit.distance - lift - toFeet - slopeGap, 0f);
        return true;
    }

    private bool CanStand()
    {
        if (!IsCrouching) return true;

        float radius = capsule.radius * 0.9f;
        float distance = standHeight * Size - capsule.height / 2f - radius;
        return !Physics.SphereCast(rb.position + capsule.center, radius, Vector3.up, out _,
            distance, groundMask, QueryTriggerInteraction.Ignore);
    }

    private Vector3 AlongGround(Vector3 direction)
    {
        return Vector3.ProjectOnPlane(direction, groundNormal).normalized;
    }

    public Vector3 SpawnPosition => spawnPosition;

    public void Respawn(Vector3 position)
    {
        StopSlide();
        sprintToggled = false;
        IsGrounded = false;
        Rooted = false;
        IsFlying = false;
        dash = Vector3.zero;
        transform.position = rb.position = position;
        rb.linearVelocity = Vector3.zero;
    }
}