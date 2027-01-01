using UnityEngine;

// Смерть і переродження гравця. Скільки здоров'я, знає Health, а тут - що стається, коли воно закінчилось:
// тіло відкидає пострілом, камера стежить за ним, і за кілька секунд гравець знову тварина десь на карті.
[RequireComponent(typeof(Health), typeof(Pl_disguise), typeof(Pl_move))]
[RequireComponent(typeof(Pl_status), typeof(Pl_ability))]
public class Pl_life : MonoBehaviour
{
    [SerializeField] private Pl_cameraMove look;
    [Tooltip("Де перероджуватись: випадкове місце серед тварин. Якщо порожньо - на старті")]
    [SerializeField] private AnimalHerd herd;

    [SerializeField] private float respawnTime = 4f;
    [Tooltip("Скільки секунд тіло ще лежить після переродження")]
    [SerializeField] private float bodyTime = 6f;

    [Header("Відкидання, м/с")]
    [SerializeField] private float pushSpeed = 3f;
    [SerializeField] private float liftSpeed = 2f;

    [Header("Камера після смерті")]
    [SerializeField] private float cameraHeight = 0.5f;
    [SerializeField] private float cameraDistance = 3.5f;
    [SerializeField] private float cameraTime = 0.5f;

    private Health health;
    private Pl_disguise disguise;
    private Pl_move move;
    private Pl_vault vault;
    private Pl_weapons weapons;
    private Pl_status status;
    private Pl_ability ability;
    private Rigidbody rb;
    private Collider capsule;
    private float timer;
    private float cameraFrom;

    public Pl_cameraMove Look => look;
    public bool IsDead => health.IsDead;
    public bool IsArmed => !IsDead && disguise.IsArmed;
    // Чи може його помітити ворог
    public bool IsNoticeable => IsArmed && !status.Invisible;
    // Середина тіла, яким воно є зараз: пригнувшись чи зменшившись, нижче
    public Vector3 Middle => capsule.bounds.center;
    public float RespawnIn => Mathf.Max(timer, 0f);

    private void Awake()
    {
        health = GetComponent<Health>();
        disguise = GetComponent<Pl_disguise>();
        move = GetComponent<Pl_move>();
        vault = GetComponent<Pl_vault>();
        weapons = GetComponent<Pl_weapons>();
        status = GetComponent<Pl_status>();
        ability = GetComponent<Pl_ability>();
        health.SetMax(weapons.Character.maxHealth);
        rb = GetComponent<Rigidbody>();
        capsule = GetComponent<Collider>();
        // Крізь тіла вбитих можна пройти
        capsule.excludeLayers = 1 << Ragdoll.Layer;
    }

    private void OnEnable()
    {
        health.Died += Die;
    }

    private void OnDisable()
    {
        health.Died -= Die;
    }

    private void Update()
    {
        if (!IsDead) return;
        timer -= Time.deltaTime;
        float back = Mathf.SmoothStep(cameraFrom, 1f, (respawnTime - timer) / cameraTime);
        look.SetThirdPerson(back, cameraHeight, cameraDistance);
        if (timer <= 0f) Respawn();
    }

    private void Die()
    {
        timer = respawnTime;
        // Спершу зняти ефекти, щоб тіло не лишилося прозорим
        ability.Cancel();
        status.Clear();
        // Замаскований уже дивиться від третьої особи
        cameraFrom = disguise.IsAnimal ? 1f : 0f;

        Vector3 velocity = rb.linearVelocity;
        Ragdoll body = disguise.Die();
        Vector3 away = Vector3.ProjectOnPlane(health.HitDirection, Vector3.up).normalized;
        body.Launch(velocity, away * pushSpeed + Vector3.up * liftSpeed, health.HitPoint);
        look.Follow = body.Center;
        Destroy(body.gameObject, respawnTime + bodyTime);

        vault.Cancel();
        SetControl(false);
        rb.linearVelocity = Vector3.zero;
        rb.isKinematic = true;
    }

    private void Respawn()
    {
        look.Follow = null;
        rb.isKinematic = false;
        MoveToFreePlace();
        SetControl(true);

        weapons.Refill();
        ability.Refill();
        health.Restore();
        disguise.Revive();
    }

    public void MoveToFreePlace()
    {
        Vector3 place = move.SpawnPosition;
        if (herd != null && herd.FindPlace(out Vector3 free)) place = free + Vector3.down * move.FeetHeight;
        move.Respawn(place);
    }

    private void SetControl(bool value)
    {
        capsule.enabled = value;
        move.enabled = value;
        weapons.enabled = value;
    }
}
