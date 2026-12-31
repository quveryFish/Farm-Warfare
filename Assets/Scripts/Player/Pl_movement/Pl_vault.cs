using UnityEngine;

// Перелізання через перешкоди, як у Rainbow Six Siege.
// Тонку перешкоду гравець перелазить, на товсту вилазить зверху.
// Коли починати і чим рухати після, вирішує Pl_move.
[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public class Pl_vault : MonoBehaviour
{
    private const float TopClearance = 0.05f;

    [Header("Яку перешкоду можна подолати")]
    [SerializeField] private float minHeight = 0.6f;
    [SerializeField] private float maxHeight = 1.7f;
    [Tooltip("Товстіші перешкоди не перелазимо, а вилазимо на них")]
    [SerializeField] private float maxThickness = 1.2f;
    [Tooltip("Відстань від тіла гравця до перешкоди")]
    [SerializeField] private float reach = 0.7f;
    [Tooltip("Наскільки прямо треба дивитися на перешкоду")]
    [SerializeField] private float maxLookAngle = 45f;
    [SerializeField] private LayerMask obstacleMask = Physics.DefaultRaycastLayers;

    [Header("Рух")]
    [SerializeField] private float duration = 0.65f;
    [SerializeField] private float minExitSpeed = 2.5f;
    [SerializeField] private float maxExitSpeed = 6f;

    [SerializeField] private bool showPrompt = true;

    private readonly Collider[] overlaps = new Collider[16];
    private Rigidbody rb;
    private CapsuleCollider capsule;
    private float feetOffset;

    private Vector3 startFeet;
    private Vector3 endFeet;
    private float crestY;
    private Vector3 exitVelocity;
    private GUIStyle promptStyle;

    public bool IsVaulting { get; private set; }
    // Від 0 до 1, для нахилу камери та анімації тіла
    public float Progress { get; private set; }
    // Верх перешкоди навпроти гравця, туди тіло спирається рукою
    public Vector3 HandPoint { get; private set; }
    public bool PromptVisible { get; set; }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        capsule = GetComponent<CapsuleCollider>();
        feetOffset = capsule.height / 2f - capsule.center.y;
    }

    // Чи є перед гравцем перешкода, яку можна подолати. bodyHeight - зріст пригнувшись
    public bool FindVault(Vector3 lookDirection, float bodyHeight, out Vector3 end, out float crest)
    {
        end = default;
        crest = 0f;
        Vector3 feet = rb.position + Vector3.down * feetOffset;

        // 1. Стінка попереду
        Vector3 origin = feet + Vector3.up * (minHeight - 0.05f);
        if (!Physics.Raycast(origin, lookDirection, out RaycastHit wall, capsule.radius + reach,
                obstacleMask, QueryTriggerInteraction.Ignore))
            return false;
        // Через гравців і рухомі предмети не лазимо
        if (wall.rigidbody != null || Mathf.Abs(wall.normal.y) > 0.3f) return false;

        Vector3 into = new Vector3(-wall.normal.x, 0f, -wall.normal.z).normalized;
        if (Vector3.Angle(into, lookDirection) > maxLookAngle) return false;

        // 2. Верх перешкоди
        Vector3 face = new Vector3(wall.point.x, feet.y, wall.point.z);
        if (!Physics.Raycast(face + into * 0.05f + Vector3.up * (maxHeight + 0.1f), Vector3.down,
                out RaycastHit top, maxHeight + 0.1f, obstacleMask, QueryTriggerInteraction.Ignore))
            return false;
        float height = top.point.y - feet.y;
        if (height < minHeight || height > maxHeight || top.normal.y < 0.7f) return false;
        crest = top.point.y + TopClearance;
        Vector3 edge = top.point + into * 0.08f;
        HandPoint = edge + Vector3.Cross(into, Vector3.up) * 0.3f;

        // 3. Товщина: йдемо вглиб, доки під нами є верх
        float thickness = 0.05f;
        while (thickness <= maxThickness && Physics.Raycast(
                   face + into * thickness + Vector3.up * (height + 0.15f), Vector3.down, 0.3f,
                   obstacleMask, QueryTriggerInteraction.Ignore))
            thickness += 0.05f;

        bool climbOnTop = thickness > maxThickness;
        float endDistance = climbOnTop ? capsule.radius + 0.1f : thickness + capsule.radius + 0.1f;
        end = face + into * endDistance;
        end.y = crest;

        if (!climbOnTop)
        {
            // Трохи опускаємось за перешкодою, далі гравець падає сам
            float lowest = crest - 0.6f;
            if (Physics.Raycast(end, Vector3.down, out RaycastHit ground, 0.6f,
                    obstacleMask, QueryTriggerInteraction.Ignore))
                lowest = ground.point.y + 0.02f;
            end.y = lowest;
        }

        // 4. Чи вистачає місця: над собою, над перешкодою і в кінці
        Vector3 raised = new Vector3(feet.x, crest, feet.z);
        Vector3 middle = face + into * (climbOnTop ? endDistance : thickness / 2f);
        middle.y = crest;
        return IsFree(raised, bodyHeight) && IsFree(middle, bodyHeight) && IsFree(end, bodyHeight);
    }

    public void Begin(Vector3 end, float crest)
    {
        startFeet = rb.position + Vector3.down * feetOffset;
        endFeet = end;
        crestY = crest;

        Vector3 velocity = rb.linearVelocity;
        float speed = new Vector2(velocity.x, velocity.z).magnitude;
        Vector3 direction = new Vector3(end.x - startFeet.x, 0f, end.z - startFeet.z).normalized;
        exitVelocity = direction * Mathf.Clamp(speed, minExitSpeed, maxExitSpeed);

        rb.linearVelocity = Vector3.zero;
        rb.isKinematic = true;
        IsVaulting = true;
        Progress = 0f;
        PromptVisible = false;
    }

    public void Tick(float dt)
    {
        Progress = Mathf.Min(Progress + dt / duration, 1f);

        // Спершу піднімаємось, потім переносимо тіло вперед і опускаємось
        float up = Mathf.SmoothStep(0f, 1f, Progress / 0.5f);
        float forward = Mathf.SmoothStep(0f, 1f, (Progress - 0.25f) / 0.75f);
        float down = Mathf.SmoothStep(0f, 1f, (Progress - 0.75f) / 0.25f);

        Vector3 feet = Vector3.Lerp(startFeet, endFeet, forward);
        feet.y = Mathf.Lerp(Mathf.Lerp(startFeet.y, crestY, up), endFeet.y, down);
        Vector3 position = feet + Vector3.up * feetOffset;

        if (Progress < 1f)
        {
            rb.MovePosition(position);
            return;
        }

        rb.isKinematic = false;
        rb.position = position;
        rb.linearVelocity = exitVelocity;
        IsVaulting = false;
    }

    // Гравця вбито посеред перелізання
    public void Cancel()
    {
        PromptVisible = false;
        if (!IsVaulting) return;
        IsVaulting = false;
        rb.isKinematic = false;
    }

    private bool IsFree(Vector3 feet, float bodyHeight)
    {
        float radius = capsule.radius * 0.9f;
        Vector3 bottom = feet + Vector3.up * (radius + 0.02f);
        Vector3 top = feet + Vector3.up * Mathf.Max(bodyHeight - radius, radius + 0.02f);
        int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, overlaps,
            obstacleMask, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
            if (overlaps[i] != capsule) return false;
        return true;
    }

    // Тимчасова підказка, поки в грі немає свого HUD
    private void OnGUI()
    {
        if (!showPrompt || !PromptVisible) return;

        float scale = Hud.Scale;
        promptStyle ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter };
        promptStyle.fontSize = Mathf.RoundToInt(24f * scale);
        GUI.Box(new Rect(Screen.width / 2f - 130f * scale, Screen.height * 0.65f, 260f * scale, 42f * scale),
            TouchInput.Enabled ? "Jump to climb over" : "[Space] Climb over", promptStyle);
    }
}
