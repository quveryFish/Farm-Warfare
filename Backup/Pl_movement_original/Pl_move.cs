using UnityEngine;

public class Pl_move : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float fovSmoothTime = 0.2f;

    [Header("Стрибок і присідання")]
    [SerializeField] private float jumpForce = 3f;
    [SerializeField] private float crouchSpeed = 2.5f;
    [SerializeField] private float crouchHeight = 1f;

    [Header("Ковзання")]
    [SerializeField] private float slideSpeed = 13f;
    [SerializeField] private float slideDuration = 1.2f;

    private Rigidbody rb;
    private CapsuleCollider capsule;
    private Vector3 movementInput;
    private Vector3 slideDirection;
    private bool isSprinting;
    private bool isCrouching;
    private bool isSliding;
    private float slideTimer;
    private Camera playerCamera;
    private float normalFov;
    private float fovVelocity;
    private float standHeight;
    private Vector3 standCenter;
    private float standCameraY;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        capsule = GetComponent<CapsuleCollider>();
        playerCamera = Camera.main;
        normalFov = playerCamera.fieldOfView;

        standHeight = capsule.height;
        standCenter = capsule.center;
        standCameraY = playerCamera.transform.localPosition.y;
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.LeftShift))
        {
            isSprinting = !isSprinting;
        }

        float horizontal = Input.GetAxis("Horizontal");
        float vertical = Input.GetAxis("Vertical");

        movementInput = Vector3.ClampMagnitude(
            new Vector3(horizontal, 0f, vertical),
            1f);

        bool grounded = IsGrounded();

        // Ковзання: біжимо і натискаємо присідання
        if (Input.GetKeyDown(KeyCode.LeftControl) && isSprinting && grounded && movementInput.magnitude > 0.1f)
        {
            isSliding = true;
            slideTimer = slideDuration;
            slideDirection = transform.TransformDirection(movementInput).normalized;
        }

        // Ковзання закінчується по часу або коли відпустили клавішу
        if (isSliding && (slideTimer <= 0f || !Input.GetKey(KeyCode.LeftControl)))
        {
            isSliding = false;
        }

        // Стрибок (також перериває ковзання)
        if (Input.GetKeyDown(KeyCode.Space) && grounded && CanStand())
        {
            isSliding = false;
            rb.linearVelocity = new Vector3(rb.linearVelocity.x, jumpForce, rb.linearVelocity.z);
        }

        // Присідання: тримаємо клавішу. Встаємо, тільки якщо над головою вільно
        if (Input.GetKey(KeyCode.LeftControl))
        {
            SetCrouch(true);
        }
        else if (isCrouching && CanStand())
        {
            SetCrouch(false);
        }

        UpdateCamera();
    }

    private void FixedUpdate()
    {
        Vector3 movement;

        if (isSliding)
        {
            // Швидкість плавно падає від slideSpeed до crouchSpeed
            float speed = Mathf.Lerp(crouchSpeed, slideSpeed, slideTimer / slideDuration);
            movement = slideDirection * speed;
            slideTimer -= Time.fixedDeltaTime;
        }
        else
        {
            float speed = moveSpeed;
            if (isCrouching) speed = crouchSpeed;
            else if (isSprinting) speed = moveSpeed * 1.5f;

            movement = transform.TransformDirection(movementInput) * speed;
        }

        rb.linearVelocity = new Vector3(movement.x, rb.linearVelocity.y, movement.z);
    }

    private void SetCrouch(bool crouch)
    {
        isCrouching = crouch;

        float height = crouch ? crouchHeight : standHeight;
        capsule.height = height;
        // Зсуваємо центр вниз, щоб ноги лишалися на землі
        capsule.center = standCenter + Vector3.down * (standHeight - height) / 2f;
    }

    private void UpdateCamera()
    {
        // Опускаємо камеру при присіданні
        Vector3 position = playerCamera.transform.localPosition;
        float targetY = standCameraY - (isCrouching ? standHeight - crouchHeight : 0f);
        position.y = Mathf.MoveTowards(position.y, targetY, 6f * Time.deltaTime);
        playerCamera.transform.localPosition = position;

        float targetFov = normalFov + (isSliding ? 15f : isSprinting && !isCrouching ? 10f : 0f);
        playerCamera.fieldOfView = Mathf.SmoothDamp(
            playerCamera.fieldOfView,
            targetFov,
            ref fovVelocity,
            fovSmoothTime);
    }

    private bool IsGrounded()
    {
        return Physics.Raycast(
            capsule.bounds.center,
            Vector3.down,
            capsule.bounds.extents.y + 0.1f,
            Physics.AllLayers,
            QueryTriggerInteraction.Ignore);
    }

    private bool CanStand()
    {
        if (!isCrouching) return true;

        float radius = capsule.radius * 0.9f;
        float distance = standHeight - capsule.height / 2f - radius;

        return !Physics.SphereCast(
            capsule.bounds.center,
            radius,
            Vector3.up,
            out _,
            distance,
            Physics.AllLayers,
            QueryTriggerInteraction.Ignore);
    }
}