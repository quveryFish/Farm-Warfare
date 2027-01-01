using UnityEngine;

// Мішень, яка відстрілюється, щоб було на чому перевірити шкоду, смерть і переродження.
// Стріляє лише в озброєного гравця поблизу, а замаскованого не чіпає.
[RequireComponent(typeof(Health), typeof(WeaponEffects), typeof(AudioSource))]
public class DummyShooter : MonoBehaviour, IAffected
{
    [SerializeField] private float radius = 13f;
    [SerializeField] private float damage = 14f;
    [SerializeField] private float interval = 0.7f;
    [Tooltip("Скільки часу гравець має, щоб сховатися, коли його помітили")]
    [SerializeField] private float noticeTime = 1.2f;
    [SerializeField] private float spread = 2.5f;
    [SerializeField] private float muzzleHeight = 1.2f;
    [SerializeField] private float turnSpeed = 240f;

    private Health health;
    private WeaponEffects effects;
    private AudioSource sound;
    private Pl_life target;
    private float timer;
    private float helplessTimer;

    private void Awake()
    {
        health = GetComponent<Health>();
        effects = GetComponent<WeaponEffects>();
        sound = GetComponent<AudioSource>();
    }

    private void Start()
    {
        target = FindFirstObjectByType<Pl_life>();
        timer = noticeTime;
    }

    private void Update()
    {
        helplessTimer -= Time.deltaTime;
        Vector3 eye = transform.position + Vector3.up * muzzleHeight;
        if (health.IsDead || helplessTimer > 0f || target == null || !target.IsNoticeable || !Sees(eye, target.Middle))
        {
            timer = noticeTime;
            return;
        }

        Vector3 aim = target.Middle - eye;
        Quaternion facing = Quaternion.LookRotation(new Vector3(aim.x, 0f, aim.z));
        transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, turnSpeed * Time.deltaTime);

        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = interval;
        Shoot(eye, aim.normalized);
    }

    // Оглушена чи засліплена мішень просто не стріляє
    public void Stun(float seconds) => helplessTimer = Mathf.Max(helplessTimer, seconds);
    public void Blind(float seconds) => helplessTimer = Mathf.Max(helplessTimer, seconds);
    public void Disarm(float seconds) => helplessTimer = Mathf.Max(helplessTimer, seconds);
    public void Push(Vector3 velocity) { }

    private bool Sees(Vector3 eye, Vector3 point)
    {
        if ((point - eye).sqrMagnitude > radius * radius || Cloud.Hides(eye, point)) return false;
        Vector3 direction = (point - eye).normalized;
        return Cast(eye, direction, out RaycastHit hit) && hit.collider.GetComponentInParent<Pl_life>() == target;
    }

    private void Shoot(Vector3 eye, Vector3 direction)
    {
        Vector2 offset = Random.insideUnitCircle * Mathf.Tan(spread * Mathf.Deg2Rad);
        Quaternion turn = Quaternion.LookRotation(direction);
        direction = (turn * new Vector3(offset.x, offset.y, 1f)).normalized;
        Vector3 muzzle = eye + direction * 0.6f;

        sound.pitch = Random.Range(0.95f, 1.05f);
        sound.Play();
        effects.ShowFlash(muzzle);
        if (!Cast(eye, direction, out RaycastHit hit))
        {
            effects.ShowTracer(muzzle, eye + direction * 60f);
            return;
        }

        effects.ShowTracer(muzzle, hit.point);
        Health victim = hit.collider.GetComponentInParent<Health>();
        if (victim != null) victim.TakeDamage(damage, hit.point, direction, health);
        else effects.ShowImpact(hit.point, hit.normal);
    }

    // Промінь починається вже за власним колайдером
    private static bool Cast(Vector3 eye, Vector3 direction, out RaycastHit hit)
    {
        return Physics.Raycast(eye + direction * 0.6f, direction, out hit, 60f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }
}
