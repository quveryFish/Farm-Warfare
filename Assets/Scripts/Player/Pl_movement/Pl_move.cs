using UnityEngine;
public class Pl_move: MonoBehaviour
{
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float fovSmoothTime = 0.2f;
    private Rigidbody rb;
    private Vector3 movementInput;
    private bool isSprinting;
    private Camera playerCamera;
    private float normalFov;
    private float fovVelocity;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        playerCamera = Camera.main;
        normalFov = playerCamera.fieldOfView;
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.LeftShift))
        {
            if (!isSprinting)
            {
                moveSpeed *= 1.5f;
                isSprinting = true;
            }
            else
            {
                moveSpeed /= 1.5f;
                isSprinting = false;
            }
        }

        float horizontal = Input.GetAxis("Horizontal");
        float vertical = Input.GetAxis("Vertical");

        movementInput = Vector3.ClampMagnitude(
            new Vector3(horizontal, 0f, vertical),
            1f);
    }

    private void FixedUpdate()
    {
        Vector3 movement = transform.TransformDirection(movementInput) * moveSpeed;

        rb.linearVelocity = new Vector3(movement.x, rb.linearVelocity.y, movement.z);

        float targetFov = normalFov + (isSprinting ? 10f : 0f);
        playerCamera.fieldOfView = Mathf.SmoothDamp(
            playerCamera.fieldOfView,
            targetFov,
            ref fovVelocity,
            fovSmoothTime);
    }
}
